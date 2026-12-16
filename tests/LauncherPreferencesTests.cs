using System;
using System.IO;
using VaumisDevLauncher;
internal static class LauncherPreferencesTests
{
    private static int count;
    private static void Check(bool yes,string msg) { if(!yes) throw new Exception(msg); count++; }
    private static void Reject(Action action)
    {
        bool denied=false;
        try { action(); } catch(ArgumentException) { denied=true; } catch(FormatException) { denied=true; }
        Check(denied,"invalid settings rejected");
    }
    private static int Main()
    {
        string path=Path.Combine(Path.GetTempPath(),"vaumis-prefs-"+Guid.NewGuid().ToString("N"),"preferences.v1");
        try
        {
            Check(LauncherPreferences.Load(path)==null,"missing settings");
            var p=new LauncherPreferences("Codex CLI","Manual","http://127.0.0.1:8080",@"C:\Work Folder","Dark");
            p.Save(path);
            var q=LauncherPreferences.Load(path);
            Check(q.Tool==p.Tool && q.Mode==p.Mode && q.Proxy==p.Proxy && q.Project==p.Project && q.Theme==p.Theme,"round trip");
            new LauncherPreferences("OpenBot","System","","","Light","fa").Save(path);
            Check(LauncherPreferences.Load(path).Tool=="OpenBot","OpenBot selection persists independently");
            var next=new LauncherPreferences("Claude Code","Direct","ignored",@"C:\Work","Light");
            next.Save(path);
            q=LauncherPreferences.Load(path);
            Check(q.Tool=="Claude Code" && q.Proxy=="" && q.Theme=="Light","atomic replacement, unused proxy cleared");
            Check(Directory.GetFiles(Path.GetDirectoryName(path)).Length==1,"no temporary file residue");
            Reject(delegate { new LauncherPreferences("Other","Manual","http://localhost:8080","","Dark"); });
            Reject(delegate { new LauncherPreferences("Codex CLI","Manual","http://user:pass@localhost:8080","","Dark"); });
            Reject(delegate { new LauncherPreferences("Codex CLI","Manual","http://localhost:8080/?secret=x","","Dark"); });
            Reject(delegate { new LauncherPreferences("Codex CLI","Direct","","bad\npath","Dark"); });
            Reject(delegate { new LauncherPreferences("Codex CLI","Direct","","","Other"); });
            Reject(delegate { LauncherPreferences.Parse("VAUMIS-PREFERENCES-2\n"); });
            Reject(delegate { LauncherPreferences.Parse("VAUMIS-PREFERENCES-1\n!\n!\n!\n!\n!"); });
            File.WriteAllText(path,new string('x',20000));
            Reject(delegate { LauncherPreferences.Load(path); });
            LauncherPreferences.Forget(path);
            Check(LauncherPreferences.Load(path)==null,"forget settings");
            Check(DailyLaunchPolicy.CanLaunchAfterCheck("codex",true,true,true),"confirmed Codex");
            Check(!DailyLaunchPolicy.CanLaunchAfterCheck("codex",true,true,false),"unconfirmed Codex network");
            Check(!DailyLaunchPolicy.CanLaunchAfterCheck("codex",false,true,true),"expired lease");
            Check(!DailyLaunchPolicy.CanLaunchAfterCheck("claude",true,false,false),"auth unconfirmed");
            Check(DailyLaunchPolicy.CanLaunchAfterCheck("claude",true,true,false),"Claude HTTPS and auth preflight only");
            Check(!DailyLaunchPolicy.CanLaunchAfterCheck("other",true,true,true),"unknown tool");
            var localized=new LauncherPreferences("Codex CLI","Direct","",@"C:\Work","Dark","fa",false);
            var restored=LauncherPreferences.Parse(localized.Serialize());
            Check(restored.Language=="fa"&&!restored.AutoUpdates,"language and auto-check persisted");
            string old=String.Join("\n",new[]{"VAUMIS-PREFERENCES-1",Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("Codex CLI")),Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("Direct")),"","",Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("Dark"))});
            var legacy=LauncherPreferences.Parse(old);
            Check(legacy.Language=="en"&&legacy.AutoUpdates,"legacy settings migration");
            Reject(delegate{new LauncherPreferences("Codex CLI","Direct","","","Dark","unknown",true);});
            Reject(delegate{LauncherPreferences.Parse(localized.Serialize().Substring(0,localized.Serialize().Length-1)+"x");});
            foreach(string code in UiLanguage.LanguageCodes())
            {
                var languageSettings=new LauncherPreferences("Codex CLI","Direct","","","Dark",code,false);
                Check(LauncherPreferences.Parse(languageSettings.Serialize()).Language==code,"language code round trip");
            }
            string recovery=Path.Combine(Path.GetDirectoryName(path),"recovery");
            using(var first=RecoveryStorage.TryAcquire(recovery))
            {
                Check(first!=null,"first recovery owner");
                using(var second=RecoveryStorage.TryAcquire(recovery))
                    Check(second==null,"concurrent recovery refused");
            }
            using(var nextOwner=RecoveryStorage.TryAcquire(recovery))
                Check(nextOwner!=null,"lease reacquired after disposal");
            Check(File.Exists(Path.Combine(recovery,"repair.lock")),"lock file retained across owners");
            Console.WriteLine("PASS: "+count+" preferences/daily-launch assertions"); return 0;
        }
        finally { if(Directory.Exists(Path.GetDirectoryName(path))) Directory.Delete(Path.GetDirectoryName(path),true); }
    }
}
