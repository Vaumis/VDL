using System;
using System.Diagnostics;
using System.IO;
using System.Collections.Generic;
using Microsoft.Win32;

namespace VaumisDevLauncher
{
    // PATH entries are user-controlled trust inputs. Never search the project/CWD.
    // This is a path-resolution guard, not a publisher/signature verifier.
    internal static class CliPathGuard
    {
        internal static string Resolve(string tool, string path, string excludedDirectory)
        {
            if (tool != "codex" && tool != "claude") throw new ArgumentException("Unsupported tool", "tool");
            if (String.IsNullOrEmpty(path)) return null;
            string excluded = NormalizeDirectory(excludedDirectory);
            string cwd = NormalizeDirectory(Environment.CurrentDirectory);
            foreach (string entry in path.Split(';'))
            {
                string dir = NormalizeDirectory(entry);
                if (dir == null || Within(dir, excluded) || String.Equals(dir, cwd, StringComparison.OrdinalIgnoreCase)) continue;
                foreach (string ext in new string[] { ".exe", ".cmd" })
                {
                    string candidate = Path.Combine(dir, tool + ext);
                    if (ext == ".cmd" && !SafeBatchPath(candidate)) continue;
                    if (File.Exists(candidate)) return candidate;
                }
            }
            return null;
        }

        // Merge only local, normalized directories. Do not mutate the parent environment.
        internal static string MergePaths(string process,string machine,string user,string appData,string project)
        {
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var result=new List<string>();
            string excluded=NormalizeDirectory(project),cwd=NormalizeDirectory(Environment.CurrentDirectory);
            string npm=NormalizeDirectory(appData);
            if(npm!=null)npm=Path.Combine(npm,"npm");
            foreach(string list in new[]{process,machine,user,npm})
            {
                if(String.IsNullOrEmpty(list))continue;
                foreach(string entry in list.Split(';'))
                {
                    string dir=NormalizeDirectory(entry);
                    if(dir==null||dir.IndexOf(';')>=0||Within(dir,excluded)||String.Equals(dir,cwd,StringComparison.OrdinalIgnoreCase)||!seen.Add(dir))continue;
                    result.Add(dir.TrimEnd('\\')+(dir.Length==3?"\\":""));
                }
            }
            return String.Join(";",result);
        }
        private static string ReadPath(RegistryKey hive,string subkey)
        {
            try
            {
                using(var key=hive.OpenSubKey(subkey,false))
                    return key==null?null:key.GetValue("Path") as string;
            }
            catch(System.Security.SecurityException){return null;}
            catch(UnauthorizedAccessException){return null;}
            catch(IOException){return null;}
        }
        internal static string CurrentSearchPath(string process,string project)
        {
            return MergePaths(process,ReadPath(Registry.LocalMachine,@"SYSTEM\CurrentControlSet\Control\Session Manager\Environment"),ReadPath(Registry.CurrentUser,@"Environment"),
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),project);
        }

        // Local installation discovery only. No installation, proxy changes or provider access.
        internal static string ResolveInstalled(string tool, string project, string path, string home)
        {
            return ResolveInstalled(tool,project,path,home,Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
        }
        internal static string ResolveInstalled(string tool,string project,string path,string home,string localAppData)
        {
            string found=Resolve(tool,path,project);
            // Preserve a selected PATH client; only use the exact known WinGet
            // package directory when no command is discoverable.
            if(found!=null)return found;
            if(tool=="claude")
            {
                string portable=ResolveClaudePortable(project,localAppData);
                if(portable!=null)return portable;
            }
            // Documented official standalone installer paths, never Desktop internals.
            string root=NormalizeDirectory(tool=="codex"?localAppData:home);
            if(root==null||root.IndexOf(';')>=0)return null;
            return Resolve(tool,Path.Combine(root,tool=="codex"?@"Programs\OpenAI\Codex\bin":@".local\bin"),project);
        }

        internal static string ResolveClaudePortable(string project,string localAppData)
        {
            string local=NormalizeDirectory(localAppData);
            if(local==null||local.IndexOf(';')>=0)return null;
            string portable=Resolve("claude",Path.Combine(local,@"Microsoft\WinGet\Packages\Anthropic.ClaudeCode_Microsoft.Winget.Source_8wekyb3d8bbwe"),project);
            return portable!=null&&String.Equals(Path.GetExtension(portable),".exe",StringComparison.OrdinalIgnoreCase)?portable:null;
        }

        private static string NormalizeDirectory(string raw)
        {
            if (String.IsNullOrWhiteSpace(raw)) return null;
            try
            {
                string p = Environment.ExpandEnvironmentVariables(raw.Trim().Trim('"'));
                // Fully qualified local drive only; reject relative, drive-relative and UNC.
                if (p.Length < 3 || !Char.IsLetter(p[0]) || p[1] != ':' ||
                    (p[2] != '\\' && p[2] != '/')) return null;
                return Path.GetFullPath(p).TrimEnd('\\', '/') + "\\";
            }
            catch (Exception ex)
            {
                if (ex is ArgumentException || ex is NotSupportedException || ex is IOException ||
                    ex is System.Security.SecurityException) return null;
                throw;
            }
        }

        private static bool Within(string path, string root)
        {
            return root != null && path.StartsWith(root, StringComparison.OrdinalIgnoreCase);
        }

        private static bool SafeBatchPath(string path)
        {
            return path.IndexOfAny(new char[] { '%', '!', '"', '\r', '\n', '&', '|', '<', '>', '^' }) < 0;
        }

        // Arguments are an exact allowlist of fixed diagnostics; never user shell text.
        internal static ProcessStartInfo Create(string executable, string command, bool interactive, string folder, string searchPath=null)
        {
            if (String.IsNullOrEmpty(executable) || !File.Exists(executable)) throw new FileNotFoundException("CLI not found");
            if (NormalizeDirectory(Path.GetDirectoryName(executable)) == null || !Path.GetFullPath(executable).Equals(executable, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Expected a fully qualified local CLI path");
            string filename = Path.GetFileName(executable).ToLowerInvariant();
            if (filename != "codex.exe" && filename != "claude.exe" && filename != "codex.cmd" && filename != "claude.cmd")
                throw new ArgumentException("Unexpected CLI filename");
            if (!Allowed(command, interactive)) throw new ArgumentException("Unsupported command");
            if (!Directory.Exists(folder)) throw new DirectoryNotFoundException("Working directory is missing");
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.UseShellExecute = false;
            psi.WorkingDirectory = folder;
            if (filename.EndsWith(".cmd", StringComparison.Ordinal))
            {
                if (!SafeBatchPath(executable)) throw new ArgumentException("Unsafe batch path");
                psi.FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe");
                // /c makes the console process lifetime follow the official shim, instead of leaving a misleading idle shell.
                psi.Arguments = "/d /v:off /s /c " +
                    "\"\"" + executable + "\"" + (command.Length == 0 ? "" : " " + command) + "\"";
            }
            else
            {
                psi.FileName = executable;
                psi.Arguments = command;
            }
            // Prevent cmd's implicit CWD lookup, including in npm shim fallback commands.
            psi.EnvironmentVariables["NoDefaultCurrentDirectoryInExePath"] = "1";
            if(searchPath!=null)psi.EnvironmentVariables["PATH"]=searchPath;
            return psi;
        }

        private static bool Allowed(string command, bool interactive)
        {
            if (interactive) return command == "";
            switch (command)
            {
                case "--version":
                case "login status":
                case "auth status":
                case "doctor --network-only --json":
                case "doctor --network-only --summary --no-color":
                case "doctor --summary":
                case "doctor":
                case "features list":
                case "features enable respect_system_proxy":
                case "features disable respect_system_proxy":
                    return true;
                default:
                    return false;
            }
        }
    }
}
