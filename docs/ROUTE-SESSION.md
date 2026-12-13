# Route-session guard

Problem: a previous successful network probe can remain visible after a network change, sleep/resume or a long idle period. A late completion of an old scan must not re-enable a launch button.

The core is an offline, synchronized, expiring generation token. Begin invalidates previous verification. Invalidate revokes pending and completed generations. TryComplete accepts only the current pending generation once. IsFresh uses a monotonic clock and fails closed at expiry or clock rollback. It is not proof of provider authentication, VPN identity or a current live connection.

UI integration in the full source import must call Invalidate on network-address changes, resume and route-setting changes; gate all launch actions on IsFresh; discard results from invalidated scans. No change to global network configuration, no automatic account switching, no unattended provider inference.

The isolated test harness requires no account, credentials or network. Windows compilation and UI integration tests remain required. This branch is not a distributable product.
