using System;
using System.IO;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading;

namespace VaumisDevLauncher
{
    internal sealed class HttpsProbe
    {
        internal readonly int Status, ConnectStatus, ExitCode;
        internal readonly string Detail;
        internal HttpsProbe(int status, int connect, int exit, string detail)
        { Status=status; ConnectStatus=connect; ExitCode=exit; Detail=detail; }
        internal bool Reachable { get { return ExitCode == 0 && RouteProfile.IsReachableStatus(Status); } }
        // A bounded same-route retry is allowed only for an unclassified transport interruption.
        // A received HTTP denial/rate limit, proxy rejection or certificate failure is never retried.
        internal bool TransientTransportFailure
        {get{return Status==0&&(ConnectStatus==0||ConnectStatus==200)&&(ExitCode==28||ExitCode==56);}}
        // A refused TCP socket can be observed again without changing the route.
        // It is not a retry for an HTTP denial, proxy rejection, or TLS failure.
        internal bool MayObserveSameRoute
        {get{return TransientTransportFailure||(Status==0&&ConnectStatus==0&&ExitCode==7);}}
    }
    internal static class WindowsCurlProbe
    {
        internal const string OpenRouterCatalog = "https://openrouter.ai/api/v1/models";
        private static bool Supported(Uri endpoint)
        {
            if(endpoint!=null && endpoint.IsAbsoluteUri && endpoint.AbsoluteUri==OpenRouterCatalog)return true;
            if(endpoint==null || !endpoint.IsAbsoluteUri || endpoint.Scheme!="https" || !endpoint.IsDefaultPort ||
                endpoint.AbsolutePath!="/" || endpoint.UserInfo!="" || endpoint.Query!="" || endpoint.Fragment!="") return false;
            switch(endpoint.Host)
            {
                case "chatgpt.com": case "auth.openai.com": case "api.anthropic.com": case "claude.ai": case "openbot.run": return true;
                default: return false;
            }
        }
        internal static ProcessStartInfo Create(Uri endpoint, Uri proxy)
        {
            if(!Supported(endpoint)) throw new ArgumentException("Unsupported HTTPS probe endpoint.");
            if(proxy!=null) proxy=RouteProfile.ParseProxy(proxy.AbsoluteUri);
            string p=proxy==null ? "" : proxy.AbsoluteUri;
            if(p.IndexOfAny(new[]{'"','\r','\n','\\'})>=0) throw new ArgumentException("Invalid proxy argument.");
            string executable=Path.Combine(Environment.SystemDirectory,"curl.exe");
            var psi=new ProcessStartInfo(executable,
                "-q --silent "+(endpoint.AbsoluteUri==OpenRouterCatalog?"":"--head ")+"--connect-timeout 8 --max-time 20 --proto =https --output NUL " +
                "--proxy \""+p+"\" --noproxy \""+(proxy==null?"*":"")+"\" " +
                "--write-out \"VAUMIS_HTTP:%{http_code}:%{http_connect}\" \""+endpoint.AbsoluteUri+"\"")
                { UseShellExecute=false, WorkingDirectory=Environment.SystemDirectory };
            // Do not load curlrc, ambient proxy selection, custom trust bundles or TLS key logging.
            new RouteProfile(proxy).Apply(psi);
            foreach(string name in new[]{"CURL_CA_BUNDLE","SSL_CERT_FILE","SSL_CERT_DIR","SSLKEYLOGFILE"})
                psi.EnvironmentVariables.Remove(name);
            return psi;
        }
        internal static HttpsProbe Interpret(ProbeResult result, bool proxied)
        {
            if(result==null) return new HttpsProbe(0,0,-1,"No diagnostic result");
            if(result.TimedOut) return new HttpsProbe(0,0,-1,"Diagnostic timed out");
            if(!result.OutputComplete) return new HttpsProbe(0,0,-1,"Incomplete diagnostic output");
            Match m=Regex.Match(result.Output.Trim(),@"\AVAUMIS_HTTP:([0-9]{3}):([0-9]{3})\z");
            if(!m.Success)return new HttpsProbe(0,0,-1,"Unrecognized diagnostic response");
            int status=Int32.Parse(m.Groups[1].Value);
            int connect=Int32.Parse(m.Groups[2].Value);
            string detail;
            if(result.ExitCode==0 && m.Success && status>=100 && status<=599 && (proxied?connect==200:connect==0))
                return new HttpsProbe(status,connect,0,DescribeStatus(status));
            if(result.ExitCode==0) return new HttpsProbe(0,connect,-1,"Unexpected response or proxy tunnel status");
            if(connect==407) detail="Proxy authentication required";
            else if(connect>=400) detail="Proxy CONNECT rejected (HTTP "+connect+")";
            else switch(result.ExitCode)
            {
                case 5: detail="Proxy DNS resolution failed"; break;
                case 6: detail="Host DNS resolution failed"; break;
                case 7: detail="Connection refused or unreachable"; break;
                case 28: detail="Connection timed out"; break;
                case 35: detail="TLS handshake failed"; break;
                case 60: detail="TLS certificate verification failed"; break;
                case 56: detail="Receive or proxy tunnel failed"; break;
                default: detail="HTTPS transport failed"; break;
            }
            return new HttpsProbe(status,connect,result.ExitCode,detail+"; curl exit "+result.ExitCode);
        }
        internal static string DescribeStatus(int status)
        {
            string suffix="; HTTP "+status+"; curl exit 0";
            switch(status)
            {
                case 401: return "Endpoint requires authentication; account access not verified"+suffix;
                case 403: return "Endpoint denied access; cause unknown (not proof of a geographic restriction)"+suffix;
                case 407: return "Proxy requires authentication"+suffix;
                case 429: return "Endpoint rate limit; do not retry automatically"+suffix;
                case 451: return "Endpoint unavailable for legal reasons; respect access restrictions"+suffix;
                default:
                    if(status>=500)return "Endpoint service error"+suffix;
                    return "HTTP "+status+"; curl exit 0";
            }
        }
        internal static HttpsProbe Run(Uri endpoint, Uri proxy, CancellationToken token)
        {
            var psi=Create(endpoint,proxy);
            if(!File.Exists(psi.FileName)) throw new InvalidOperationException("Windows system curl.exe is unavailable. No alternate route attempted.");
            return Interpret(DiagnosticRunner.Run(psi,25000,token),proxy!=null);
        }
    }
}
