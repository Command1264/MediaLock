# Own the installed Browser Integration lifecycle

## Status

Accepted for Phase 19 implementation on 2026-08-30.

## Context

The Phase 16C Browser Session Lock candidate uses a fixed-ID unpacked Chromium Extension and a current-user Native
Messaging Host. Its development script publishes a framework-dependent Host under a repository artifact directory
and registers a manifest from that disposable path. The stable installer packages only `MediaLock.exe`, so installed
repair, upgrade and uninstall cannot establish or preserve Browser Integration ownership.

The installation rules include canonical path validation, installed-versus-portable qualification, manifest
generation, exact current-user registry ownership, idempotent repair, upgrade ordering, uninstall cleanup, foreign
registration preservation and structured failure mapping. Spreading those rules across Inno Setup, App startup and UI
would make each caller learn the same fragile contract.

## Decision

Place installed ownership behind one deep Browser Integration installation Module in `MediaLock.Browser`. Its Interface
accepts an immutable package descriptor plus a non-mutating Inspect operation or Ensure／Remove Owned intent and
returns a structured ownership state and action. The Module owns stable installed paths, manifest contents,
current-user Chrome-compatible registration,
ownership classification and lifecycle transitions. Callers do not read or write those resources directly.

The production implementation uses the Windows registry and filesystem behind internal seams. Tests exercise the
same installation Module Interface with isolated local adapters. Core, Router, Application routing and WPF receive no
registry path, manifest schema or installer rule.

The installed package contains a self-contained `win-x64` Browser Host, its fixed bounded configuration and the
version-matched fixed-ID Extension files under the exact installation root. Chromium launches the Host on demand; it
is not a separately started application. The portable artifact does not qualify as an installed owner and does not
claim or repair the registration.

Ensure is idempotent for an exact current owner. It may repair damaged owned state or replace a recognized prior
installed owner only after the successor payload is ready. Ambiguous, development, portable and foreign registrations
are preserved and reported as conflicts. Remove Owned deletes only a registry value and manifest whose complete
identity still matches the exact installed package.

Setup extracts the candidate executable to its temporary directory and calls Inspect during `PrepareToInstall`.
Expected ownership failures therefore stop before installed files change and use the installer's normal localized
failure surface. Setup calls Ensure again after the version-matched payload is copied but while Inno can still roll the
file transaction back; this second check protects the boundary if ownership changes after Inspect.

## Alternatives considered

- Register directly from Inno Setup. This shortens the initial install path, but duplicates ownership and cleanup
  rules between installer code and App repair, and cannot expose the same structured result through deterministic
  tests.
- Put registry ownership in `MediaLock.Windows`. Registry access is Windows-specific, but the identity, manifest and
  Host layout belong to the Browser Adapter Module. Adding a Windows-to-Browser project dependency would separate
  behavior that must change and be verified together.
- Let Media Lock extract and register a Host from every portable launch. This hides the sidecar but gives arbitrary
  portable copies competing ownership of one current-user Host name and makes uninstall／upgrade provenance unclear.
- Delete any existing value with the fixed Host name. The account can contain a development, portable or foreign
  registration at that path; name equality alone is not ownership evidence.

## Consequences

The installer payload becomes multi-file even though the portable ZIP may remain a single Media Lock executable. A
new artifact contract must bind the main executable, Host, configuration and Extension files to one source identity.
Installed startup gains bounded inspection／repair, and uninstall cleanup expands beyond the login-startup value.

In return, every lifecycle caller receives one tested ownership contract, the person never launches a separate Native
Host, and no-Extension／portable GSMTC behavior remains independent. Extension-store publication, silent Extension
installation, additional Browser Routing Modes, persistence, tagging and release publication remain separate gates.
