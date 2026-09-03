[CmdletBinding()]
param(
    [string] $InnoCompilerPath = "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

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

$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$temporaryRoot = Join-Path `
    ([IO.Path]::GetTempPath()) `
    "MediaLock-InstalledBrowserPackage-Test-$([Guid]::NewGuid().ToString('N'))"
$version = '0.4.0-rc.1'

try {
    New-Item -ItemType Directory -Path $temporaryRoot | Out-Null
    & (Join-Path $repositoryRoot 'eng\Publish-ReleaseCandidate.ps1') `
        -Version $version `
        -OutputRoot $temporaryRoot `
        -InnoCompilerPath $InnoCompilerPath `
        -AllowDirty | Out-Null

    $manifestPath = Join-Path $temporaryRoot "MediaLock-$version-win-x64.manifest.json"
    $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
    Assert-Condition ($manifest.schemaVersion -eq 4) `
        'Installed Browser Integration requires artifact manifest schema 4.'
    Assert-Condition ($manifest.browserIntegration.portableIncluded -eq $false) `
        'The portable ZIP must remain independent of installed Browser Integration.'
    Assert-Condition ($manifest.browserIntegration.installerIncluded -eq $true) `
        'Setup must include installed Browser Integration.'
    $installerScript = Get-Content -LiteralPath (
        Join-Path $repositoryRoot 'installer\MediaLock.iss') -Raw
    $traditionalChineseLanguagePath = Join-Path $repositoryRoot `
        'installer\languages\ChineseTraditional.isl'
    Assert-Condition (Test-Path -LiteralPath $traditionalChineseLanguagePath -PathType Leaf) `
        'Setup must vendor the reviewed Traditional Chinese Inno Setup translation.'
    $traditionalChineseLanguage = Get-Content -LiteralPath `
        $traditionalChineseLanguagePath -Raw
    Assert-Condition ($installerScript -match
        'Name:\s*"traditionalchinese";\s*MessagesFile:\s*"languages\\ChineseTraditional\.isl"') `
        'Traditional Chinese Setup must use its complete language file instead of English messages.'
    Assert-Condition ($installerScript -notmatch
        'Name:\s*"traditionalchinese";\s*MessagesFile:\s*"compiler:Default\.isl"') `
        'Setup must not advertise Traditional Chinese while displaying the English wizard.'
    Assert-Condition ($installerScript -match
        '(?m)^LanguageDetectionMethod=none\s*$') `
        'Setup language selection must default to the first listed language instead of the Windows UI language.'
    Assert-Condition ($installerScript -match
        '(?m)^UsePreviousLanguage=no\s*$') `
        'Setup language selection must not silently reuse the previous installation language.'
    Assert-Condition ($installerScript -match
        '(?m)^CloseApplicationsFilter=MediaLock\.exe,MediaLock\.BrowserHost\.exe\s*$') `
        'Setup and Uninstall must ask Restart Manager to release only Media Lock and its package-owned Browser Host.'
    Assert-Condition ($installerScript -match
        'Name:\s*"\{group\}\\Media Lock";\s*Filename:\s*"\{app\}\\MediaLock\.exe"') `
        'Setup must preserve the published current-user Start Menu shortcut identity.'
    Assert-Condition ($installerScript -notmatch
        'Name:\s*"\{userprograms\}\\Media Lock";\s*Filename:\s*"\{app\}\\MediaLock\.exe"') `
        'Setup must not move the published shortcut and strand the Windows app resolver cache.'
    Assert-Condition ($installerScript -match
        '(?s)\[InstallDelete\].*Type:\s*files;\s*Name:\s*"\{userprograms\}\\Media Lock\.lnk"') `
        'Setup must remove the rejected candidate shortcut before restoring the published identity.'
    Assert-Condition ($installerScript -match
        '(?s)\[Languages\]\s*Name:\s*"english";[^\r\n]*\r?\n' +
        'Name:\s*"traditionalchinese";') `
        'English must remain the first and therefore default Setup language.'
    Assert-Condition ($traditionalChineseLanguage -match
        '(?m)^LanguageName=繁體中文\s*$') `
        'The vendored translation must identify itself as Traditional Chinese.'
    Assert-Condition ($traditionalChineseLanguage -match
        '(?m)^LanguageID=\$0404\s*$') `
        'The vendored translation must retain the Traditional Chinese language ID.'
    Assert-Condition ($traditionalChineseLanguage -match
        '(?m)^WelcomeLabel1=歡迎使用 \[name\] 安裝程式\s*$') `
        'The vendored translation must include the Setup wizard content, not only language metadata.'
    Assert-Condition ($installerScript -match
        'Source:\s*"\{#BrowserPayloadPath\}\\browser-package\.json"[\s\S]{0,300}AfterInstall:\s*InstallBrowserIntegration') `
        'Setup must register Browser Integration inside the rollback-capable Files transaction.'
    Assert-Condition ($installerScript -match
        'Source:\s*"\{#PayloadPath\}"[\s\S]{0,200}Flags:[^\r\n]*noencryption') `
        'Setup must make the candidate executable available for pre-install Browser Integration checks.'
    Assert-Condition ($installerScript -match
        'PrepareToInstall[\s\S]+ExtractTemporaryFile\(''MediaLock\.exe''\)[\s\S]+' +
        '--check-browser-integration[\s\S]+BrowserIntegrationConflict') `
        'Setup must present known Native Messaging ownership conflicts before changing installed files.'
    Assert-Condition ($installerScript -match
        'CreateOutputProgressPage\([\s\S]+BrowserIntegrationCheckingCaption[\s\S]+' +
        'BrowserIntegrationCheckingDescription') `
        'Setup must create a localized progress page for Browser Integration preflight.'
    Assert-Condition ($installerScript -match
        'BrowserIntegrationProgressPage\.Show[\s\S]+ExtractTemporaryFile' +
        '[\s\S]+BrowserIntegrationProgressPage\.SetProgress\(1, 2\)' +
        '[\s\S]+--check-browser-integration[\s\S]+finally[\s\S]+' +
        'BrowserIntegrationProgressPage\.Hide') `
        'Setup must show bounded preflight progress and always restore the wizard page.'
    Assert-Condition ($installerScript -notmatch
        'CurStepChanged[\s\S]+ssPostInstall[\s\S]+InstallBrowserIntegration') `
        'Setup must not defer Browser Integration registration past the rollback boundary.'
    Assert-Condition ($installerScript -notmatch '(?m)^\[UninstallRun\]\s*$') `
        'Uninstall must not ignore a nonzero cleanup process result through an UninstallRun entry.'
    Assert-Condition ($installerScript -match
        'CurUninstallStepChanged[\s\S]+usUninstall[\s\S]+--uninstall-cleanup' +
        '[\s\S]+ewWaitUntilTerminated[\s\S]+BrowserIntegrationUninstallFailed') `
        'Uninstall must run owned cleanup before file deletion and stop visibly when cleanup fails.'
    Assert-Condition ($installerScript -match
        'case ExitCode of[\s\S]+13:[\s\S]+BrowserIntegrationUninstallForeignPreserved' +
        '[\s\S]+14:[\s\S]+BrowserIntegrationUninstallDamagedPreserved') `
        'Uninstall must preserve and explain foreign or damaged registrations without blocking package removal.'
    Assert-Condition ($manifest.browserIntegration.extensionId -eq `
        'kggfkkiifnclhhmibdglkbdfbacakemn') `
        'The artifact must retain the pinned production Extension ID.'
    Assert-Condition ($manifest.browserIntegration.nativeHost.fileName -eq `
        'BrowserIntegration/MediaLock.BrowserHost.exe') `
        'The artifact must record the stable installed Native Host path.'
    Assert-Condition ($manifest.browserIntegration.nativeHost.selfContained -eq $true) `
        'The installed Native Host must be self-contained.'
    Assert-Condition ($manifest.browserIntegration.nativeHost.singleFile -eq $true) `
        'The installed Native Host must be one executable.'
    Assert-Condition ($manifest.browserIntegration.nativeHost.sha256 -match '^[0-9a-f]{64}$') `
        'The artifact must record the installed Native Host SHA-256.'
    Assert-Condition ($manifest.browserIntegration.extension.fileCount -gt 0) `
        'The installed Extension payload must contain files.'
    Assert-Condition ($manifest.browserIntegration.extension.sha256 -match '^[0-9a-f]{64}$') `
        'The artifact must record one deterministic Extension tree hash.'
    Assert-Condition ($manifest.browserIntegration.extension.files.Count -eq
        $manifest.browserIntegration.extension.fileCount) `
        'The artifact must name every installed Extension file.'
    foreach ($extensionFile in $manifest.browserIntegration.extension.files) {
        Assert-Condition ($extensionFile.fileName -like 'BrowserIntegration/Extension/*') `
            'An Extension provenance entry escaped the installed Extension root.'
        Assert-Condition ($extensionFile.sha256 -match '^[0-9a-f]{64}$') `
            'Every installed Extension file must carry its own SHA-256.'
    }
    Assert-Condition ($manifest.browserIntegration.ownershipReceipt.fileName -eq `
        'BrowserIntegration/browser-package.json') `
        'The artifact must record the installed package ownership receipt.'
    Assert-Condition ($manifest.browserIntegration.ownershipReceipt.schemaVersion -eq 1) `
        'The installed package ownership receipt must use schema 1.'
    Assert-Condition ($manifest.browserIntegration.ownershipReceipt.sha256 -match '^[0-9a-f]{64}$') `
        'The artifact must record the ownership receipt SHA-256.'
    Assert-Condition ($manifest.browserIntegration.nativeMessagingManifest.fileName -eq
        'BrowserIntegration/native-host-manifest.json') `
        'The artifact must name the generated installed Native Messaging manifest.'
    Assert-Condition ($manifest.browserIntegration.nativeMessagingManifest.generatedAtInstall -eq $true) `
        'The artifact must distinguish the install-path-specific generated manifest.'
    Assert-Condition ($manifest.browserIntegration.nativeMessagingManifest.templateSha256 -match
        '^[0-9a-f]{64}$') `
        'The artifact must hash the generated Native Messaging manifest template.'

    $archivePath = Join-Path $temporaryRoot "MediaLock-$version-win-x64.zip"
    $expandedRoot = Join-Path $temporaryRoot 'portable'
    Expand-Archive -LiteralPath $archivePath -DestinationPath $expandedRoot
    $portableFiles = @(Get-ChildItem -LiteralPath $expandedRoot -File -Recurse)
    Assert-Condition ($portableFiles.Count -eq 1 -and $portableFiles[0].Name -eq 'MediaLock.exe') `
        'The portable ZIP must continue to contain only MediaLock.exe.'
}
finally {
    $resolvedTemporaryParent = (Resolve-Path ([IO.Path]::GetTempPath())).Path.TrimEnd('\')
    if (Test-Path -LiteralPath $temporaryRoot) {
        $resolvedTemporaryRoot = (Resolve-Path -LiteralPath $temporaryRoot).Path
        if (-not $resolvedTemporaryRoot.StartsWith(
            $resolvedTemporaryParent + [IO.Path]::DirectorySeparatorChar,
            [StringComparison]::OrdinalIgnoreCase)) {
            throw "Refusing to remove test output outside the temporary directory: $resolvedTemporaryRoot"
        }

        Remove-Item -LiteralPath $resolvedTemporaryRoot -Recurse -Force
    }
}
