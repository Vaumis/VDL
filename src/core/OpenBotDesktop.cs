using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;

namespace VaumisDevLauncher
{
    // Only a local, signed desktop installation. No PATH search, shell, project or model credentials.
    internal enum OpenBotCheckStep { FindInstallation, VerifyPublisher, SelectRoute, CheckProxy, ProbeNetwork, ConfirmRoute, Complete }
    internal sealed class OpenBotDesktop : IDisposable
    {
        internal const string Publisher = "SYNTHETIFY LABS SP\u00d3\u0141KA Z OGRANICZON\u0104 ODPOWIEDZIALNO\u015aCI\u0104";
        internal const string Catalog = WindowsCurlProbe.OpenRouterCatalog;
        internal const string Existing = "OpenBot is running. Quit it before changing its route.";
        internal const string Untrusted = "OpenBot publisher not verified.";
        internal const string Changed = "Network or power state changed. Recheck.";
        internal readonly RouteProfile Route, RetryRoute;
        internal readonly string Failure;
        internal readonly HttpsProbe Network;
        private FileStream pinned;
        private readonly string verifiedPath;

        private OpenBotDesktop(string failure,RouteProfile retryRoute=null,HttpsProbe network=null)
        { Failure=failure; RetryRoute=retryRoute; Network=network; }
        private OpenBotDesktop(FileStream file, RouteProfile route, HttpsProbe network,string path)
        { pinned = file; Route = route; Network = network; verifiedPath=path; }

        internal static string Executable
        {
            get
            {
                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (String.IsNullOrEmpty(local) || !Path.IsPathRooted(local)) throw new IOException();
                return Path.Combine(local, "Programs", "OpenBot", "OpenBot.exe");
            }
        }

        internal static string SelectExecutable(string path)
        {
            if(String.IsNullOrEmpty(path))return Executable;
            if(path.Length>2048 || path.Length<4 || !Char.IsLetter(path[0]) || path[1]!=':' ||
                path[2]!='\\' || path.IndexOf(':',2)>=0 || path.IndexOf('\0')>=0)
                throw new ArgumentException("Select a local OpenBot executable.");
            string full=Path.GetFullPath(path);
            if(!String.Equals(Path.GetExtension(full),".exe",StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Select a local OpenBot executable.");
            return full;
        }
        internal static bool IsOpenBotProduct(string name)
        { return String.Equals(name,"OpenBot",StringComparison.OrdinalIgnoreCase); }

        internal static bool Installed()
        {
            try { return File.Exists(Executable); }
            catch (IOException) { return false; }
        }

        internal static bool TryObserve(string pathOverride,out bool running)
        {
            running=false;
            try{running=Running(SelectExecutable(pathOverride));return true;}
            catch(ArgumentException){return false;}
            catch(InvalidOperationException){return false;}
            catch(System.ComponentModel.Win32Exception){return false;}
            catch(IOException){return false;}
            catch(UnauthorizedAccessException){return false;}
        }

        private static bool Running(string path)
        {
            string name=Path.GetFileNameWithoutExtension(path);
            return RunningName("OpenBot")||(!String.Equals(name,"OpenBot",StringComparison.OrdinalIgnoreCase)&&RunningName(name));
        }

        private static bool RunningName(string name)
        {
            Process[] found = Process.GetProcessesByName(name);
            try
            {
                int session;
                using (Process self = Process.GetCurrentProcess()) session = self.SessionId;
                foreach (Process app in found)
                    if (!app.HasExited && app.SessionId == session) return true;
                return false;
            }
            finally { foreach (Process app in found) app.Dispose(); }
        }

        internal static bool Trusted(ProbeResult result)
        {
            if (result == null || result.TimedOut || !result.OutputComplete || result.ExitCode != 0) return false;
            string encoded = (result.StandardOutput ?? "").Trim();
            return encoded == Convert.ToBase64String(Encoding.UTF8.GetBytes("SYNTHETIFY LABS")) ||
                encoded == Convert.ToBase64String(Encoding.UTF8.GetBytes(Publisher));
        }

        private static bool CheckSignature(string path, CancellationToken token)
        {
            // Fixed code and a literal path supplied separately. Limit module resolution to Windows.
            const string script =
                "$ErrorActionPreference='Stop';" +
                "$s=Microsoft.PowerShell.Security\\Get-AuthenticodeSignature -LiteralPath $env:VDL_VERIFY_FILE;" +
                "if($s.Status -ne 'Valid' -or !$s.SignerCertificate){exit 1};" +
                "$n=$s.SignerCertificate.GetNameInfo([System.Security.Cryptography.X509Certificates.X509NameType]::SimpleName,$false);" +
                "[Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($n))";
            string root = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0");
            var psi = new ProcessStartInfo(Path.Combine(root, "powershell.exe"),
                "-NoLogo -NoProfile -NonInteractive -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(script)))
                { UseShellExecute = false, WorkingDirectory = Environment.SystemDirectory };
            psi.EnvironmentVariables["VDL_VERIFY_FILE"] = path;
            psi.EnvironmentVariables["PSModulePath"] = Path.Combine(root, "Modules");
            return Trusted(DiagnosticRunner.Run(psi, 20000, token));
        }

        internal static ProcessStartInfo LaunchInfo(RouteProfile route, string pathOverride=null)
        {
            if (route == null) throw new ArgumentNullException("route");
            string path = SelectExecutable(pathOverride);
            var psi = new ProcessStartInfo(path) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(path) };
            foreach (string name in new[] { "ELECTRON_RUN_AS_NODE", "NODE_OPTIONS", "NODE_TLS_REJECT_UNAUTHORIZED",
                "SSLKEYLOGFILE", "ELECTRON_NO_ASAR", "ELECTRON_ENABLE_LOGGING", "NODE_USE_ENV_PROXY" })
                psi.EnvironmentVariables.Remove(name);
            route.Apply(psi);
            // OpenBot uses Node fetch for Custom model discovery. Only opt this
            // child into its selected proxy; local RPC stays on the route bypass list.
            if (!route.IsDirect) psi.EnvironmentVariables["NODE_USE_ENV_PROXY"] = "1";
            return psi;
        }

        internal static bool CatalogReady(HttpsProbe result)
        { return result != null && result.ExitCode == 0 && result.Status == 200; }

        internal static bool ServiceReady(HttpsProbe result)
        {return result!=null&&result.ExitCode==0&&result.Status>=200&&result.Status<400;}

        // Background checks prove only reachability, not a running process or model access.
        // Revalidate the Windows-selected route without starting or changing the running app.
        internal static HttpsProbe RefreshServiceNetwork(string mode,string manual,RouteProfile expected,bool recovering,CancellationToken token,out RouteProfile checkedRoute)
        {
            checkedRoute=null;
            token.ThrowIfCancellationRequested();
            var endpoints=new[]{new Uri("https://openbot.run/"),new Uri(Catalog)};
            RouteProfile route;
            try{route=RouteProfile.Select(mode,manual,endpoints);}
            catch(InvalidOperationException){return null;}
            if(expected==null||(!expected.SameRoute(route)&&(!recovering||!expected.CanRevalidateResolvedRoute(mode,route))))return null;
            if(!route.CheckLocalListener(1500,token))return new HttpsProbe(0,0,7,"Selected local proxy is unavailable.");
            var result=route.Probe(endpoints[0],token);
            token.ThrowIfCancellationRequested();
            try{if(!route.SameRoute(RouteProfile.Select(mode,manual,endpoints)))return null;}
            catch(InvalidOperationException){return null;}
            checkedRoute=route;
            return result;
        }

        internal static OpenBotDesktop Check(string mode, string manual, bool catalog, RouteProfile expected, CancellationToken token, string pathOverride=null,bool readOnlyWhileRunning=false,bool verifyService=false,IProgress<OpenBotCheckStep> progress=null,bool resumedConnectionCheck=false)
        {
            token.ThrowIfCancellationRequested();
            if(progress!=null)progress.Report(OpenBotCheckStep.FindInstallation);
            string path = SelectExecutable(pathOverride);
            if (!readOnlyWhileRunning&&Running(path)) return new OpenBotDesktop(Existing);
            if (!File.Exists(path)) return new OpenBotDesktop("Not installed");
            FileStream file = null;
            try
            {
                for (string current = path; current != null; current = Path.GetDirectoryName(current))
                    if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) return new OpenBotDesktop(Untrusted);
                if(progress!=null)progress.Report(OpenBotCheckStep.VerifyPublisher);
                file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                if (!CheckSignature(path, token)) return new OpenBotDesktop(Untrusted);
                if(!IsOpenBotProduct(FileVersionInfo.GetVersionInfo(path).ProductName))return new OpenBotDesktop("Signed executable is not identified as OpenBot.");
                if(progress!=null)progress.Report(OpenBotCheckStep.SelectRoute);
                // The checkbox controls the GET, not which configured routes are resolved.
                var endpoints = new[] { new Uri("https://openbot.run/"), new Uri(Catalog) };
                RouteProfile route;
                try { route = RouteProfile.Select(mode, manual, endpoints); }
                catch (InvalidOperationException)
                {
                    if(mode!="System")throw;
                    return new OpenBotDesktop("OpenBot system route is unavailable or mixed.");
                }
                if(resumedConnectionCheck&&!route.CanResumeInterruptedCheck(mode))
                    return new OpenBotDesktop(RouteProfile.InterruptedRouteNeedsConfirmation);
                if (expected != null && !expected.SameRoute(route)) return new OpenBotDesktop(Changed);
                if(progress!=null)progress.Report(OpenBotCheckStep.CheckProxy);
                if (!route.CheckLocalListener(1500, token)) return new OpenBotDesktop("Selected local proxy is unavailable.",verifyService&&!catalog?route:null);
                if((catalog||verifyService)&&progress!=null)progress.Report(OpenBotCheckStep.ProbeNetwork);
                HttpsProbe probe = catalog ? route.Probe(endpoints[1], token) : verifyService?route.Probe(endpoints[0],token):null;
                token.ThrowIfCancellationRequested();
                if ((catalog && !CatalogReady(probe)) || (verifyService && !catalog && !ServiceReady(probe)))
                    return new OpenBotDesktop(null,verifyService&&!catalog&&probe.MayObserveSameRoute?route:null,probe);
                if(progress!=null)progress.Report(OpenBotCheckStep.ConfirmRoute);
                if (!route.SameRoute(RouteProfile.Select(mode, manual, endpoints))) return new OpenBotDesktop(Changed);
                var result = new OpenBotDesktop(file, route, probe,path);
                file = null;
                return result;
            }
            finally { if (file != null) file.Dispose(); }
        }

        // Called only on an explicit Open, after rechecking the installation and route.
        internal bool Start(CancellationToken token)
        {
            if (pinned == null || Route == null) throw new InvalidOperationException();
            using (var gate = new Mutex(false, @"Local\VAUMIS.VDL.OpenBot.Launch"))
            {
                try { if (!gate.WaitOne(0)) return false; }
                catch (AbandonedMutexException) { }
                try
                {
                    if (Running(verifiedPath)) return false;
                    token.ThrowIfCancellationRequested();
                    using (var child = Process.Start(LaunchInfo(Route,verifiedPath)))
                        if (child == null) throw new InvalidOperationException();
                    return true;
                }
                finally { gate.ReleaseMutex(); }
            }
        }

        public void Dispose() { if (pinned != null) { pinned.Dispose(); pinned = null; } }
    }
}
