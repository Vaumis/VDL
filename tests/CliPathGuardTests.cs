using System;
using System.Diagnostics;
using System.IO;
using VaumisDevLauncher;

internal static class CliPathGuardTests
{
    private static int assertions;
    private static void Check(bool value, string name)
    {
        if (!value) throw new InvalidOperationException(name);
        assertions++;
    }
    private static int Main()
    {
        string root = Path.Combine(Path.GetTempPath(), "vaumis-path-test-" + Guid.NewGuid().ToString("N"));
        string project = Path.Combine(root, "project");
        string nested = Path.Combine(project, "bin");
        string installed = Path.Combine(root, "installed tools");
        string special = Path.Combine(root, "percent%name");
        string previous = Environment.CurrentDirectory;
        try
        {
            foreach (string directory in new string[] { project, nested, installed, special }) Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(project, "codex.exe"), "");
            File.WriteAllText(Path.Combine(nested, "codex.exe"), "");
            File.WriteAllText(Path.Combine(installed, "codex.cmd"), "@echo off\r\necho VAUMIS_TEST_SHIM %1\r\nexit /b 0\r\n");
            File.WriteAllText(Path.Combine(special, "codex.cmd"), "");
            Environment.CurrentDirectory = project;
            string shim = Path.Combine(installed, "codex.cmd");
            Check(CliPathGuard.Resolve("codex", ".;bin;" + project + ";" + nested + ";" + installed, project) == shim, "project shadow ignored");
            Check(CliPathGuard.Resolve("codex", project + ";" + nested, project) == null, "no safe tool found");
            Check(CliPathGuard.Resolve("codex", @"C:relative;\\server\share;" + special, project) == null, "nonlocal and batch expansion rejected");
            Check(CliPathGuard.Resolve("claude", installed, project) == null, "no substitute tool");
            Check(CliPathGuard.Resolve("codex", null, project) == null, "empty PATH");
            Check(CliPathGuard.Resolve("codex", "\"" + installed + "\"", project) == shim, "quoted PATH entry");
            ProcessStartInfo p = CliPathGuard.Create(shim, "--version", false, project);
            Check(p.FileName == Path.Combine(Environment.SystemDirectory, "cmd.exe"), "absolute system shell");
            Check(p.Arguments == "/d /v:off /s /c \"\"" + shim + "\" --version\"", "correct batch quoting");
            Check(p.EnvironmentVariables["NoDefaultCurrentDirectoryInExePath"] == "1", "CWD lookup disabled");
            Check(!p.UseShellExecute && p.WorkingDirectory == project, "scope to child and working dir");
            Check(CliPathGuard.Create(shim, "", true, project).Arguments=="/d /v:off /s /c \"\""+shim+"\"\"", "interactive shell exits with official shim");
            p.RedirectStandardOutput = true;
            p.CreateNoWindow = true;
            using (Process child = Process.Start(p))
            {
                if (!child.WaitForExit(5000))
                {
                    child.Kill();
                    throw new InvalidOperationException("test shim timed out");
                }
                Check(child.ExitCode == 0 && child.StandardOutput.ReadToEnd().Trim() == "VAUMIS_TEST_SHIM --version", "real shim invocation succeeds");
            }
            Environment.CurrentDirectory = root;
            Check(CliPathGuard.Resolve("codex", installed, project) == shim, "launcher parent directory does not exclude installed child directory");
            Environment.CurrentDirectory = project;
            string exe = Path.Combine(installed, "codex.exe");
            File.WriteAllText(exe, "");
            Check(CliPathGuard.Resolve("codex", installed, project) == exe, "native preferred in same directory");
            Check(CliPathGuard.Create(exe, "--version", false, project).FileName == exe, "native no shell");
            bool rejected = false;
            try { CliPathGuard.Create(shim, "--version & whoami", false, project); } catch (ArgumentException) { rejected = true; }
            Check(rejected, "shell text rejected");
            rejected = false;
            try { CliPathGuard.Create(shim, "--version", true, project); } catch (ArgumentException) { rejected = true; }
            Check(rejected, "interactive arguments rejected");
            string home=Path.Combine(root,"home"), native=Path.Combine(home,@".local\bin");
            Directory.CreateDirectory(native);
            string claude=Path.Combine(native,"claude.exe");
            File.WriteAllText(claude,"synthetic");
            Check(CliPathGuard.ResolveInstalled("claude",project,null,home)==claude,"documented native install outside PATH");
            Check(CliPathGuard.ResolveInstalled("claude",project,native,home)==claude,"native install on PATH");
            Check(CliPathGuard.ResolveInstalled("claude",home,null,home)==null,"native fallback cannot resolve within excluded project");
            string local=Path.Combine(root,"local"),codexNative=Path.Combine(local,@"Programs\OpenAI\Codex\bin");
            Directory.CreateDirectory(codexNative);
            string portableClaude=Path.Combine(local,@"Microsoft\WinGet\Packages\Anthropic.ClaudeCode_Microsoft.Winget.Source_8wekyb3d8bbwe");
            Directory.CreateDirectory(portableClaude);
            string portableExe=Path.Combine(portableClaude,"claude.exe");
            File.WriteAllText(portableExe,"synthetic");
            Check(CliPathGuard.ResolveInstalled("claude",project,null,home,local)==portableExe,"WinGet portable Claude installation discovered without PATH alias");
            Check(CliPathGuard.ResolveInstalled("claude",local,null,home,local)==claude,"WinGet fallback excludes project");
            File.Delete(portableExe);
            string nativeCodex=Path.Combine(codexNative,"codex.exe");
            Check(CliPathGuard.ResolveInstalled("codex",project,null,home,local)==null,"no cross-tool substitution");
            File.WriteAllText(nativeCodex,"synthetic");
            Check(CliPathGuard.ResolveInstalled("codex",project,null,home,local)==nativeCodex,"official Windows standalone Codex path outside PATH");
            Check(CliPathGuard.ResolveInstalled("codex",local,null,home,local)==null,"native Codex fallback excludes project");
            Check(CliPathGuard.ResolveInstalled("codex",project,installed,home,local)==exe,"explicit PATH retains precedence");
            File.Delete(claude);
            Check(CliPathGuard.ResolveInstalled("claude",project,null,home)==null,"missing native install");
            string appData=Path.Combine(root,"appdata"),npm=Path.Combine(appData,"npm");
            Directory.CreateDirectory(npm);string npmShim=Path.Combine(npm,"codex.cmd");File.WriteAllText(npmShim,"synthetic");
            string merged=CliPathGuard.MergePaths(project+";"+nested,installed,installed,appData,project);
            Check(CliPathGuard.ResolveInstalled("codex",project,merged,home)==exe,"persisted machine PATH fallback");
            Check(merged.Split(';').Length==2,"deduplication and project exclusion");
            merged=CliPathGuard.MergePaths(null,null,null,appData,project);
            Check(CliPathGuard.ResolveInstalled("codex",project,merged,home)==npmShim,"standard npm user bin");
            Check(CliPathGuard.MergePaths(project,null,null,null,project)=="","no project search");
            Check(CliPathGuard.Create(exe,"--version",false,project,merged).EnvironmentVariables["PATH"]==merged,"child-only refreshed PATH");
            string before=Environment.GetEnvironmentVariable("PATH");
            CliPathGuard.CurrentSearchPath(before,project);
            Check(Environment.GetEnvironmentVariable("PATH")==before,"parent PATH unchanged");
            Console.WriteLine("PASS: " + assertions + " CLI-path assertions");
            return 0;
        }
        finally
        {
            Environment.CurrentDirectory = previous;
            Directory.Delete(root, true);
        }
    }
}
