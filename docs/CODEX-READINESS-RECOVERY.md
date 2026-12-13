# Codex readiness observation follow-up

Based on the 2.4.43 preview behavior: a background Doctor report can show HTTP failure and successful WebSocket while an existing official client continues working. This is a readiness uncertainty, not evidence that the live session disconnected.

- A previously verified CLI or Desktop route with a schema-v1, isolated unclassified HTTP failure and healthy WebSocket can enter the existing delayed, bounded recovery schedule (30 s, 60 s, 120 s, 300 s, 300 s). No immediate retry is added for this category.
- New launch authorization remains revoked until a fresh full check passes. Existing official sessions, credentials, routes and TLS settings are not changed. Explicit denial, auth, TLS, quota, policy, malformed reports and conflicting checks do not qualify for this new category.
- CLI and Desktop use the same classifier; initial connection checks retain the previous policy. The CLI shows warning rather than a neutral Connect state while its retained route is unverified.
- No changes to normal successful connection paths, release tags, or Claude access behavior. The follow-up changes routine Codex CLI checks from 30 to 60 seconds after successful completion; Desktop remains at 60 seconds. The two-minute launch lease is unchanged. Desktop can perform a new full check after natural lease expiry while waiting for the serialized queue; explicit invalidation and user stop cannot be revived. Actual probe load and long-running device behavior still require measurement.

## Acceptance still required

Run the Windows offline/installer and UI suites on this exact revision. On an authorized Windows device, reproduce a split HTTP/WebSocket report during a working official session; verify warning, no process termination, delayed same-route checks, launch lock until positive verification, successful recovery, bounded exhaustion, cancellation, and independent CLI/Desktop state. Check explicit access denial remains blocked. Do not publish a new installer before build evidence is available.
