using System;
using System.IO;
using System.Threading;
using VaumisDevLauncher;

internal static class OpenBotDesktopTests
{
    private static int count;
    private static void Check(bool ok, string text)
    {
        if (!ok) throw new Exception(text);
        count++;
    }

    private static string Signer(string value)
    { return Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(value)); }

    private sealed class ProbeProgress : IProgress<OpenBotCheckStep>
    {
        internal readonly System.Collections.Generic.List<OpenBotCheckStep> Stages=new System.Collections.Generic.List<OpenBotCheckStep>();
        public void Report(OpenBotCheckStep step){Stages.Add(step);}
    }
    private static int Main()
    {
        var missingProgress=new ProbeProgress();
        string missing=Path.Combine(Path.GetTempPath(),"vaumis-missing-"+Guid.NewGuid().ToString("N"),"OpenBot.exe");
        using(var missingCheck=OpenBotDesktop.Check("Direct","",false,null,CancellationToken.None,missing,true,false,missingProgress))
            Check(missingCheck.Route==null&&missingProgress.Stages.Count==1&&missingProgress.Stages[0]==OpenBotCheckStep.FindInstallation,
                "missing executable never reports network stages or completion");
        string before = Environment.GetEnvironmentVariable("HTTPS_PROXY");
        string url = "http://127.0.0.1:38765/";
        var route = RouteProfile.Select("Manual", url, null);
        var app = OpenBotDesktop.LaunchInfo(route);
        Check(app.FileName == Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs", "OpenBot", "OpenBot.exe"), "standard installation only");
        Check(!app.UseShellExecute && app.Arguments == "" && app.WorkingDirectory == Path.GetDirectoryName(app.FileName),
            "no shell, project path or arguments");
        Check(app.EnvironmentVariables["HTTPS_PROXY"] == url && app.EnvironmentVariables["HTTP_PROXY"] == url, "selected proxy");
        Check(app.EnvironmentVariables["NO_PROXY"] == "localhost,127.0.0.1,::1", "loopback stays local");
        Check(app.EnvironmentVariables["NODE_USE_ENV_PROXY"] == "1", "proxied OpenBot child opts Node fetch into the route");
        var direct = OpenBotDesktop.LaunchInfo(RouteProfile.Select("Direct", "", null));
        foreach (string key in new[] { "HTTP_PROXY", "HTTPS_PROXY", "ALL_PROXY", "WS_PROXY", "WSS_PROXY", "NODE_OPTIONS",
            "ELECTRON_RUN_AS_NODE", "NODE_TLS_REJECT_UNAUTHORIZED", "SSLKEYLOGFILE", "NODE_USE_ENV_PROXY" })
            Check(direct.EnvironmentVariables[key] == null, "clean child: " + key);
        Check(app.EnvironmentVariables["HTTPS_PROXY"] == url && Environment.GetEnvironmentVariable("HTTPS_PROXY") == before,
            "isolated launch environments");
        var opt = new OpenBotRoutePreferences("System",url);
        Check(opt.Proxy=="" && opt.Mode=="System","system retains no unused proxy");
        string scratch=Path.Combine(Path.GetTempPath(),"VDL-openbot-test-"+Guid.NewGuid().ToString("N"));
        try
        {
            string stable=Path.Combine(scratch,"preferences.v1"), bot=Path.Combine(scratch,"openbot-route.v1");
            new LauncherPreferences("Claude Code","System","","","Dark").Save(stable);
            string beforeStable=File.ReadAllText(stable);
            Check(OpenBotRoutePreferences.Load(bot)==null,"no OpenBot profile");
            new OpenBotRoutePreferences("Manual",url).Save(bot);
            Check(OpenBotRoutePreferences.Load(bot).Proxy==url,"dedicated OpenBot settings");
            opt.Save(bot);
            Check(OpenBotRoutePreferences.Load(bot).Proxy=="","clear unused OpenBot-only proxy");
            Check(File.ReadAllText(stable)==beforeStable && LauncherPreferences.Load(stable).Tool=="Claude Code","stable settings untouched");
            bool rejected=false;
            try{new OpenBotRoutePreferences("Manual","http://user:pass@127.0.0.1:38765");}catch(ArgumentException){rejected=true;}
            Check(rejected,"reject proxy credentials");
        }
        finally { if(Directory.Exists(scratch)) Directory.Delete(scratch,true); }
        string renamed=Path.Combine(Path.GetTempPath(),"OpenBot QA","DifferentName.exe");
        Check(OpenBotDesktop.LaunchInfo(route,renamed).FileName==renamed,"selected local executable may be renamed");
        Check(OpenBotDesktop.IsOpenBotProduct("OpenBot") && !OpenBotDesktop.IsOpenBotProduct("another signed product"),"check signed product identity, not filesystem name");
        foreach(string rejectedPath in new[]{@"\\server\share\OpenBot.exe",@"C:OpenBot.exe",@"C:\OpenBot.exe:stream",@"C:\OpenBot.ps1"})
        {
            bool rejectedPathChecked=false;
            try{OpenBotDesktop.SelectExecutable(rejectedPath);}catch(ArgumentException){rejectedPathChecked=true;}
            Check(rejectedPathChecked,"reject nonlocal or non-executable path");
        }
        var sig = new ProbeResult { ExitCode = 0, OutputComplete = true, StandardOutput = Signer(OpenBotDesktop.Publisher) };
        Check(OpenBotDesktop.Trusted(sig), "expected signer");
        sig.StandardOutput = Signer(OpenBotDesktop.Publisher + " Impostor");
        Check(!OpenBotDesktop.Trusted(sig), "reject partial match");
        sig.StandardOutput = Signer("SYNTHETIFY LABS");
        Check(OpenBotDesktop.Trusted(sig), "short signer");
        sig.ExitCode = 1;
        Check(!OpenBotDesktop.Trusted(sig), "signature validation failure");
        sig.ExitCode = 0; sig.TimedOut = true;
        Check(!OpenBotDesktop.Trusted(sig), "timeout");
        sig.TimedOut = false; sig.OutputComplete = false;
        Check(!OpenBotDesktop.Trusted(sig), "truncated result");
        var probe = WindowsCurlProbe.Create(new Uri(OpenBotDesktop.Catalog), new Uri(url));
        Check(!probe.Arguments.Contains("--head") && !probe.Arguments.Contains("--location") &&
            probe.Arguments.Contains("--output NUL") && probe.Arguments.Contains(url), "public GET on selected route");
        foreach (string other in new[] { "http://openrouter.ai/api/v1/models", "https://openrouter.ai/api/v1/chat/completions",
            "https://openrouter.ai/api/v1/models?x=1", "https://example.org/api/v1/models" })
        {
            bool rejected = false;
            try { WindowsCurlProbe.Create(new Uri(other), null); } catch (ArgumentException) { rejected = true; }
            Check(rejected, "catalog allowlist");
        }
        foreach (int code in new[] { 200, 301, 401, 403, 404, 429, 500 })
            Check(OpenBotDesktop.CatalogReady(new HttpsProbe(code, 200, 0, "")) == (code == 200), "strict HTTP status");
        Check(!OpenBotDesktop.CatalogReady(new HttpsProbe(200, 200, 60, "")), "transport failure");
        foreach(int code in new[]{0,200,204,301,399,400,403,429,503})
            Check(OpenBotDesktop.ServiceReady(new HttpsProbe(code,200,0,""))==(code>=200&&code<400),
                "public reachability is not provider auth");
        Check(!OpenBotDesktop.ServiceReady(null),"no receipt, no green");
        Check(!OpenBotDesktop.ServiceReady(new HttpsProbe(200,200,28,"")),"transport timeout never green");
        RouteProfile observed;
        Check(OpenBotDesktop.RefreshServiceNetwork("Manual","http://127.0.0.1:38766/",route,true,CancellationToken.None,out observed)==null&&observed==null,
            "background heartbeat cannot change the previous proxy or send a request");
        bool cancelledRefresh=false;
        try{OpenBotDesktop.RefreshServiceNetwork("Manual",url,route,true,new CancellationToken(true),out observed);}
        catch(OperationCanceledException){cancelledRefresh=true;}
        Check(cancelledRefresh,"cancelled heartbeat performs no route discovery");
        bool cancelled = false;
        try { using (OpenBotDesktop.Check("System", "", true, null, new CancellationToken(true))) { } }
        catch (OperationCanceledException) { cancelled = true; }
        Check(cancelled, "cancel before discovery");
        Console.WriteLine("PASS: OpenBot desktop (" + count + " assertions)");
        return 0;
    }
}
