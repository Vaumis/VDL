using System;
using System.Diagnostics;

namespace VaumisDevLauncher
{
    // One scan owns a generation. A network change or newer scan invalidates it.
    // The clock is monotonic in production and injectable for offline tests.
    internal sealed class RouteSessionGuard
    {
        private readonly object gate = new object();
        private readonly Func<long> clock;
        private readonly long maxAgeMs;
        private long generation;
        private long verifiedAt;
        private bool pending;
        private bool verified;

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
                return true;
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
                    return false;
                }
                return true;
            }
        }
    }
}
