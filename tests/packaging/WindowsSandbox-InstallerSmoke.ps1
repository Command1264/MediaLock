[CmdletBinding()]
param(
    [string] $ArtifactRoot = 'C:\MediaLockArtifacts',
    [string] $ResultPath = 'C:\MediaLockResults\installer-smoke.json'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

trap {
    $failureResult = [ordered]@{
        passed = $false
        error = $_.Exception.Message
        scriptStackTrace = $_.ScriptStackTrace
    }

    $failureResultDirectory = Split-Path -Parent $ResultPath
    New-Item -ItemType Directory -Path $failureResultDirectory -Force |
        Out-Null
    $failureResult |
        ConvertTo-Json |
        Set-Content -LiteralPath $ResultPath -Encoding utf8
    exit 1
}

function Assert-Condition {
    param(
        [Parameter(Mandatory)]
        [bool] $Condition,

        [Parameter(Mandatory)]
        [string] $Message
    )

    if (-not $Condition) {
        throw $Message
    }
}

function Get-MediaLockUninstallEntry {
    $uninstallRoot = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall'
    if (-not (Test-Path -LiteralPath $uninstallRoot)) {
        return $null
    }

    Get-ChildItem -LiteralPath $uninstallRoot |
        ForEach-Object { Get-ItemProperty $_.PSPath } |
        Where-Object { $_.DisplayName -eq 'Media Lock' } |
        Select-Object -First 1
}

function Invoke-Installer {
    param(
        [Parameter(Mandatory)]
        [string] $Path
    )

    $process = Start-Process `
        -FilePath $Path `
        -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/CURRENTUSER' `
        -Wait `
        -PassThru
    Assert-Condition ($process.ExitCode -eq 0) "Installer failed with exit code $($process.ExitCode)."
}

function Invoke-Uninstaller {
    param(
        [Parameter(Mandatory)]
        [string] $Path
    )

    $process = Start-Process `
        -FilePath $Path `
        -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' `
        -Wait `
        -PassThru
    Assert-Condition ($process.ExitCode -eq 0) "Uninstaller failed with exit code $($process.ExitCode)."
}

$manifestPath = Get-ChildItem `
    -LiteralPath $ArtifactRoot `
    -Filter 'MediaLock-*-win-x64.manifest.json' `
    -File |
    Select-Object -First 1 -ExpandProperty FullName
Assert-Condition (-not [string]::IsNullOrWhiteSpace($manifestPath)) 'Manifest was not found.'

$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
$archivePath = Join-Path $ArtifactRoot $manifest.archive.fileName
$installerPath = Join-Path $ArtifactRoot $manifest.installer.fileName
$archiveHash = (Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash.ToLowerInvariant()
$installerHash = (Get-FileHash -LiteralPath $installerPath -Algorithm SHA256).Hash.ToLowerInvariant()
Assert-Condition ($manifest.schemaVersion -eq 4) 'Manifest schemaVersion must be 4.'
Assert-Condition ($manifest.singleFileCompressed -eq $true) `
    'Manifest must declare single-file compression.'
Assert-Condition (-not $manifest.sourceDirty) 'Sandbox artifacts must come from a clean source.'
Assert-Condition ($archiveHash -eq $manifest.archive.sha256) 'Archive SHA-256 mismatch.'
Assert-Condition ($installerHash -eq $manifest.installer.sha256) 'Installer SHA-256 mismatch.'
Assert-Condition (
    (Get-AuthenticodeSignature -LiteralPath $installerPath).Status -eq 'NotSigned') `
    'Installer must be explicitly unsigned.'

$installRoot = Join-Path $env:LOCALAPPDATA 'Programs\MediaLock'
$installedExe = Join-Path $installRoot 'MediaLock.exe'
$browserRoot = Join-Path $installRoot 'BrowserIntegration'
$browserHost = Join-Path $browserRoot 'MediaLock.BrowserHost.exe'
$browserHostConfiguration = Join-Path $browserRoot 'browser-host.json'
$browserPackageReceipt = Join-Path $browserRoot 'browser-package.json'
$nativeMessagingManifest = Join-Path $browserRoot 'native-host-manifest.json'
$extensionRoot = Join-Path $browserRoot 'Extension'
$nativeHostKey =
    'HKCU:\Software\Google\Chrome\NativeMessagingHosts\com.command1264.medialock.browser'
$uninstaller = Join-Path $installRoot 'unins000.exe'
$shortcut = Join-Path `
    $env:APPDATA `
    'Microsoft\Windows\Start Menu\Programs\Media Lock\Media Lock.lnk'
$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$userDataRoot = Join-Path $env:LOCALAPPDATA 'MediaLock'
$retainedMarker = Join-Path $userDataRoot 'installer-smoke-retained.txt'

Assert-Condition (-not (Test-Path -LiteralPath $installRoot)) `
    "Sandbox install root was not clean: $installRoot"
Assert-Condition ($null -eq (Get-MediaLockUninstallEntry)) `
    'Sandbox already contained a Media Lock uninstall entry.'
Assert-Condition (-not (Test-Path -LiteralPath $nativeHostKey)) `
    'Sandbox already contained the Media Lock Native Messaging registration.'

$initialStartupProperty =
    (Get-ItemProperty -Path $runKey).PSObject.Properties['MediaLock']
Assert-Condition ($null -eq $initialStartupProperty) `
    'Sandbox already contained a Media Lock startup value.'

Invoke-Installer -Path $installerPath
$installedEntry = Get-MediaLockUninstallEntry
Assert-Condition (Test-Path -LiteralPath $installedExe -PathType Leaf) `
    'Installed MediaLock.exe was not found.'
Assert-Condition (Test-Path -LiteralPath $browserHost -PathType Leaf) `
    'Installed Browser Host was not found.'
Assert-Condition (Test-Path -LiteralPath $browserHostConfiguration -PathType Leaf) `
    'Installed Browser Host configuration was not found.'
Assert-Condition (Test-Path -LiteralPath $browserPackageReceipt -PathType Leaf) `
    'Installed Browser Integration ownership receipt was not found.'
Assert-Condition (Test-Path -LiteralPath $nativeMessagingManifest -PathType Leaf) `
    'Installed Native Messaging manifest was not found.'
Assert-Condition (Test-Path -LiteralPath $extensionRoot -PathType Container) `
    'Installed Extension directory was not found.'
Assert-Condition (Test-Path -LiteralPath $shortcut -PathType Leaf) `
    'Current-user Start Menu shortcut was not found.'
$startAppDeadline = [DateTime]::UtcNow.AddSeconds(10)
do {
    $startApps = @(Get-StartApps | Where-Object { $_.Name -eq 'Media Lock' })
    if ($startApps.Count -eq 1) {
        break
    }

    Start-Sleep -Milliseconds 500
} while ([DateTime]::UtcNow -lt $startAppDeadline)
Assert-Condition ($startApps.Count -eq 1) `
    'Windows did not index exactly one Media Lock Start app within ten seconds.'
Assert-Condition ($null -ne $installedEntry) 'Installed apps entry was not found.'
Assert-Condition ($installedEntry.DisplayVersion -eq $manifest.version) `
    'Installed apps version does not match the manifest.'
Assert-Condition (
    (Get-FileHash -LiteralPath $installedExe -Algorithm SHA256).Hash.ToLowerInvariant() -eq
        $manifest.executable.sha256) `
    'Installed executable does not match the staged payload.'
Assert-Condition (
    (Get-FileHash -LiteralPath $browserHost -Algorithm SHA256).Hash.ToLowerInvariant() -eq
        $manifest.browserIntegration.nativeHost.sha256) `
    'Installed Browser Host does not match the staged payload.'
Assert-Condition (
    (Get-FileHash -LiteralPath $browserHostConfiguration -Algorithm SHA256).Hash.ToLowerInvariant() -eq
        $manifest.browserIntegration.configuration.sha256) `
    'Installed Browser Host configuration does not match the staged payload.'
Assert-Condition (
    (Get-FileHash -LiteralPath $browserPackageReceipt -Algorithm SHA256).Hash.ToLowerInvariant() -eq
        $manifest.browserIntegration.ownershipReceipt.sha256) `
    'Installed Browser Integration ownership receipt does not match the staged payload.'
$hostStartInfo = [Diagnostics.ProcessStartInfo]::new()
$hostStartInfo.FileName = $browserHost
$hostStartInfo.Arguments =
    'chrome-extension://kggfkkiifnclhhmibdglkbdfbacakemn/'
$hostStartInfo.UseShellExecute = $false
$hostStartInfo.CreateNoWindow = $true
$hostStartInfo.RedirectStandardInput = $true
$hostStartInfo.RedirectStandardOutput = $true
$hostStartInfo.RedirectStandardError = $true
$hostProcess = [Diagnostics.Process]::Start($hostStartInfo)
try {
    $hostProcess.StandardInput.Close()
    Assert-Condition ($hostProcess.WaitForExit(10000)) `
        'Installed self-contained Browser Host did not exit within its bounded connection timeout.'
    Assert-Condition ($hostProcess.ExitCode -eq 0) `
        "Installed self-contained Browser Host failed its clean launch probe: $($hostProcess.StandardError.ReadToEnd())"
}
finally {
    if (-not $hostProcess.HasExited) {
        $hostProcess.Kill()
        $hostProcess.WaitForExit()
    }

    $hostProcess.Dispose()
}
$installedBrowserPackage =
    Get-Content -LiteralPath $browserPackageReceipt -Raw | ConvertFrom-Json
Assert-Condition ($installedBrowserPackage.schemaVersion -eq 1) `
    'Installed Browser Integration ownership receipt used an unexpected schema.'
Assert-Condition ($installedBrowserPackage.version -eq $manifest.version -and
    $installedBrowserPackage.sourceCommit -eq $manifest.sourceCommit) `
    'Installed Browser Integration ownership receipt did not match artifact provenance.'
$installedNativeManifest =
    Get-Content -LiteralPath $nativeMessagingManifest -Raw | ConvertFrom-Json
Assert-Condition ($installedNativeManifest.name -eq 'com.command1264.medialock.browser') `
    'Installed Native Messaging manifest used an unexpected Host name.'
Assert-Condition ([string]::Equals(
    [string]$installedNativeManifest.path,
    $browserHost,
    [StringComparison]::Ordinal)) `
    'Installed Native Messaging manifest did not point to the installed Browser Host.'
Assert-Condition ($installedNativeManifest.type -eq 'stdio') `
    'Installed Native Messaging manifest did not use stdio.'
Assert-Condition ($installedNativeManifest.allowed_origins.Count -eq 1 -and
    $installedNativeManifest.allowed_origins[0] -eq
        'chrome-extension://kggfkkiifnclhhmibdglkbdfbacakemn/') `
    'Installed Native Messaging manifest did not pin the production Extension.'
Assert-Condition (Test-Path -LiteralPath $nativeHostKey) `
    'Native Messaging registration was not created.'
Assert-Condition ([string]::Equals(
    [string](Get-Item -LiteralPath $nativeHostKey).GetValue(''),
    $nativeMessagingManifest,
    [StringComparison]::Ordinal)) `
    'Native Messaging registration did not name the owned manifest.'
Assert-Condition ($null -eq (Get-ItemProperty -Path $runKey).PSObject.Properties['MediaLock']) `
    'Installer enabled login startup without user consent.'

New-Item -ItemType Directory -Path $userDataRoot -Force | Out-Null
Set-Content -LiteralPath $retainedMarker -Value 'retain' -Encoding ascii -NoNewline
$installedStartupValue = '"{0}" --startup' -f $installedExe
Set-ItemProperty -Path $runKey -Name 'MediaLock' -Value $installedStartupValue
$installedAppProcess = Start-Process -FilePath $installedExe -PassThru
$activeHostProcess = $null
try {
    Start-Sleep -Seconds 2
    $activeHostStartInfo = [Diagnostics.ProcessStartInfo]::new()
    $activeHostStartInfo.FileName = $browserHost
    $activeHostStartInfo.Arguments =
        'chrome-extension://kggfkkiifnclhhmibdglkbdfbacakemn/'
    $activeHostStartInfo.UseShellExecute = $false
    $activeHostStartInfo.CreateNoWindow = $true
    $activeHostStartInfo.RedirectStandardInput = $true
    $activeHostStartInfo.RedirectStandardOutput = $true
    $activeHostStartInfo.RedirectStandardError = $true
    $activeHostProcess = [Diagnostics.Process]::Start($activeHostStartInfo)
    Start-Sleep -Seconds 2
    Assert-Condition (-not $activeHostProcess.HasExited) `
        'Installed Browser Host did not remain connected for the active-host uninstall test.'

    Invoke-Uninstaller -Path $uninstaller
    Assert-Condition ($installedAppProcess.HasExited -or $installedAppProcess.WaitForExit(10000)) `
        'Uninstall did not close the installed Media Lock process.'
    Assert-Condition ($activeHostProcess.HasExited -or $activeHostProcess.WaitForExit(10000)) `
        'Uninstall did not close the exact package-owned Browser Host process.'
}
finally {
    foreach ($process in @($activeHostProcess, $installedAppProcess)) {
        if ($null -ne $process) {
            if (-not $process.HasExited) {
                $process.Kill()
                $process.WaitForExit()
            }

            $process.Dispose()
        }
    }
}
Assert-Condition (-not (Test-Path -LiteralPath $installedExe)) `
    'Installed executable remained after uninstall.'
Assert-Condition (-not (Test-Path -LiteralPath $browserRoot)) `
    'Browser Integration payload remained after uninstall.'
Assert-Condition (-not (Test-Path -LiteralPath $nativeHostKey)) `
    'Owned Native Messaging registration remained after uninstall.'
Assert-Condition (-not (Test-Path -LiteralPath $shortcut)) `
    'Start Menu shortcut remained after uninstall.'
Assert-Condition ($null -eq (Get-MediaLockUninstallEntry)) `
    'Installed apps entry remained after uninstall.'
Assert-Condition ($null -eq (Get-ItemProperty -Path $runKey).PSObject.Properties['MediaLock']) `
    'Owned login startup value remained after uninstall.'
Assert-Condition (Test-Path -LiteralPath $retainedMarker -PathType Leaf) `
    'Uninstall removed user data without consent.'

Invoke-Installer -Path $installerPath
$portableStartupValue = '"C:\Portable\MediaLock.exe" --startup'
Set-ItemProperty -Path $runKey -Name 'MediaLock' -Value $portableStartupValue
$foreignRoot = 'C:\MediaLockForeign'
$foreignManifest = Join-Path $foreignRoot 'native-host-manifest.json'
New-Item -ItemType Directory -Path $foreignRoot -Force | Out-Null
Set-Content -LiteralPath $foreignManifest -Value '{"owner":"foreign"}' -Encoding ascii -NoNewline
(Get-Item -LiteralPath $nativeHostKey).SetValue(
    '',
    $foreignManifest,
    [Microsoft.Win32.RegistryValueKind]::String)
Invoke-Uninstaller -Path $uninstaller
$remainingStartupProperty =
    (Get-ItemProperty -Path $runKey).PSObject.Properties['MediaLock']
Assert-Condition ($null -ne $remainingStartupProperty) `
    'Uninstall removed a portable-owned startup value.'
Assert-Condition (
    [string]::Equals(
        [string]$remainingStartupProperty.Value,
        $portableStartupValue,
        [StringComparison]::Ordinal)) `
    'Uninstall changed a portable-owned startup value.'
Remove-ItemProperty -Path $runKey -Name 'MediaLock'
$remainingProcesses = @(Get-Process MediaLock -ErrorAction SilentlyContinue)
Assert-Condition ($remainingProcesses.Count -eq 0) `
    'Media Lock process remained after installer transaction smoke.'
Assert-Condition (-not (Test-Path -LiteralPath $installedExe)) `
    'Installed executable remained after portable-ownership uninstall.'
Assert-Condition (Test-Path -LiteralPath $nativeHostKey) `
    'Uninstall removed a replacement foreign Native Messaging registration.'
Assert-Condition ([string]::Equals(
    [string](Get-Item -LiteralPath $nativeHostKey).GetValue(''),
    $foreignManifest,
    [StringComparison]::Ordinal)) `
    'Uninstall changed a replacement foreign Native Messaging registration.'
Remove-Item -LiteralPath $nativeHostKey
Remove-Item -LiteralPath $foreignRoot -Recurse

$result = [ordered]@{
    passed = $true
    version = $manifest.version
    sourceCommit = $manifest.sourceCommit
    archiveSha256 = $archiveHash
    installerSha256 = $installerHash
    installerSignature = 'NotSigned'
    installedPayloadMatched = $true
    startMenuShortcutCreated = $true
    installedAppsEntryCreated = $true
    browserIntegrationPayloadMatched = $true
    ownedNativeMessagingRegistrationRemoved = $true
    foreignNativeMessagingRegistrationPreserved = $true
    startupDisabledByDefault = $true
    ownedStartupRemoved = $true
    portableStartupPreserved = $true
    userDataRetained = $true
    processCount = $remainingProcesses.Count
}

$resultDirectory = Split-Path -Parent $ResultPath
New-Item -ItemType Directory -Path $resultDirectory -Force | Out-Null
$result | ConvertTo-Json | Set-Content -LiteralPath $ResultPath -Encoding utf8
$result | ConvertTo-Json
