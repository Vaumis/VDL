using System;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Web.Script.Serialization;
namespace VaumisDevLauncher
{
    internal enum ClaudeAuthState { Unknown, SignedOut, Configured }
    internal static class ProviderDiagnostics
    {
        // Official auth status returns JSON and exit 0/1. Do not retain account
        // fields or confuse local credentials with a successful model request.
        internal static ClaudeAuthState ClaudeAuth(ProbeResult result)
        {
            if(result==null||result.TimedOut||!result.OutputComplete||
                String.IsNullOrWhiteSpace(result.Output)||result.Output.Length>24000)
                return ClaudeAuthState.Unknown;
            try
            {
                var json=new JavaScriptSerializer { MaxJsonLength=24000, RecursionLimit=16 };
                var fields=json.DeserializeObject(result.Output.Trim()) as Dictionary<string,object>;
                object method;
                if(fields==null||!fields.TryGetValue("authMethod",out method)||!(method is string))
                    return ClaudeAuthState.Unknown;
                string m=(string)method;
                if(m=="none"&&result.ExitCode==1)return ClaudeAuthState.SignedOut;
                if(result.ExitCode!=0)return ClaudeAuthState.Unknown;
                switch(m)
                {
                    case "claude.ai": case "oauth_token": case "api_key":
                    case "api_key_helper": case "third_party": return ClaudeAuthState.Configured;
                    default:return ClaudeAuthState.Unknown;
                }
            }
            catch(ArgumentException){return ClaudeAuthState.Unknown;}
            catch(InvalidOperationException){return ClaudeAuthState.Unknown;}
        }
        internal static bool CodexNetworkConfirmed(ProbeResult result)
        {
            if (result == null || result.TimedOut || !result.OutputComplete || result.ExitCode != 0) return false;
            string text = Regex.Replace(result.Output ?? "", @"\x1b\[[0-?]*[ -/]*[@-~]", "");
            // Intentionally conservative: unknown formats are not a positive result.
            bool ws = Regex.IsMatch(text, @"(?im)^[^\r\n]*\bwebsocket\s+connected\s+\(HTTP\s+101\b");
            bool http = Regex.IsMatch(text, @"(?im)^[^\r\n]*\breachability\s+active provider endpoints are reachable over HTTP\b");
            return ws && http;
        }
    }
}
