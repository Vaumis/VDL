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
        // Renewal extends only an existing live generation and cannot restore a revoked lease.
        now=2000;
        long first=g.Begin(), captured;
        Check(g.TryComplete(first)&&g.TryCaptureFresh(out captured),"capture verified generation");
        Check(g.TryCaptureFresh(out captured)&&captured==first,"capture stable generation");
        now=2500;
        Check(g.TryRenew(captured),"renew live lease");
        Check(!g.TryRenew(captured)&&!g.TryRevoke(captured),"old refresh cannot renew or revoke new generation");
        now=3000;
        Check(g.IsFresh(),"renewal extends original expiration");
        Check(g.TryCaptureFresh(out captured),"capture renewed lease");
        now=3500;
        Check(!g.TryRenew(captured)&&!g.IsFresh(),"late result cannot revive expired lease");
        first=g.Begin();Check(g.TryComplete(first)&&g.TryCaptureFresh(out captured),"new verified lease");
        g.Invalidate();Check(!g.TryRenew(captured)&&!g.TryRevoke(captured),"network invalidation wins against refresh");
        first=g.Begin();Check(g.TryComplete(first)&&g.TryCaptureFresh(out captured),"capture before explicit recheck");
        long second=g.Begin();Check(g.TryComplete(second),"explicit recheck succeeds");
        Check(!g.TryRenew(captured)&&!g.TryRevoke(captured)&&g.IsFresh(),"obsolete refresh cannot change explicit success");
        Check(g.TryCaptureFresh(out captured)&&g.TryRevoke(captured)&&!g.IsFresh(),"real refresh failure revokes current lease");
        // A newly verified result may replace expired authorization only for its own generation.
        now=4000;first=g.Begin();Check(g.TryComplete(first),"refresh baseline");
        long started;now=4500;Check(g.TryCaptureRefresh(out captured,out started),"capture fresh refresh");
        now=5000;Check(!g.IsFresh(),"launch stays locked during expiry");
        Check(g.TryCompleteRefresh(captured,started)&&g.IsFresh(),"new evidence restores authorization");
        Check(!g.TryCompleteRefresh(captured,started),"refresh cannot replay");
        Check(g.TryCaptureRefresh(out captured,out started),"capture before invalidation");
        g.Invalidate();Check(!g.TryCompleteRefresh(captured,started),"invalidation blocks late refresh");
        first=g.Begin();Check(g.TryComplete(first)&&g.TryCaptureRefresh(out captured,out started),"capture bounded refresh");
        now+=1000;Check(!g.TryCompleteRefresh(captured,started),"overlong refresh rejected");
        // A delayed timer may recover only a naturally expired authorization,
        // never one cancelled explicitly or invalidated by a network event.
        now=10000;first=g.Begin();Check(g.TryComplete(first),"delayed timer baseline");
        now=11000;Check(!g.IsFresh()&&g.HasNaturallyExpiredAuthorization(),"natural expiry permits recheck but locks launch");
        long recovery;
        Check(g.TryBeginExpiredRecovery(out recovery)&&!g.IsFresh(),"one independent recovery begins");
        Check(!g.HasNaturallyExpiredAuthorization(),"pending recovery not reusable");
        long duplicate;Check(!g.TryBeginExpiredRecovery(out duplicate),"no overlapping expired recovery");
        Check(g.TryComplete(recovery)&&g.IsFresh(),"successful fresh recovery reauthorizes launch");
        now=12000;Check(g.HasNaturallyExpiredAuthorization(),"next natural expiry detected");
        g.Invalidate();Check(!g.TryBeginExpiredRecovery(out recovery),"explicit invalidation cannot recover automatically");
        first=g.Begin();Check(g.TryComplete(first),"new authorization after invalidation");
        now=13000;Check(g.TryBeginExpiredRecovery(out recovery),"recovery before network event");
        g.Invalidate();Check(!g.TryComplete(recovery)&&!g.IsFresh(),"network event rejects recovery completion");
        first=g.Begin();Check(g.TryComplete(first),"rollback fixture");
        now=12999;Check(!g.IsFresh()&&!g.HasNaturallyExpiredAuthorization(),"clock rollback never grants recovery");
        now=15000;Check(!g.TryBeginExpiredRecovery(out recovery),"clock recovery cannot revive invalid authorization");
        // Observed WebSocket warning: launch locked immediately, one new
        // generation may complete; no stale or user-cancelled completion.
        now=20000;first=g.Begin();Check(g.TryComplete(first),"warning recovery baseline");
        now+=100;Check(g.TryCaptureRefresh(out captured,out started),"capture before warning");
        Check(g.TryBeginRefreshRecovery(captured,started,out recovery)&&!g.IsFresh(),"warning locks launch");
        Check(!g.TryBeginRefreshRecovery(captured,started,out duplicate),"warning recovery cannot replay");
        Check(!g.TryCompleteRefresh(captured,started),"previous refresh cannot overwrite recovery");
        Check(g.TryComplete(recovery)&&g.IsFresh(),"confirmed recovery restores authorization");
        Check(g.TryCaptureRefresh(out captured,out started),"capture before user stop");
        g.Invalidate();Check(!g.TryBeginRefreshRecovery(captured,started,out recovery),"user stop prevents recovery");
        first=g.Begin();Check(g.TryComplete(first)&&g.TryCaptureRefresh(out captured,out started),"capture before recovery interruption");
        Check(g.TryBeginRefreshRecovery(captured,started,out recovery),"begin recovery");
        g.Invalidate();Check(!g.TryComplete(recovery)&&!g.IsFresh(),"network change cancels pending recovery");
        first=g.Begin();Check(g.TryComplete(first)&&g.TryCaptureRefresh(out captured,out started),"capture before overlong warning");
        now+=1000;Check(!g.TryBeginRefreshRecovery(captured,started,out recovery),"overlong warning cannot authorize recovery");
        Check(RouteSessionGuard.RecoveryDelayMilliseconds(1)==30000,"first transient retry waits 30 seconds");
        Check(RouteSessionGuard.RecoveryDelayMilliseconds(2)==60000,"second transient retry waits 60 seconds");
        Check(RouteSessionGuard.RecoveryDelayMilliseconds(3)==120000,"third transient retry waits 120 seconds");
        Check(RouteSessionGuard.RecoveryDelayMilliseconds(4)==90000&&RouteSessionGuard.RecoveryDelayMilliseconds(50)==120000,"retry backoff caps at two minutes");
        Check(RouteSessionGuard.MaxAutomaticRecoveryAttempts==5,"rapid recovery attempts are bounded");
        Check(!RouteSessionGuard.IsSparseRecovery(0)&&!RouteSessionGuard.IsSparseRecovery(4),"initial retries stay in rapid recovery");
        Check(RouteSessionGuard.IsSparseRecovery(5)&&RouteSessionGuard.IsSparseRecovery(6),"exhausted recovery uses sparse observations");
        Check(RouteSessionGuard.PersistentObservationIntervalMilliseconds==120000,"persistent observations wait two minutes");
        Check(RouteSessionGuard.AdvanceRecoveryAttempt(0)==1&&RouteSessionGuard.AdvanceRecoveryAttempt(4)==5,"first five observations are bounded");
        Check(RouteSessionGuard.AdvanceRecoveryAttempt(5)==6&&RouteSessionGuard.AdvanceRecoveryAttempt(6)==6,"counter saturates in sparse mode");
        Check(RouteSessionGuard.ReadinessRetryDelayMilliseconds(5)==120000&&RouteSessionGuard.ReadinessRetryDelayMilliseconds(6)==120000,"sparse cadence cannot become a tight loop");
        Check(RouteSessionGuard.AfterNetworkChangeDue(1000,601000,true)==11000,"network event advances a long recovery wait");
        Check(RouteSessionGuard.AfterNetworkChangeDue(1000,6000,true)==6000,"quick pending recovery is not postponed");
        Check(RouteSessionGuard.AfterNetworkChangeDue(1000,1000,true)==3000,"network events cannot trigger an immediate tight loop");
        Check(RouteSessionGuard.AfterNetworkChangeDue(1000,Int64.MaxValue,false)==11000,"known healthy route rechecks after settling");
        g.Invalidate();
        Check(!g.IsFresh(),"waiting for sparse recovery cannot enable launch");
        long sparse=g.Begin();
        Check(!g.IsFresh()&&g.TryRevoke(sparse),"one failed sparse observation leaves the launch gate locked");
        sparse=g.Begin();
        Check(!g.IsFresh()&&g.TryComplete(sparse)&&g.IsFresh(),"only a successful fresh observation restores readiness");
        // A serialized worker can delay a Desktop timer beyond the lease.
        // Scheduled recovery must never silently grant launch or revive an
        // explicitly invalidated route.
        now=30000;first=g.Begin();Check(g.TryComplete(first),"scheduled refresh baseline");
        now+=500;bool scheduledRecovery;
        Check(g.TryCaptureScheduledRefresh(true,out captured,out started,out scheduledRecovery)&&!scheduledRecovery&&g.IsFresh(),"fresh scheduled refresh retains current lease");
        long scheduledCapture=captured,scheduledStart=started;
        Check(!g.TryCaptureScheduledRefresh(true,out captured,out started,out scheduledRecovery),"overlapping scheduled refresh refused");
        Check(g.TryCompleteRefresh(scheduledCapture,scheduledStart),"original scheduled refresh renews after duplicate refusal");
        now+=1000;
        Check(!g.TryCaptureScheduledRefresh(false,out captured,out started,out scheduledRecovery)&&!g.IsFresh(),"expired recovery opt-out locks launch");
        Check(g.TryCaptureScheduledRefresh(true,out captured,out started,out scheduledRecovery)&&scheduledRecovery&&!g.IsFresh(),"delayed scheduled refresh starts independent recovery");
        long scheduledGeneration=captured;
        Check(!g.TryCaptureScheduledRefresh(true,out captured,out started,out scheduledRecovery),"pending scheduled recovery cannot overlap");
        Check(g.TryComplete(scheduledGeneration)&&g.IsFresh(),"full scheduled recovery restores launch");
        now+=1000;Check(g.HasNaturallyExpiredAuthorization(),"second scheduled expiry");
        g.Invalidate();
        Check(!g.TryCaptureScheduledRefresh(true,out captured,out started,out scheduledRecovery)&&!g.IsFresh(),"explicit stop cannot be revived by scheduled refresh");
        first=g.Begin();Check(g.TryComplete(first),"network invalidation fixture");
        now+=1000;Check(g.TryCaptureScheduledRefresh(true,out captured,out started,out scheduledRecovery)&&scheduledRecovery,"scheduled recovery before network change");
        g.Invalidate();Check(!g.TryComplete(captured)&&!g.IsFresh(),"network change wins over late scheduled result");
        Check(RouteSessionGuard.CodexRefreshIntervalMilliseconds==60000&&RouteSessionGuard.DesktopRefreshIntervalMilliseconds==60000,"routine Codex checks use one minute interval");
        bool threw = false;
        try { new RouteSessionGuard(0); } catch (ArgumentOutOfRangeException) { threw = true; }
        Check(threw, "invalid age rejected");
        Console.WriteLine("PASS: " + assertions + " route-session assertions");
        return 0;
    }
}
