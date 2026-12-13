using System;
using VaumisDevLauncher;

internal static class RouteSessionGuardTests
{
    private static int assertions;
    private static void Check(bool value, string name)
    {
        if (!value) throw new InvalidOperationException(name);
        assertions++;
    }

    private static int Main()
    {
        long now = 100;
        RouteSessionGuard g = new RouteSessionGuard(1000, delegate { return now; });
        Check(!g.IsFresh(), "initial state must be stale");
        long a = g.Begin();
        Check(!g.IsFresh(), "pending scan cannot authorize launch");
        Check(g.TryComplete(a), "current scan can complete");
        Check(g.IsFresh(), "completed scan fresh");
        now = 1099;
        Check(g.IsFresh(), "before expiry");
        now = 1100;
        Check(!g.IsFresh(), "exact expiry");
        Check(!g.TryComplete(a), "duplicate completion cannot renew lease");
        long b = g.Begin();
        g.Invalidate();
        Check(!g.TryComplete(b), "network change rejects late scan");
        Check(!g.IsFresh(), "invalidation is sticky");
        long c = g.Begin();
        long d = g.Begin();
        Check(!g.TryComplete(c), "older overlapping scan cannot complete");
        Check(g.TryComplete(d), "latest scan can complete");
        Check(g.IsFresh(), "new scan recovers");
        now = 1099;
        Check(!g.IsFresh(), "clock rollback fails closed");
        now = 1100;
        Check(!g.IsFresh(), "clock recovery does not resurrect lease");
        long e = g.Begin();
        Check(g.TryComplete(e), "scan after clock rollback recovers");
        g.Invalidate();
        Check(!g.IsFresh(), "resume or network event clears authorization");
        bool threw = false;
        try { new RouteSessionGuard(0); } catch (ArgumentOutOfRangeException) { threw = true; }
        Check(threw, "invalid age rejected");
        Console.WriteLine("PASS: " + assertions + " route-session assertions");
        return 0;
    }
}
