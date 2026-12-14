using System;
using System.Diagnostics;
using VaumisDevLauncher;
internal static class DesktopActivationTests
{
    private static int count;
    private static void Check(bool yes,string message) { if(!yes) throw new Exception(message); count++; }
    private static ProbeResult Report(string text) { return new ProbeResult { ExitCode=0, OutputComplete=true, Output=text }; }
    private static int Main()
    {
        string id="OpenAI.Codex_2p2nqsd0c76g0!App";
        Check(DesktopActivation.SelectId(Report(id))==id,"single registered identity");
        Check(DesktopActivation.SelectId(Report(id+"\r\n"+id+"\n"))==id,"duplicate identity");
        Check(DesktopActivation.SelectId(Report(id+"\nOpenAI.Codex_2p2nqsd0c76g0!Other"))==null,"ambiguous registration");
        Check(DesktopActivation.SelectId(Report("Codex.exe"))==null,"not package identity");
        Check(DesktopActivation.SelectId(Report("OpenAI.Codex_fakepublisher!App"))==null,"different package family");
        Check(DesktopActivation.SelectId(Report(id+"\nwarning"))==null,"unexpected output");
        Check(DesktopActivation.SelectId(Report(""))==null,"no registration");
        var incomplete=Report(id); incomplete.OutputComplete=false;
        Check(DesktopActivation.SelectId(incomplete)==null,"incomplete discovery");
        var failed=Report(id); failed.ExitCode=1;
        Check(DesktopActivation.SelectId(failed)==null,"failed discovery");
        Check(!DesktopActivation.CanRequest("codex","Manual",id,true),"no manual proxy Desktop inheritance assumption");
        Check(!DesktopActivation.CanRequest("codex","System",id,false),"stale verification");
        Check(!DesktopActivation.CanRequest("claude","System",id,true),"wrong tool");
        Check(DesktopActivation.CanRequest("codex","System",id,true),"system route request");
        Check(DesktopActivation.CanRequest("codex","Direct",id,true),"explicit OS route request");
        Check(DesktopActivation.PackageHealth(Report("OK"))=="ok","package usable");
        Check(DesktopActivation.PackageHealth(Report("MISSING"))=="missing","package missing");
        Check(DesktopActivation.PackageHealth(Report("UNHEALTHY"))=="unhealthy","package unhealthy");
        Check(DesktopActivation.PackageHealth(Report("OK\nUNHEALTHY"))=="unknown","ambiguous health refused");
        var health=Report("OK");health.ExitCode=1;Check(DesktopActivation.PackageHealth(health)=="unknown","nonzero health refused");
        health=Report("OK");health.StandardOutput="UNHEALTHY";Check(DesktopActivation.PackageHealth(health)=="unhealthy","health uses stdout");
        ProcessStartInfo healthCommand=DesktopActivation.HealthCheck();
        Check(!healthCommand.UseShellExecute&&healthCommand.Arguments.Contains("Get-AppxPackage -Name 'OpenAI.Codex'")&&!healthCommand.Arguments.Contains("Remove-AppxPackage"),"read-only exact package query");
        ProcessStartInfo discovery=DesktopActivation.Discovery();
        Check(System.IO.Path.IsPathRooted(discovery.FileName) && !discovery.UseShellExecute,"fixed PowerShell executable");
        Check(discovery.Arguments.Contains("-NoProfile") && discovery.Arguments.Contains("-NonInteractive"),"noninteractive discovery");
        using(var cancelled=new System.Threading.CancellationTokenSource())
        {
            cancelled.Cancel();bool rejected=false;
            try{DesktopActivation.RequestAsync(id,cancelled.Token).GetAwaiter().GetResult();}catch(OperationCanceledException){rejected=true;}
            Check(rejected,"cancelled graphical activation never contacts OS broker");
        }
        bool invalidAsync=false;
        try{DesktopActivation.RequestAsync("Codex.exe",System.Threading.CancellationToken.None);}catch(ArgumentException){invalidAsync=true;}
        Check(invalidAsync,"async activation rejects unsupported package");
        Console.WriteLine("PASS: "+count+" desktop-activation assertions");
        return 0;
    }
}
