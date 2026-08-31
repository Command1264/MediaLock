# Release artifact runbook

## Scope and release status

The published stable `0.3.0` release for `win-x64` remains a compressed self-contained single-file WPF application.
It promoted the published `0.3.0-rc.1` feature set without adding another product feature; Browser Integration was
outside that immutable release. Phase 19 source-built candidates add Browser Integration only to Setup while the
portable ZIP remains the one-EXE GSMTC lane. No Phase 19 build changes the published `0.3.0` artifacts.

The published `v0.2.0` assets remain frozen and portable-only; public `v0.3.0-rc.1` assets also remain immutable.
`v0.3.0` is now Stable／Latest. Re-running the command with a published
version is development evidence only and must not mutate or be attached to an existing GitHub Release.

The release is unsigned. Its manifest records `signed: false`; Windows may therefore show reputation or
SmartScreen warnings. Only continue with an artifact whose SHA-256 matches a trusted build. Phase 11／12 development
evidence and published `0.2.0` evidence do not transfer to the candidate's different source commit, executable, ZIP or
Setup digest.

Single-file publication embeds native libraries for extraction. On Windows, .NET can extract bundled files beneath
`%TEMP%\.net` while the program runs. Trimming and ReadyToRun are disabled for this release.

## Build from a reviewed commit

Prerequisites:

- Windows x64.
- PowerShell 7.
- The .NET SDK selected by `global.json` (`10.0.400`, with latest-patch roll-forward).
- Official Inno Setup `6.7.3`; the publish command rejects an absent or different compiler version.
- A clean Git worktree at the reviewed source commit.

Run the automated local gate:

```powershell
dotnet restore MediaLock.sln
dotnet format MediaLock.sln --verify-no-changes --no-restore
dotnet test MediaLock.sln --configuration Release --no-restore
dotnet build MediaLock.sln --configuration Release --no-restore
node --test .\src\MediaLock.Browser\Extension\tests\*.test.mjs
pwsh -NoProfile -File .\tests\MediaLock.Browser.Tests\NativeMessagingRegistration.Tests.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass `
    -File .\tests\MediaLock.Browser.Tests\NativeMessagingRegistration.Tests.ps1
& .\tests\packaging\Publish-ReleaseCandidate.Tests.ps1
& .\tests\packaging\InstalledBrowserIntegrationPackage.Tests.ps1
& .\tests\packaging\InstallerArtifactSelection.Tests.ps1
& .\tests\packaging\Measure-PublishFootprint.Tests.ps1
```

Then create the formal artifact:

```powershell
& .\eng\Publish-ReleaseCandidate.ps1 -Version 0.3.1-rc.1
```

The command refuses to overwrite existing outputs and refuses dirty source by default. It fingerprints tracked and
untracked source before and after publication, then withholds all final outputs if source content or `HEAD` changed
during the build. `-AllowDirty` exists only for explicitly disclosed test artifacts; its manifest sets
`sourceDirty: true`.

Expected files:

- `artifacts\MediaLock-0.3.1-rc.1-win-x64.zip`
- `artifacts\MediaLock-0.3.1-rc.1-win-x64.manifest.json`
- `artifacts\MediaLock-0.3.1-rc.1-win-x64.sha256`
- `artifacts\MediaLock-Setup-0.3.1-rc.1-win-x64.exe`
- `artifacts\MediaLock-Setup-0.3.1-rc.1-win-x64.sha256`

The ZIP must contain exactly one file named `MediaLock.exe`. Manifest schema 4 is the source of truth for Phase 19
source-built artifacts: version, source commit, SDK, Inno version, RID, dirty/signing state, compression state, payload
hash, each container's size/hash and the installed Browser Host／configuration／Extension provenance. It explicitly
states `portableIncluded: false`, `installerIncluded: true` and `enablement: manual`. Historical stable `0.2.0`
artifacts retain schema 2; published `0.3.0` artifacts retain schema 3 and their original bytes. ZIP and Setup must be
produced from one source snapshot; neither may independently rebuild version-mismatched content.

## Verify a transferred artifact

Place all five files in one directory and run:

```powershell
$archive = '.\MediaLock-0.3.0-win-x64.zip'
$installer = '.\MediaLock-Setup-0.3.0-win-x64.exe'
$manifest = Get-Content '.\MediaLock-0.3.0-win-x64.manifest.json' -Raw | ConvertFrom-Json
$archiveHash = (Get-FileHash $archive -Algorithm SHA256).Hash.ToLowerInvariant()
$installerHash = (Get-FileHash $installer -Algorithm SHA256).Hash.ToLowerInvariant()
$archiveHash
$manifest.archive.sha256
$installerHash
$manifest.installer.sha256
```

Each pair must match before extraction or installation. A formal release also requires `sourceDirty: false`, both
payload and installer `signed: false`, `runtimeIdentifier: win-x64`, `selfContained: true` and `singleFile: true`.
Phase 12B and later source-built artifacts additionally require `singleFileCompressed: true`; historical `0.2.0`
artifacts keep their original manifest schema and payload bytes.

## Host smoke test

1. Exit every running Media Lock instance from the notification area.
2. Extract the ZIP to a new directory and confirm it contains only `MediaLock.exe`.
3. Start `MediaLock.exe`; confirm one main window and one notification-area icon appear.
4. Start the same EXE again; confirm it activates the first instance and leaves only one process/icon.
5. Confirm discovered Sessions, Routing Mode and media controls render without an error.
6. Open Settings, save a reversible change, reopen Settings and confirm the saved value.
7. Enable then disable `Start with Windows`; confirm both operations succeed without elevation.
8. Use notification-area `Exit`; confirm no `MediaLock` process remains.
9. Confirm `%LocalAppData%\MediaLock\settings.json`, `state.json` and bounded `logs\*.jsonl` remain readable.

Record Windows build, artifact hash, manifest source commit, actual results and any warning shown.

### Installer transaction smoke test

1. Confirm no installed Media Lock entry or fixed install directory already exists; preserve any unrelated portable
   process and startup value instead of overwriting them.
2. Run Setup as the current user and confirm no UAC, one
   `%LocalAppData%\Programs\MediaLock\MediaLock.exe`, one Start Menu shortcut and one Installed apps entry.
3. Confirm the installed ProductVersion, default-disabled login startup and retained `%LocalAppData%\MediaLock\` data.
4. Confirm Setup installed the self-contained Host, fixed configuration and unpacked Extension under
   `%LocalAppData%\Programs\MediaLock\BrowserIntegration`, generated the exact Native Messaging manifest and registered
   that manifest under the current-user Chrome-compatible Host key.
5. Enable login startup, uninstall, and confirm the exact installed-path Run value and exact owned Native Messaging
   registration are removed.
6. Repeat with a Run value pointing to a portable path and a replacement foreign Native Messaging manifest; uninstall
   must preserve both byte-for-byte. Remove only the exact test values after recording the assertions.
7. Confirm program files, shortcut and uninstall entry are gone while user data and browser-owned permissions remain.

## Clean supported Windows gate

Use Windows Sandbox or a disposable x64 Windows VM that has not built Media Lock. Transfer the five artifact files,
verify both container hashes, then repeat the host smoke test items that do not require preinstalled media applications:

The repeatable PowerShell 5.1 transaction gate is
`tests\packaging\WindowsSandbox-InstallerSmoke.ps1`. Map the five artifacts read-only to
`C:\MediaLockArtifacts`, map a writable results directory to `C:\MediaLockResults`, then run the script inside the
Sandbox. Its JSON result covers hashes, installed payload identity, Browser Integration payload and registration,
Start Menu/Installed apps registration, default startup state, owned/nonowned startup and Native Messaging cleanup,
user-data retention and final process count. It does not replace the interactive runtime items below.

For a two-version compatibility gate, place the explicitly named predecessor and candidate artifact sets under the
mapped artifact root, then run:

```powershell
& '.\tests\packaging\WindowsSandbox-InstallerUpgradeSmoke.ps1' `
    -OlderVersion 0.3.0-rc.1 `
    -NewerVersion 0.3.0 `
    -ExpectedOlderInstallerSha256 0ec8c554e7eb7ceb9e7857e07ed1388babc7b70ff42ca1e24684b064c740d2c3
```

For stable promotion, use the exact public `0.3.0-rc.1` Setup as the installer predecessor. Test the real public
portable `0.2.0` data/state path separately because it did not ship Setup. The script must report a successful in-place
upgrade, same-version stable repair, one Installed apps entry, byte-identical settings/state, retained user data and
startup command, followed by downgrade exit code 7 with the installed EXE, Start Menu shortcut, complete uninstall
registration, startup command and user data unchanged. Prepare cancellation with:

```powershell
& '.\tests\packaging\WindowsSandbox-InstallerCancellationSmoke.ps1' `
    -Mode Prepare `
    -OlderVersion 0.3.0-rc.1 `
    -NewerVersion 0.3.0 `
    -ExpectedOlderInstallerSha256 0ec8c554e7eb7ceb9e7857e07ed1388babc7b70ff42ca1e24684b064c740d2c3
```

Visibly start the candidate Setup and cancel on its Ready page, then run the same script with `-Mode Verify`, both
version parameters, the same pinned older-installer digest and `-CancellationExitCode 2`. Record the cancellation stage
precisely. Verify must load the preparation snapshot bound to both installer hashes and confirm that the installed EXE,
shortcut, complete uninstall registration, startup command and user data are unchanged; this gate does not establish
rollback after file extraction has begun.

- cold start without a separately installed .NET runtime;
- one window/process/icon after second launch;
- Settings save and user-file creation;
- reversible current-user startup registration;
- tray resources and explicit Exit without an orphan process.

Install or open a named GSMTC-capable source only when the environment policy permits it, then verify Session
enumeration and one routed command. A host-only pass is not a clean-environment pass.

## Rollback and cleanup

The ZIP remains portable and has no installer transaction. To roll it back, exit the release and start the previous
trusted executable. An installed release uses same-`AppId`, same-directory replacement for upgrades and same-version
repair. Setup rejects an older complete release version, including RC ordering, because a newer settings schema may not
be backward compatible. Use the currently installed version or a newer installer; do not delete user settings as
routine rollback. If login startup was enabled, disable it from the running release before changing distribution mode,
or remove only the exact current-user `MediaLock` startup entry after confirming its target.

The separately approved publication created GPG-signed annotated tag `v0.3.0` at exact artifact source
`a773fac983728f5d4b2d8cbe40bfad9d1c016737` and published a GitHub Stable／Latest Release on 2026-08-26. Its only
assets are the independently verified ZIP and Setup. Manifest and standalone checksum files remain trusted local
provenance evidence. Published `v0.2.0`／`v0.3.0-rc.1` assets and the then-retained `release/0.2` hotfix baseline remain
unchanged during the stable publication itself. After public verification, the separately authorized retirement
removed the local／remote `release/0.2` branch and its Worktree while preserving its historical tag, Release, assets
and provenance.

## Release baseline retention policy

Keep one current stable release branch／Worktree per product edition as the hotfix baseline. Once a newer stable
baseline is established at its exact verified artifact source, integrated through `develop` and `main`, publicly
released and independently download-verified, the immediately preceding release branch／Worktree becomes eligible for
routine retirement. The destructive local／remote deletion still requires task-specific authorization naming the
branch; no additional product or architecture decision is needed once these eligibility gates pass.

Before retirement, verify the previous Worktree is clean, its commits are reachable from `develop` or `main`, no open
PR uses the branch as head or base, and the successor branch exists locally and remotely at the accepted source. Remove
the exact Worktree without force, delete the local and remote branch, prune Worktree metadata, then verify all three are
absent and the successor remains clean. Historical tags, GitHub Releases, public assets and provenance stay immutable;
deleting any of those requires separate explicit authorization naming the exact target.

Historical `0.2.0-rc.1` host-side and clean-environment evidence is recorded in
[Phase 6 packaged validation](phase-6/host-smoke.md), and `0.2.0-rc.2` evidence is preserved in
[Phase 9 packaged validation](phase-9/release-candidate-smoke.md). A different version, source commit or archive digest
always requires new evidence. Historical `0.2.0-rc.3` results remain in
[Phase 10C packaged validation](phase-10/release-candidate-smoke.md); record stable results separately in
[Phase 10D packaged validation](phase-10/stable-release-smoke.md). Record the new candidate independently in
[Phase 13B packaged validation](phase-13/release-candidate-smoke.md).
Record stable `0.3.0` independently in [Phase 14 stable validation](phase-14/stable-release-smoke.md).
