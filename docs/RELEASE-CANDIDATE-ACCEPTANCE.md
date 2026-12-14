# Launch candidate acceptance

This integration candidate stacks on PR #11 and reconciles fixes that were not present in that branch: the report-driven diagnostics from PR #6 and the install-test de-duplication from PR #7. The independent metadata retry change is already present in the candidate. No branch is merged by this checklist.

## Evidence required before a stable release

| Gate | Evidence to record for the same commit/artifact | Status on candidate preparation |
|---|---|---|
| Automated Windows build and offline checks | Successful compile, installed-copy self-test, WinForms render inventory, sanitized readiness, package verification | Candidate run pending |
| Official client discovery and launch | Verify selected executable provenance; explicitly open each supported client; confirm identity, account/session and a user-authorized response separately | Not verified in a real session |
| Route and restart/reconnect acceptance | Verify on supported Windows builds and authorized routes; test an interruption, reconnect, sleep/resume and repeated launches; keep existing sessions intact | Not verified |
| Claude Code setup | Real permitted WinGet installation or discovery, sanitized result and separate UI launch; distinguish missing flags, download failure, access denial and auth | Not verified |
| Visual and accessibility acceptance | Review the rendered Persian and English UI, contrast, keyboard and DPI on supported Windows displays | Not manually accepted |
| Stable distribution and updates | Signed and independently verified executable, version, checksum, install/update/rollback and owner approval | Not ready for release |

Do not publish account data, actual network configuration, raw console output or recordings that reveal it. Use synthetic fixtures in public CI. Unsigned preview artifacts and independent HTTP/WebSocket success cannot substitute for these gates.
