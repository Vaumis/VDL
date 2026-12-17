using System;
using System.Diagnostics;

namespace VaumisDevLauncher
{
    // One scan owns a generation. A network change or newer scan invalidates it.
    // The clock is monotonic in production and injectable for offline tests.
    internal sealed class RouteSessionGuard
    {
        internal const int MaxAutomaticRecoveryAttempts=5;
        internal const int PersistentObservationIntervalMilliseconds=120000;
        // After the bounded quick recovery window, continue low-frequency probes.
        // Only a genuinely positive full check can restore a launch lease.
        internal static bool IsSparseRecovery(int attempts)
        {return attempts>=MaxAutomaticRecoveryAttempts;}
        internal static int AdvanceRecoveryAttempt(int attempt)
        {return attempt>=MaxAutomaticRecoveryAttempts?MaxAutomaticRecoveryAttempts+1:Math.Max(0,attempt)+1;}
        internal static int ReadinessRetryDelayMilliseconds(int attempt)
        {return attempt>MaxAutomaticRecoveryAttempts?PersistentObservationIntervalMilliseconds:RecoveryDelayMilliseconds(attempt);}
        // Keep the two-minute launch lease unchanged. Reduce routine Codex CLI
        // probe frequency without treating a stale lease as authorization.
        internal const int CodexRefreshIntervalMilliseconds=60000;
        internal const int DesktopRefreshIntervalMilliseconds=60000;
        // Conservative backoff: no tight retry loop and no model requests.
        internal static int RecoveryDelayMilliseconds(int attempt)
        {
            if(attempt<=1)return 30000;
            if(attempt==2)return 60000;
            if(attempt==3)return 120000;
            if(attempt==4)return 90000;
            return PersistentObservationIntervalMilliseconds;
        }

        // A Windows topology event can make a pending long wait obsolete. Recheck
        // shortly, without letting a burst of events schedule an immediate tight loop.
        internal static long AfterNetworkChangeDue(long now, long existingDue, bool recovering)
        {
            long settle=now+10000;
            return recovering&&existingDue>0&&existingDue!=Int64.MaxValue?
                Math.Max(now+2000,Math.Min(existingDue,settle)):settle;
        }

        private readonly object gate = new object();
        private readonly Func<long> clock;
        private readonly long maxAgeMs;
        private long generation;
        private long verifiedAt;
        private bool pending;
        private bool verified;
        private bool naturallyExpired;
        private bool refreshCaptured;
        private long refreshStartedAt;

        internal RouteSessionGuard(long maxAgeMs)
            : this(maxAgeMs, NewClock()) { }

        internal RouteSessionGuard(long maxAgeMs, Func<long> clock)
        {
            if (maxAgeMs <= 0) throw new ArgumentOutOfRangeException("maxAgeMs");
            if (clock == null) throw new ArgumentNullException("clock");
            this.clock = clock;
            this.maxAgeMs = maxAgeMs;
        }

        private static Func<long> NewClock()
        {
            Stopwatch watch = Stopwatch.StartNew();
            return delegate { return watch.ElapsedMilliseconds; };
        }

        internal long Begin()
        {
            lock (gate)
            {
                generation++;
                pending = true;
                verified = false;
                naturallyExpired = false;
                refreshCaptured = false;
                return generation;
            }
        }

        internal void Invalidate()
        {
            lock (gate)
            {
                generation++;
                pending = false;
                verified = false;
                naturallyExpired = false;
                refreshCaptured = false;
            }
        }

        internal bool TryComplete(long scanGeneration)
        {
            lock (gate)
            {
                if (!pending || scanGeneration != generation) return false;
                verifiedAt = clock();
                pending = false;
                verified = true;
                naturallyExpired = false;
                return true;
            }
        }

        // Background renewal must never revive an invalidated or expired generation.
        internal bool TryCaptureFresh(out long capturedGeneration)
        {
            lock(gate)
            {
                capturedGeneration=generation;
                return IsFresh();
            }
        }

        internal bool TryRenew(long capturedGeneration)
        {
            lock(gate)
            {
                if(capturedGeneration!=generation||!IsFresh())return false;
                verifiedAt=clock();
                refreshCaptured=false;
                generation++;
                return true;
            }
        }

        // Complete a fresh, independently verified background scan even if the old
        // launch authorization expired during the scan. A newer generation always wins.
        internal bool TryCompleteRefresh(long capturedGeneration, long startedAt)
        {
            lock(gate)
            {
                long now=clock();
                if(capturedGeneration!=generation||pending||!refreshCaptured||startedAt!=refreshStartedAt)return false;
                refreshCaptured=false;
                if(startedAt<verifiedAt||now<startedAt||now-startedAt>=maxAgeMs)return false;
                verifiedAt=now;verified=true;naturallyExpired=false;generation++;return true;
            }
        }

        internal bool TryCaptureRefresh(out long capturedGeneration,out long startedAt)
        {
            lock(gate)
            {
                capturedGeneration=generation;startedAt=clock();
                refreshCaptured=IsFresh();refreshStartedAt=startedAt;return refreshCaptured;
            }
        }

        // Revoke launch authorization before a single recovery attempt, without
        // allowing a stale refresh to revive a generation invalidated by the user.
        internal bool TryBeginRefreshRecovery(long capturedGeneration,long startedAt,out long recoveryGeneration)
        {
            lock(gate)
            {
                recoveryGeneration=generation;
                long now=clock();
                if(capturedGeneration!=generation||pending||!refreshCaptured||startedAt!=refreshStartedAt||now<startedAt||now-startedAt>=maxAgeMs)return false;
                recoveryGeneration=Begin();
                return true;
            }
        }

        internal bool TryRevoke(long capturedGeneration)
        {
            lock(gate)
            {
                if(capturedGeneration!=generation)return false;
                Invalidate();
                return true;
            }
        }

        // Natural age expiry is not a user/network revocation. A caller may
        // begin one independent full check, but no launch is authorized until it passes.
        internal bool HasNaturallyExpiredAuthorization()
        {
            lock(gate)
            {
                if(IsFresh()||pending||!naturallyExpired||refreshCaptured)return false;
                long now=clock();
                if(now<verifiedAt||now-verifiedAt<maxAgeMs){naturallyExpired=false;return false;}
                return true;
            }
        }
        internal bool TryBeginExpiredRecovery(out long scanGeneration)
        {
            lock(gate)
            {
                scanGeneration=generation;
                if(!HasNaturallyExpiredAuthorization())return false;
                scanGeneration=Begin();
                return true;
            }
        }

        // Scheduled observers may recover from natural expiry, not an explicit
        // invalidation. The new generation remains locked until a full check passes.
        internal bool TryCaptureScheduledRefresh(bool allowExpiredRecovery,out long capturedGeneration,out long startedAt,out bool recovering)
        {
            lock(gate)
            {
                recovering=false;capturedGeneration=generation;startedAt=clock();
                if(refreshCaptured||pending)return false;
                if(TryCaptureRefresh(out capturedGeneration,out startedAt))return true;
                if(!allowExpiredRecovery||!TryBeginExpiredRecovery(out capturedGeneration))return false;
                recovering=true;startedAt=clock();return true;
            }
        }

        internal bool IsFresh()
        {
            lock (gate)
            {
                if (!verified) return false;
                long now = clock();
                if (now < verifiedAt || now - verifiedAt >= maxAgeMs)
                {
                    verified = false;
                    naturallyExpired=now>=verifiedAt;
                    if(now<verifiedAt)refreshCaptured=false;
                    return false;
                }
                return true;
            }
        }
    }
}
