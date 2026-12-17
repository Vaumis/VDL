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
        Check(DesktopActivation.ObserveProcess(0)=="unknown","zero process ID not evidence");
        Check(DesktopActivation.ObserveProcess(UInt32.MaxValue)=="unknown","out of range process ID rejected");
        using(var current=Process.GetCurrentProcess())
            Check(DesktopActivation.ObserveProcess((uint)current.Id)=="running; session not verified","process presence is not model readiness");
        string evidence=DesktopActivation.ClassifyDesktopLog("ERR_TUNNEL_CONNECTION_FAILED token=private-secret\nWebSocket handshake failed\nunexpected status 403");
        Check(evidence.Contains("proxy/tunnel")&&evidence.Contains("WebSocket transport")&&evidence.Contains("access denial"),"specific local error classes");
        Check(!evidence.Contains("private-secret"),"no raw Desktop log contents exported");
        Check(DesktopActivation.ClassifyDesktopLog("Codex app-server is not available").Contains("app-server handshake"),"actual app-server unavailable pattern");
        Check(DesktopActivation.ClassifyDesktopLog("unsupported feature enablement workspace_dependencies").Contains("feature mismatch"),"known Desktop app-server feature mismatch");

        Check(DesktopActivation.ClassifyDesktopLog("403 unrelated number")=="No classified recent Desktop error.","unrelated numeric data not an HTTP rejection");
        string root=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"vaumis-desktop-"+Guid.NewGuid().ToString("N"));
        try
        {
            DateTime now=DateTime.UtcNow;
            string directory=System.IO.Path.Combine(root,@"Packages\OpenAI.Codex_2p2nqsd0c76g0\LocalCache\Local\Codex\Logs",now.ToString("yyyy",System.Globalization.CultureInfo.InvariantCulture),now.ToString("MM",System.Globalization.CultureInfo.InvariantCulture),now.ToString("dd",System.Globalization.CultureInfo.InvariantCulture));
            System.IO.Directory.CreateDirectory(directory);
            string log=System.IO.Path.Combine(directory,"codex-desktop-fixture.log");
            System.IO.File.WriteAllText(log,"app-server handshake timed out; private-secret");
            System.IO.File.SetLastWriteTimeUtc(log,now);
            string emptyLog=System.IO.Path.Combine(directory,"codex-desktop-empty.log");
            System.IO.File.WriteAllText(emptyLog,"");
            System.IO.File.SetLastWriteTimeUtc(emptyLog,now.AddSeconds(1));
            evidence=DesktopActivation.RecentLogEvidence(root,now,System.Threading.CancellationToken.None);
            Check(evidence.Contains("app-server handshake")&&!evidence.Contains("private-secret"),"packaged Desktop log read only and sanitized");
            System.IO.File.SetLastWriteTimeUtc(log,now.AddHours(-2));
            Check(DesktopActivation.RecentLogEvidence(root,now,System.Threading.CancellationToken.None).Contains("No recent"),"old evidence excluded");
        }
        finally{if(System.IO.Directory.Exists(root))System.IO.Directory.Delete(root,true);}
        string audit=DesktopActivation.RuntimeAuditSummary(Report("VERSION=26.1021.3705.0\nBUNDLED_PRESENT\nOVERRIDE_USER\nprivate-path-or-token\nAUDIT_COMPLETE"));
        Check(audit.Contains("26.1021.3705.0")&&audit.Contains("bundled engine=present")&&audit.Contains("override=user"),"specific runtime audit evidence");
        Check(!audit.Contains("private-path-or-token"),"runtime audit never exports raw paths or values");
        Check(DesktopActivation.RuntimeAuditSummary(Report("VERSION=26.1021.3705.0\nOVERRIDE_USER")).Contains("inconclusive"),"partial runtime audit not trusted");
        Check(DesktopActivation.RuntimeAuditSummary(Report("BUNDLED_NOT_FOUND\nAUDIT_COMPLETE")).Contains("not observed"),"no override inferred without evidence");
        string encoded=DesktopActivation.RuntimeAudit().Arguments.Split(' ')[4];
        string script=System.Text.Encoding.Unicode.GetString(Convert.FromBase64String(encoded));
        Check(script.Contains("Get-AppxPackage")&&script.Contains("CODEX_CLI_PATH")&&!script.Contains("SetEnvironmentVariable")&&!script.Contains("Remove-Item"),"read-only runtime audit");
        Check(DesktopActivation.ClassifyDesktopLog("Desktop startup policy read failed attempt=1 phase=policy-read reason=protocol").Contains("startup protocol mismatch"),"specific Desktop startup protocol failure");
        var doctor=Report("{\"schemaVersion\":1,\"overallStatus\":\"ok\",\"checks\":{\"network.provider_reachability\":{\"id\":\"network.provider_reachability\",\"status\":\"ok\"},\"network.websocket_reachability\":{\"id\":\"network.websocket_reachability\",\"status\":\"ok\"}}}");
        string native=DesktopActivation.BundledDoctorSummary(doctor);
        Check(native.Contains("HTTP=ok; WebSocket=ok")&&native.Contains("not the running GUI session"),"bundled engine success never implies GUI connection");
        doctor.ExitCode=93;Check(DesktopActivation.BundledDoctorSummary(doctor).Contains("skipped"),"unverified runtime not executed");
        foreach(var info in new[]{DesktopActivation.BundledDoctor(),DesktopActivation.ClaudeDesktopIntegrity()})
            Check(info.EnvironmentVariables["PSModulePath"]==System.IO.Path.Combine(System.IO.Path.GetDirectoryName(info.FileName),"Modules"),
                "Desktop integrity commands use the protected Windows PowerShell module directory");
        var missingModule=new ProbeResult{ExitCode=1,OutputComplete=true,StandardOutput="",Output="CouldNotAutoloadMatchingModule private-secret"};
        string missing=DesktopActivation.BundledDoctorSummary(missingModule);
        Check(missing.Contains("could not load a required module")&&!missing.Contains("private-secret"),"module failure distinguished from outage without exporting raw output");
        missingModule.Output="";
        Check(DesktopActivation.BundledDoctorSummary(missingModule).Contains("returned no report; exit=1"),"empty report is separate from network or oversize");
        string nativeScript=System.Text.Encoding.Unicode.GetString(Convert.FromBase64String(DesktopActivation.BundledDoctor().Arguments.Split(' ')[4]));
        Check(nativeScript.Contains("Get-AuthenticodeSignature")&&nativeScript.Contains("WindowsApps")&&nativeScript.Contains("doctor --network-only --json")&&!nativeScript.Contains("CODEX_CLI_PATH"),"protected and signed bundled engine only");
        Check(nativeScript.Contains("VerifyContentIntegrityAsync")&&nativeScript.Contains("SignatureKind -ne 'Store'")&&nativeScript.Contains("IsDevelopmentMode")&&nativeScript.Contains("FindPackageForUser"),"unsigned member requires exact verified Store package");
        Check(nativeScript.IndexOf("Status -ne 'Valid' -and",StringComparison.Ordinal)<nativeScript.IndexOf("VerifyContentIntegrityAsync",StringComparison.Ordinal)&&nativeScript.Contains("Status -ne 'NotSigned'"),"invalid individual signatures rejected before package verification");
        Check(nativeScript.Contains("if (-not $individualTrusted)")&&nativeScript.Contains("VDL_TRUST_STORE")&&nativeScript.Contains("VDL_TRUST_INDIVIDUAL"),"valid differing signer or unsigned member requires independent package verification");
        Check(nativeScript.IndexOf("if (-not $task.Result)",StringComparison.Ordinal)<nativeScript.IndexOf("& $exe doctor",StringComparison.Ordinal),"integrity rejection precedes bundled invocation");
        foreach(string reason in new[]{"IDENTITY","API","TIMEOUT","INTEGRITY"})
        {
            var refusal=Report("VDL_SKIP_STORE_"+reason);refusal.ExitCode=93;
            Check(DesktopActivation.BundledDoctorSummary(refusal).Contains("skipped"),"Store validation failures remain closed");
        }
        // Parse the actual generated PowerShell command on Windows, without executing the package probe.
        string payload=Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(nativeScript));
        string parse="$s=[Text.Encoding]::Unicode.GetString([Convert]::FromBase64String('"+payload+"')); $tokens=$null; $errors=$null; [void][System.Management.Automation.Language.Parser]::ParseInput($s,[ref]$tokens,[ref]$errors); if($errors.Count -ne 0){ $errors | ForEach-Object { $_.Message }; exit 1 }; 'PARSE_OK'";
        var parseInfo=new ProcessStartInfo(DesktopActivation.BundledDoctor().FileName,"-NoLogo -NoProfile -NonInteractive -EncodedCommand "+Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(parse))){UseShellExecute=false,WorkingDirectory=Environment.SystemDirectory};
        var parsed=DiagnosticRunner.Run(parseInfo,15000,System.Threading.CancellationToken.None);
        Check(parsed.ExitCode==0&&parsed.OutputComplete&&!parsed.TimedOut&&(parsed.StandardOutput??parsed.Output).Trim()=="PARSE_OK","actual bundled diagnostic PowerShell syntax");
        Check(DesktopActivation.ClaudeDesktopInventoryStatus(Report("PRESENT"))=="package present; identity and Code access not verified","Claude presence is not entitlement or trust");
        Check(DesktopActivation.ClaudeDesktopInventoryStatus(Report("MISSING")).Contains("other installation types not checked"),"missing package does not exclude other installs");
        Check(DesktopActivation.ClaudeDesktopInventoryStatus(Report("UNHEALTHY"))=="registered package unhealthy","Claude package health");
        Check(DesktopActivation.ClaudeDesktopInventoryStatus(Report("PRESENT\nMISSING"))=="unknown","ambiguous Claude evidence rejected");
        var claudeReport=Report("PRESENT");claudeReport.TimedOut=true;
        Check(DesktopActivation.ClaudeDesktopInventoryStatus(claudeReport)=="unknown","Claude timeout fails closed");
        claudeReport=Report("PRESENT");claudeReport.OutputComplete=false;
        Check(DesktopActivation.ClaudeDesktopInventoryStatus(claudeReport)=="unknown","incomplete Claude inventory rejected");
        claudeReport=Report("PRESENT");claudeReport.ExitCode=1;
        Check(DesktopActivation.ClaudeDesktopInventoryStatus(claudeReport)=="unknown","failed Claude inventory rejected");
        claudeReport=Report("PRESENT");claudeReport.StandardOutput="MISSING";
        Check(DesktopActivation.ClaudeDesktopInventoryStatus(claudeReport).StartsWith("registered package not found"),"Claude inventory uses stdout");
        var claudeInventory=DesktopActivation.ClaudeDesktopInventory();
        string claudeScript=System.Text.Encoding.Unicode.GetString(Convert.FromBase64String(claudeInventory.Arguments.Split(' ')[4]));
        Check(!claudeInventory.UseShellExecute&&claudeScript.Contains("Get-AppxPackage -Name 'Claude'")&&!claudeScript.Contains("OpenAI.Codex")&&!claudeScript.Contains("Remove-AppxPackage"),"independent read-only Claude inventory");
        Check(DesktopActivation.SelectId(Report(id))==id&&!DesktopActivation.CanRequest("claude","System",id,true),"Codex identity and provider isolation retained");
        payload=Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(claudeScript));
        parse="$s=[Text.Encoding]::Unicode.GetString([Convert]::FromBase64String('"+payload+"')); $tokens=$null; $errors=$null; [void][System.Management.Automation.Language.Parser]::ParseInput($s,[ref]$tokens,[ref]$errors); if($errors.Count -ne 0){ exit 1 }; 'PARSE_OK'";
        parseInfo=new ProcessStartInfo(claudeInventory.FileName,"-NoLogo -NoProfile -NonInteractive -EncodedCommand "+Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(parse))){UseShellExecute=false,WorkingDirectory=Environment.SystemDirectory};
        parsed=DiagnosticRunner.Run(parseInfo,15000,System.Threading.CancellationToken.None);
        Check(parsed.ExitCode==0&&parsed.OutputComplete&&!parsed.TimedOut&&(parsed.StandardOutput??parsed.Output).Trim()=="PARSE_OK","Claude inventory PowerShell syntax");
        string claudeId="Claude_pzs8sxrjxfjjc!Claude";
        Check(DesktopActivation.SelectClaudeDesktopId(Report(claudeId))==claudeId,"single Claude registration");
        Check(DesktopActivation.SelectClaudeDesktopId(Report(claudeId+"\r\n"+claudeId.ToUpperInvariant()))==claudeId,"case insensitive duplicate");
        foreach(string invalid in new[]{id,"Claude_fake!App","Claude_pzs8sxrjxfjjc!","Claude_pzs8sxrjxfjjc!App;command",claudeId+"\nwarning",claudeId+"\nClaude_pzs8sxrjxfjjc!Other",""})
            Check(DesktopActivation.SelectClaudeDesktopId(Report(invalid))==null,"invalid or ambiguous Claude registration");
        Check(!DesktopActivation.IsSupportedId(claudeId)&&!DesktopActivation.IsClaudeDesktopId(id),"provider identity boundaries");
        var registration=Report(claudeId);registration.TimedOut=true;
        Check(DesktopActivation.SelectClaudeDesktopId(registration)==null,"Claude registration timeout");
        registration=Report(claudeId);registration.OutputComplete=false;
        Check(DesktopActivation.SelectClaudeDesktopId(registration)==null,"Claude registration truncated");
        registration=Report(claudeId);registration.ExitCode=92;
        Check(DesktopActivation.SelectClaudeDesktopId(registration)==null,"unsupported signature type");
        registration=Report(claudeId);registration.StandardOutput=id;
        Check(DesktopActivation.SelectClaudeDesktopId(registration)==null,"Claude identity uses actual stdout");
        var registrationInfo=DesktopActivation.ClaudeDesktopRegistration();
        string registrationScript=System.Text.Encoding.Unicode.GetString(Convert.FromBase64String(registrationInfo.Arguments.Split(' ')[4]));
        Check(registrationScript.Contains("Claude_pzs8sxrjxfjjc")&&registrationScript.Contains("IsDevelopmentMode")&&registrationScript.Contains("SignatureKind -notin @('Store','Developer','Enterprise')")&&registrationScript.Contains("Get-StartApps")&&!registrationScript.Contains("OpenAI.Codex"),"strict independent package registration");
        Check(!registrationScript.Contains("$primary")&&!registrationScript.Contains("VDL_CLAUDE_INTEGRITY_START_MENU_ID_MISMATCH"),"Claude registration discovery is independent from integrity-only manifest state");
        payload=Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(registrationScript));
        parse="$s=[Text.Encoding]::Unicode.GetString([Convert]::FromBase64String('"+payload+"')); $tokens=$null; $errors=$null; [void][System.Management.Automation.Language.Parser]::ParseInput($s,[ref]$tokens,[ref]$errors); if($errors.Count -ne 0){ exit 1 }; 'PARSE_OK'";
        parseInfo=new ProcessStartInfo(registrationInfo.FileName,"-NoLogo -NoProfile -NonInteractive -EncodedCommand "+Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(parse))){UseShellExecute=false,WorkingDirectory=Environment.SystemDirectory};
        parsed=DiagnosticRunner.Run(parseInfo,15000,System.Threading.CancellationToken.None);
        Check(parsed.ExitCode==0&&parsed.OutputComplete&&!parsed.TimedOut&&(parsed.StandardOutput??parsed.Output).Trim()=="PARSE_OK","Claude registration PowerShell syntax");
        var integrityInfo=DesktopActivation.ClaudeDesktopIntegrity();
        string integrityScript=System.Text.Encoding.Unicode.GetString(Convert.FromBase64String(integrityInfo.Arguments.Split(' ')[4]));
        Check(integrityScript.Contains("VerifyContentIntegrityAsync")&&integrityScript.Contains("FindPackageForUser")&&integrityScript.Contains("Claude_pzs8sxrjxfjjc")&&!integrityScript.Contains("OpenAI.Codex"),"Claude integrity checks exact provider");
        Check(integrityScript.Contains("$claudeApps")&&integrityScript.Contains("$primary.Executable")&&integrityScript.Contains("VDL_CLAUDE_INTEGRITY_PRIMARY_APP_AMBIGUOUS")&&!integrityScript.Contains("$apps.Count -ne 1"),"Claude manifest selects one primary Claude.exe without rejecting unrelated app entries");
        Check(integrityScript.Contains("$primary.Id")&&integrityScript.Contains("VDL_CLAUDE_INTEGRITY_START_MENU_ID_MISMATCH"),"Claude activation ID is bound to the verified manifest application");
        Check(integrityScript.Contains("SignatureKind -notin @('Store','Developer','Enterprise')")&&integrityScript.Contains("IsDevelopmentMode")&&integrityScript.Contains("VerifyIsOK")&&integrityScript.Contains("Get-AuthenticodeSignature")&&integrityScript.Contains("Anthropic, PBC")&&integrityScript.Contains("Status -ne 'Valid'"),"Claude integrity fails closed on untrusted package");
        Check(integrityScript.IndexOf("if (-not $task.Result)",StringComparison.Ordinal)>=0&&integrityScript.IndexOf("if (-not $task.Result)",StringComparison.Ordinal)<integrityScript.IndexOf("Get-StartApps",StringComparison.Ordinal)&&integrityScript.Contains("$current[0].PackageFullName -ne $p[0].PackageFullName"),"Claude integrity verified before registration and package rechecked");
        for(int code=91;code<=99;code++){var refused=Report(claudeId);refused.ExitCode=code;Check(DesktopActivation.SelectClaudeDesktopId(refused)==null,"failed integrity cannot authorize activation");}
        var integrityFailure=Report("VDL_CLAUDE_INTEGRITY_PRIMARY_APP_AMBIGUOUS");integrityFailure.ExitCode=97;
        Check(DesktopActivation.ClaudeDesktopIntegrityFailure(integrityFailure).Contains("exactly one Claude.exe"),"manifest ambiguity has a precise safe diagnostic");
        integrityFailure=Report("VDL_CLAUDE_INTEGRITY_PRIMARY_EXE_INVALID");integrityFailure.ExitCode=97;
        Check(DesktopActivation.ClaudeDesktopIntegrityFailure(integrityFailure).Contains("outside the registered package"),"package path rejection is classified");
        integrityFailure=Report("VDL_CLAUDE_INTEGRITY_START_MENU_ID_MISMATCH");integrityFailure.ExitCode=99;
        Check(DesktopActivation.ClaudeDesktopIntegrityFailure(integrityFailure).Contains("Start menu registration"),"manifest application and Start menu identity are bound");
        Check(DesktopActivation.ClaudeDesktopIntegrityFailure(Report(claudeId))==null,"verified Claude identity has no integrity failure");
        integrityFailure=Report("");integrityFailure.TimedOut=true;
        Check(DesktopActivation.ClaudeDesktopIntegrityFailure(integrityFailure).Contains("timed out"),"Claude integrity timeout is classified");
        integrityFailure=Report("");integrityFailure.OutputComplete=false;
        Check(DesktopActivation.ClaudeDesktopIntegrityFailure(integrityFailure).Contains("incomplete"),"Claude integrity truncated output is classified");
        payload=Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(integrityScript));
        parse="$s=[Text.Encoding]::Unicode.GetString([Convert]::FromBase64String('"+payload+"')); $tokens=$null; $errors=$null; [void][System.Management.Automation.Language.Parser]::ParseInput($s,[ref]$tokens,[ref]$errors); if($errors.Count -ne 0){ exit 1 }; 'PARSE_OK'";
        parseInfo=new ProcessStartInfo(integrityInfo.FileName,"-NoLogo -NoProfile -NonInteractive -EncodedCommand "+Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(parse))){UseShellExecute=false,WorkingDirectory=Environment.SystemDirectory};
        parsed=DiagnosticRunner.Run(parseInfo,15000,System.Threading.CancellationToken.None);
        Check(parsed.ExitCode==0&&parsed.OutputComplete&&!parsed.TimedOut&&(parsed.StandardOutput??parsed.Output).Trim()=="PARSE_OK","Claude integrity PowerShell syntax");
        bool crossRejected=false;
        try{DesktopActivation.RequestClaudeAsync(id,System.Threading.CancellationToken.None);}catch(ArgumentException){crossRejected=true;}
        Check(crossRejected,"Claude broker rejects Codex identity before contacting OS");
        crossRejected=false;
        try{DesktopActivation.RequestAsync(claudeId,System.Threading.CancellationToken.None);}catch(ArgumentException){crossRejected=true;}
        Check(crossRejected,"Codex broker rejects Claude identity before contacting OS");
        using(var cancelledClaude=new System.Threading.CancellationTokenSource())
        {
            cancelledClaude.Cancel();bool cancelledBeforeBroker=false;
            try{DesktopActivation.RequestClaudeAsync(claudeId,cancelledClaude.Token).GetAwaiter().GetResult();}catch(OperationCanceledException){cancelledBeforeBroker=true;}
            Check(cancelledBeforeBroker,"cancelled Claude request never contacts broker");
        }
        Check(DesktopActivation.MatchesRegisteredFamily(id,"OpenAI.Codex_2p2nqsd0c76g0"),"Codex process package matches");
        Check(DesktopActivation.MatchesRegisteredFamily(claudeId,"CLAUDE_PZS8SXRJXFJJC"),"Claude process package matches case independently");
        Check(!DesktopActivation.MatchesRegisteredFamily(id,"Claude_pzs8sxrjxfjjc")&&!DesktopActivation.MatchesRegisteredFamily(claudeId,"OpenAI.Codex_2p2nqsd0c76g0"),"cross-provider process identity rejected");
        Check(!DesktopActivation.MatchesRegisteredFamily("unregistered!App","unregistered")&&!DesktopActivation.MatchesRegisteredFamily(id,null),"unknown identity never matched");
        Check(DesktopActivation.ObserveRegisteredProcess(0,id)=="unknown"&&DesktopActivation.ObserveRegisteredProcess(UInt32.MaxValue,claudeId)=="unknown","invalid process identifier rejected");
        using(var self=Process.GetCurrentProcess())
        {
            // The test executable is not either registered Desktop application.
            foreach(string registeredId in new[]{id,claudeId})
                Check(!DesktopActivation.ObserveRegisteredProcess((uint)self.Id,registeredId).StartsWith("matching package"),"unrelated process never accepted as Desktop identity");
        }
        Console.WriteLine("PASS: "+count+" desktop-activation assertions");
        return 0;
    }
}
