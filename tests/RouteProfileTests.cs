using System;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using VaumisDevLauncher;
internal static class RouteProfileTests
{
    private static int count;
    private static void Check(bool ok, string description) { if (!ok) throw new Exception(description); count++; }
    private static void Reject(string value) { bool fail = false; try { RouteProfile.ParseProxy(value); } catch (ArgumentException) { fail = true; } Check(fail, "invalid proxy rejected"); }
    private sealed class FixtureProxy:IWebProxy
    {
        private readonly Uri first,second;
        internal FixtureProxy(Uri a,Uri b){first=a;second=b;}
        public ICredentials Credentials{get;set;}
        private Uri For(Uri u){return u.Host=="one.example"?first:second;}
        public bool IsBypassed(Uri u){return For(u)==null;}
        public Uri GetProxy(Uri u){return For(u)??u;}
    }
    private sealed class OneDecisionProxy:IWebProxy
    {
        private readonly Uri result;
        private readonly bool explicitBypass;
        internal int Resolves,BypassQueries;
        internal OneDecisionProxy(Uri result,bool explicitBypass){this.result=result;this.explicitBypass=explicitBypass;}
        public ICredentials Credentials{get;set;}
        public Uri GetProxy(Uri endpoint){Resolves++;return result;}
        public bool IsBypassed(Uri endpoint){BypassQueries++;return explicitBypass;}
    }
    private static void RejectSystem(IWebProxy proxy,Uri[] endpoints)
    {
        bool fail=false;try{RouteProfile.SelectSystem(proxy,endpoints);}catch(InvalidOperationException){fail=true;}
        Check(fail,"mixed system routes refused");
    }
    private static int Main()
    {
        Reject("socks5://127.0.0.1:1080"); Reject("http://user:pass@127.0.0.1:8080"); Reject("http://localhost:8080/path"); Reject("http://localhost:8080/?secret=x"); Reject("");
        Uri uri = RouteProfile.ParseProxy("http://127.0.0.1:8080");
        var profile = new RouteProfile(uri);
        var psi = new ProcessStartInfo();
        psi.EnvironmentVariables["ALL_PROXY"] = "old";
        psi.EnvironmentVariables["HTTPS_PROXY"] = "old";
        string before = Environment.GetEnvironmentVariable("HTTPS_PROXY");
        profile.Apply(psi);
        Check(psi.EnvironmentVariables["HTTPS_PROXY"] == uri.AbsoluteUri, "HTTPS scope");
        Check(psi.EnvironmentVariables["WSS_PROXY"] == uri.AbsoluteUri, "WebSocket scope");
        Check(!psi.EnvironmentVariables.ContainsKey("ALL_PROXY"), "old child ALL_PROXY removed");
        Check(Environment.GetEnvironmentVariable("HTTPS_PROXY") == before, "parent unchanged");
        new RouteProfile(null).Apply(psi);
        Check(!psi.EnvironmentVariables.ContainsKey("HTTPS_PROXY"), "direct child clears inherited proxy");
        Check(RouteProfile.IsReachableStatus(200), "success");
        Check(RouteProfile.IsReachableStatus(401), "auth required is reachability only");
        Check(RouteProfile.IsReachableStatus(404), "root-path not found still proves HTTP host reachability, not API access");
        Check(RouteProfile.IsReachableStatus(405), "method not allowed still proves HTTP host reachability, not API access");
        Check(!RouteProfile.IsReachableStatus(403), "blocked");
        Check(!RouteProfile.IsReachableStatus(407), "proxy auth required");
        Check(!RouteProfile.IsReachableStatus(429), "rate limit");
        Check(!RouteProfile.IsReachableStatus(503), "unavailable");
        var endpoints=new[]{new Uri("https://one.example/"),new Uri("https://two.example/")};
        var direct = new RouteProfile(null);
        Check(RouteProfile.SelectSystem(new FixtureProxy(null,null),endpoints).IsDirect,"OS policy direct for all endpoints");
        Check(RouteProfile.SelectSystem(new FixtureProxy(uri,uri),endpoints).SameRoute(profile),"OS policy same proxy for all endpoints");
        var changingPolicy=new OneDecisionProxy(uri,true);
        Check(RouteProfile.SelectSystem(changingPolicy,endpoints).SameRoute(profile)&&changingPolicy.Resolves==2&&changingPolicy.BypassQueries==0,
            "a stale bypass query cannot override Windows proxy decisions");
        var explicitBypass=new OneDecisionProxy(null,true);
        Check(RouteProfile.SelectSystem(explicitBypass,endpoints).IsDirect&&explicitBypass.BypassQueries==2,
            "confirmed null bypass supported");
        RejectSystem(new OneDecisionProxy(null,false),endpoints);
        RejectSystem(new OneDecisionProxy(new Uri("socks5://127.0.0.1:1080"),false),endpoints);
        RejectSystem(new OneDecisionProxy(new Uri("http://user:dummy@127.0.0.1:8080"),false),endpoints);
        RejectSystem(new OneDecisionProxy(new Uri("/bad",UriKind.Relative),false),endpoints);
        RejectSystem(new FixtureProxy(null,uri),endpoints);
        RejectSystem(new FixtureProxy(uri,null),endpoints);
        RejectSystem(new FixtureProxy(uri,new Uri("http://127.0.0.1:8081")),endpoints);
        RejectSystem(new FixtureProxy(null,null),new Uri[0]);
        RejectSystem(null,endpoints);
        Check(direct.SameRoute(new RouteProfile(null)), "equal direct routes");
        Check(!direct.SameRoute(profile), "proxy differs from direct");
        Check(profile.SameRoute(new RouteProfile(uri)), "equal configured proxies");
        Check(profile.WinGetProxyArguments=="--proxy \""+uri.AbsoluteUri+"\"", "WinGet receives the exact configured proxy");
        Check(direct.WinGetProxyArguments=="--no-proxy", "WinGet direct route is explicit and cannot inherit another proxy");
        Check(!profile.SameRoute(new RouteProfile(RouteProfile.ParseProxy("http://127.0.0.1:8081"))), "changed proxy port");
        var restarted=new RouteProfile(RouteProfile.ParseProxy("http://127.0.0.1:8081"));
        var remote=new RouteProfile(RouteProfile.ParseProxy("http://proxy.example.invalid:8080"));
        Check(profile.CanRevalidateResolvedRoute("System",restarted),"observe a new Windows-selected loopback port");
        Check(direct.CanRevalidateResolvedRoute("System",restarted),"observe Windows return to its loopback VPN");
        Check(!profile.CanRevalidateResolvedRoute("System",direct),"never fall back from proxy to direct");
        Check(!profile.CanRevalidateResolvedRoute("System",remote),"unexpected remote proxy is refused");
        Check(!remote.CanRevalidateResolvedRoute("System",restarted),"do not abandon a previously selected remote proxy");
        Check(!profile.CanRevalidateResolvedRoute("Manual",restarted),"fixed manual route is retained");
        Check(!direct.CanRevalidateResolvedRoute("Direct",restarted),"explicit Direct mode stays direct");
        Check(profile.CanRevalidateResolvedRoute("Manual",profile),"unchanged manual route is allowed");
        Check(restarted.CanResumeInterruptedCheck("System"),"early replay may probe an OS-selected local proxy");
        Check(!direct.CanResumeInterruptedCheck("System"),"early replay cannot turn System into direct traffic");
        Check(!remote.CanResumeInterruptedCheck("System"),"early replay cannot send to an unexpected remote proxy");
        Check(profile.CanResumeInterruptedCheck("Manual")&&!direct.CanResumeInterruptedCheck("Manual"),"only the user-pinned Manual proxy");
        Check(direct.CanResumeInterruptedCheck("Direct")&&!profile.CanResumeInterruptedCheck("Direct"),"only explicitly selected Direct mode");
        string stamp=RouteProfile.ProxySettingsStamp(1,"127.0.0.1:8080");
        Check(stamp==RouteProfile.ProxySettingsStamp(1,"127.0.0.1:8080")&&!stamp.Contains("8080"),"stable stamp exposes no proxy address");
        Check(stamp!=RouteProfile.ProxySettingsStamp(1,"127.0.0.1:8081"),"system proxy port edit is observable");
        Check(stamp!=RouteProfile.ProxySettingsStamp(0,"127.0.0.1:8080"),"system proxy toggle is observable");
        Check(RouteProfile.ProxySettingsStamp(1,new string('x',4097))==null,"oversized settings ignored");
        Check(direct.CheckLocalListener(100, CancellationToken.None), "direct route skips local check");
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var local = new RouteProfile(RouteProfile.ParseProxy("http://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port));
        try { Check(local.CheckLocalListener(1000, CancellationToken.None), "real loopback listener accepts TCP"); }
        finally { listener.Stop(); }
        Check(!local.CheckLocalListener(1000, CancellationToken.None), "closed loopback listener rejected");
        using (var c = new CancellationTokenSource())
        {
            c.Cancel(); bool cancelled = false;
            try { local.CheckLocalListener(1000, c.Token); } catch (OperationCanceledException) { cancelled = true; }
            Check(cancelled, "local check respects cancellation");
        }
        Console.WriteLine("PASS: " + count + " route-profile assertions");
        return 0;
    }
}
