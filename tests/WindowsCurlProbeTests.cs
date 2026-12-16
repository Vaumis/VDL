using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using VaumisDevLauncher;
internal static class WindowsCurlProbeTests
{
    private static int count;
    private static void Check(bool yes,string msg){if(!yes)throw new Exception(msg);count++;}
    private static ProbeResult Report(int code,string output)
    {return new ProbeResult { ExitCode=code, Output=output, OutputComplete=true };}
    private static int Main()
    {
        Uri endpoint=new Uri("https://chatgpt.com/");
        Uri proxy=new Uri("http://127.0.0.1:8080/");
        var psi=WindowsCurlProbe.Create(endpoint,proxy);
        Check(psi.FileName==Path.Combine(Environment.SystemDirectory,"curl.exe"),"system executable");
        Check(psi.Arguments.StartsWith("-q "),"curlrc disabled");
        Check(psi.Arguments.Contains("--proxy \"http://127.0.0.1:8080/\" --noproxy \"\""),"explicit proxy, no bypass");
        Check(!psi.Arguments.Contains("--insecure")&&!psi.Arguments.Contains("--location"),"TLS checks and no redirect");
        Check(WindowsCurlProbe.Create(endpoint,null).Arguments.Contains("--proxy \"\" --noproxy \"*\""),"explicit direct only");
        bool denied=false;
        try{WindowsCurlProbe.Create(new Uri("https://example.org/"),proxy);}catch(ArgumentException){denied=true;}
        Check(denied,"unsupported endpoint rejected");
        Check(WindowsCurlProbe.Interpret(Report(0,"VAUMIS_HTTP:200:200"),true).Reachable,"proxy and origin response");
        Check(!WindowsCurlProbe.Interpret(Report(0,"VAUMIS_HTTP:200:000"),true).Reachable,"no tunnel must not pass");
        Check(!WindowsCurlProbe.Interpret(Report(0,"VAUMIS_HTTP:403:200"),true).Reachable,"blocked response");
        Check(!WindowsCurlProbe.Interpret(Report(60,"VAUMIS_HTTP:000:200"),true).Reachable,"TLS failure");
        Check(WindowsCurlProbe.Interpret(Report(60,"VAUMIS_HTTP:000:200"),true).Detail.Contains("certificate"),"TLS classification");
        Check(WindowsCurlProbe.Interpret(Report(56,"VAUMIS_HTTP:000:407"),true).Detail.Contains("authentication"),"proxy authentication classification");
        Check(!WindowsCurlProbe.Interpret(Report(0,"extra\nVAUMIS_HTTP:200:200"),true).Reachable,"unexpected output");
        Check(WindowsCurlProbe.Interpret(Report(0,"VAUMIS_HTTP:200:000"),false).Reachable,"direct successful");
        var incomplete=Report(0,"VAUMIS_HTTP:200:200");incomplete.OutputComplete=false;
        Check(!WindowsCurlProbe.Interpret(incomplete,true).Reachable,"incomplete output");
        Check(File.Exists(psi.FileName),"system curl available");
        // Local synthetic HTTP CONNECT rejection: no provider request or real credentials.
        var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();
        Exception serverError=null;
        Thread server=new Thread(delegate(){
            try {
                using(var client=listener.AcceptTcpClient())
                using(var stream=client.GetStream()){
                    stream.ReadTimeout=5000;
                    var buffer=new byte[4096];int n=stream.Read(buffer,0,buffer.Length);
                    string req=System.Text.Encoding.ASCII.GetString(buffer,0,n);
                    if(!req.StartsWith("CONNECT chatgpt.com:443 "))throw new Exception("unexpected CONNECT target");
                    byte[] response=System.Text.Encoding.ASCII.GetBytes("HTTP/1.1 407 Proxy Authentication Required\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
                    stream.Write(response,0,response.Length);
                }
            }catch(Exception e){serverError=e;}
        });
        server.IsBackground=true;server.Start();
        try{
            var fake=new Uri("http://127.0.0.1:"+((IPEndPoint)listener.LocalEndpoint).Port+"/");
            HttpsProbe result=WindowsCurlProbe.Run(endpoint,fake,CancellationToken.None);
            Check(!result.Reachable && result.ConnectStatus==407,"actual curl CONNECT rejection not origin success");
        }finally{listener.Stop();server.Join(6000);}
        Check(serverError==null&&!server.IsAlive,"synthetic server completed");
        foreach(int status in new[]{403,429,451,503})
            Check(!WindowsCurlProbe.Interpret(Report(0,"VAUMIS_HTTP:"+status+":200"),true).Reachable,"denial, rate limit or service error cannot pass");
        Check(WindowsCurlProbe.DescribeStatus(403).Contains("cause unknown"),"no geographic inference");
        Check(WindowsCurlProbe.DescribeStatus(429).Contains("do not retry"),"rate limit respected");
        Check(WindowsCurlProbe.DescribeStatus(451).Contains("respect access restrictions"),"legal restrictions respected");
        foreach(int exit in new[]{28,56})
            Check(WindowsCurlProbe.Interpret(Report(exit,"VAUMIS_HTTP:000:200"),true).TransientTransportFailure,"temporary transport retry allowed");
        foreach(int status in new[]{403,407,429,451,503})
            Check(!WindowsCurlProbe.Interpret(Report(56,"VAUMIS_HTTP:"+status+":200"),true).TransientTransportFailure,"received denial or service error cannot retry");
        foreach(int exit in new[]{5,6,7,35,60})
            Check(!WindowsCurlProbe.Interpret(Report(exit,"VAUMIS_HTTP:000:000"),false).TransientTransportFailure,"non-retryable failure");
        Check(!WindowsCurlProbe.Interpret(Report(56,"VAUMIS_HTTP:000:407"),true).TransientTransportFailure,"proxy rejection cannot retry");
        Check(WindowsCurlProbe.Interpret(Report(7,"VAUMIS_HTTP:000:000"),false).MayObserveSameRoute,"initial TCP refusal permits observing the same selected route");
        foreach(int code in new[]{35,60})
            Check(!WindowsCurlProbe.Interpret(Report(code,"VAUMIS_HTTP:000:000"),false).MayObserveSameRoute,"TLS failure cannot arm observation");
        Check(!WindowsCurlProbe.Interpret(Report(7,"VAUMIS_HTTP:000:407"),true).MayObserveSameRoute,"proxy rejection cannot arm observation");
        Check(!WindowsCurlProbe.Interpret(Report(56,"VAUMIS_HTTP:403:200"),true).MayObserveSameRoute,"provider denial cannot arm observation");
        Check(!WindowsCurlProbe.Interpret(Report(56,"garbled output"),true).TransientTransportFailure,"unrecognized report cannot retry");
        Console.WriteLine("PASS: "+count+" Windows-curl assertions");
        return 0;
    }
}
