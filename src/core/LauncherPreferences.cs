using System;
using System.IO;
using System.Text;

namespace VaumisDevLauncher
{
    internal sealed class LauncherPreferences
    {
        internal readonly string Tool, Mode, Proxy, Project, Theme, Language;
        internal readonly bool AutoUpdates;
        private const int MaxBytes = 16384;
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        internal LauncherPreferences(string tool, string mode, string proxy, string project, string theme, string language="en", bool autoUpdates=true)
        {
            if(!UiLanguage.Supported(language))throw new ArgumentException("Invalid language.");
            Language=language;AutoUpdates=autoUpdates;
            if (tool != "Codex CLI" && tool != "Claude Code") throw new ArgumentException("Invalid tool.");
            if (mode != "System" && mode != "Manual" && mode != "Direct") throw new ArgumentException("Invalid route mode.");
            if (theme != "Dark" && theme != "Light") throw new ArgumentException("Invalid theme.");
            if (project == null || project.Length > 2048 || project.IndexOfAny(new[] {'\0','\r','\n'}) >= 0)
                throw new ArgumentException("Invalid project path.");
            Tool = tool; Mode = mode; Theme = theme; Project = project;
            // Do not retain unused proxy values, userinfo, query strings, or arbitrary CLI settings.
            Proxy = mode == "Manual" ? RouteProfile.ParseProxy(proxy).AbsoluteUri : "";
            if (Proxy.Length > 512) throw new ArgumentException("Proxy address too long.");
        }
        private static string Encode(string value) { return Convert.ToBase64String(Utf8.GetBytes(value)); }
        private static string Decode(string value) { return Utf8.GetString(Convert.FromBase64String(value)); }
        internal string Serialize()
        {
            return String.Join("\n", new[] {"VAUMIS-PREFERENCES-2", Encode(Tool), Encode(Mode), Encode(Proxy), Encode(Project), Encode(Theme), Encode(Language), AutoUpdates?"1":"0"});
        }
        internal static LauncherPreferences Parse(string text)
        {
            if (text == null || text.Length > MaxBytes) throw new FormatException("Invalid preferences size.");
            string[] lines = text.Split('\n');
            if(lines.Length==6&&lines[0]=="VAUMIS-PREFERENCES-1")
                return new LauncherPreferences(Decode(lines[1]),Decode(lines[2]),Decode(lines[3]),Decode(lines[4]),Decode(lines[5]));
            if(lines.Length!=8||lines[0]!="VAUMIS-PREFERENCES-2"||(lines[7]!="1"&&lines[7]!="0"))throw new FormatException("Unsupported preferences format.");
            return new LauncherPreferences(Decode(lines[1]),Decode(lines[2]),Decode(lines[3]),Decode(lines[4]),Decode(lines[5]),Decode(lines[6]),lines[7]=="1");
        }
        internal static string DefaultPath()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VAUMIS", "DevLauncher", "preferences.v1");
        }
        internal static LauncherPreferences Load(string file)
        {
            if (!File.Exists(file)) return null;
            // Bound actual reads, not only the initial reported size.
            using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (stream.Length > MaxBytes) throw new FormatException("Preferences too large.");
                byte[] bytes = new byte[MaxBytes+1];
                int n = 0, count;
                while (n < bytes.Length && (count = stream.Read(bytes, n, bytes.Length-n)) != 0) n += count;
                if (n > MaxBytes) throw new FormatException("Preferences too large.");
                return Parse(Utf8.GetString(bytes, 0, n));
            }
        }
        internal void Save(string file)
        {
            string target = Path.GetFullPath(file);
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            string temp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                byte[] bytes = Utf8.GetBytes(Serialize());
                if (bytes.Length > MaxBytes) throw new FormatException("Preferences too large.");
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                { stream.Write(bytes, 0, bytes.Length); stream.Flush(true); }
                if (File.Exists(target)) File.Replace(temp, target, null);
                else File.Move(temp, target);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        internal static void Forget(string file) { File.Delete(file); }
    }

    internal sealed class OpenBotRoutePreferences
    {
        internal readonly string Mode,Proxy,ExecutableOverride;
        internal OpenBotRoutePreferences(string mode,string proxy,string path="")
        {
            if(mode!="Manual"&&mode!="System")throw new ArgumentException("Invalid OpenBot route mode.");
            Mode=mode;Proxy=mode=="Manual"?RouteProfile.ParseProxy(proxy).AbsoluteUri:"";
            ExecutableOverride=String.IsNullOrEmpty(path)?"":OpenBotDesktop.SelectExecutable(path);
            if(Proxy.Length>512)throw new ArgumentException("Proxy address too long.");
        }
        internal static string DefaultPath(){return Path.Combine(Path.GetDirectoryName(LauncherPreferences.DefaultPath()),"openbot-route.v1");}
        internal void Save(string path){new LauncherPreferences("Codex CLI",Mode,Proxy,ExecutableOverride,"Light","en",false).Save(path);}
        internal static OpenBotRoutePreferences Load(string path)
        {
            if(!File.Exists(path))return null;
            string text;
            using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                var bytes=new byte[8193];
                int n=0,k;
                while(n<bytes.Length&&(k=file.Read(bytes,n,bytes.Length-n))>0)n+=k;
                if(n>8192)throw new FormatException("Invalid OpenBot route preferences size.");
                text=new UTF8Encoding(false,true).GetString(bytes,0,n);
            }
            // Only the separate profile can translate the historical OpenBot sentinel.
            const string legacy="VAUMIS-PREFERENCES-2\nT3BlbkJvdA==\n";
            const string compatible="VAUMIS-PREFERENCES-2\nQ29kZXggQ0xJ\n";
            if(text.StartsWith(legacy,StringComparison.Ordinal))text=compatible+text.Substring(legacy.Length);
            if(!text.StartsWith(compatible,StringComparison.Ordinal))throw new FormatException("Invalid OpenBot route preferences.");
            var p=LauncherPreferences.Parse(text);
            if(p.AutoUpdates||p.Theme!="Light"||p.Language!="en")throw new FormatException("Invalid OpenBot route preferences.");
            return new OpenBotRoutePreferences(p.Mode,p.Proxy,p.Project);
        }
    }

    internal sealed class AppearancePreferences
    {
        internal readonly string Theme,Language;
        internal readonly bool AutoUpdates;
        internal AppearancePreferences(string theme,string language,bool autoUpdates)
        {
            if(theme!="Dark"&&theme!="Light")throw new ArgumentException("Invalid theme.");
            if(!UiLanguage.Supported(language))throw new ArgumentException("Invalid language.");
            Theme=theme;Language=language;AutoUpdates=autoUpdates;
        }
        internal static string DefaultPath(){return Path.Combine(Path.GetDirectoryName(LauncherPreferences.DefaultPath()),"appearance.v1");}
        // Reuse bounded, atomic persistence without saving any actual network/project fields.
        internal void Save(string path){new LauncherPreferences("Codex CLI","Direct","","",Theme,Language,AutoUpdates).Save(path);}
        internal static void SaveLanguage(string path,string language,string fallbackTheme,bool fallbackAutoUpdates)
        {
            var prior=Load(path);
            new AppearancePreferences(prior==null?fallbackTheme:prior.Theme,language,
                prior==null?fallbackAutoUpdates:prior.AutoUpdates).Save(path);
        }
        internal static AppearancePreferences Load(string path)
        {
            var p=LauncherPreferences.Load(path);return p==null?null:new AppearancePreferences(p.Theme,p.Language,p.AutoUpdates);
        }
    }

    // File lease is not thread-affine: it can span asynchronous repair operations.
    // Never delete the lock file or forcibly take ownership from another process.
    internal static class RecoveryStorage
    {
        internal static void RejectRedirectedPath(string path)
        {
            string current=Path.GetFullPath(path);
            while(!String.IsNullOrEmpty(current))
            {
                try
                {
                    if((File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0)
                        throw new InvalidOperationException("Redirected recovery path refused.");
                }
                catch(FileNotFoundException){}
                catch(DirectoryNotFoundException){}
                current=Path.GetDirectoryName(current);
            }
        }
        internal static FileStream TryAcquire(string root)
        {
            RejectRedirectedPath(root);
            Directory.CreateDirectory(root);
            string file=Path.Combine(root,"repair.lock");
            RejectRedirectedPath(file);
            try{return new FileStream(file,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
            catch(IOException){return null;}
        }
    }

    internal static class DailyLaunchPolicy
    {
        internal static bool CanLaunchAfterCheck(string tool, bool fresh, bool authConfirmed, bool codexNetworkConfirmed)
        {
            // Claude lacks a matching offline end-to-end network check.
            return fresh && authConfirmed && (tool == "claude" || (tool == "codex" && codexNetworkConfirmed));
        }
    }
}
