# Media Lock Product Specification

## 1. Product intent

Media Lock is a Windows media-control router. It lets Windows continue discovering every compatible Media Session
while giving the user explicit control over which Session receives a Media Command.

The product succeeds when it reliably finds a Session, locks it, prevents competing applications from stealing
the physical media-key action, survives target loss, and restores the lock when an appropriate successor appears.

## 2. Users and primary scenario

The primary user regularly plays music in one application or browser Session while other applications also
publish media. They want physical media keys to remain attached to the chosen source without closing other media
or maintaining external AutoHotkey and PowerShell scripts.

Primary acceptance scenario:

1. YouTube Music is playing in Brave.
2. The user locks that Media Session.
3. Spotify or Discord begins playing and Windows Current Session changes.
4. The user presses Play/Pause or Next.
5. Only the Locked Target receives the Media Command.

## 3. Routing modes

### Windows Auto

Resolve the target from Windows Current Session at command time. Media Lock does not preserve a target choice,
but may still surface Session information and manual controls.

### Priority Rules

Evaluate an ordered list of enabled source-application identities and use the first application that currently has
an available Media Session. Within one application, use the same playing, recency and stable-key candidate policy
as App Lock. If no rule matches, resolve Windows Current Session at command time. Priority Rules do not inspect
track metadata, browser URLs or tabs, and duplicate source-application identities are invalid settings.

### App Lock

Prefer Media Sessions whose source application matches the Locked Target. If multiple Sessions belong to the same
application, prefer a playing Session, then the most recently observed Session, then stable Session-key order.
App Lock does not claim song, browser-URL or browser-tab precision.

### Session Lock

Preserve the selected Media Session as the Locked Target even when Windows Current Session changes. When the live
Session disappears, transition to Recovery instead of retaining a dead object reference.

## 4. MVP — v0.1

The MVP includes:

1. Request and enumerate GSMTC Sessions.
2. Display source application, title, artist and playback status.
3. React to manager and Session change events.
4. Select, lock and unlock a Media Session.
5. Support Windows Auto and Session Lock.
6. Route Play, Pause, TogglePlayPause, Previous, Next and Stop where supported.
7. Capture and consume supported physical media keys through a replaceable backend.
8. Detect target loss and expose Locked, Recovering and fallback status.
9. Recover an equivalent or same-application Session according to policy.
10. Fall back to Windows Current Session when configured.
11. Provide a WPF main window and system-tray control surface.
12. Close to tray, single-instance operation and optional login startup.
13. Persist settings separately from recoverable runtime state.
14. Write diagnostic logs without media-control failures crashing the UI.
15. Handle suspend/resume by reacquiring the manager and re-evaluating the Locked Target.

Phase 0 must first prove that at least one feasible input backend can capture and consume the target hardware media
keys without duplicate Windows dispatch under ordinary user privileges. If it cannot, the MVP input promise and
supported-device scope must be revised before GUI implementation.

## 5. Session observation

For each available Session, collect available values including:

- `SourceAppUserModelId`
- playback status and supported controls
- title, artist, album title, track number and playback type
- timeline position and bounds
- an optional Reported Playback Rate when the provider supplies a finite value in the supported product range

Prefer `SessionsChanged`, `CurrentSessionChanged`, `MediaPropertiesChanged`, `PlaybackInfoChanged` and
`TimelinePropertiesChanged` over continuous polling. Event handlers schedule refresh work; they do not directly
mutate UI-bound collections from arbitrary threads.

A missing, invalid or out-of-range playback-rate observation remains absent rather than being normalized to 1× at the
provider boundary. Presentation resolves one Effective Playback Rate in this order: valid reported value, sufficiently
confident estimate from authoritative same-target timeline observations, then 1× fallback. The estimate is continuously
re-evaluated while Playing so a sustained mid-play rate change can replace the prior value. It is presentation-only and
must not influence identity, routing, Recovery, persistence or media-command capability.

## 6. Identity and Recovery

A live GSMTC Session object is ephemeral and must not be persisted as identity. A Session Fingerprint combines
stable source information with observed characteristics and timestamps. Track metadata can influence candidate
confidence but must not define identity because it changes during normal playback.

When a Locked Target disappears:

1. Record target loss and enter Recovering.
2. Observe new and changed Sessions.
3. Rank candidates using an explicit, testable matching policy.
4. Re-lock only when the policy yields an acceptable candidate.
5. Otherwise apply the configured Fallback Policy.

The default product proposal is: wait up to 15 seconds for a suitable successor, then consider a same-application
Session, then use Windows Current Session. This remains a configurable policy rather than hard-coded behavior.
The desktop timeout editor accepts finite ordinary decimal values from 0 through 300 seconds. Invalid, negative,
infinite, scientific-notation or out-of-range input is marked before Save and cannot be persisted.

## 7. Settings and runtime state

Store user files beneath `%LocalAppData%\MediaLock\`:

- `settings.json`: durable preferences, routing defaults, input and startup options.
- `state.json`: last mode, last target and Session Fingerprint used for crash recovery.
- `logs\`: bounded diagnostic logs.

Writes must be atomic enough that interruption cannot replace a valid file with partial JSON. Corrupt files yield
an actionable error and safe defaults; they are not silently overwritten.

A successful Settings save is an application-wide commit, not only a file write. Before reporting success or closing
Settings, Media Lock must persist the validated snapshot, apply it to every running consumer and publish application
state containing the same snapshot. Priority Rules, Recovery timeout and Fallback Policy update the active Router
immediately; changing the timeout during Recovery replaces the outstanding deadline. Desktop lifecycle, global-key
interception, Playback State Lock override behavior, language and theme likewise observe the committed values without
a process restart. A failed runtime or platform update leaves Settings open, reports an actionable failure and attempts
to restore the previous durable and platform values.

Every future setting must identify its runtime consumer and application time. Runtime-applicable settings require an
observable immediate-application test; an intentionally startup-only setting must say so explicitly in the UI and
specification rather than silently deferring its effect.

The desktop settings persist a UI language preference independently from routing state. Supported choices are
Windows language, English (`en-US`) and Traditional Chinese (`zh-TW`). Windows-language selection uses Traditional
Chinese for a Traditional-Chinese Windows UI and otherwise falls back to English. Language changes take effect on
successful Settings save across the existing WPF windows, notification-area surface and presentation projections.
Language choices display `English` and `繁體中文` as language-native names regardless of the current UI culture.

Every known user-facing warning or error resolves from one structured semantic problem rather than raw English or an
exception message. It displays one stable public `ML-*` code and actionable copy in the active English or Traditional
Chinese language. A visible problem re-renders immediately after a successful language change. Logs and the
privacy-safe diagnostic summary carry the same latest reported code; bounded technical context is limited to non-private categories
such as exception type. Missing locale text falls back to English without changing the code, and unknown failures use
an identifiable localized fallback. The public catalog and compatibility policy are in
[Media Lock error codes](error-codes.md).

The desktop settings also persist a WPF client-area theme preference: Windows theme, Light or Dark. Windows-theme
selection reads the current Windows app-theme preference at startup and reacts to later Windows preference changes.
A successful Settings save applies the selected theme immediately; a failed save leaves the current theme unchanged.
The main-window frame remains Windows-owned and its caption follows the resolved Light or Dark client theme on
supported Windows 11 builds. Settings uses a fixed-size, owned, modal, frameless rounded surface with an explicit
draggable header; it has no minimize, maximize or native close actions, and its owner cannot be manipulated while it
is open. Cancel and Escape discard unsaved edits, while a successful save closes the surface. Closing Settings
returns focus directly to the main window even after the user has switched applications.

Settings ends with one About and diagnostics card. It shows the executable version, Windows product/display/build
and architecture, prerelease/stable state, and whether the executable contains an Authenticode signature. It can
copy a privacy-safe diagnostic summary, open the bounded log directory, open support, or open the canonical bug
form. The summary contains environment, routing, catalog, interception and Recovery facts, but excludes media title,
artist, account name, full path, complete settings and persisted target identity. Media-key interception distinguishes
an active hook from an enabled setting whose hook is unavailable. The summary uses the host operating system's native
line separator and explicitly asks the user to review the text before sharing.

Successful informational confirmations in Settings are transient: they clear after five seconds, clear immediately
when Settings closes, and refresh to the active UI language while visible. Actionable failures remain visible instead
of disappearing on a timer.

Every successful explicit Routing Mode choice on the main window becomes the startup Routing Mode. Merely selecting
a Session or sending a Media Command does not change it. Settings shows this startup choice as read-only state while
remaining the editing surface for Recovery, desktop behavior and Priority Rules. A failed startup-mode or Locked
Target persistence attempt keeps the prior startup choice and remains observable instead of creating an invalid
durable lock. When startup recovery safely falls back to a mode that differs from that prior startup choice, the
already-selected fallback action remains enabled so the user can explicitly make it durable without selecting an
unrelated mode first.

At startup, saved Windows Auto ignores any previously saved lock. Saved App Lock restores a valid persisted source
application and resolves its current candidate with the same deterministic policy used for an interactive App Lock;
it enters Recovery when that application has no current Session. Saved Priority Rules loads its ordered settings
without requiring a persisted Locked Target. Saved Session Lock restores only a valid
persisted Session Lock whose fingerprint has one acceptable, unambiguous catalog successor. Missing, corrupt,
expired or ambiguous state remains safely unbound and observable rather than selecting a guess.

## 8. UI and tray behavior

The main window shows the current target, routing status, media controls, discovered Sessions and lock actions. Its
four Routing Mode actions expose exactly one checked mode with a fixed-size marker, accent border and themed selection
surface; the status line remains the detailed Ready, Recovery or Unavailable signal.
If the selected list item was the Locked Target when Recovery began, the list remains unselected while that target is
absent and selects the Router-resolved successor when it returns. An explicit user selection during Recovery cancels
that presentation-only selection recovery.
Independently of Routing Mode, the list keeps a presentation-only bookmark for its last explicit or initial selection.
The row remains selected across catalog reconstruction when its Session Key is unchanged or when exactly one replacement
has the same source-application identity. While no successor exists the list remains unselected; a successor returning
within the configured Recovery timeout restores selection. An explicit selection replaces the bookmark. Timeout or
ambiguous same-application replacements leave the list unselected rather than choosing the first row. This presentation
continuity does not change the Locked Target or routing target.
The main media-source surface groups exact Browser page targets and ordinary browser-owned GSMTC Sessions under one
expandable presentation source when the Browser provider supplies a family hint and the GSMTC application identity is
an exact supported ordinary-browser match. Matching uses the family key and raw GSMTC source-application identity;
localized or friendly display names never participate in identity. Installed PWAs and other distinct
source-application identities remain separate.
This visual grouping does not create Authoritative Media Target Correlation, merge identities or hide either control
path. Selecting the group header represents the available GSMTC application scope; selecting an exact page or Windows
Session child retains that target's own supported actions. The existing **Lock Session** action locks either selected
child through one provider-neutral selection flow; Browser pages do not expose a second lock action inside the list.
Each Browser row exposes authorization revocation through its own overflow action, which carries that exact target and
does not select or lock it. Browser and Windows rows reserve the same trailing action and playback-status columns and
render playback status through one shared style. Adding an authorized Browser child to an existing ordinary-browser
GSMTC group preserves that group's presentation identity and expansion state. Expansion is independent from selection.
All groups and children share one vertically bounded scrolling surface; wheel input over either nested child list is
forwarded to that surface, so expanding a source never moves the transport controls or pushes another source outside
the window without making it reachable through the same scrollbar. Selection and keyboard focus change colors only,
not row border thickness or geometry.
Closing the window hides it when close-to-tray is enabled; only an explicit Exit command terminates the process.
Tray state distinguishes Windows Auto, Locked, Recovering, Suspended, Reacquiring and Unavailable, and provides
essential controls without opening the window.

The WPF client area uses one shared semantic visual system for Light and Dark themes. Routing status, current target,
Session selection and primary media action have distinct visual hierarchy without changing their command semantics.
Motion is short, non-blocking and disabled when Windows client-area animation is disabled.

The current-target surface may show optional Now Playing artwork and a read-only timeline. Both are projections of
the Session that would receive a command at that moment; selecting a different list row does not change them. Artwork
and its title／artist metadata come from the same immutable provider observation; an asynchronous result from an older
media-properties generation cannot be combined with or replace a newer observation. Artwork failure falls back to a
neutral placeholder and never changes routing state. Timeline interpolation is presentation
only, clamps to the last observed provider bounds and resets when the routed target disappears or changes. Playing
interpolation uses the Effective Playback Rate and a monotonic observation anchor. It never feeds an interpolated UI
position back into rate estimation. The slider may refresh smoothly while localized `mm:ss` text changes only when its
displayed unit changes. While Playing, WPF adapts its presentation refresh interval to the Effective Playback Rate so
one refresh spans no more than approximately one media second, bounded from 50 through 500 milliseconds; Paused or
missing-timeline presentation returns to the 500-millisecond idle cadence. An occasional bounded label step is not
equivalent to a frozen timeline. The progress indicator
is not seekable until player-specific capability and acceptance evidence is documented.

Phase 8A may request absolute playback positions only from the disposable Console Probe. It does not add Seek to the
production router, input backend, persisted settings or WPF interaction model. A Session advertising playback-position
support and returning `true` are necessary observations, not sufficient evidence of movement; the requested and
observed timelines must also be compared on each supported player.

Phase 8B makes the routed target's valid timeline seekable when that Media Session advertises playback-position
support. A completed pointer or keyboard gesture submits one absolute-position Media Command through the same Router
as transport commands. Dragging is local preview only. GSMTC acceptance retains the preview temporarily, while a later
timeline snapshot remains authoritative; rejection, failure, target loss or confirmation timeout restores the observed
position with an actionable error. Seek adds no physical-key binding, setting or persisted state.
Pressing an empty point on the timeline may continue directly into a captured drag; only release commits the final
previewed position.
The main-window error card provides an explicit dismiss action; errors do not disappear on an arbitrary timer. An
explicitly dismissed Application error stays dismissed across ordinary state refreshes while the same underlying
error remains active. It may appear again after the condition clears and recurs, and a different error remains
immediately visible.
Transport controls combine the resolved target's advertised capability with its current presentation state: Play is
disabled while Playing and Pause is disabled while Paused. Toggle remains available when advertised, while Unknown
or Changing presentation does not suppress an otherwise supported explicit Play or Pause.

The desktop settings persist whether Media Lock intercepts global media keys. It defaults to enabled so the installed
application fulfils its routing promise; disabling it takes effect immediately and passes physical media keys through
to Windows without restarting discovery or routing.

## 9. Non-functional requirements

- Run without administrator privileges in supported scenarios.
- Keep Core free of WPF and direct WinRT/Win32 dependencies.
- Serialize state transitions so events and key input cannot race the router into contradictory states.
- Unsubscribe platform events and release resources during shutdown or adapter restart.
- Make all failed control attempts observable through return values and structured logs.
- Avoid logging sensitive or excessive media metadata by default; document diagnostic modes before enabling them.
- Keep user-triggered diagnostic export privacy-safe by construction; never require raw logs or complete settings
  merely to obtain the standard summary.

## 10. Explicit non-goals for MVP

- Reliably identifying a browser tab URL such as `music.youtube.com`.
- Browser DevTools Protocol or extension integration.
- Volume, mute, customizable shortcuts and metadata/URL-based rule conditions.
- Cross-platform operation.
- Requiring elevation to broaden interception coverage without a separate reviewed decision.

## 11. Later versions

### v0.2

App Lock, ordered application Priority Rules, artwork, timeline/seek, global media-key interception and richer Recovery.

The first packaged candidate was `0.2.0-rc.1`, containing App Lock and ordered Priority Rules. The second candidate,
`0.2.0-rc.2`, adds the completed localization and visual foundation, routed-target artwork and timeline, absolute Seek,
and production global media-key interception. The third candidate, `0.2.0-rc.3`, adds the in-app About surface and
privacy-safe diagnostic summary without broadening the routing feature set. Customizable shortcuts and volume remain
separately scoped; candidate versioning does not imply those unfinished features are present.

### v0.3

Playback State Lock and a feasibility-gated Windows Media Surface Mirror. Optional Chromium and Firefox adapters that
correlate browser tabs with GSMTC Sessions remain later `v0.3.x` work when technically feasible.

Phase 19 packages the accepted Chromium Browser Session Lock bridge for an installed candidate without expanding its
Routing Mode semantics. The installed payload owns a self-contained Native Messaging Host, fixed-ID Extension files,
one exact current-user registration and ownership-safe repair／upgrade／uninstall behavior. Chromium launches the Host
on demand; the user does not separately start it. Extension installation remains an explicit browser action, while
portable and no-Extension compositions stay fully GSMTC-capable and never claim installed-package registration.
Store publication, silent Extension installation, Browser App Lock, Browser Priority Rules, Browser Windows Auto and
Browser lock persistence remain later independent work.

Before browser integration, Phase 7 establishes localization and visual foundations as independently reviewed
post-RC work. Localization does not alter Session matching or routing semantics.

The published stable `0.2.0` artifact and retained `release/0.2` hotfix baseline remain frozen. Executable Phase 11
work targets `0.3.0` and does not transfer stable-release evidence.

#### Playback State Lock

Playback State Lock is an explicit two-state control on the current-target surface:

- **Off** sends ordinary one-shot media commands and performs no later correction.
- **Keep Playing** can be armed only while the routed target is Playing and corrects an externally observed Paused
  state with an explicit Play request.

Enforcement never uses TogglePlayPause because a delayed or duplicate toggle could invert the intended state. A Media
Lock Pause, TogglePlayPause or Stop action clears Keep Playing before routing, so an explicit Media Lock action can
pause or stop normally. Play, Next and Previous preserve it. Off ignores both external Playing-to-Paused and
Paused-to-Playing changes. Keep Playing does not resurrect a Stopped, Closed or unavailable source, including a
naturally exhausted queue.

Windows lock-screen media controls are an explicit user override. A Paused, Stopped or Closed observation from the
Armed Playback Target while the workstation is locked, or in the first fresh observation immediately after unlock,
clears Keep Playing without sending Play. Locking and unlocking without changing playback preserves the policy; the
post-unlock GSMTC refresh closes this attribution window before later desktop observations are evaluated normally.

Windows Power Suspend is a separate safety boundary. Entering sleep turns Keep Playing Off immediately. Resume may
reacquire the catalog and routing target, but it never restarts audio or automatically re-arms the policy. The user may
start playback and explicitly enable Keep Playing again after wake.

An enabled-by-default repeated-pause override gives a person another deliberate escape path. The defaults are three
distinct Playing-to-Paused transitions within five seconds and one system notification sound. The threshold event is
not corrected: it turns Keep Playing Off and leaves the target paused. Settings allow a 1–60 second window, a 2–10
transition threshold and sound on/off. Changing/buffering observations, duplicate Paused events, Recovery, catalog
loss, target changes, Media Lock commands and lock-screen overrides do not increment the sequence. Because GSMTC does
not expose the origin of a Paused value, a player that reports sustained buffering as a genuine direct
Playing-to-Paused transition cannot be distinguished perfectly; Media Lock uses the explicit Changing state and
transition history rather than claiming source attribution it does not receive.

The lock is armed against the active target identity at the moment the user selects it. Recovery may resume enforcement
only for the accepted successor of that same target. Catalog loss and ambiguous Recovery suspend correction; Windows
Power Suspend clears the policy as described above.
In Windows Auto and Priority Rules, temporary disappearance of the Armed Playback Target also suspends correction even
when the Router temporarily exposes a competing or stale Active Target. Enforcement resumes only when exactly one
fingerprint-acceptable successor becomes the Active Target. If the original Session still exists while the Active Target
changes, Keep Playing clears; a competing or fallback Session never receives a correction. Corrections wait for fresh
catalog observations, allow at most two unconfirmed Play attempts for one paused episode, and expose an actionable
Failed state instead of fighting the player indefinitely. A fresh Playing observation confirms recovery and resets the
bounded attempt state.

The first version is process-lifetime state and is not restored at login or application restart. This prevents a
background startup from unexpectedly starting audio. Persisted automatic re-arming, if ever added, requires a separate
opt-in product decision and migration. The current-target surface shows Off or Keep Playing so the policy is not
hidden in Settings.
Settings schema v7 persists only repeated-pause override preferences; the active policy and its counter remain
process-lifetime state. Schema v1–v6 documents migrate to the enabled 5-second/3-transition/sound defaults.

#### Windows Media Surface Mirror

The documented GSMTC manager can observe Windows Current Session but cannot set it. Media Lock therefore does not
promise to replace Windows' current-session selection or force the native media flyout to follow a target.

Phase 11 first probes a Media Lock-owned SMTC Media Session created through the documented desktop interop boundary.
The session mirrors the routed target's title, artist, artwork, playback state, timeline and supported controls, while
buttons and seek requests received from Windows enter the same serialized Media Lock routing path. The Media Lock-owned
session must be excluded from discovery and target selection, and every received action must route at most once without
feeding back into itself.

The feature ships only if named Windows builds reliably surface the mirror and lifecycle evidence proves that target
changes, Recovery, suspend/resume and shutdown cannot leave stale metadata or a route loop. Otherwise the result is
documented as limited or rejected; a separate Media Lock-owned on-screen display may later provide guaranteed visual
feedback, but it must not be described as the Windows native media surface.

#### Installable Windows package

Media Lock `0.3.x` may add an unsigned per-user installer beside, not in place of, the supported portable ZIP. The
installer must require no elevation, use a stable `%LocalAppData%\Programs\MediaLock\` path, create one current-user
Start Menu entry for Windows Search, register one Installed apps uninstall entry and preserve user data by default.
Installer and ZIP must contain the same reviewed payload and carry independent hashes tied to the same source commit.

Login startup remains an explicit Settings choice. In-place upgrades must preserve its exact executable command, while
the running primary instance must repair a later external overwrite when the persisted choice remains enabled.
Disabling startup and uninstall may remove only a matching installed-path value and must not disturb a portable copy.
Until a trusted signing path is separately approved, documentation must identify both installer and executable as
unsigned and must not imply
that installer format suppresses SmartScreen or Smart App Control. Portable distribution remains available until
clean-Windows upgrade, rollback and uninstall evidence passes. The installer permits same-version repair and upgrades,
but blocks a complete release version older than the registered installation with an actionable message so it cannot
silently expose persisted settings to an older schema.

#### Future direct browser integration

A later optional integration may control supported standards-based web media through a browser extension and Native
Messaging rather than using the browser's GSMTC Session as the command transport. A generic Adapter targets compatible
`HTMLMediaElement` playback on a user-authorized page; site Adapters may add richer capabilities for platforms such as
YouTube and YouTube Music. It may provide exact browser-profile／Page Binding／Endpoint or installed-PWA identity,
page-aware Recovery, human-readable source names and direct playback state, metadata, timeline and command exchange.
The existing GSMTC path remains available whenever the integration is absent, unsupported, disconnected or denied
permission.

The first production candidate treats browser reload or navigation as terminal for every existing Page Binding on
that tab and removes the old target immediately. A one-time grant requires a new explicit authorization. Under an
exact-site grant, a replacement top-level HTTPS document automatically receives one new binding after load completes
and the Extension revalidates the exact origin permission. The new opaque target is never auto-selected and never
satisfies a lock on its predecessor. Reauthorizing one unchanged tab likewise replaces its old binding instead of
accumulating opaque ghost targets. Direct presentation observes page-originated Play／Pause,
timeline and bounded playback-rate changes so WPF interpolation does not assume 1× playback. Seek capability follows
the exact Endpoint's live finite duration and seekable ranges; metadata or buffering that becomes ready after binding
must enable both the desktop slider and the exact command gate without reauthorizing the page.
The Extension Popup queries the exact active tab's current Page Binding when opened. It distinguishes Checking,
Authorized, trusted-site waiting, Not authorized and unavailable-page results. An exact-site permission without a
live Binding displays trusted-site waiting; a page with neither Binding nor site grant displays Not authorized. The
status contract returns only authorization state and scope, not URL, title, Binding ID or media metadata. Closing and
reopening the Popup preserves Authorized for the same live document. Popup labels and status prose follow the browser
UI language, with English fallback and a Traditional Chinese locale; its two authorization actions remain vertically
separated rather than collapsing into adjacent controls. Internal Extension error identifiers are never shown as the
primary prose. Known failures resolve to localized, actionable English／Traditional Chinese text and one stable
`ML-BR-*` support code; unknown failures use an identifiable localized fallback. This earlier Browser Integration
subset remains compatibility-stable under the application-wide Phase 17 warning and error contract.
When an exact-site page is already eligible but Media Lock starts after the browser, the Extension reconciles that
completed, still-authorized HTTPS document automatically. Native Host discovery uses one serialized availability
monitor with capped backoff and a Manifest V3 alarm wake-up; it stops when no eligible trusted page remains or the
desktop connection succeeds, and never auto-selects or repairs a prior Page Binding lock.
The generic direct target also exposes Toggle Play／Pause: execution reads the exact bound media element's live paused
state and performs one explicit Play or Pause. This enables the existing UI toggle and provider-neutral physical
media-key path without adding generic Previous, Next or Stop semantics that `HTMLMediaElement` does not define.
Playback State Lock observes the same provider-neutral target snapshot. A playing, directly locked Browser target may
arm Keep Playing; an external Paused observation sends one explicit Play only to that exact provider-qualified target.
Loss of the Page Binding suspends correction while preserving the Armed Playback Target identity, and a replacement
binding or competing GSMTC Session never receives the correction. The existing repeated-pause override and bounded
confirmation-attempt policy apply without creating a Browser-specific policy loop.
The candidate's Browser Session Lock remains runtime-only: later catalog observations and media commands must not
serialize it through the GSMTC runtime-state schema. Persistence rejects any invalid mode／Locked Target combination
before writing a file.

The Extension is an optional enhancement, not a prerequisite or replacement installation path. A user who never
installs it must retain the complete `0.3.0` GSMTC experience: Session discovery, all four routing modes, Recovery,
global media-key interception, playback-state lock, controls, Seek, Settings, tray and startup continue through the
existing adapters. Media Lock must not show a blocking installation prompt or silently disable a supported GSMTC
capability merely because browser-direct capability is unavailable.

Provider absence and an active-provider failure are different states. If no compatible Extension is installed, target
discovery and routing remain GSMTC-only from the outset. If an already-bound direct target disconnects or becomes
stale, Media Lock must preserve that logical target and enter explicit Recovery／Unavailable handling; it must not
reinterpret "fallback" as permission to control Windows Current Session or another competing source.

Direct browser control, source-native GSMTC suppression and Windows media-surface projection are separate product
capabilities. Media Lock does not claim that direct control can hide another process's GSMTC Session. Public Windows
APIs do not allow Media Lock to disable another application's SMTC publication or force its own mirror to remain
Windows Current Session. A browser-specific mechanism that voluntarily disables native media integration must be
documented, reversible and independently verified before any "only Media Lock" presentation can be described for that
exact browser configuration.

Production integration requires an explicit neutral target identity and adapter contract so browser targets and GSMTC
Sessions can share routing behavior without treating a URL, title or DOM object as a GSMTC Session Fingerprint. It must
preserve existing App Lock, Session Lock, Priority Rules, Recovery, expected-target capture and exactly-once command
semantics. Site DOM or private JavaScript dependencies remain isolated behind site-specific adapters and must fail
closed rather than route to another tab when the page changes.

Browser routing identity is page-aware in every Routing Mode. Session Lock captures one Page Binding and never
adopts a trusted-site successor after reload／navigation without a new explicit lock action. App Lock uses a Browser Application
Scope rather than the whole browser executable and must
resolve a unique page using an explicit candidate policy. Priority Rules persist their exact selector scope and never
collapse distinct pages, profiles or Web Apps into one `Chrome`／`Brave` entry. Windows Auto does not persist a binding,
but its selected target and UI projection still identify the exact page. Ambiguity produces no route instead of
choosing the first tab.

The first production candidate deliberately enables only runtime Session Lock for Browser targets. Its authorization
and target identity are not persisted, and App Lock, Priority Rules and Windows Auto continue to resolve GSMTC only.
This staged limitation prevents an unpacked Extension or unproven restart identity from silently changing existing
settings semantics. The remaining modes require their own two-page ambiguity and schema-migration gates.

#### Human-readable source identities

User-facing Session and Priority Rule surfaces resolve an exact `SourceAppUserModelId` through authoritative Windows
Shell application metadata. A trusted display name may replace the raw identifier visually, and a distinct executable
product name may qualify hosted applications such as an installed Chromium web app. Missing or unusable metadata
falls back to the exact identifier. Duplicate friendly names append that identifier so they remain distinguishable.

The raw identity remains available through details／accessibility text and remains the only value used by App Lock,
Session Lock, Priority Rules, Recovery and persistence. A friendly-name change, application reinstall or metadata
failure must never silently rebind a saved rule or Locked Target. Song title, artist, URL and hard-coded PWA IDs are
not application-name evidence.

### v1.0

Stabilized Session Lock, App Lock, rules, browser integration, tray control, recovery, startup, logging and settings
import/export, distributed as a portable Windows package.

## 12. Success criteria

The MVP is not complete until relevant automated tests pass and the supported hardware/application matrix proves:

1. Sessions are discovered and updated.
2. A selected Session stays the control target.
3. Other media applications do not receive the consumed key action.
4. Session loss does not corrupt state or crash the application.
5. A suitable returning Session can be recovered according to policy.
