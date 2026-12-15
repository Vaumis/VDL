using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;

namespace VaumisDevLauncher
{
    // Only a local, signed desktop installation. No PATH search, shell, project or model credentials.
    internal sealed class OpenBotDesktop : IDisposable
    {
        internal const string Publisher = "SYNTHETIFY LABS SP\u00d3\u0141KA Z OGRANICZON\u0104 ODPOWIEDZIALNO\u015aCI\u0104";
        internal const string Catalog = WindowsCurlProbe.OpenRouterCatalog;
        internal const string Existing = "OpenBot is running. Quit it before changing its route.";
        internal const string Untrusted = "OpenBot publisher not verified.";
        internal const string Changed = "Network or power state changed. Recheck.";
        internal readonly RouteProfile Route;
        internal readonly string Failure;
        internal readonly HttpsProbe Network;
        private FileStream pinned;

        private OpenBotDesktop(string failure) { Failure = failure; }
        private OpenBotDesktop(FileStream file, RouteProfile route, HttpsProbe network)
        { pinned = file; Route = route; Network = network; }

        internal static string Executable
        {
            get
            {
                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (String.IsNullOrEmpty(local) || !Path.IsPathRooted(local)) throw new IOException();
                return Path.Combine(local, "Programs", "OpenBot", "OpenBot.exe");
            }
        }

        internal static bool Installed()
        {
            try { return File.Exists(Executable); }
            catch (IOException) { return false; }
        }

        private static bool Running()
        {
            Process[] found = Process.GetProcessesByName("OpenBot");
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

        internal static ProcessStartInfo LaunchInfo(RouteProfile route)
        {
            if (route == null) throw new ArgumentNullException("route");
            string path = Executable;
            var psi = new ProcessStartInfo(path) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(path) };
            foreach (string name in new[] { "ELECTRON_RUN_AS_NODE", "NODE_OPTIONS", "NODE_TLS_REJECT_UNAUTHORIZED",
                "SSLKEYLOGFILE", "ELECTRON_NO_ASAR", "ELECTRON_ENABLE_LOGGING" })
                psi.EnvironmentVariables.Remove(name);
            route.Apply(psi);
            return psi;
        }

        internal static bool CatalogReady(HttpsProbe result)
        { return result != null && result.ExitCode == 0 && result.Status == 200; }

        internal static OpenBotDesktop Check(string mode, string manual, bool catalog, RouteProfile expected, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (Running()) return new OpenBotDesktop(Existing);
            string path = Executable;
            if (!File.Exists(path)) return new OpenBotDesktop("Not installed");
            FileStream file = null;
            try
            {
                for (string current = path; current != null; current = Path.GetDirectoryName(current))
                    if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) return new OpenBotDesktop(Untrusted);
                file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                if (!CheckSignature(path, token)) return new OpenBotDesktop(Untrusted);
                var endpoints = catalog ? new[] { new Uri("https://openbot.run/"), new Uri(Catalog) } : new[] { new Uri("https://openbot.run/") };
                var route = RouteProfile.Select(mode, manual, endpoints);
                if (expected != null && !expected.SameRoute(route)) return new OpenBotDesktop(Changed);
                if (!route.CheckLocalListener(1500, token)) return new OpenBotDesktop("Selected local proxy is unavailable.");
                HttpsProbe probe = catalog ? route.Probe(endpoints[1], token) : null;
                token.ThrowIfCancellationRequested();
                if (catalog && !CatalogReady(probe))
                    return new OpenBotDesktop(null, null, probe);
                if (!route.SameRoute(RouteProfile.Select(mode, manual, endpoints))) return new OpenBotDesktop(Changed);
                var result = new OpenBotDesktop(file, route, probe);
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
                    if (Running()) return false;
                    token.ThrowIfCancellationRequested();
                    using (var child = Process.Start(LaunchInfo(Route)))
                        if (child == null) throw new InvalidOperationException();
                    return true;
                }
                finally { gate.ReleaseMutex(); }
            }
        }

        public void Dispose() { if (pinned != null) { pinned.Dispose(); pinned = null; } }
    }
}
