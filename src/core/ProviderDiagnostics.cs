using System;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Web.Script.Serialization;
namespace VaumisDevLauncher
{
    internal enum ClaudeAuthState { Unknown, SignedOut, Configured }
    internal static class ProviderDiagnostics
    {
        // Process-local only. Never rewrite the user's environment, Claude
        // settings, managed policy or saved account. Do not pass a gateway
        // credential to the official API when selecting the account route.
        internal static void UseOfficialClaudeAccount(ProcessStartInfo child)
        {
            if(child.UseShellExecute)throw new ArgumentException("Child environment requires a direct process.");
            foreach(string key in new[]{"ANTHROPIC_BASE_URL","ANTHROPIC_AUTH_TOKEN","ANTHROPIC_API_KEY"})
                child.EnvironmentVariables.Remove(key);
        }
        // Official auth status returns JSON and exit 0/1. Do not retain account
        // fields or confuse local credentials with a successful model request.
        internal static ClaudeAuthState ClaudeAuth(ProbeResult result,bool officialAccountOnly=false)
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
                if(officialAccountOnly)
                {
                    object provider;
                    if(!Object.Equals(loggedIn,true)||(fields.TryGetValue("apiProvider",out provider)&&!Object.Equals(provider,"firstParty")))
                        return ClaudeAuthState.Unknown;
                    return m=="claude.ai"||m=="oauth_token"?ClaudeAuthState.Configured:ClaudeAuthState.Unknown;
                }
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
        // Classify only fixed categories; never return arbitrary provider text or URLs.
        internal static string CodexFailureEvidence(ProbeResult result)
        {
            if(result==null)return "No diagnostic result.";
            if(result.TimedOut)return "Diagnostic timed out; retry on the same configured route.";
            if(!result.OutputComplete)return "Diagnostic output incomplete; no cause confirmed.";
            string text=(result.StandardOutput??result.Output??"").Trim();
            if(text.Length==0||text.Length>24000)return "Diagnostic report unavailable.";
            try
            {
                var root=new JavaScriptSerializer{MaxJsonLength=24000,RecursionLimit=24}.DeserializeObject(text) as Dictionary<string,object>;
                object schema,raw;
                if(root==null||!root.TryGetValue("schemaVersion",out schema)||!Object.Equals(schema,1)||!root.TryGetValue("checks",out raw))return "Unsupported diagnostic schema.";
                var checks=raw as Dictionary<string,object>;
                if(checks==null||CheckStatus(checks,"network.provider_reachability")!="fail")return "No confirmed provider HTTP failure category.";
                var item=checks["network.provider_reachability"] as Dictionary<string,object>;
                string evidence=new JavaScriptSerializer{MaxJsonLength=24000,RecursionLimit=24}.Serialize(item);
                var causes=new List<string>();
                if(Regex.IsMatch(evidence,@"(?i)\b407\b|proxy authentication required"))causes.Add("Possible proxy authentication failure");
                if(Regex.IsMatch(evidence,@"(?i)certificate verify|certificate validation|unknown issuer|certificate chain|invalid peer certificate"))causes.Add("Possible TLS certificate validation failure");
                if(Regex.IsMatch(evidence,@"(?i)dns lookup|name resolution|failed to resolve|no such host"))causes.Add("Possible DNS resolution failure");
                if(Regex.IsMatch(evidence,@"(?i)timed out|timeout|deadline exceeded"))causes.Add("Possible transport timeout");
                if(Regex.IsMatch(evidence,@"(?i)connection refused|connection reset|broken pipe"))causes.Add("Possible transport interruption");
                if(Regex.IsMatch(evidence,@"(?i)\b401\b|unauthorized"))causes.Add("Possible authentication rejection");
                if(Regex.IsMatch(evidence,@"(?i)\b403\b|forbidden"))causes.Add("Possible provider access denial");
                if(Regex.IsMatch(evidence,@"(?i)\b429\b|rate limit"))causes.Add("Possible rate limit");
                string fallback=CheckStatus(checks,"network.websocket_reachability")=="ok"?"Provider HTTP failed while WebSocket succeeded; detailed cause not classified. Inspect official Doctor locally.":"Provider HTTP failed; detailed cause not classified. Inspect official Doctor locally.";
                return causes.Count==0?fallback:String.Join("; ",causes.ToArray())+". Review official Doctor locally before changing settings.";
            }
            catch(ArgumentException){return "Unrecognized diagnostic report.";}
            catch(InvalidOperationException){return "Unrecognized diagnostic report.";}
        }
        internal static bool CodexTransientRetryEligible(ProbeResult result)
        {
            // Fixed classifier output, not raw diagnostic strings. Mixed causes
            // are not eligible. A diagnostic timeout itself is not proof of a transport fault.
            string evidence=CodexFailureEvidence(result);
            const string suffix=". Review official Doctor locally before changing settings.";
            return evidence=="Possible transport timeout"+suffix||
                evidence=="Possible transport interruption"+suffix||
                evidence=="Possible transport timeout; Possible transport interruption"+suffix;
        }
        // A first failed check must not become a watcher after an explicit
        // security rejection. If Doctor was unclassified, only an independent
        // public transport failure may arm observation of that same route.
        internal static bool CodexMayArmInitialRecovery(ProbeResult result,bool publicTransportFailed)
        {
            if(result==null||result.TimedOut||!result.OutputComplete||(result.ExitCode!=0&&result.ExitCode!=1))return false;
            string raw=(result.StandardOutput??result.Output??"").Trim();
            if(raw.Length==0||raw.Length>24000)return false;
            try
            {
                var report=new JavaScriptSerializer{MaxJsonLength=24000,RecursionLimit=24}.DeserializeObject(raw) as Dictionary<string,object>;
                object schema,overall,data;
                if(report==null||HasExplicitSecurityEvidence(report)||!report.TryGetValue("schemaVersion",out schema)||!Object.Equals(schema,1)||
                    !report.TryGetValue("overallStatus",out overall)||(!Object.Equals(overall,"fail")&&!Object.Equals(overall,"warning"))||
                    !report.TryGetValue("checks",out data))return false;
                var checks=data as Dictionary<string,object>;
                if(checks==null)return false;
                foreach(string key in checks.Keys)
                    if(key!="network.provider_reachability"&&key!="network.websocket_reachability"&&CheckStatus(checks,key)!="ok")return false;
                if(CodexSameRouteRetryEligible(result))return true;
                if(!publicTransportFailed||!Object.Equals(overall,"fail"))return false;
                string evidence=CodexFailureEvidence(result);
                return evidence=="Provider HTTP failed; detailed cause not classified. Inspect official Doctor locally."||
                    evidence=="Provider HTTP failed while WebSocket succeeded; detailed cause not classified. Inspect official Doctor locally.";
            }
            catch(ArgumentException){return false;}
            catch(InvalidOperationException){return false;}
        }
        internal static bool CodexSameRouteRetryEligible(ProbeResult result)
        {
            return CodexTransientRetryEligible(result)||CodexWebSocketWarningRetryEligible(result);
        }
        // Background only: a previously verified route may be observed again after
        // an isolated, unclassified HTTP failure with a healthy WebSocket. This
        // is uncertainty, not proof of a transient fault or a live model session.
        // Do not use this to authorize launch or retry initial access checks.
        internal static bool CodexBackgroundSplitRecheckEligible(ProbeResult result)
        {
            return CodexBackgroundSplitDecision(result)=="eligible isolated HTTP failure";
        }
        // Fixed diagnostic categories only. Never export raw Doctor details.
        internal static string CodexBackgroundSplitDecision(ProbeResult result)
        {
            if(result==null||result.TimedOut||!result.OutputComplete||(result.ExitCode!=0&&result.ExitCode!=1))return "incomplete or unexpected diagnostic result";
            string text=(result.StandardOutput??result.Output??"").Trim();
            if(text.Length==0||text.Length>24000)return "missing or oversized diagnostic report";
            try
            {
                var root=new JavaScriptSerializer{MaxJsonLength=24000,RecursionLimit=24}.DeserializeObject(text) as Dictionary<string,object>;
                object schema,overall,raw;
                if(root==null||!root.TryGetValue("schemaVersion",out schema)||!Object.Equals(schema,1)||!root.TryGetValue("overallStatus",out overall)||!Object.Equals(overall,"fail")||!root.TryGetValue("checks",out raw))return "unsupported or inconsistent diagnostic report";
                var checks=raw as Dictionary<string,object>;
                if(checks==null||CheckStatus(checks,"network.provider_reachability")!="fail"||CheckStatus(checks,"network.websocket_reachability")!="ok")return "not an isolated HTTP/WebSocket split";
                foreach(string key in checks.Keys)
                {
                    if(key=="network.provider_reachability")continue;
                    if(CheckStatus(checks,key)!="ok")return "additional diagnostic check not healthy";
                }
                if(CodexFailureEvidence(result)!="Provider HTTP failed while WebSocket succeeded; detailed cause not classified. Inspect official Doctor locally.")return "classified HTTP failure";
                // A healthy check may describe TLS, authentication, certificate,
                // policy or quota metadata. Their mere presence is not a denial.
                // Explicit negative evidence anywhere still blocks observation.
                if(HasExplicitSecurityEvidence(root))
                    return "explicit access or security evidence";
                return "eligible isolated HTTP failure";
            }
            catch(ArgumentException){return "unrecognized diagnostic report";}
            catch(InvalidOperationException){return "unrecognized diagnostic report";}
        }
        private static bool HasExplicitSecurityEvidence(object value)
        {
            var map=value as Dictionary<string,object>;
            if(map!=null)
            {
                foreach(var pair in map)
                {
                    if(Object.Equals(pair.Value,false)&&Regex.IsMatch(pair.Key,@"(?i)^(tlsVerified|certificateValid|authenticated|authorized|policyAllowed)$"))return true;
                    if(HasExplicitSecurityEvidence(pair.Key)||HasExplicitSecurityEvidence(pair.Value))return true;
                }
                return false;
            }
            var array=value as System.Collections.IList;
            if(array!=null)
            {
                foreach(object item in array)if(HasExplicitSecurityEvidence(item))return true;
                return false;
            }
            if(value is int||value is long)
                return Regex.IsMatch(Convert.ToString(value,System.Globalization.CultureInfo.InvariantCulture),@"^(401|403|407|429|451)$");
            string evidence=value as string;
            // Match within one field, never across unrelated JSON keys/values.
            return evidence!=null&&Regex.IsMatch(evidence,@"(?i)\b(401|403|407|429|451)\b|unauthori[sz]ed|forbidden|denied|blocked|restricted|restriction|not permitted|not allowed|access.control|invalid token|expired token|rate.limit|quota.{0,32}(exceed|exhaust|reject|fail)|(?:certificate|TLS|SSL|authenticat|policy|proxy|token).{0,48}(?:reject|invalid|expired|untrusted|unknown issuer|failed|failure|error|required|not verified|not configured)|(?:reject|invalid|expired|untrusted|failed|failure|error).{0,32}(?:certificate|TLS|SSL|authenticat|policy|token)");
        }
        // A successful HTTP probe with a WebSocket-only warning can be rechecked once.
        // Never retry on access/auth denial, TLS rejection, unknown schemas, or failed checks.
        internal static bool CodexWebSocketWarningRetryEligible(ProbeResult result)
        {
            if(result==null||result.TimedOut||!result.OutputComplete||result.ExitCode!=0)return false;
            string text=(result.StandardOutput??result.Output??"").Trim();
            if(text.Length==0||text.Length>24000)return false;
            try
            {
                var root=new JavaScriptSerializer{MaxJsonLength=24000,RecursionLimit=24}.DeserializeObject(text) as Dictionary<string,object>;
                object schema,overall,raw;
                if(root==null||!root.TryGetValue("schemaVersion",out schema)||!Object.Equals(schema,1)||!root.TryGetValue("overallStatus",out overall)||!Object.Equals(overall,"warning")||!root.TryGetValue("checks",out raw))return false;
                var checks=raw as Dictionary<string,object>;
                if(checks==null||CheckStatus(checks,"network.provider_reachability")!="ok"||CheckStatus(checks,"network.websocket_reachability")!="warning")return false;
                foreach(string key in checks.Keys)
                {
                    if(key=="network.websocket_reachability")continue;
                    if(CheckStatus(checks,key)!="ok")return false;
                }
                string evidence=new JavaScriptSerializer{MaxJsonLength=24000,RecursionLimit=24}.Serialize(checks["network.websocket_reachability"]);
                return !Regex.IsMatch(evidence,@"(?i)\b(401|403|407|429)\b|unauthori[sz]ed|forbidden|denied|certificate|rate.limit|authentication|policy|quota");
            }
            catch(ArgumentException){return false;}
            catch(InvalidOperationException){return false;}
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
