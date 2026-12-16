using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using VaumisDevLauncher;
internal static class DiagnosticRunnerTests
{
    private static int count;
    private static void Check(bool ok, string description) { if (!ok) throw new Exception(description); count++; }
    private static ProcessStartInfo Child(string arg)
    {
        return new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, arg) { WorkingDirectory = Path.GetTempPath(), UseShellExecute = false };
    }
    private static int Main(string[] args)
    {
        if (args.Length != 0)
        {
            if (args[0] == "--instant") { Console.WriteLine("INSTANT"); return 0; }
            Thread.Sleep(250);
            if (args[0] == "--short-wait") { Thread.Sleep(2800); return 0; }
            if (args[0] == "--owned-child") { using (Process child = Process.Start(Child("--short-wait"))) { Console.WriteLine(child.Id); Console.Out.Flush(); } return 0; }
            if (args[0] == "--owned-control-exit") { using (Process child = Process.Start(Child("--short-wait"))) { Console.WriteLine(child.Id); Console.Out.Flush(); } return unchecked((int)0xC000013A); }
            if (args[0] == "--ok") { Console.WriteLine("SYNTHETIC OUT"); Console.Error.WriteLine("SYNTHETIC ERR"); return 0; }
            if (args[0] == "--live") { Console.Write("STAGE ONE\r"); Console.Out.Flush(); Thread.Sleep(1800); Console.WriteLine("STAGE TWO"); return 0; }
            if (args[0] == "--wait") { Thread.Sleep(15000); return 0; }
            if (args[0] == "--child") { using (Process child = Process.Start(Child("--wait"))) { Console.WriteLine(child.Id); Console.Out.Flush(); } return 0; }
            if (args[0] == "--long-line") { Console.Write(new string('x', 100000)); return 0; }
            if (args[0] == "--large") { for (int i=0;i<30;i++) Console.WriteLine(new string('x', 1500)); return 0; }
            return 7;
        }
        var launcherChild=Child("--instant");
        var untouchedChild=Child("--instant");
        foreach(string key in new[]{"ANTHROPIC_BASE_URL","ANTHROPIC_AUTH_TOKEN","ANTHROPIC_API_KEY"})
        {launcherChild.EnvironmentVariables[key]="synthetic";untouchedChild.EnvironmentVariables[key]="synthetic";}
        launcherChild.EnvironmentVariables["HTTPS_PROXY"]="http://127.0.0.1:9000";
        ProviderDiagnostics.UseOfficialClaudeAccount(launcherChild);
        foreach(string key in new[]{"ANTHROPIC_BASE_URL","ANTHROPIC_AUTH_TOKEN","ANTHROPIC_API_KEY"})
            Check(!launcherChild.EnvironmentVariables.ContainsKey(key)&&untouchedChild.EnvironmentVariables[key]=="synthetic","official environment isolated: "+key);
        Check(launcherChild.EnvironmentVariables["HTTPS_PROXY"]=="http://127.0.0.1:9000","existing network route retained");
        var officialAuth=new ProbeResult{ExitCode=0,OutputComplete=true,Output="{\"loggedIn\":true,\"authMethod\":\"claude.ai\",\"apiProvider\":\"firstParty\"}"};
        Check(ProviderDiagnostics.ClaudeAuth(officialAuth,true)==ClaudeAuthState.Configured,"official account recognized");
        officialAuth.Output="{\"loggedIn\":true,\"authMethod\":\"api_key\",\"apiProvider\":\"firstParty\"}";
        Check(ProviderDiagnostics.ClaudeAuth(officialAuth,true)==ClaudeAuthState.Unknown,"API key not counted as account login");
        officialAuth.Output="{\"loggedIn\":true,\"authMethod\":\"claude.ai\",\"apiProvider\":\"bedrock\"}";
        Check(ProviderDiagnostics.ClaudeAuth(officialAuth,true)==ClaudeAuthState.Unknown,"non-official provider does not pass");
        officialAuth.Output="{\"authMethod\":\"claude.ai\"}";
        Check(ProviderDiagnostics.ClaudeAuth(officialAuth,true)==ClaudeAuthState.Unknown,"missing signed-in status does not pass");
        ProbeResult instant = DiagnosticRunner.Run(Child("--instant"), 5000, CancellationToken.None);
        Check(instant.ExitCode == 0 && instant.OutputComplete && instant.Output.Contains("INSTANT"), "immediate exit captured");
        ProbeResult tree = DiagnosticRunner.Run(Child("--child"), 5000, CancellationToken.None);
        int descendant;
        Check(tree.ExitCode == 0 && Int32.TryParse(tree.Output.Trim(), out descendant), "descendant pid captured");
        descendant = Int32.Parse(tree.Output.Trim());
        bool ended = false;
        try { using (Process p = Process.GetProcessById(descendant)) ended = p.WaitForExit(3000); } catch (ArgumentException) { ended = true; }
        Check(ended, "owned descendant terminated after parent exits");
        using(var registry=new DiagnosticRunner.OwnedCliRegistry())
        {
            var owned=registry.Start("codex",Child("--owned-child"),CancellationToken.None);
            Check(owned.WaitForRootExit(5000),"managed CLI root exit observed");
            int rootExit;
            Check(owned.TryGetRootExit(out rootExit)&&rootExit==0,"managed CLI root exit code retained");
            Check(registry.RunningRoots("codex")==0,"managed CLI root no longer running");
            Check(registry.ActiveTrees("codex")==1&&registry.ActiveProcesses("codex")>=1,"descendant remains in owned job after root exits");
            Check(registry.ReapCompleted("codex")==0,"root exit alone does not reap live descendants");
            Stopwatch childWait=Stopwatch.StartNew();
            while(registry.ActiveProcesses("codex")>0&&childWait.ElapsedMilliseconds<6000)Thread.Sleep(100);
            Check(registry.ActiveProcesses("codex")==0,"owned descendant exits naturally");
            Check(registry.ReapCompleted("codex")==1&&registry.ActiveTrees("codex")==0,"completed job is reaped only after all descendants exit");
            var interrupted=registry.Start("claude",Child("--owned-control-exit"),CancellationToken.None);
            Check(interrupted.WaitForRootExit(5000),"console-control root exit observed");
            Check(interrupted.TryGetRootExit(out rootExit)&&DiagnosticRunner.IsConsoleControlExit(rootExit),"observed 0xC000013A classified without guessing initiator");
            Check(DiagnosticRunner.DescribeInteractiveExit(rootExit).Contains("initiator unknown"),"console-control exit description preserves unknown source");
            Check(registry.RunningRoots("claude")==0&&registry.ActiveTrees("claude")==1&&registry.ActiveProcesses("claude")>=1,"console-control root exit leaves descendant tracked");
            Check(registry.ReapCompleted("claude")==0,"console-control root exit does not reap live descendant");
            Stopwatch interruptedChildWait=Stopwatch.StartNew();
            while(registry.ActiveProcesses("claude")>0&&interruptedChildWait.ElapsedMilliseconds<6000)Thread.Sleep(100);
            Check(registry.ActiveProcesses("claude")==0&&registry.ReapCompleted("claude")==1,"console-control descendant exits naturally before reaping");
        }
        ProbeResult longLine = DiagnosticRunner.Run(Child("--long-line"), 5000, CancellationToken.None);
        Check(!longLine.OutputComplete && longLine.Output.Length <= 24000, "unbounded line capped");
        ProbeResult ok = DiagnosticRunner.Run(Child("--ok"), 5000, CancellationToken.None);
        Check(ok.ExitCode == 0 && !ok.TimedOut, "real process exit");
        Check(ok.OutputComplete && ok.Output.Contains("SYNTHETIC OUT") && ok.Output.Contains("SYNTHETIC ERR"), "both output streams drained");
        Check(ok.StandardOutput.Contains("SYNTHETIC OUT")&&!ok.StandardOutput.Contains("SYNTHETIC ERR"),"stdout remains separate from stderr");
        Check(DiagnosticRunner.Run(Child("--fail"), 5000, CancellationToken.None).ExitCode == 7, "nonzero preserved");
        Stopwatch sw = Stopwatch.StartNew();
        Check(DiagnosticRunner.Run(Child("--wait"), 500, CancellationToken.None).TimedOut, "timeout");
        Check(sw.ElapsedMilliseconds < 5000, "bounded timeout");
        using (CancellationTokenSource c = new CancellationTokenSource())
        {
            c.CancelAfter(500);
            bool cancelled = false;
            try { DiagnosticRunner.Run(Child("--wait"), 10000, c.Token); } catch (OperationCanceledException) { cancelled = true; }
            Check(cancelled, "cancellation");
        }
        bool intermediate=false,finalObserved=false;
        ProbeResult live=DiagnosticRunner.Run(Child("--live"),8000,CancellationToken.None,delegate(string snapshot)
        {
            if(snapshot.Contains("STAGE ONE")&&!snapshot.Contains("STAGE TWO"))intermediate=true;
            if(snapshot.Contains("STAGE TWO"))finalObserved=true;
        });
        Check(intermediate&&finalObserved&&live.OutputComplete&&live.ExitCode==0,"live carriage-return stage observed before exit");
        ProbeResult bounded=DiagnosticRunner.Run(Child("--long-line"),5000,CancellationToken.None,delegate(string snapshot){if(snapshot.Length>24000)throw new Exception("observer output unbounded");});
        Check(!bounded.OutputComplete,"live observer preserves truncation failure");
        ProbeResult large = DiagnosticRunner.Run(Child("--large"), 5000, CancellationToken.None);
        Check(!large.OutputComplete && large.Output.Length <= 24000, "truncation cannot be interpreted as complete");
        var report = new ProbeResult { ExitCode=0, OutputComplete=true, Output="  websocket connected (HTTP 101 Switching Protocols)\n  reachability active provider endpoints are reachable over HTTP" };
        Check(ProviderDiagnostics.CodexNetworkConfirmed(report), "confirmed positive");
        report.ExitCode = 1; Check(!ProviderDiagnostics.CodexNetworkConfirmed(report), "failed exit");
        report.ExitCode = 0; report.OutputComplete = false; Check(!ProviderDiagnostics.CodexNetworkConfirmed(report), "incomplete output");
        report.OutputComplete = true; report.Output = "websocket failed\nreachability active provider endpoints are reachable over HTTP"; Check(!ProviderDiagnostics.CodexNetworkConfirmed(report), "missing handshake");
        report.Output="  ✓ websocket    connected (HTTP 101 Switching Protocols) · 15s timeout\n  ✓ reachability active provider endpoints are reachable over HTTP\n4 ok · 0 warn · 0 fail ok";
        Check(ProviderDiagnostics.CodexNetworkConfirmed(report),"actual summary format");
        report.Output="not websocket connected (HTTP 101)\nreachability active provider endpoints are reachable over HTTP";
        Check(!ProviderDiagnostics.CodexNetworkConfirmed(report),"negative wording cannot masquerade as success");
        report.Output="websocket connected (HTTP 101)\nwebsocket failed\nreachability active provider endpoints are reachable over HTTP";
        Check(!ProviderDiagnostics.CodexNetworkConfirmed(report),"conflicting component rejected");
        report.Output="websocket connected (HTTP 101)\nreachability active provider endpoints are reachable over HTTP\n3 ok · 1 fail";
        Check(!ProviderDiagnostics.CodexNetworkConfirmed(report),"failed summary rejected");
        string doctorJson="{\"schemaVersion\":1,\"overallStatus\":\"ok\",\"checks\":{\"network.provider_reachability\":{\"id\":\"network.provider_reachability\",\"status\":\"ok\"},\"network.websocket_reachability\":{\"id\":\"network.websocket_reachability\",\"status\":\"ok\",\"details\":{\"private\":\"must-not-be-logged\"}}}}";
        var structured=new ProbeResult{ExitCode=0,OutputComplete=true,Output=doctorJson};
        bool confirmed;
        string safe=ProviderDiagnostics.CodexJsonSummary(structured,out confirmed);
        Check(confirmed&&safe=="HTTP=ok; WebSocket=ok; overall=ok; exit=0","structured Doctor status allowlist");
        Check(!safe.Contains("must-not-be-logged"),"details not exported");
        structured.StandardOutput=doctorJson;structured.Output=doctorJson+"\nsynthetic stderr warning";
        ProviderDiagnostics.CodexJsonSummary(structured,out confirmed);
        Check(confirmed,"stderr warning cannot corrupt valid JSON stdout");
        structured.StandardOutput=null;

        structured.Output=doctorJson.Replace("\"status\":\"ok\",\"details\"","\"status\":\"warning\",\"details\"");
        safe=ProviderDiagnostics.CodexJsonSummary(structured,out confirmed);
        Check(!confirmed&&safe.Contains("WebSocket=warning"),"structured degraded websocket");
        structured.Output=doctorJson;structured.ExitCode=1;ProviderDiagnostics.CodexJsonSummary(structured,out confirmed);
        Check(!confirmed,"structured nonzero exit refused");
        structured.Output="{\"schemaVersion\":1,\"overallStatus\":\"fail\",\"checks\":{\"network.provider_reachability\":{\"id\":\"network.provider_reachability\",\"status\":\"fail\",\"details\":{\"error\":\"unclassified provider HTTP failure\"}},\"network.websocket_reachability\":{\"id\":\"network.websocket_reachability\",\"status\":\"ok\"}}}";
        Check(ProviderDiagnostics.CodexFailureEvidence(structured).Contains("while WebSocket succeeded"),"HTTP failure with healthy WebSocket is explicit");
        string splitJson=structured.Output;
        Check(ProviderDiagnostics.CodexMayArmInitialRecovery(structured,true),"public TCP failure can arm observation after an unclassified Doctor failure");
        Check(!ProviderDiagnostics.CodexMayArmInitialRecovery(structured,false),"unclassified Doctor failure alone does not arm observation");
        Check(ProviderDiagnostics.CodexBackgroundSplitRecheckEligible(structured),"isolated HTTP fail with healthy WebSocket allows delayed background observation");
        Check(!ProviderDiagnostics.CodexSameRouteRetryEligible(structured),"split observation does not enable initial or immediate retry");
        ProviderDiagnostics.CodexJsonSummary(structured,out confirmed);
        Check(!confirmed,"split observation never authorizes launch");
        foreach(string denial in new[]{"HTTP 401","HTTP 403","HTTP 407","HTTP 429","HTTP 451","certificate rejected","TLS handshake rejected","policy restriction","invalid token","quota exceeded","access blocked"})
        {
            structured.Output=splitJson.Replace("unclassified provider HTTP failure",denial);
            Check(!ProviderDiagnostics.CodexBackgroundSplitRecheckEligible(structured),"split with explicit denial or security evidence refused");
        }
        // Successful checks and report metadata may name security mechanisms.
        structured.Output=splitJson.Replace("\"checks\":{","\"runtime\":{\"TLS\":\"verified\",\"authentication\":\"configured\",\"policy\":\"standard\",\"certificate\":\"valid\"},\"checks\":{\"network.authentication\":{\"id\":\"network.authentication\",\"status\":\"ok\",\"details\":{\"TLS\":\"enabled\",\"certificate\":\"verified\"}},");
        Check(ProviderDiagnostics.CodexBackgroundSplitRecheckEligible(structured),"healthy TLS/auth/policy metadata is not a denial");
        ProviderDiagnostics.CodexJsonSummary(structured,out confirmed);
        Check(!confirmed,"healthy metadata cannot authorize a failed HTTP report");
        string metadataSplit=structured.Output;
        foreach(string negativeEvidence in new[]{"HTTP 403","TLS handshake failed","certificate untrusted","authentication required","policy restriction","quota exhausted","invalid token"})
        {
            structured.Output=metadataSplit.Replace("\"certificate\":\"verified\"","\"certificate\":\"verified\",\"error\":\""+negativeEvidence+"\"");
            Check(!ProviderDiagnostics.CodexBackgroundSplitRecheckEligible(structured),"explicit negative evidence outside HTTP check refused");
            Check(!ProviderDiagnostics.CodexMayArmInitialRecovery(structured,true),"external security rejection refused even with public TCP failure");
        }
        structured.Output=metadataSplit.Replace("\"TLS\":\"enabled\"","\"tlsVerified\":false");
        Check(!ProviderDiagnostics.CodexBackgroundSplitRecheckEligible(structured),"explicit false TLS verification refused");
        structured.Output=splitJson.Replace("\"network.websocket_reachability\",\"status\":\"ok\"","\"network.websocket_reachability\",\"status\":\"warning\"");
        Check(ProviderDiagnostics.CodexBackgroundSplitDecision(structured)=="not an isolated HTTP/WebSocket split","fixed split decision explains refusal");
        Check(!ProviderDiagnostics.CodexBackgroundSplitRecheckEligible(structured),"split with unhealthy WebSocket refused");
        structured.Output=splitJson.Replace("\"schemaVersion\":1","\"schemaVersion\":2");
        Check(!ProviderDiagnostics.CodexBackgroundSplitRecheckEligible(structured),"unknown split schema refused");
        structured.Output=splitJson.Replace("\"overallStatus\":\"fail\"","\"overallStatus\":\"ok\"");
        Check(!ProviderDiagnostics.CodexBackgroundSplitRecheckEligible(structured),"inconsistent split overall status refused");
        structured.Output=splitJson.Replace("\"network.websocket_reachability\":{","\"other\":{\"id\":\"other\",\"status\":\"fail\"},\"network.websocket_reachability\":{");
        Check(!ProviderDiagnostics.CodexBackgroundSplitRecheckEligible(structured),"additional failed check refused");
        structured.Output=splitJson;structured.OutputComplete=false;
        Check(!ProviderDiagnostics.CodexBackgroundSplitRecheckEligible(structured),"incomplete split refused");
        structured.OutputComplete=true;structured.TimedOut=true;
        Check(!ProviderDiagnostics.CodexBackgroundSplitRecheckEligible(structured),"timed out split refused");
        structured.TimedOut=false;structured.ExitCode=2;
        Check(!ProviderDiagnostics.CodexBackgroundSplitRecheckEligible(structured),"unexpected exit refused");
        structured.Output=doctorJson;structured.ExitCode=0;
        structured.ExitCode=0;structured.Output=doctorJson.Replace("\"schemaVersion\":1","\"schemaVersion\":2");ProviderDiagnostics.CodexJsonSummary(structured,out confirmed);
        Check(!confirmed,"unknown structured schema refused");
        structured.Output=doctorJson;structured.OutputComplete=false;ProviderDiagnostics.CodexJsonSummary(structured,out confirmed);
        Check(!confirmed,"truncated structured output refused");
        structured.OutputComplete=true;
        structured.Output=doctorJson.Replace("\"status\":\"ok\"},","\"status\":\"fail\",\"details\":{\"error\":\"proxy authentication required HTTP 407\",\"secret\":\"never-export-this\"}},");
        string evidence=ProviderDiagnostics.CodexFailureEvidence(structured);
        Check(evidence.Contains("Possible proxy authentication failure"),"provider failure classified");
        Check(!evidence.Contains("never-export-this"),"provider failure secrets not exported");
        structured.Output=structured.Output.Replace("proxy authentication required HTTP 407","certificate validation failed");
        Check(ProviderDiagnostics.CodexFailureEvidence(structured).Contains("Possible TLS"),"TLS failure classified");
        Check(!ProviderDiagnostics.CodexTransientRetryEligible(structured),"TLS failure never retried automatically");
        structured.Output=structured.Output.Replace("certificate validation failed","connection reset");
        Check(ProviderDiagnostics.CodexTransientRetryEligible(structured),"transport-only failure eligible");
        structured.Output=structured.Output.Replace("connection reset","connection reset HTTP 403");
        Check(!ProviderDiagnostics.CodexTransientRetryEligible(structured),"mixed access denial and transport failure not eligible");
        structured.OutputComplete=false;
        Check(ProviderDiagnostics.CodexFailureEvidence(structured).Contains("incomplete"),"incomplete evidence refused");
        structured.OutputComplete=true;
        string warningJson=doctorJson.Replace("\"overallStatus\":\"ok\"","\"overallStatus\":\"warning\"").Replace("\"status\":\"ok\",\"details\"","\"status\":\"warning\",\"details\"");
        structured.Output=warningJson;
        Check(ProviderDiagnostics.CodexWebSocketWarningRetryEligible(structured),"isolated WebSocket warning permits one recheck");
        Check(ProviderDiagnostics.CodexSameRouteRetryEligible(structured),"CLI and Desktop share the same strict retry policy");
        structured.Output=warningJson.Replace("must-not-be-logged","HTTP 403");
        Check(!ProviderDiagnostics.CodexWebSocketWarningRetryEligible(structured),"WebSocket denial never retried");
        structured.Output=warningJson.Replace("must-not-be-logged","certificate validation failed");
        Check(!ProviderDiagnostics.CodexWebSocketWarningRetryEligible(structured),"WebSocket TLS rejection never retried");
        structured.Output=warningJson.Replace("\"status\":\"ok\"},","\"status\":\"fail\"},");
        Check(!ProviderDiagnostics.CodexWebSocketWarningRetryEligible(structured),"HTTP failure with warning refused");
        structured.Output=warningJson.Replace("\"schemaVersion\":1","\"schemaVersion\":2");
        Check(!ProviderDiagnostics.CodexWebSocketWarningRetryEligible(structured),"unknown warning schema refused");
        structured.Output=warningJson;structured.OutputComplete=false;
        Check(!ProviderDiagnostics.CodexWebSocketWarningRetryEligible(structured),"incomplete warning refused");
        structured.OutputComplete=true;structured.ExitCode=1;
        Check(!ProviderDiagnostics.CodexWebSocketWarningRetryEligible(structured),"failed diagnostic exit refused");
        var ca=new ProbeResult { ExitCode=0, OutputComplete=true, Output="{\"authMethod\":\"claude.ai\",\"email\":\"synthetic@example.invalid\"}" };
        Check(ProviderDiagnostics.ClaudeAuth(ca)==ClaudeAuthState.Configured,"Claude structured local auth");
        ca.StandardOutput="{\"authMethod\":\"claude.ai\",\"loggedIn\":false}";ca.Output="synthetic stderr";
        Check(ProviderDiagnostics.ClaudeAuth(ca)==ClaudeAuthState.SignedOut,"explicit logged-out flag overrides cached auth method");
        ca.StandardOutput=null;
        foreach(string method in new[]{"oauth_token","api_key","api_key_helper","third_party"})
        {
            ca.Output="{\"authMethod\":\""+method+"\"}";
            Check(ProviderDiagnostics.ClaudeAuth(ca)==ClaudeAuthState.Configured,"documented auth method");
        }
        ca.ExitCode=1;ca.Output="{\"authMethod\":\"none\"}";
        Check(ProviderDiagnostics.ClaudeAuth(ca)==ClaudeAuthState.SignedOut,"explicit signed out");
        ca.ExitCode=0;
        Check(ProviderDiagnostics.ClaudeAuth(ca)==ClaudeAuthState.Unknown,"inconsistent exit");
        ca.Output="";Check(ProviderDiagnostics.ClaudeAuth(ca)==ClaudeAuthState.Unknown,"empty success rejected");
        ca.Output="{broken";Check(ProviderDiagnostics.ClaudeAuth(ca)==ClaudeAuthState.Unknown,"malformed JSON rejected");
        ca.Output="{\"authMethod\":\"unknown\"}";Check(ProviderDiagnostics.ClaudeAuth(ca)==ClaudeAuthState.Unknown,"unknown auth method");
        ca.Output="{\"authMethod\":\"claude.ai\"}";ca.OutputComplete=false;
        Check(ProviderDiagnostics.ClaudeAuth(ca)==ClaudeAuthState.Unknown,"incomplete auth response rejected");
        ca.OutputComplete=true;ca.TimedOut=true;
        Check(ProviderDiagnostics.ClaudeAuth(ca)==ClaudeAuthState.Unknown,"timeout rejected");
        Console.WriteLine("PASS: " + count + " diagnostic-runner assertions");
        return 0;
    }
}
