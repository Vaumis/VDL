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
            string output=result==null?null:result.StandardOutput??result.Output;
            if(result==null||result.TimedOut||!result.OutputComplete||
                String.IsNullOrWhiteSpace(output)||output.Length>24000)
                return ClaudeAuthState.Unknown;
            try
            {
                var json=new JavaScriptSerializer { MaxJsonLength=24000, RecursionLimit=16 };
                var fields=json.DeserializeObject(output.Trim()) as Dictionary<string,object>;
                object method;
                if(fields==null||!fields.TryGetValue("authMethod",out method)||!(method is string))
                    return ClaudeAuthState.Unknown;
                object loggedIn;
                if(fields.TryGetValue("loggedIn",out loggedIn))
                {
                    if(!(loggedIn is bool))return ClaudeAuthState.Unknown;
                    if(!(bool)loggedIn)return result.ExitCode==0||result.ExitCode==1?ClaudeAuthState.SignedOut:ClaudeAuthState.Unknown;
                }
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
        // Schema v1 machine-readable Doctor report. Only allowlisted status values
        // leave this parser; never expose account fields, URLs or raw output.
        internal static string CodexJsonSummary(ProbeResult result,out bool confirmed)
        {
            confirmed=false;
            if(result==null)return "no result";
            if(result.TimedOut)return "timeout";
            if(!result.OutputComplete)return "incomplete output";
            string text=(result.StandardOutput??result.Output??"").Trim();
            if(text.Length==0||text.Length>24000)return "empty or oversized output";
            try
            {
                var root=new JavaScriptSerializer{MaxJsonLength=24000,RecursionLimit=24}.DeserializeObject(text) as Dictionary<string,object>;
                object schema,overall,raw;
                if(root==null||!root.TryGetValue("schemaVersion",out schema)||!Object.Equals(schema,1)||
                    !root.TryGetValue("overallStatus",out overall)||!root.TryGetValue("checks",out raw))
                    return "unknown report schema; exit "+result.ExitCode;
                var checks=raw as Dictionary<string,object>;
                if(checks==null)return "unknown checks schema; exit "+result.ExitCode;
                string ws=CheckStatus(checks,"network.websocket_reachability");
                string http=CheckStatus(checks,"network.provider_reachability");
                bool conflict=false;
                foreach(var key in checks.Keys)
                {string state=CheckStatus(checks,key);if(state=="fail"||state=="unknown")conflict=true;}
                string all=SafeStatus(overall);
                confirmed=result.ExitCode==0&&!conflict&&ws=="ok"&&http=="ok"&&(all=="ok"||all=="warning");
                return "HTTP="+http+"; WebSocket="+ws+"; overall="+all+"; exit="+result.ExitCode;
            }
            catch(ArgumentException){return "unrecognized structured output; exit "+result.ExitCode;}
            catch(InvalidOperationException){return "unrecognized structured output; exit "+result.ExitCode;}
        }
        private static string SafeStatus(object value)
        {return Object.Equals(value,"ok")?"ok":Object.Equals(value,"warning")?"warning":Object.Equals(value,"fail")?"fail":"unknown";}
        private static string CheckStatus(Dictionary<string,object> checks,string key)
        {
            object row,id,status;
            if(!checks.TryGetValue(key,out row))return "missing";
            var item=row as Dictionary<string,object>;
            if(item==null||!item.TryGetValue("id",out id)||!Object.Equals(id,key)||!item.TryGetValue("status",out status))return "unknown";
            return SafeStatus(status);
        }
        internal static bool CodexNetworkConfirmed(ProbeResult result)
        {
            if (result == null || result.TimedOut || !result.OutputComplete || result.ExitCode != 0) return false;
            string text = Regex.Replace(result.Output ?? "", @"\x1b\[[0-?]*[ -/]*[@-~]", "");
            // Intentionally conservative: unknown formats are not a positive result.
            const string marker=@"(?im)^[ \t]*(?:[✓✔✗✘×!][ \t]+)?";
            var ws=Regex.Matches(text,marker+@"websocket\b[^\r\n]*");
            var http=Regex.Matches(text,marker+@"reachability\b[^\r\n]*");
            if(ws.Count!=1||http.Count!=1)return false;
            if(!Regex.IsMatch(ws[0].Value,@"(?i)^[ \t]*(?:[✓✔][ \t]+)?websocket[ \t]+connected[ \t]+\(HTTP[ \t]+101\b"))return false;
            if(!Regex.IsMatch(http[0].Value,@"(?i)^[ \t]*(?:[✓✔][ \t]+)?reachability[ \t]+active provider endpoints are reachable over HTTP[ \t]*$"))return false;
            // Refuse a conflicting failure summary even if both component lines look positive.
            return !Regex.IsMatch(text,@"(?im)\b[1-9][0-9]*[ \t]+fail\b");
        }
    }
}
