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
        internal static ProcessStartInfo Discovery()
        {
            string powershell = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
            return new ProcessStartInfo(powershell,
                "-NoLogo -NoProfile -NonInteractive -Command \"Get-StartApps | Where-Object { $_.AppID -like 'OpenAI.Codex_2p2nqsd0c76g0!*' } | ForEach-Object { $_.AppID }\"")
            { UseShellExecute=false, WorkingDirectory=Environment.SystemDirectory };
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
        internal static uint Request(string id)
        {
            if (!IsSupportedId(id)) throw new ArgumentException("Unsupported package identity.");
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
