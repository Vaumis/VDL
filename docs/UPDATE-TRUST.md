# Production update trust policy (pending implementation)

The current preview does not fetch or install updates automatically. Its release button opens only the fixed GitHub project releases URL. No update signing certificate, signing key or trusted publisher pin is provisioned. Do not equate HTTPS, a release manifest, a GitHub artifact digest or a matching SHA-256 with publisher authentication.

Production gate: establish the maintainer's independently authenticated signing identity; protect signing keys in an appropriate signing service; sign release binaries and metadata; validate signature/trust chain, publisher binding, timestamp, version/channel and manifest hash before installation; reject unsigned, wrong-publisher, corrupted or unintended downgrade packages. Require explicit user approval of an update, preserve last known-good installation, avoid modifying running sessions, and test rollback/recovery. Validate expired/revoked certs, certificate rotation and malicious release metadata. Never place private signing keys in repository or CI logs.

Until these controls are implemented and independently reviewed, keep the application in development preview status. Manual preview installation uses an independently sourced hash only, as documented in PREVIEW-INSTALL.md. It is not a trusted production updater.

Implementation status update: see [IN-APP-UPDATES.md](IN-APP-UPDATES.md). Stable release discovery and fail-closed signed-download/staging code are now present, but not enabled for installation. The public publisher pin is intentionally unset. This supersedes the earlier browser-only status above.
