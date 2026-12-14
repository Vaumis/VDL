using System;
using VaumisDevLauncher;
internal static class UpdateStatusTests
{
    private static int count;
    private static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);count++;}
    private static int Main()
    {
        long now=1000;
        var s=new UpdateStatus(delegate{return now;});
        var c=new ReleaseCandidate(new Version(3,0,0,0),"fixture",new string('a',64),1);
        Check(!s.CanInstall(false,true),"initial disabled");
        s.Checking();Check(!s.CanInstall(false,true)&&s.Candidate==null,"checking disabled");
        s.Result(null,true);Check(s.State==UpdateState.Current&&!s.CanInstall(false,true),"current disabled");
        s.Result(c,false);Check(s.State==UpdateState.TrustRequired&&!s.CanInstall(false,true),"unenrolled publisher blocked");
        s.Result(c,true);Check(s.CanInstall(false,true),"fresh candidate");
        Check(!s.CanInstall(true,true),"busy disabled");
        Check(!s.CanInstall(false,false),"trust required");
        now+=30*60*1000L;Check(!s.CanInstall(false,true),"expired disabled");
        Check(s.Expire()&&s.Candidate==null,"expiry discards candidate");
        s.Result(c,true);now--;Check(!s.CanInstall(false,true),"clock regression disabled");
        s.Reset();Check(!s.CanInstall(false,true),"invalidation clears candidate");
        s.Result(c,true);s.Installing();Check(!s.CanInstall(false,true)&&s.Candidate==null,"installing disabled");
        s.Failure();Check(!s.CanInstall(false,true)&&s.State==UpdateState.Unavailable,"failure disabled");
        Console.WriteLine("PASS: "+count+" update-state assertions");return 0;
    }
}
