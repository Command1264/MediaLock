# Phase 19 installed Browser Integration candidate smoke

This file is the durable source of truth for the exact Phase 19 candidate run. Chat history and agent memory are not
acceptance evidence. Update this record after every manual row, defect discovery, candidate replacement or deliberate
deferral.

## Candidate history

### Rejected candidate used for the recorded 2/8 results

- Version: `0.4.0-rc.1`
- Source commit: `5e7b2cac9f1290c0e1ef7fcd5dbf23da48723f37`
- Setup: `MediaLock-Setup-0.4.0-rc.1-win-x64.exe`
- Setup SHA-256: `5db1f9a2e538a32e2abf6e8fa317ee3d6e13ffad4f78653f29e1382c75c43037`
- ZIP SHA-256: `2a5564e4d2ebf5ce86d0a7ca918af4c99f4ccbd563676a659572ea46bd6232fc`
- Source dirty at build: `false`
- Inno Setup: `6.7.3`
- Manual environment: Windows x64, Brave and Google Chrome, 2026-09-01 through 2026-09-02.

### Successor candidate awaiting affected-row retest

This `cf14e80` artifact is retained only as prior diagnostic evidence and is superseded for future retest by the
`78e6959` shortcut-identity successor below.

- Version: `0.4.0-rc.1`
- Source commit: `cf14e8083d50d75a34821076437aeed89537a054`
- Setup: `artifacts/lifecycle-hardening-cf14e80/MediaLock-Setup-0.4.0-rc.1-win-x64.exe`
- Setup SHA-256: `d7f6b45851a91b703023fdba62469fc07e984cbc05ab3e89ac4779894a25e77b`
- ZIP SHA-256: `7d3e86b17b567e7d725b5e8f18b5b92d5c0d678d6c3d662143e646f53d3fd5be`
- Source dirty at build: `false`
- Inno Setup: `6.7.3`
- Automated gates before manual use: .NET `603/603`, Extension `76/76`, Release build with zero warnings/errors,
  formatting, package contract, PowerShell parse and artifact identity all passed.

The successor has not inherited any manual result. Rows 1, 3, 4, 6 and 8 are the affected retest set; row 2's
accepted grouping/command-isolation evidence remains historical evidence unless a new regression appears.

Any source or installer change invalidates the remaining results for this candidate unless the affected rows are
explicitly identified and repeated against a newly recorded hash.

### Shortcut-identity successor awaiting post-sign-in discovery retest

- Version: `0.4.0-rc.1`
- Source commit: `78e6959a408f6dfd5cc0c163deeb6785871f91c8`
- Setup: `artifacts/shortcut-migration-78e6959/MediaLock-Setup-0.4.0-rc.1-win-x64.exe`
- Setup SHA-256: `28534507a4f18d5a873f2e3fa59ba45b8cc073a0e4f71afaf2d433b2fda6e164`
- Source dirty at build: `false`
- Relevant automated gates: installed-package contract GREEN after two RED/GREEN slices; four affected Sandbox scripts
  parse with zero errors; clean publication and manifest/hash identity passed.

This successor restores the published 0.3 `{group}\Media Lock` Start shortcut identity and explicitly removes the
direct `{userprograms}\Media Lock.lnk` created only by the rejected Phase 19 candidate. A same-version host repair
returned exit code 0, removed the direct shortcut, retained exactly one grouped shortcut and one uninstall entry, and
restarted Media Lock successfully.

Two clean Windows Sandbox runs — one for source `cf14e80` and one for this exact `78e6959` successor — both progressed
past the shortcut, `Get-StartApps` and installed-apps assertions. Each later failed at the independent active-process
uninstall assertion (`Uninstall did not close the installed Media Lock process`, line 258). Fresh-install discovery is
therefore reproducibly GREEN in a clean environment, while P19-CAND-005 remains open.

The repeatedly repaired host still returned zero entries from `Get-StartApps` and `shell:AppsFolder` after the
migration. Restarting only `StartMenuExperienceHost` and `SearchHost` did not rebuild that resolver state. Temporary
A/B probes also ruled out a missing shortcut AUMID, the generic SDK Win32 manifest identity, App Paths registration,
shortcut root versus group placement in isolation, Shell association notification and the extra inherited AppContainer
ACL as sufficient causes. Do not add those speculative changes. Visible Start/Search and Settings acceptance for this
host required a sign-out or Windows restart as a diagnostic experiment, not a proven remedy. Do not terminate
Explorer or State Repository or classify the symptom as a cache artifact without evidence.

The full Windows restart did not restore this host's resolver. After sign-in, the direct rejected-candidate shortcut
remained absent, the grouped shortcut and one complete uninstall entry remained present, but `Get-StartApps` and
`shell:AppsFolder` still returned zero Media Lock entries. Launching the installed grouped `.lnk` directly started
exactly one process from the expected installed path, proving that the shortcut and target are functional. Computer
Use could not supply visible UI evidence after the restart because its Windows app inventory was empty and the
required Sky RPC reported `Trusted RPC service is not configured`; no fallback UI automation was used. Visible
Start/Search and Settings installed-apps checks therefore required explicit human observations rather than inferred
passes. The root cause remains unresolved; the clean Sandbox result does not establish that the host profile or a
temporary cache is responsible.

The user subsequently supplied two post-restart screenshots for the installed `78e6959` candidate. Windows Search
with the complete query `Media Lock` displayed repository Markdown documents rather than the application. Settings >
Apps > Installed apps with the query `Media` displayed one Photos result and no Media Lock entry (that row's size still
showed a loading label). These visible observations corroborate the host discovery failure; P19-CAND-001 and manual
row 1 of 8 remain failed, not accepted. The shortcut migration works as a file-layout change but has not fixed the
reported user-visible problem. Do not request another reinstall or restart on the same unverified cache hypothesis.

The subsequent read-only identity/path comparison excluded three further explanations. The diagnostic PowerShell,
Explorer, SearchHost, SystemSettings and installed MediaLock processes all belonged to the same current-user SID and
interactive Session 1. The resolved Programs Known Folder and User Shell Folders registry values matched the grouped
shortcut location; its target existed at the expected installed path. Opening HKEY_USERS directly for that same SID in
both Registry32 and Registry64 returned the complete Media Lock uninstall entry with version `0.4.0-rc.1` and no
SystemComponent hiding value. `Get-StartApps` still returned zero. No permissions, policies, caches or installation
state were changed during this comparison. A different account, redirected Programs folder or wrong registry view is
not supported by this evidence; the next diagnostic boundary is actual Shell/Settings enumeration and access results.

Trace preflight found no Procmon executable on PATH or in the checked common tool/download directories, no running
Procmon process and no PROCMON service registration. WPR was available but no capture was started. Since the latest
boot, the checked Shell-Core Operational (218 events) and AppModel-Runtime Admin (167 events) channels contained no
Media Lock or installer-GUID matches and no warning/error events; StartLayoutPopulation contained no post-boot events.
These logs do not identify a cause. A bounded Process Monitor capture requires separate approval for downloading the
Microsoft tool, elevation/driver loading and local diagnostic collection. No tool installation, driver loading,
capture or log upload was performed during this preflight.

After explicit approval, Process Monitor 4.1 was downloaded from Microsoft's Sysinternals distribution into
`%LocalAppData%\MediaLock-Diagnostics\Procmon`; Procmon64.exe had a Valid Microsoft Corporation signature. Two
RunAs launch attempts with `/NoConnect` failed with a path-not-found error, including one with the verified tool
directory explicitly selected as working directory. No Procmon process was running afterward and no capture started.
A `Process Monitor - Paused.lnk` shortcut with `/NoConnect` was created in that directory for a user-side launch
comparison. Its launch outcome is pending; do not infer an elevation or path-isolation root cause from this error alone.

### Filesystem visibility correction, 2026-09-04

The user pasted the exact diagnostic folder path into Explorer and supplied a screenshot of Windows reporting that
it could not find it. Agent-side `Test-Path` still returned true. Read-only file opens followed by
`GetFinalPathNameByHandle` then established the following actual paths (the returned `\\?\` prefix is omitted here):

- Requested `C:\Users\comma\AppData\Local\MediaLock-Diagnostics\Procmon\Procmon64.exe` resolved to
  `C:\Users\comma\AppData\Local\Packages\OpenAI.Codex_2p2nqsd0c76g0\LocalCache\Local\MediaLock-Diagnostics\Procmon\Procmon64.exe`.
- Requested `C:\Users\comma\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\Media Lock\Media Lock.lnk`
  resolved to `C:\Users\comma\AppData\Local\Packages\OpenAI.Codex_2p2nqsd0c76g0\LocalCache\Roaming\Microsoft\Windows\Start Menu\Programs\Media Lock\Media Lock.lnk`.
- Requested `C:\Users\comma\AppData\Local\Programs\MediaLock\MediaLock.exe` resolved to that same installed path,
  without the package-cache redirection.

This directly establishes redirected file access in the diagnostic process. Earlier claims that logical shortcut
existence, matching SID/session and matching Known Folder strings proved placement in the desktop-visible Start
Menu were too strong and are superseded by this evidence. Earlier A/B probes did not establish that their modified
shortcuts reached the desktop's actual enumeration scope; they cannot rule out those hypotheses outside this process
view. The user's inability to find the diagnostic folder was valid counterevidence, not an input mistake.

A read-only `NtQueryKey(KeyNameInformation)` of the opened HKCU uninstall key returned the expected current-user
native registry path. That result alone does not prove what Settings enumerates or exclude layered registry views.
The installed-apps-list failure remains unresolved. No product fix, reinstall, reboot, permission change, elevation,
driver load or capture was performed during these probes. Row 1/8 remains failed; user-side visibility of the explicit
physical diagnostic path is the next comparison. Do not infer general Codex behavior beyond this observed process.

The user subsequently confirmed visibility at the explicit physical path and opened Process Monitor after UAC.
Following a short Settings discovery attempt, the user again confirmed that Installed apps did not list Media Lock.
The supplied paused Process Monitor screenshot showed 83 displayed events out of 591,044 total, filtered by Path
containing `MediaLock`, `Media Lock`, or the uninstall GUID. Visible SystemSettings.exe events successfully read the
package-cache diagnostic directory and package-cache Start Menu shortcut. The screenshot did not show an uninstall
registry query; it is not evidence that the complete trace contains none. Directory reads could serve purposes other
than installed-app discovery and do not prove recognition of Media Lock as an installed application. Request only the
currently displayed events as CSV for analysis, not the full unrelated capture. Row 1/8 remains failed and no new
installation or product change has been performed.

The user supplied `C:\Users\comma\Downloads\MediaLock-discovery-filtered.CSV`, SHA-256
`8AE94C7E5732B6E395CEB2D858C219303DBA779D3F4C45CA838EC0D8AC6EA36D`. Parsing confirmed 83 rows: 75 concerned
`MediaLock-Diagnostics`, and the other eight were SystemSettings.exe directory/attribute operations on the
package-cache Start Menu group/shortcut. There were zero `Reg*` operations and zero `ACCESS DENIED` results in this
filtered export. This export does not establish registry absence or the reason Settings omits the app. The next
minimal comparison is an explicit read-only query of the exact uninstall DisplayName from a user-launched,
non-elevated terminal outside Codex; repeating the agent-side query would not test the disputed visibility boundary.

The user ran the escape-independent three-line query from a desktop PowerShell 7.6.5 terminal: the uninstall leaf
was constructed with `[char]95`, and path separators with `[char]92`. `reg.exe query ... /v DisplayName` returned
key-or-value-not-found. Running the same construction in the agent shell subsequently returned `DisplayName REG_SZ
Media Lock`. Earlier assistant attribution of this failure to extra backslashes in user input was not established;
message escaping/rendering may have differed from the user's actual terminal input. Do not blame user transcription.

Read-only examination of the loaded hive list mapped a `\REGISTRY\WC\Silo...user_sid` hive to
`C:\Users\comma\AppData\Local\Packages\OpenAI.Codex_2p2nqsd0c76g0\SystemAppData\Helium\User.dat`.
An attempt to read only the exact uninstall leaf via that native hive path returned `0xC0000022` (access denied).
No elevation, ACL modification, hive loading, copying or bypass was attempted. Thus the specific value's physical
backing hive has not been directly verified. `GetCurrentPackageFullName` on the diagnostic shell returned 15700,
so package identity must not be inferred solely from its parent application or the redirected file paths.

The confirmed result is a registry visibility discrepancy between the desktop and tool processes, in addition to
the confirmed redirected shortcut. Windows documentation describes private HKCU writes and merged AppData views for
virtualized packaged apps: https://learn.microsoft.com/en-us/windows/msix/desktop/desktop-to-uwp-behind-the-scenes .
Package-associated virtualization is the leading explanation, not yet proof of the exact value's backing storage or
the original installer process context. Further speculative installer changes are not justified. The proposed next
controlled experiment is the same hashed candidate launched by the user from desktop Explorer, outside the tool
process tree, followed only by discovery checks. This is a proposal, not a performed repair or a passed row.

### Desktop-launched discovery comparison passed, 2026-09-04

With explicit user approval, the same `78e6959` Setup was selected; its SHA-256 was recomputed and still matched
`28534507a4f18d5a873f2e3fa59ba45b8cc073a0e4f71afaf2d433b2fda6e164`. No installer/product source change or rebuild
occurred. The user was instructed to exit Media Lock, launch Setup directly from Windows Explorer (not the tool
process tree), retain the install directory and leave automatic post-install app launch unchecked.

The user reported `all yes` for successful installation without UAC/errors, Windows Search discovery and the reopened
Installed apps list. Their desktop PowerShell query, using the escape-independent path construction, now returned
`DisplayName REG_SZ Media Lock`. Rendered backslashes/underscores in pasted output are not evidence of mistyped input.

The focused P19-CAND-001 discovery retest is PASS for this exact candidate and desktop-launch procedure. The unchanged
artifact's different outcome strongly supports an execution-context/visibility issue; it does not prove the precise
private backing location of the earlier registry value. Retain the earlier redirected-file and access-denied facts.
Future installed acceptance must launch from the user's desktop and verify desktop-visible records, not accept the
agent process's merged view as proof. Do not manually delete the Codex private hive or duplicate files.

This same-version repair is not a fresh no-Extension install, does not repeat Browser/media-control acceptance, and
does not close the complete eight-row matrix. The user subsequently supplied a Windows Search screenshot showing
Media Lock as an application, then reported `all yes` for launching from that result: the main window opened normally,
exactly one tray icon appeared and no warning/error/crash occurred. The focused discovery-and-launch retest is complete.
The screenshot used a generic application icon; icon presentation is deferred and is not a discovery failure.
The active guided lane now advances to row 3/8, reconnect within five seconds; it is not yet accepted. Row 2 is not
being repeated as part of this focused retest. No remote write occurred.

### Agent-operated continuation blocked by desktop control, 2026-09-04

The user explicitly reiterated that the agent, not the user, must operate the remaining eight-row testing workflow.
Manual step handoffs are not the agreed default. After rereading the Computer Use skill and runtime guidance, the
agent refreshed the surface inventory: Brave and Chrome browser connections were available, but native apps were
absent. Importing `@oai/sky` succeeded; `sky.list_apps()` failed with
`Trusted RPC service is not configured: sky`. The existing Chrome Big Buck Bunny tab was successfully selected and
its media-control accessibility tree read; no playback, page reload or authorization action was performed.

Row 3/8 has not run. Native Media Lock/installer interaction cannot be claimed while that desktop service is missing.
Do not substitute a tool-launched install in the already-disputed process context, invent UI evidence, or turn this
capability failure into a product regression. Restore desktop control before the agent-operated lifecycle matrix can
continue; browser connectivity alone does not satisfy the required desktop/installer observations.

A subsequent supported JavaScript-session reset, fresh `cua.getState()`, reimport of `@oai/sky` and `sky.list_apps()`
retry returned the same missing trusted-RPC service error; native apps remained absent while browsers were connected.
No desktop recovery was achieved. Official setup guidance at https://learn.chatgpt.com/docs/computer-use describes
Plugins > Computer Use with its server and skill enabled, plus Settings > Computer use app access. The next handoff
is only to inspect that control configuration; it is not a request for the user to execute the Media Lock test matrix.
Do not promise that toggling or restarting will fix this specific RPC error, and do not modify app security settings,
delete caches or launch a private helper to bypass the unavailable service.

After the user toggled both integrations and restarted/updated the app, the agent reread Computer Use version
`26.901.22334` and repeated the supported session reset and connection checks. Native apps were still absent and
`sky.list_apps()` still returned `Trusted RPC service is not configured: sky`. Chrome's existing Big Buck Bunny tab
and its media-control accessibility tree were readable. No playback or installation action was taken; row 3/8
remains unrun. The update did not restore desktop control in this session; do not ask for the same restart loop again
without new diagnostic evidence.

## Successor interactive retest, 2026-09-03

This is partial evidence for source `cf14e80`, not a replacement for the historical eight-row matrix below.
No complete successor row has passed yet; the current lane is row 1 of 8.

- Recomputed Setup SHA-256 matched `d7f6b45851a91b703023fdba62469fc07e984cbc05ab3e89ac4779894a25e77b`.
- With explicit user approval, Computer Use installed to the existing per-user package path. The language dialog
  was English; selecting Traditional Chinese produced localized destination, ready, extraction and completion
  pages. No UAC, `ML-BR-013` or installation-error dialog was encountered. The installed main window opened.
- A direct `Programs\Media Lock.lnk` and complete HKCU uninstall entry were created. Two `Get-StartApps` checks
  still returned no matching entry. P19-CAND-001 therefore remains open. Visible Start/Search and Windows Settings
  installed-apps acceptance were not completed; an attempted Settings launch exposed no targetable window.
- The agent selected and locked YouTube Music GSMTC `gsmtc-3`; the screenshot showed the locked state. One Play
  changed its UI state to playing, and one Pause changed it back to paused, with the same target retained.
  Chrome Big Buck Bunny continued advancing (approximately 0:11 to 0:46) across those operations. These are
  point-in-time observations, not continuous event-count proof or a complete no-Extension baseline.
- Existing browser Extension presence/health was not verified, so row 1's no-Extension prerequisite and rows 2/3
  must not be inferred from the successful GSMTC commands.
- Browser Use could inspect/control the direct HTTPS test-video tab, but refused to claim `chrome://extensions/`.
  Computer Use then stopped the turn because it could not confidently determine the browser URL. No further input
  was sent after that stop. The user requested Browser Use URL/content and Computer Use window cross-checks for
  subsequent work; neither tool's evidence overrides the other's safety stop.
- At that interruption Media Lock remained open, YouTube Music was paused and the test video was playing.
  No successor repair, upgrade, conflict, uninstall or reinstall row has been executed.
- On 2026-09-04 Browser Use again identified the foreground test tab as the exact Archive.org HTTPS video. Computer
  Use independently returned a Chrome window title containing that same URL, but its browser-window capture still
  stopped because it could not independently establish the URL with sufficient confidence. Subsequent automation
  therefore assigns browser URLs/content exclusively to Browser Use and Media Lock/installer windows exclusively to
  Computer Use; evidence is correlated by media identity and state rather than cross-controlling Chrome.
- The successor row-1 discovery check is **failed**. Three consecutive runs of the agent-runnable check each found the
  direct shortcut and one complete HKCU uninstall entry but zero `Get-StartApps` entries. `shell:AppsFolder` likewise
  returned zero matching items, and Computer Use application discovery returned no Media Lock app while separately
  returning its running `MediaLock.exe` window. A Shell association-change notification did not change the result.
  The installed EXE exists and exposes Media Lock product/version metadata; the shortcut target and working directory
  are valid. Direct placement under the current-user `Programs` directory, a blank shortcut icon location and lack of
  an explicit shortcut AUMID are not sufficient explanations by themselves because discoverable comparison shortcuts
  share those properties. `winget list --exact --name "Media Lock" --disable-interactivity` also found no installed
  package despite the complete HKCU entry. Visible Start/Search automation could not target the transient Start
  surface, but the independent launcher/package enumerations reproduce both of the user's missing-app symptoms.
  P19-CAND-001 remains a candidate blocker; no other successor row is accepted from this run.

## Historical candidate preflight regressions

Status: **3/3 passed** against the rejected candidate; successor preflight acceptance is not inferred.

1. The language selector defaults to English and the selected language controls the remaining Setup wizard.
2. The localized two-stage preflight progress surface appears, advances and redraws correctly.
3. A controlled foreign Native Messaging registration produces the localized `ML-BR-013` preparation failure without
   exposing `Internal error`, `Expression error` or `Runtime error` text.

The preflight remains synchronous with Inno's preparation transaction, so the window cannot be dragged during the
short check. This is an accepted candidate limitation, not an asynchronous implementation claim. Reconsider it if the
check routinely exceeds two to three seconds.

## Exact eight-row manual matrix

Blank anomaly answers were explicitly defined to mean that no anomaly was observed. A shorthand `all yes` response is
therefore recorded as all positive acceptance statements passing and the final anomaly statement being absent.

| Row | Acceptance lane | Status | Actual evidence |
| --- | --- | --- | --- |
| 1 | Fresh per-user install with no Extension | **Pass** | English was the selector default; the selected Traditional Chinese Setup completed without UAC or `ML-BR-013`; one tray/main-window instance started without an Extension prompt; no Browser target appeared; distinct YouTube Music and Big Buck Bunny GSMTC Sessions were listed; locking YouTube Music routed one Pause and one Play while Big Buck Bunny remained unaffected. |
| 2 | Bundled Extension in Chrome and Brave | **Pass** | Both browsers loaded the installed Extension with ID `kggfkkiifnclhhmibdglkbdfbacakemn`; first exact-site permission completed without a second Extension click; one Chrome and one Brave Browser target appeared; commands affected only the selected page. The original Chrome test page did not publish a Windows GSMTC Session and was also absent from Windows media controls. A normal Chrome YouTube Session was therefore used to prove that the Chrome Browser target and Chrome GSMTC Session share one Google Chrome group while Brave remains a separate group. |
| 3 | App exit/restart with trusted Brave page retained | **Fail — fix and repeat** | The Brave Browser target eventually republished once without page reload, but required approximately 30 seconds rather than the five-second acceptance bound. The installed app was also not discoverable through Start Menu search or the visible Windows installed-apps surface, so the tester launched the executable by path. Once republished, exactly one Brave target remained, the closed Chrome target did not return, Router reached `Locked`, one Pause and one Play affected only Brave Big Buck Bunny, and YouTube Music remained unaffected. No reauthorization request, extra Host launch, duplicate／ghost target, Extension error, warning or crash was observed. |
| 4 | Same-version repair and forward upgrade | **In progress** | Same-version repair completed while Brave remained open; only Media Lock needed to close. No `DeleteFile` code 5, retry／skip page, UAC, `ML-BR-013` or install error appeared. Existing Extension/site permission survived; one Browser target republished within two to three seconds; Router returned to `Locked`; one Pause and one Play affected only Brave Big Buck Bunny while YouTube Music remained unaffected. No stale path, duplicate Host／target, Extension error, warning or crash was observed. Forward upgrade has not run. |
| 5 | Foreign/development registration conflict | Not run | The exact-candidate `ML-BR-013` preflight regression passed, but the complete matrix row is still independent and has not run. |
| 6 | Uninstall with owned registration | **Fail — fix and repeat** | The uninstaller remained Traditional Chinese, required no UAC, completed visibly, removed the app process, preserved browser-owned Extension/site permission state and sent no media command. It did not complete package cleanup while Brave remained open: `MediaLock.BrowserHost.exe`, the package manifest, exact Native Messaging registry value, Start Menu shortcut and uninstall entry remained. The main EXE and installed Extension directory were removed. No uninstaller/Host process or pending reboot deletion remained after completion. |
| 7 | Uninstall with replacement foreign registration | Not run | — |
| 8 | Reinstall after clean uninstall | Not run | — |

Current result: **2/8 passed; rows 3 and 6 failed and await correction; row 4 is in progress; rows 5, 7 and 8 have not
run**. Phase 19 is not accepted and must not be merged or described as complete.

## Candidate defect and decision ledger

These entries are local durable records. “Pending” does not authorize implementation beyond the current approved task.

### Must resolve or explicitly disposition before Phase 19 acceptance

1. **P19-CAND-001 — focused discovery retest passed after desktop-launched repair.** See the 2026-09-04 comparison
   above for current scoped acceptance; the following is historical failure evidence, not the current desktop result.
   The user could not find Media Lock in
   Start Menu search or the visible installed-apps list after either fresh install or same-version repair. Read-only
   inspection proved that `Programs\Media Lock\Media Lock.lnk` exists, targets the installed `MediaLock.exe`, and that
   the target exists; the complete HKCU Inno uninstall entry also exists with version `0.4.0-rc.1`. Nevertheless,
   `Get-StartApps` returned no Media Lock entry and the user-facing Windows surfaces remained empty. Diagnose Shell
   indexing／registration visibility rather than assuming the installer omitted both records. This violates the
   existing Phase 12 discovery contract if the UI cannot expose the valid package metadata.
2. **P19-CAND-002 — Browser target republish exceeds the reconnect bound.** With Brave and its authorized page left
   open, restarting Media Lock republished the target only after roughly 30 seconds. Expected: within five seconds,
   exactly once, without page interaction.
3. **P19-CAND-003 — installing or repairing while Chromium is open can encounter a locked Host file.** An earlier
   candidate displayed Inno `DeleteFile` error code 5 for `MediaLock.BrowserHost.exe` while Brave or Chrome was open;
   closing the browsers allowed installation to continue. Row 4 must test the exact candidate with browsers open.
   Longer-term installation should avoid requiring browser shutdown while preserving file and registration ownership.
4. **P19-CAND-004 — uninstaller language must follow the language selected by Setup.** An older installed candidate's
   uninstaller appeared in English after a Traditional Chinese workflow. The intended contract is to use the Setup
   language persisted by Inno, not the Media Lock application-language setting. The exact candidate passed this
   language check in row 6; retain it as a regression requirement rather than an open implementation defect.
5. **P19-CAND-005 — uninstall with an active Chromium Host leaves an inconsistent partial installation.** With Brave
   and the unpacked Extension open, the Traditional Chinese uninstaller visibly completed but left the package-owned
   `MediaLock.BrowserHost.exe`, `native-host-manifest.json`, exact Native Messaging registry value, Start Menu shortcut
   and uninstall entry. It removed `MediaLock.exe` and the installed Extension directory. No uninstaller／Host process
   remained and Windows had no pending Media Lock file rename, so this was not delayed cleanup. Uninstall must either
   release／retire the active Host safely or fail visibly without claiming success; it may not leave a registered Host
   pointing into a partially removed package.

### Successor-source remediation awaiting a new candidate

- **P19-CAND-001:** the original remediation created one direct `{userprograms}\Media Lock.lnk` instead of nesting it
  in a program group. Diagnosis later proved that change moved the published 0.3 shortcut identity and did not solve the
  repeatedly repaired host. Successor `78e6959` restores `{group}\Media Lock`, deletes the rejected direct shortcut
  during migration, and keeps the Sandbox requirement that `Get-StartApps` expose exactly one `Media Lock` entry within
  ten seconds. Two clean Sandbox installs passed discovery. The repeatedly repaired host still failed the resolver
  check after a full Windows restart even though the grouped shortcut launched the installed app successfully. Visible
  host Search and Settings behavior remain pending explicit human observation and must not be inferred.
- **P19-CAND-002:** the Extension's default Native Host retry sequence is capped at `1 s`, `2 s`, then `5 s`; it never
  escalates to the previously observed 10／30-second waits. A deterministic default-policy test is GREEN.
- **P19-CAND-003／005:** Restart Manager now targets only `MediaLock.exe` and the exact package Host. Uninstall runs
  owned cleanup at the first uninstall transition, checks its exit code before file deletion, preserves explained
  foreign／damaged registrations, and aborts on execution／unknown failure instead of reporting partial success. The
  Sandbox lane now keeps both app and Host running during uninstall.

These changes have passed Extension and package-contract tests but do not change the failed candidate results above.
They require a new source commit, artifact hashes and affected-row retest before any defect is closed.

### Observed external compatibility, not presently a Media Lock defect

1. The supplied Big Buck Bunny page did not cause Google Chrome to publish a GSMTC Session, and Windows media controls
   likewise showed none. A Chrome YouTube page did publish one and Media Lock grouped it correctly. This is recorded as
   a site／Chromium／Windows Media Session compatibility variation; Media Lock cannot list a Session Windows does not
   publish.

### Deliberately deferred product and UX work

1. **Browser Integration presentation modes.** After the eight Phase 19 rows finish, add a Browser Integration master
   toggle. When off, show the legacy flat GSMTC cards and do not discover Browser targets. When on, expose a choice
   between the simplified grouped browser presentation and the traditional GSMTC presentation with authorized browser
   pages shown separately. Hide the presentation choice while Browser Integration is off.
2. **Bounded media-source layout.** The authorized-browser area must not squeeze GSMTC Sessions out of view. Recalculate
   minimum window width/height, keep a useful minimum GSMTC viewport, keep bottom controls fixed and use bounded scroll
   regions across scaling and both supported languages.
3. **Scroll affordance.** Apply one consistent smooth scroll/transition language to the relevant media-source scroll
   surfaces (and Settings only if consistency requires it), while respecting reduced-motion preferences.
4. **Single-selection invariant across expanded groups.** Selecting an item in another expanded browser/source group
   has intermittently left two rows visually selected. Diagnose and test this separately from the Phase 19 lifecycle
   matrix so already accepted routing rows are not needlessly repeated.
5. **Friendlier Extension distribution.** Investigate an installation path that does not require Developer mode and a
   manually loaded unpacked Extension. Store publication, enterprise policy and silent installation remain outside
   Phase 19 and require a separate distribution/security decision.
6. **Seamless upgrades with browsers open.** Beyond the row-4 correctness fix, research a humane upgrade design that
   leaves Brave, Chrome and other Chromium browsers running while replacing package files safely.

## Resolved exact-candidate changes retained for regression

- Foreign/development Native Messaging ownership is inspected before file copying and reported as localized
  `ML-BR-013`; ownership is checked again inside the rollback-capable install transaction.
- The installer selector defaults to English, does not reuse a prior selection and switches the remaining wizard to
  the selected English or Traditional Chinese language.
- Slow preparation displays localized progress rather than an apparently frozen wizard.
- Native Host ownership is bundled with Media Lock; the user never separately starts the Host.
- Browser reconnect/relay, duplicate-target replacement, Browser/Windows grouping, atomic current-media artwork,
  playback-state controls, Seek and rate-aware timeline behavior remain regression obligations even when their
  implementation was completed in an earlier phase or commit.
