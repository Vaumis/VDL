using System;
using System.Diagnostics;

namespace VaumisDevLauncher
{
    internal enum UpdateState { NotChecked, Checking, Current, Available, TrustRequired, Unavailable, Installing }
    internal sealed class UpdateStatus
    {
        internal UpdateState State { get; private set; }
        internal ReleaseCandidate Candidate { get; private set; }
        private long checkedAt;
        private readonly Func<long> clock;
        private const long FreshMs=30*60*1000L;
        internal UpdateStatus() : this(delegate { return (long)(Stopwatch.GetTimestamp()*1000.0/Stopwatch.Frequency); }) {}
        internal UpdateStatus(Func<long> now) { clock=now; Reset(); }
        internal void Reset(){State=UpdateState.NotChecked;Candidate=null;checkedAt=0;}
        internal void Checking(){Reset();State=UpdateState.Checking;}
        internal void Result(ReleaseCandidate candidate,bool trusted)
        {
            Candidate=candidate;checkedAt=clock();
            State=candidate==null?UpdateState.Current:trusted?UpdateState.Available:UpdateState.TrustRequired;
        }
        internal void Failure(){Reset();State=UpdateState.Unavailable;}
        internal bool Fresh { get { long age=clock()-checkedAt;return age>=0&&age<FreshMs; } }
        internal bool CanInstall(bool busy,bool trusted)
        { return !busy&&trusted&&State==UpdateState.Available&&Candidate!=null&&Fresh; }
        internal void Installing(){State=UpdateState.Installing;Candidate=null;}
        internal bool Expire()
        {
            if((State==UpdateState.Available||State==UpdateState.TrustRequired)&&!Fresh){Reset();return true;}
            return false;
        }
        internal string Summary
        {
            get
            {
                switch(State)
                {
                    case UpdateState.Checking:return "Checking the official release channel...";
                    case UpdateState.Current:return "No newer stable release found.";
                    case UpdateState.Available:return "Version "+Candidate.Version.ToString(3)+" is available. Signature checked before installation.";
                    case UpdateState.TrustRequired:return "Version "+Candidate.Version.ToString(3)+" found. Installation requires trusted publisher enrollment.";
                    case UpdateState.Installing:return "Verifying and installing update...";
                    case UpdateState.Unavailable:return "Update check unavailable. Use Check now to try again.";
                    default:return "Update status not checked.";
                }
            }
        }
    }
}
