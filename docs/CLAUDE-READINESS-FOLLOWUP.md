# Claude CLI background readiness follow-up

After 2.4.44, review found that a queued operation could consume the full two-minute Claude CLI launch lease. The timer then discarded the route even though no explicit disconnect or network change occurred. The follow-up retains the route only on natural expiry and begins a new independent same-route check, never authorizing a launch until it passes. Explicit invalidation, cancellation and pending network notifications still block renewal.

The final API probe result (including one bounded retry) now determines API reachability before evaluating the website. A successful retry clears stale transient evidence; an origin 403 on claude.ai remains advisory only and still blocks launch. No policy denial, TLS error, or account restriction is bypassed. A missing previously verified executable or project stops rechecking; a temporarily unavailable local proxy uses existing bounded recovery. UI shows a warning while launch readiness is unconfirmed, without affecting Codex.

Automated UI fixtures cover revoked Claude readiness, warning text, disabled Claude launch, and independent Codex availability. Existing fake-clock guard tests cover natural expiry and explicit invalidation. Real Claude account, model and device acceptance are still outstanding. This change is not in the immutable 2.4.44 preview.
