# Use a current-user Native Messaging bridge for browser targets

## Status

Accepted for the Phase 16C Browser Session Lock candidate on 2026-08-27.

## Context

Chromium Native Messaging launches one short-lived host process per Extension connection. The Media Lock desktop
process owns routing state and must support both Chrome and Brave connections without exposing a network listener or
moving browser protocol details into Core／Application. The Extension, registration and Native Host are still an
unpacked development candidate; no distribution decision has been made.

## Decision

The fixed Extension ID `kggfkkiifnclhhmibdglkbdfbacakemn` connects to
`com.command1264.medialock.browser`. The minimal Native Host validates the exact launch origin and relays bounded
Native Messaging frames to the running Media Lock process through the fixed current-user-only named pipe
`Command1264.MediaLock.Browser.v1`. Media Lock owns the pipe server and the Browser Adapter protocol state.

The bridge accepts only protocol v2 with exact schemas, a 64 KiB frame limit, bounded frame-completion and command
deadlines, fresh nonces, a derived connection identity, strictly monotonic sequences, bounded pending commands and
Play／Pause／Toggle Play／Pause／bounded Seek. Toggle resolves the exact bound element's live paused state and performs
one explicit action. Unknown command outcomes are never retried. Diagnostics expose exception categories only; page
URLs, titles and message payloads are not logged.

Browser presentation snapshots include bounded playback rate and are republished after exact-document
`play`／`pause`／`ratechange`／timeline events. High-frequency timeline events are coalesced. The service worker accepts
an observation only when its browser-owned tab, top-level frame, document and current Page Binding／Endpoint all
match. Reauthorizing a tab removes the prior binding before publishing its replacement; reload removes that tab's
current bindings immediately. Temporary authority does not create a successor. A retained exact-site grant may
authorize the completed replacement top-level HTTPS document after the Extension revalidates its exact origin, but
that document receives a new opaque target which is only a catalog candidate: it never repairs, selects or satisfies
the predecessor's lock. Native port disconnect consumes Chromium's scoped `runtime.lastError`, resets connection
state without disconnecting the already-closed port again and still reports an unavailable Host through the Popup
authorization result.
The Native Host treats either browser stdio EOF or desktop named-pipe EOF as the end of its process-scoped Relay
session. It cancels the opposite direction and returns without awaiting a platform read that may ignore cancellation;
this prevents a disconnected Host from retaining a false-live Extension port or locking its installed executable.

Capabilities in those snapshots are re-evaluated from the exact live Endpoint. A finite seekable range that appears
after initial binding updates the registry's command gate before publication, so stale identity cannot gain control.
The Extension requests `alarms` only to recover optional Native Host availability when an already-authorized browser
page precedes Media Lock startup. One serialized monitor revalidates the exact completed HTTPS document and retained
site permission, uses capped 1／2／5／10／30-second backoff with a Manifest V3 alarm wake-up, and stops after connection
or when no eligible trusted page remains. It never retries a media command, broadens host permission, auto-selects a
replacement target or satisfies the predecessor's lock.

The candidate registration script writes only the exact current-user Chrome-compatible Native Messaging value and
uses a content-addressed Host output. Unregistration removes only a value that still points to its exact owned
manifest. Chrome and Brave share this one verified registry seam. The files remain unsigned and same-user replacement
is an explicit development-candidate trust limitation.

## Consequences

Core and Application see only provider-neutral Media Targets. Extension IDs, profile／tab／frame／document identities,
permissions and transport envelopes stay inside the Browser Module. No Extension means no Browser targets and no
prompt; GSMTC remains unchanged. Losing an already locked Browser target preserves its exact identity and never
routes to an uncorrelated Brave／Chrome GSMTC Session.

This ADR does not approve Extension-store distribution, installed-package registration, persistence, App Lock,
Priority Rules, Windows Auto browser routing, tagging or release publication. Those remain independent gates.
