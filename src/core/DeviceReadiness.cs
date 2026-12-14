using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace VaumisDevLauncher
{
    internal static class DeviceReadiness
    {
        internal static string BuildNumber()
        {
            // .NET Framework OSVersion can be affected by compatibility manifests.
            try
            {
                using(var key=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion",false))
                {
                    string value=key==null?null:key.GetValue("CurrentBuildNumber") as string;
                    int number;
                    if(Int32.TryParse(value,out number)&&number>0)return number.ToString(System.Globalization.CultureInfo.InvariantCulture);
                }
            }
            catch(System.Security.SecurityException){}
            catch(UnauthorizedAccessException){}
            return "Unknown";
        }
        internal static string Sha256(string path)
        {
            using(var sha=SHA256.Create())
            using(var file=File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(file)).Replace("-","").ToLowerInvariant();
        }
        internal static string DesktopState(ProbeResult result)
        {
            if(result==null||result.TimedOut||!result.OutputComplete||result.ExitCode!=0)return "Unknown";
            if(String.IsNullOrWhiteSpace(result.Output))return "Not found";
            return DesktopActivation.SelectId(result)!=null?"Found":"Unknown";
        }
        internal static string Format(Version version,string hash,string build,bool x64,bool codex,bool claude,string desktop,PackageChannel channel)
        {
            var b=new StringBuilder();
            b.AppendLine("VAUMIS Dev Launcher | Local device readiness");
            b.AppendLine("Version: "+version.ToString());
            b.AppendLine("Executable SHA-256: "+hash);
            b.AppendLine("Windows build: "+build);
            b.AppendLine("64-bit Windows: "+(x64?"Yes":"No"));
            b.AppendLine("Distribution: "+channel.ToString());
            b.AppendLine("Codex CLI: "+(codex?"Found":"Not found in supported locations"));
            b.AppendLine("Claude Code: "+(claude?"Found":"Not found in supported locations"));
            b.AppendLine("Codex Desktop registration: "+desktop);
            b.AppendLine("Publisher signature: Not evaluated by this report");
            b.AppendLine("Integrity: Compare SHA-256 with independently verified build evidence");
            b.AppendLine("Live service access: Not tested by this report");
            b.AppendLine("No credentials, account identifiers, project paths or proxy addresses included.");
            return b.ToString();
        }
        internal static string Inspect(string executable,string project,string path,string home,PackageChannel channel,CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            path=CliPathGuard.CurrentSearchPath(path,project);
            bool codex=CliPathGuard.ResolveInstalled("codex",project,path,home)!=null;
            bool claude=CliPathGuard.ResolveInstalled("claude",project,path,home)!=null;
            string desktop="Unknown";
            try
            {
                desktop=DesktopState(DiagnosticRunner.Run(DesktopActivation.Discovery(),15000,token));
            }
            catch(OperationCanceledException){throw;}
            catch(Exception){desktop="Unknown";}
            token.ThrowIfCancellationRequested();
            string hash=Sha256(executable);
            token.ThrowIfCancellationRequested();
            return Format(typeof(DeviceReadiness).Assembly.GetName().Version,hash,BuildNumber(),Environment.Is64BitOperatingSystem,codex,claude,desktop,channel);
        }
    }
}
