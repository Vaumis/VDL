using System;
using System.IO;
using VaumisDevLauncher;
internal static class AppearanceTests
{
    private static int count;
    private static void Check(bool ok,string name){if(!ok)throw new Exception(name);count++;}
    [STAThread] private static int Main()
    {
        string dir=Path.Combine(Path.GetTempPath(),"vaumis-appearance-"+Guid.NewGuid().ToString("N"));
        string path=Path.Combine(dir,"appearance.v1");
        try
        {
            Check(AppearancePreferences.Load(path)==null,"missing is normal");
            foreach(string code in UiLanguage.LanguageCodes())
            {
                new AppearancePreferences("Dark",code,false).Save(path);
                var p=AppearancePreferences.Load(path);
                Check(p.Theme=="Dark"&&p.Language==code&&!p.AutoUpdates,"locale round trip");
            }
            new AppearancePreferences("Light","fa",true).Save(path);
            var a=AppearancePreferences.Load(path);
            Check(a.Theme=="Light"&&a.Language=="fa"&&a.AutoUpdates,"atomic replacement");
            AppearancePreferences.SaveLanguage(path,"en","Dark",false);
            a=AppearancePreferences.Load(path);
            Check(a.Language=="en"&&a.Theme=="Light"&&a.AutoUpdates,"selecting language persists it without changing saved appearance or update preferences");
            var data=LauncherPreferences.Load(path);
            Check(data.Proxy==""&&data.Project=="","no actual network or project settings persisted");
            LauncherPreferences.Forget(path);Check(!File.Exists(path),"forget appearance");
            Console.WriteLine("PASS: "+count+" independent appearance assertions");return 0;
        }
        finally{if(Directory.Exists(dir))Directory.Delete(dir,true);}
    }
}
