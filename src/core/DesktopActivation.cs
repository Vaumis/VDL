using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace VaumisDevLauncher
{
    internal static class DesktopActivation
    {
        // Supported Store package family; updates may change the application ID.
        // Discover the registered ID rather than guessing it or running a WindowsApps path.
        private static readonly Regex Id = new Regex(@"\AOpenAI\.Codex_2p2nqsd0c76g0![A-Za-z0-9][A-Za-z0-9._-]{0,127}\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        internal static bool IsSupportedId(string value) { return value != null && Id.IsMatch(value); }
        internal static string SelectId(ProbeResult result)
        {
            if (result == null || result.TimedOut || !result.OutputComplete || result.ExitCode != 0) return null;
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string line in result.Output.Split(new char[] {'\r','\n'}, StringSplitOptions.RemoveEmptyEntries))
            {
                string candidate = line.Trim();
                if (candidate.Length == 0) continue;
                if (!IsSupportedId(candidate)) return null;
                ids.Add(candidate);
            }
            if (ids.Count != 1) return null;
            foreach (string id in ids) return id;
            return null;
        }
        internal static bool CanRequest(string selectedTool, string mode, string id, bool fresh)
        {
            // The Windows app activation broker does NOT promise child proxy inheritance.
            // Never use this path for a manually scoped HTTP proxy.
            return fresh && selectedTool == "codex" && (mode == "Direct" || mode == "System") && IsSupportedId(id);
        }
        internal static string PackageHealth(ProbeResult result)
        {
            if(result==null||result.TimedOut||!result.OutputComplete||result.ExitCode!=0)return "unknown";
            string value=(result.StandardOutput??result.Output??"").Trim();
            switch(value){case "OK":return "ok";case "MISSING":return "missing";case "UNHEALTHY":return "unhealthy";default:return "unknown";}
        }
        internal static ProcessStartInfo HealthCheck()
        {
            string powershell=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
            return new ProcessStartInfo(powershell,
                "-NoLogo -NoProfile -NonInteractive -Command \"$ErrorActionPreference='Stop'; $p=@(Get-AppxPackage -Name 'OpenAI.Codex' | Where-Object { $_.PackageFamilyName -eq 'OpenAI.Codex_2p2nqsd0c76g0' }); if ($p.Count -eq 0) { 'MISSING' } elseif ($p.Count -eq 1) { if ([string]$p[0].Status -eq 'Ok') { 'OK' } else { 'UNHEALTHY' } } else { 'UNKNOWN' }\"")
            {UseShellExecute=false,WorkingDirectory=Environment.SystemDirectory};
        }
        // Independent Claude Desktop inventory; package presence is not publisher
        // trust, Code entitlement, authenticated connectivity or process ownership.
        // Observed MSIX family, separate from Codex. Registration is not proof
        // of content integrity, entitlement, or process ownership.
        private static readonly Regex ClaudeId=new Regex(@"\AClaude_pzs8sxrjxfjjc![A-Za-z0-9][A-Za-z0-9._-]{0,127}\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        internal static bool IsClaudeDesktopId(string value){return value!=null&&ClaudeId.IsMatch(value);}
        internal static string SelectClaudeDesktopId(ProbeResult result)
        {
            if(result==null||result.TimedOut||!result.OutputComplete||result.ExitCode!=0)return null;
            var ids=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(string raw in (result.StandardOutput??result.Output??"").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries))
            {
                string id=raw.Trim();
                if(id.Length==0)continue;
                if(!IsClaudeDesktopId(id))return null;
                ids.Add(id);
            }
            if(ids.Count!=1)return null;
            foreach(string id in ids)return id;
            return null;
        }
        internal static ProcessStartInfo ClaudeDesktopRegistration()
        {
            const string script="$ErrorActionPreference='Stop'; $p=@(Get-AppxPackage -Name 'Claude' | Where-Object { $_.PackageFamilyName -eq 'Claude_pzs8sxrjxfjjc' }); if ($p.Count -ne 1 -or [string]$p[0].Status -ne 'Ok' -or $p[0].IsDevelopmentMode) { exit 91 }; if ([string]$p[0].SignatureKind -notin @('Store','Developer','Enterprise')) { exit 92 }; Get-StartApps | Where-Object { $_.AppID -like 'Claude_pzs8sxrjxfjjc!*' } | ForEach-Object { $_.AppID }";
            return EncodedPowerShell(script);
        }
        // Verify exact Windows package identity and integrity; non-Store packages also require a valid Anthropic-signed registered executable.
        // Return only registration evidence, never account data or filesystem paths.
        internal static ProcessStartInfo ClaudeDesktopIntegrity()
        {
            const string script="$ErrorActionPreference='Stop'; $p=@(Get-AppxPackage -Name 'Claude' | Where-Object { $_.PackageFamilyName -eq 'Claude_pzs8sxrjxfjjc' }); if ($p.Count -ne 1 -or [string]$p[0].Status -ne 'Ok' -or $p[0].IsDevelopmentMode -or [string]$p[0].SignatureKind -notin @('Store','Developer','Enterprise')) { exit 91 }; try { Add-Type -AssemblyName System.Runtime.WindowsRuntime; $manager=[Activator]::CreateInstance([Windows.Management.Deployment.PackageManager,Windows.Management.Deployment,ContentType=WindowsRuntime]); $package=$manager.FindPackageForUser('',[string]$p[0].PackageFullName); if ($null -eq $package -or [string]$package.SignatureKind -ne [string]$p[0].SignatureKind -or $package.IsDevelopmentMode -or $package.Id.FamilyName -ne 'Claude_pzs8sxrjxfjjc' -or $package.Id.FullName -ne $p[0].PackageFullName -or -not $package.Status.VerifyIsOK() -or -not [string]::Equals($package.InstalledLocation.Path,$p[0].InstallLocation,[StringComparison]::OrdinalIgnoreCase)) { exit 92 }; if ([string]$p[0].SignatureKind -ne 'Store') { $manifest=Get-AppxPackageManifest -Package $p[0].PackageFullName; $apps=@($manifest.Package.Applications.Application | Where-Object { $_.Id -and $_.Executable }); $claudeApps=@($apps | Where-Object { [IO.Path]::GetFileName([string]$_.Executable) -ieq 'claude.exe' }); if ($claudeApps.Count -ne 1) { [Console]::Error.WriteLine('VDL_CLAUDE_INTEGRITY_PRIMARY_APP_AMBIGUOUS'); exit 97 }; $primary=$claudeApps[0]; $root=[IO.Path]::GetFullPath($p[0].InstallLocation).TrimEnd([char]92)+[char]92; $exe=[IO.Path]::GetFullPath((Join-Path $root ([string]$primary.Executable))); if (-not $exe.StartsWith($root,[StringComparison]::OrdinalIgnoreCase) -or [IO.Path]::GetFileName($exe) -ine 'claude.exe' -or -not (Test-Path -LiteralPath $exe -PathType Leaf)) { [Console]::Error.WriteLine('VDL_CLAUDE_INTEGRITY_PRIMARY_EXE_INVALID'); exit 97 }; $sig=Get-AuthenticodeSignature -LiteralPath $exe; if ([string]$sig.Status -ne 'Valid' -or $null -eq $sig.SignerCertificate -or $sig.SignerCertificate.GetNameInfo([System.Security.Cryptography.X509Certificates.X509NameType]::SimpleName,$false) -notin @('Anthropic, PBC','Anthropic PBC')) { exit 98 }; if ($package.Id.Publisher -ne $p[0].Publisher) { exit 98 } }; $operation=$package.VerifyContentIntegrityAsync(); $methods=@([System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object { $_.Name -eq 'AsTask' -and $_.IsGenericMethodDefinition -and $_.GetGenericArguments().Length -eq 1 -and $_.GetParameters().Length -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq ('IAsyncOperation'+[char]96+'1') }); if ($methods.Count -ne 1) { exit 93 }; $task=$methods[0].MakeGenericMethod([bool]).Invoke($null,@($operation)); if (-not $task.Wait(20000)) { exit 94 }; if (-not $task.Result) { exit 95 } } catch { exit 93 }; $current=@(Get-AppxPackage -Name 'Claude' | Where-Object { $_.PackageFamilyName -eq 'Claude_pzs8sxrjxfjjc' }); if ($current.Count -ne 1 -or $current[0].PackageFullName -ne $p[0].PackageFullName -or [string]$current[0].Status -ne 'Ok' -or $current[0].IsDevelopmentMode -or [string]$current[0].SignatureKind -ne [string]$p[0].SignatureKind) { exit 96 }; $appId=$null; if ([string]$p[0].SignatureKind -ne 'Store') { $appId=[string]$p[0].PackageFamilyName+'!'+[string]$primary.Id; $start=@(Get-StartApps | Where-Object { $_.AppID -eq $appId }) } else { $start=@(Get-StartApps | Where-Object { $_.AppID -like 'Claude_pzs8sxrjxfjjc!*' }) }; if ($start.Count -ne 1) { [Console]::Error.WriteLine('VDL_CLAUDE_INTEGRITY_START_MENU_ID_MISMATCH'); exit 99 }; $start[0].AppID";
            return EncodedPowerShell(script);
        }
        internal static string ClaudeDesktopIntegrityFailure(ProbeResult result)
        {
            if(result==null)return "integrity probe unavailable";
            if(result.TimedOut)return "integrity probe timed out";
            if(!result.OutputComplete)return "integrity probe output incomplete";
            string output=result.Output??"";
            if(output.IndexOf("VDL_CLAUDE_INTEGRITY_PRIMARY_APP_AMBIGUOUS",StringComparison.Ordinal)>=0)return "manifest does not expose exactly one Claude.exe application entry";
            if(output.IndexOf("VDL_CLAUDE_INTEGRITY_PRIMARY_EXE_INVALID",StringComparison.Ordinal)>=0)return "Claude.exe is missing or its path is outside the registered package";
            if(output.IndexOf("VDL_CLAUDE_INTEGRITY_START_MENU_ID_MISMATCH",StringComparison.Ordinal)>=0)return "verified manifest application does not match one Start menu registration";
            if(result.ExitCode==0)return SelectClaudeDesktopId(result)==null?"integrity probe returned no unique supported Start menu application ID":null;
            switch(result.ExitCode)
            {
                case 91:return "registered package status, development mode, or signature type is unsupported";
                case 92:return "package identity or installed location did not match";
                case 93:return "Windows package verification API failed";
                case 94:return "package content integrity check timed out";
                case 95:return "Windows package content integrity verification failed";
                case 96:return "package changed during verification";
                case 97:return "package manifest does not expose one safe Claude.exe entry";
                case 98:return "Anthropic executable signature or package publisher verification failed";
                case 99:return "verified application ID is not uniquely registered";
                default:return "integrity probe failed (exit "+result.ExitCode+")";
            }
        }
        internal static ProcessStartInfo ClaudeDesktopInventory()
        {
            const string script="$ErrorActionPreference='Stop'; $p=@(Get-AppxPackage -Name 'Claude' | Where-Object { $_.Name -eq 'Claude' }); if ($p.Count -eq 0) { 'MISSING' } elseif ($p.Count -eq 1) { if ([string]$p[0].Status -eq 'Ok') { 'PRESENT' } else { 'UNHEALTHY' } } else { 'UNKNOWN' }";
            return EncodedPowerShell(script);
        }
        internal static string ClaudeDesktopInventoryStatus(ProbeResult result)
        {
            if(result==null||result.TimedOut||!result.OutputComplete||result.ExitCode!=0)return "unknown";
            switch((result.StandardOutput??result.Output??"").Trim())
            {
                case "PRESENT":return "package present; identity and Code access not verified";
                case "MISSING":return "registered package not found; other installation types not checked";
                case "UNHEALTHY":return "registered package unhealthy";
                default:return "unknown";
            }
        }
        internal static ProcessStartInfo Discovery()
        {
            string powershell = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
            return new ProcessStartInfo(powershell,
                "-NoLogo -NoProfile -NonInteractive -Command \"Get-StartApps | Where-Object { $_.AppID -like 'OpenAI.Codex_2p2nqsd0c76g0!*' } | ForEach-Object { $_.AppID }\"")
            { UseShellExecute=false, WorkingDirectory=Environment.SystemDirectory };
        }
        // Audit the registered package and override presence without reading account files
        // or writing environment variables. A nonempty override is a lead, not proof.
        internal static ProcessStartInfo RuntimeAudit()
        {
            const string script="$ErrorActionPreference='Stop'; $p=@(Get-AppxPackage -Name 'OpenAI.Codex' | Where-Object { $_.PackageFamilyName -eq 'OpenAI.Codex_2p2nqsd0c76g0' }); if ($p.Count -ne 1) { 'PACKAGE_UNKNOWN'; exit 0 }; if ([string]$p[0].Status -ne 'Ok') { 'PACKAGE_UNKNOWN'; exit 0 }; $v=[string]$p[0].Version; if ($v -match '^[0-9]+\\.[0-9]+\\.[0-9]+\\.[0-9]+$') { 'VERSION='+$v }; $exe=Join-Path $p[0].InstallLocation 'app\\resources\\codex.exe'; if (Test-Path -LiteralPath $exe -PathType Leaf) { 'BUNDLED_PRESENT' } else { 'BUNDLED_NOT_FOUND' }; foreach ($scope in @('Process','User','Machine')) { if (-not [string]::IsNullOrWhiteSpace([Environment]::GetEnvironmentVariable('CODEX_CLI_PATH',$scope))) { 'OVERRIDE_'+$scope.ToUpperInvariant() } }; 'AUDIT_COMPLETE'";
            return EncodedPowerShell(script);
        }
        // Probe only a protected registered OpenAI runtime with valid individual signature
        // or verified Microsoft Store package identity and content integrity for a valid
        // signature with a different signer name, or a member without its own signature.
        // Never run an external override, change the package, or reuse its output as a GUI session result.
        internal static ProcessStartInfo BundledDoctor()
        {
            const string script="$ErrorActionPreference='Stop'; $p=@(Get-AppxPackage -Name 'OpenAI.Codex' | Where-Object { $_.PackageFamilyName -eq 'OpenAI.Codex_2p2nqsd0c76g0' }); if ($p.Count -ne 1 -or [string]$p[0].Status -ne 'Ok') { 'VDL_SKIP_PACKAGE'; exit 91 }; $root=[IO.Path]::GetFullPath($p[0].InstallLocation); $protected=[IO.Path]::GetFullPath((Join-Path $env:ProgramFiles 'WindowsApps'))+[IO.Path]::DirectorySeparatorChar; if (-not $root.StartsWith($protected,[StringComparison]::OrdinalIgnoreCase)) { 'VDL_SKIP_LOCATION'; exit 91 }; $exe=Join-Path $root 'app\\resources\\codex.exe'; if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) { 'VDL_SKIP_BINARY'; exit 92 }; foreach ($item in @($exe,(Split-Path -LiteralPath $exe),(Join-Path $root 'app'),$root)) { if ((Get-Item -LiteralPath $item -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) { 'VDL_SKIP_REDIRECT'; exit 93 } }; $sig=Get-AuthenticodeSignature -LiteralPath $exe; if ($sig.Status -ne 'Valid' -and $sig.Status -ne 'NotSigned') { 'VDL_SKIP_SIGNATURE_'+[string]$sig.Status; exit 93 }; $individualTrusted=($sig.Status -eq 'Valid' -and $null -ne $sig.SignerCertificate -and $sig.SignerCertificate.Subject -match '(?i)(^|,\\s*)(CN|O)=OpenAI(,|\\s|$)'); if (-not $individualTrusted) { try { Add-Type -AssemblyName System.Runtime.WindowsRuntime; $manager=[Activator]::CreateInstance([Windows.Management.Deployment.PackageManager,Windows.Management.Deployment,ContentType=WindowsRuntime]); $package=$manager.FindPackageForUser('',[string]$p[0].PackageFullName); if ($null -eq $package -or [string]$package.SignatureKind -ne 'Store' -or $package.IsDevelopmentMode -or $package.Id.FamilyName -ne 'OpenAI.Codex_2p2nqsd0c76g0' -or $package.Id.FullName -ne $p[0].PackageFullName -or -not $package.Status.VerifyIsOK() -or -not [string]::Equals($package.InstalledLocation.Path,$root,[StringComparison]::OrdinalIgnoreCase)) { 'VDL_SKIP_STORE_IDENTITY'; exit 93 }; $operation=$package.VerifyContentIntegrityAsync(); $methods=@([System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object { $_.Name -eq 'AsTask' -and $_.IsGenericMethodDefinition -and $_.GetGenericArguments().Length -eq 1 -and $_.GetParameters().Length -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq ('IAsyncOperation'+[char]96+'1') }); if ($methods.Count -ne 1) { 'VDL_SKIP_STORE_API'; exit 93 }; $task=$methods[0].MakeGenericMethod([bool]).Invoke($null,@($operation)); if (-not $task.Wait(20000)) { 'VDL_SKIP_STORE_TIMEOUT'; exit 93 }; if (-not $task.Result) { 'VDL_SKIP_STORE_INTEGRITY'; exit 93 } } catch { 'VDL_SKIP_STORE_API'; exit 93 } }; if ($individualTrusted) { [Console]::Error.WriteLine('VDL_TRUST_INDIVIDUAL') } else { [Console]::Error.WriteLine('VDL_TRUST_STORE') }; & $exe doctor --network-only --json; exit $LASTEXITCODE";
            return EncodedPowerShell(script);
        }
        internal static string BundledDoctorSummary(ProbeResult result)
        {
            if(result==null)return "Bundled Desktop diagnostic unavailable.";
            if(result.TimedOut)return "Bundled Desktop diagnostic timed out.";
            if(result.ExitCode==91||result.ExitCode==92||result.ExitCode==93)
            {
                string reason=(result.StandardOutput??result.Output??"").Trim();
                switch(reason)
                {
                    case "VDL_SKIP_PACKAGE":return "Bundled Desktop diagnostic skipped: registered package unavailable or unhealthy.";
                    case "VDL_SKIP_LOCATION":return "Bundled Desktop diagnostic skipped: installation location outside supported protected path.";
                    case "VDL_SKIP_BINARY":return "Bundled Desktop diagnostic skipped: bundled binary missing.";
                    case "VDL_SKIP_REDIRECT":return "Bundled Desktop diagnostic skipped: redirected path detected.";
                    case "VDL_SKIP_SIGNATURE_NotSigned":return "Bundled Desktop diagnostic skipped: individual binary has no Authenticode signature.";
                    case "VDL_SKIP_SIGNATURE_NotTrusted":return "Bundled Desktop diagnostic skipped: individual binary signature not trusted.";
                    case "VDL_SKIP_SIGNATURE_HashMismatch":return "Bundled Desktop diagnostic skipped: signature hash mismatch.";
                    case "VDL_SKIP_SIGNATURE_UnknownError":return "Bundled Desktop diagnostic skipped: signature verification returned an unknown error.";
                    case "VDL_SKIP_SIGNATURE_NotSupportedFileFormat":return "Bundled Desktop diagnostic skipped: unsupported signature file format.";
                    case "VDL_SKIP_SIGNATURE_Incompatible":return "Bundled Desktop diagnostic skipped: incompatible signature.";
                    case "VDL_SKIP_STORE_IDENTITY":return "Bundled Desktop diagnostic skipped: Store package identity or status not verified.";
                    case "VDL_SKIP_STORE_API":return "Bundled Desktop diagnostic skipped: Windows package integrity API unavailable.";
                    case "VDL_SKIP_STORE_TIMEOUT":return "Bundled Desktop diagnostic skipped: Windows package integrity check timed out.";
                    case "VDL_SKIP_STORE_INTEGRITY":return "Bundled Desktop diagnostic skipped: Windows package integrity check failed.";
                    case "VDL_SKIP_PUBLISHER":return "Bundled Desktop diagnostic skipped: signer identity did not match the allowlist.";
                    default:return "Bundled Desktop diagnostic skipped: verification reason unavailable.";
                }
            }
            if(result.OutputComplete&&String.IsNullOrWhiteSpace(result.StandardOutput??result.Output))
            {
                if((result.Output??"").IndexOf("CouldNotAutoloadMatchingModule",StringComparison.OrdinalIgnoreCase)>=0)
                    return "Bundled Desktop diagnostic failed: Windows PowerShell could not load a required module.";
                return "Bundled Desktop diagnostic returned no report; exit="+result.ExitCode+". Desktop session not verified.";
            }
            bool confirmed;
            string summary=ProviderDiagnostics.CodexJsonSummary(result,out confirmed);
            return "Bundled Desktop engine, explicit configured Windows route: "+summary+". Separate probe, not the running GUI session."+(confirmed?"":" "+ProviderDiagnostics.CodexFailureEvidence(result));
        }
        private static ProcessStartInfo EncodedPowerShell(string script)
        {
            string powershell=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
            var info=new ProcessStartInfo(powershell,"-NoLogo -NoProfile -NonInteractive -EncodedCommand "+Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script))){UseShellExecute=false,WorkingDirectory=Environment.SystemDirectory};
            // Windows PowerShell must load its own built-in Appx/Security modules.
            // A PowerShell 7 or IDE parent may have an incompatible PSModulePath.
            info.EnvironmentVariables["PSModulePath"]=Path.Combine(Path.GetDirectoryName(powershell),"Modules");
            return info;
        }
        internal static string RuntimeAuditSummary(ProbeResult result)
        {
            if(result==null||result.TimedOut||!result.OutputComplete||result.ExitCode!=0)return "Desktop runtime audit unavailable.";
            string version="unknown",bundled="unknown";
            var scopes=new List<string>();
            bool complete=false;
            foreach(string raw in (result.StandardOutput??result.Output??"").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries))
            {
                string line=raw.Trim();
                if(line=="AUDIT_COMPLETE")complete=true;
                else if(line=="BUNDLED_PRESENT")bundled="present";
                else if(line=="BUNDLED_NOT_FOUND")bundled="not found at known package location";
                else if(Regex.IsMatch(line,@"\AVERSION=[0-9]{1,9}(\.[0-9]{1,9}){3}\z"))version=line.Substring(8);
                else if(line=="OVERRIDE_PROCESS"||line=="OVERRIDE_USER"||line=="OVERRIDE_MACHINE")scopes.Add(line.Substring(9).ToLowerInvariant());
            }
            if(!complete)return "Desktop runtime audit inconclusive.";
            return "Desktop package version="+version+"; bundled engine="+bundled+"; external CODEX_CLI_PATH override="+(scopes.Count==0?"not observed":String.Join(", ",scopes.ToArray()))+". No configuration changed.";
        }
        [ComImport, Guid("2E941141-7F97-4756-BA1D-9DECDE894A3D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IApplicationActivationManager
        {
            [PreserveSig] int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string appUserModelId,
                [MarshalAs(UnmanagedType.LPWStr)] string arguments, uint options, out uint processId);
        }
        internal static System.Threading.Tasks.Task<uint> RequestAsync(string id,System.Threading.CancellationToken token)
        {
            if(!IsSupportedId(id))throw new ArgumentException("Unsupported package identity.");
            var completion=new System.Threading.Tasks.TaskCompletionSource<uint>(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously);
            var worker=new System.Threading.Thread(delegate()
            {
                try
                {
                    token.ThrowIfCancellationRequested();
                    // Once the OS broker receives the request it cannot be recalled.
                    completion.TrySetResult(Request(id));
                }
                catch(OperationCanceledException){completion.TrySetCanceled();}
                catch(Exception ex){completion.TrySetException(ex);}
            });
            worker.IsBackground=true;worker.SetApartmentState(System.Threading.ApartmentState.STA);worker.Start();
            return completion.Task;
        }
        [DllImport("kernel32.dll",SetLastError=true)]
        private static extern IntPtr OpenProcess(uint desiredAccess,bool inherit,uint processId);
        [DllImport("kernel32.dll",SetLastError=true)]
        private static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll",SetLastError=true)]
        private static extern uint WaitForSingleObject(IntPtr handle,uint milliseconds);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        private static extern int GetPackageFamilyName(IntPtr process,ref uint length,System.Text.StringBuilder familyName);

        internal static bool MatchesRegisteredFamily(string id,string family)
        {
            if(!IsSupportedId(id)&&!IsClaudeDesktopId(id))return false;
            return String.Equals(id.Substring(0,id.IndexOf('!')),family,StringComparison.OrdinalIgnoreCase);
        }
        // Broker PID is an observation hint, NOT ownership. Inspect package identity
        // through a query-only process handle, never request termination rights.
        internal static string ObserveRegisteredProcess(uint pid,string id)
        {
            if(pid==0||pid>Int32.MaxValue||(!IsSupportedId(id)&&!IsClaudeDesktopId(id)))return "unknown";
            IntPtr handle=IntPtr.Zero;
            try
            {
                // SYNCHRONIZE | PROCESS_QUERY_LIMITED_INFORMATION
                handle=OpenProcess(0x00101000,false,pid);
                if(handle==IntPtr.Zero)return "unknown";
                if(WaitForSingleObject(handle,0)!=258)return "unknown";
                uint length=0;
                if(GetPackageFamilyName(handle,ref length,null)!=122||length==0||length>256)return "package identity unavailable";
                var family=new System.Text.StringBuilder((int)length);
                if(GetPackageFamilyName(handle,ref length,family)!=0)return "package identity unavailable";
                if(!MatchesRegisteredFamily(id,family.ToString()))return "package identity mismatch";
                if(WaitForSingleObject(handle,0)!=258)return "unknown";
                return "matching package process observed; ownership and connectivity not verified";
            }
            catch(Exception){return "unknown";}
            finally{if(handle!=IntPtr.Zero)CloseHandle(handle);}
        }
        internal static string ObserveProcess(uint processId)
        {
            if(processId==0||processId>Int32.MaxValue)return "unknown";
            try
            {
                using(var process=Process.GetProcessById((int)processId))
                    return process.HasExited?"not running":"running; session not verified";
            }
            catch(ArgumentException){return "not running";}
            catch(InvalidOperationException){return "unknown";}
            catch(System.ComponentModel.Win32Exception){return "unknown";}
            catch(System.Security.SecurityException){return "unknown";}
        }
        // Local read-only, bounded evidence. Do not copy raw Desktop logs or
        // interpret old log lines as a current authenticated model session.
        internal static string ClassifyDesktopLog(string text)
        {
            if(String.IsNullOrEmpty(text)||text.Length>65536)return "No classified recent Desktop error.";
            var categories=new List<string>();
            if(Regex.IsMatch(text,@"(?i)\bERR_(PROXY_CONNECTION_FAILED|TUNNEL_CONNECTION_FAILED|PROXY_AUTH_REQUESTED)\b"))categories.Add("proxy/tunnel");
            if(Regex.IsMatch(text,@"(?i)\bERR_CERT_[A-Z_]+\b|certificate verify failed|certificate validation failed"))categories.Add("TLS certificate");
            if(Regex.IsMatch(text,@"(?i)\bERR_NAME_NOT_RESOLVED\b|failed to resolve host"))categories.Add("DNS");
            if(Regex.IsMatch(text,@"(?im)\bwebsocket\b[^\r\n]{0,200}\b(?:timed out|timeout|connection reset|handshake failed)\b"))categories.Add("WebSocket transport");
            if(Regex.IsMatch(text,@"(?im)\bapp[- ]server\b[^\r\n]{0,200}\b(?:handshake timed out|handshake timeout|failed to connect|stale or unreachable|is not available)\b"))categories.Add("app-server handshake");
            if(Regex.IsMatch(text,@"(?im)\bunsupported feature enablement\b[^\r\n]{0,200}\bworkspace_dependencies\b"))categories.Add("Desktop/app-server feature mismatch");
            if(Regex.IsMatch(text,@"(?im)\bstartup policy read failed\b[^\r\n]{0,250}\breason=protocol\b"))categories.Add("Desktop startup protocol mismatch");
            if(Regex.IsMatch(text,@"(?i)\b(?:HTTP(?:/[0-9.]+)?|unexpected status(?: code)?)\s*[:=]?\s*401\b"))categories.Add("authentication rejection");
            if(Regex.IsMatch(text,@"(?i)\b(?:HTTP(?:/[0-9.]+)?|unexpected status(?: code)?)\s*[:=]?\s*403\b"))categories.Add("access denial");
            if(Regex.IsMatch(text,@"(?i)\b(?:HTTP(?:/[0-9.]+)?|unexpected status(?: code)?)\s*[:=]?\s*429\b"))categories.Add("rate limit");
            return categories.Count==0?"No classified recent Desktop error.":"Possible recent Desktop error categories: "+String.Join("; ",categories.ToArray())+". Review in the official client; not proof of current failure.";
        }
        private static bool NoRedirectedAncestors(string path)
        {
            for(string current=Path.GetFullPath(path);!String.IsNullOrEmpty(current);current=Path.GetDirectoryName(current))
            {
                if((File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0)return false;
            }
            return true;
        }
        internal static string RecentLogEvidence(string localAppData,DateTime utcNow,System.Threading.CancellationToken token)
        {
            if(String.IsNullOrWhiteSpace(localAppData)||!Path.IsPathRooted(localAppData))return "Desktop log location unavailable.";
            try
            {
                string latest=null;DateTime written=DateTime.MinValue;
                string[] roots={Path.Combine(localAppData,@"Codex\Logs"),Path.Combine(localAppData,@"Packages\OpenAI.Codex_2p2nqsd0c76g0\LocalCache\Local\Codex\Logs")};
                foreach(string root in roots)
                foreach(DateTime day in new[]{utcNow.Date,utcNow.Date.AddDays(-1)})
                {
                    token.ThrowIfCancellationRequested();
                    string directory=Path.Combine(root,day.ToString("yyyy",System.Globalization.CultureInfo.InvariantCulture),day.ToString("MM",System.Globalization.CultureInfo.InvariantCulture),day.ToString("dd",System.Globalization.CultureInfo.InvariantCulture));
                    if(!Directory.Exists(directory)||!NoRedirectedAncestors(directory))continue;
                    int count=0;
                    foreach(string file in Directory.EnumerateFiles(directory,"codex-desktop-*.log",SearchOption.TopDirectoryOnly))
                    {
                        token.ThrowIfCancellationRequested();
                        if(++count>128)return "Desktop log scan limit reached; no cause inferred.";
                        if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)continue;
                        // A newer zero-byte log can mask an earlier useful log in this session.
                        if(new FileInfo(file).Length==0)continue;
                        DateTime stamp=File.GetLastWriteTimeUtc(file);
                        if(stamp>=utcNow.AddMinutes(-15)&&stamp<=utcNow.AddMinutes(1)&&stamp>written){latest=file;written=stamp;}
                    }
                }
                if(latest==null)return "No recent Desktop application log found in supported locations.";
                if(!NoRedirectedAncestors(latest))return "Desktop log location redirected; no log read.";
                using(var stream=new FileStream(latest,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
                {
                    int length=(int)Math.Min(65536,stream.Length);
                    stream.Seek(-length,SeekOrigin.End);
                    byte[] data=new byte[length];int offset=0;
                    while(offset<length)
                    {
                        token.ThrowIfCancellationRequested();
                        int n=stream.Read(data,offset,length-offset);if(n==0)break;offset+=n;
                    }
                    return ClassifyDesktopLog(System.Text.Encoding.UTF8.GetString(data,0,offset));
                }
            }
            catch(IOException){return "Desktop log unavailable; no cause inferred.";}
            catch(UnauthorizedAccessException){return "Desktop log access unavailable; no cause inferred.";}
            catch(System.Security.SecurityException){return "Desktop log access unavailable; no cause inferred.";}
            catch(ArgumentException){return "Desktop log location unavailable.";}
        }
        internal static uint Request(string id)
        {
            if (!IsSupportedId(id)) throw new ArgumentException("Unsupported package identity.");
            return RequestRegisteredApplication(id);
        }
        // Only the distinct Claude registration is accepted here. The caller must
        // independently confirm fresh package integrity before requesting activation.
        internal static System.Threading.Tasks.Task<uint> RequestClaudeAsync(string id,System.Threading.CancellationToken token)
        {
            if(!IsClaudeDesktopId(id))throw new ArgumentException("Unsupported Claude package identity.");
            var completion=new System.Threading.Tasks.TaskCompletionSource<uint>(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously);
            var worker=new System.Threading.Thread(delegate()
            {
                try
                {
                    token.ThrowIfCancellationRequested();
                    completion.TrySetResult(RequestRegisteredApplication(id));
                }
                catch(OperationCanceledException){completion.TrySetCanceled();}
                catch(Exception ex){completion.TrySetException(ex);}
            });
            worker.IsBackground=true;worker.SetApartmentState(System.Threading.ApartmentState.STA);worker.Start();
            return completion.Task;
        }
        private static uint RequestRegisteredApplication(string id)
        {
            Type type = Type.GetTypeFromCLSID(new Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C"), true);
            object instance = Activator.CreateInstance(type);
            try
            {
                uint pid;
                int hr = ((IApplicationActivationManager)instance).ActivateApplication(id, null, 0, out pid);
                if (hr < 0) Marshal.ThrowExceptionForHR(hr);
                return pid;
            }
            finally { if (Marshal.IsComObject(instance)) Marshal.ReleaseComObject(instance); }
        }
    }
}
