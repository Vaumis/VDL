using System;
using System.IO;
using System.Threading;
using VaumisDevLauncher;
internal static class DeviceReadinessTests
{
    private static int count;
    private static void Check(bool yes,string msg){if(!yes)throw new Exception(msg);count++;}
    private static ProbeResult R(int exit,string output){return new ProbeResult{ExitCode=exit,Output=output,OutputComplete=true};}
    private static int Main()
    {
        Check(DeviceReadiness.DesktopState(null)=="Unknown","no result");
        Check(DeviceReadiness.DesktopState(R(0,""))=="Not found","empty successful discovery");
        Check(DeviceReadiness.DesktopState(R(1,""))=="Unknown","failed discovery");
        Check(DeviceReadiness.DesktopState(R(0,"OpenAI.Codex_2p2nqsd0c76g0!App"))=="Found","registered package");
        Check(DeviceReadiness.DesktopState(R(0,"secret unexpected data"))=="Unknown","unrecognized output");
        var r=R(0,"");r.OutputComplete=false;
        Check(DeviceReadiness.DesktopState(r)=="Unknown","truncated discovery");
        string temp=Path.Combine(Path.GetTempPath(),"vaumis-readiness-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        string file=Path.Combine(temp,"test.txt");
        try
        {
            File.WriteAllText(file,"abc",new System.Text.UTF8Encoding(false));
            Check(DeviceReadiness.Sha256(file)=="ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad","known SHA256");
            string report=DeviceReadiness.Format(new Version(2,4,4,0),DeviceReadiness.Sha256(file),"28000",true,true,false,"Found",PackageChannel.Standalone);
            Check(report.Contains("Codex CLI: Found")&&report.Contains("Claude Code: Not found"),"independent inventory");
            Check(!report.Contains(temp)&&!report.Contains("secret unexpected data"),"no local paths or raw output");
            Check(report.Contains("Live service access: Not tested")&&report.Contains("Publisher signature: Not evaluated"),"no false certification");
            Check(report.Contains("Compare SHA-256"),"no self-attested integrity");
            var token=new CancellationToken(true);
            bool cancelled=false;
            try{DeviceReadiness.Inspect(file,temp,null,null,PackageChannel.Standalone,token);}catch(OperationCanceledException){cancelled=true;}
            Check(cancelled,"cancelled before discovery");
        }
        finally{Directory.Delete(temp,true);}
        Console.WriteLine("PASS: "+count+" device-readiness assertions");return 0;
    }
}
