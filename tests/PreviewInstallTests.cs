using System;
using System.IO;
using VaumisDevLauncher;
internal static class PreviewInstallTests
{
    private static int count;
    private static void Check(bool ok,string message){if(!ok)throw new Exception(message);count++;}
    private static void Reject(Action action)
    {bool rejected=false;try{action();}catch(ArgumentException){rejected=true;}catch(InvalidOperationException){rejected=true;}Check(rejected,"unsafe installation refused");}
    [STAThread] private static int Main()
    {
        string dir=Path.Combine(Path.GetTempPath(),"vaumis-preview-"+Guid.NewGuid().ToString("N"));
        string root=Path.Combine(dir,"versions"),programs=Path.Combine(dir,"programs");
        Directory.CreateDirectory(dir);Directory.CreateDirectory(programs);
        string source=Path.Combine(dir,"fixture.exe"),other=Path.Combine(dir,"other.exe");
        File.WriteAllText(source,"synthetic first");File.WriteAllText(other,"synthetic next");
        string first=ReleaseUpdate.HashFile(source),next=ReleaseUpdate.HashFile(other);
        string previewLink=Path.Combine(programs,PreviewInstall.ShortcutName),stableLink=Path.Combine(programs,UpdateActivation.ShortcutName);
        try
        {
            var now=new Version(2,4,53,0);var future=new Version(2,4,54);
            Check(PreviewInstall.MatchesDownloadedPreview("VAUMIS-Dev-Launcher.exe","VAUMIS Dev Launcher","VDL","2.4.54.0",future,now),"only advertised newer exact preview is accepted");
            Check(!PreviewInstall.MatchesDownloadedPreview("VAUMIS-Dev-Launcher.exe","VAUMIS Dev Launcher","VDL","2.4.53.0",new Version(2,4,53),now),"same-version or downgrade rejected");
            Check(!PreviewInstall.MatchesDownloadedPreview("other.exe","VAUMIS Dev Launcher","VDL","2.4.54.0",future,now),"unexpected executable name rejected");
            Check(!PreviewInstall.MatchesDownloadedPreview("VAUMIS-Dev-Launcher.exe","VAUMIS Dev Launcher","VDL","2.4.55.0",future,now),"wrong advertised version rejected");
            Reject(delegate{PreviewInstall.Stage(source,root,"");});
            Reject(delegate{PreviewInstall.Stage(source,root,next);});
            Check(!Directory.Exists(root),"mismatch performs no install");
            UpdateActivation.WriteLink(stableLink,other);
            string target=PreviewInstall.Install(source,root,programs,first);
            Check(ReleaseUpdate.HashFile(target)==first,"installed bytes match expected digest");
            Check(UpdateActivation.ReadTarget(previewLink)==target,"preview shortcut created");
            Check(UpdateActivation.ReadTarget(stableLink)==other,"stable shortcut untouched");
            Check(PreviewInstall.Install(source,root,programs,first)==target,"idempotent");
            string second=PreviewInstall.Install(other,root,programs,next);
            Check(File.Exists(target)&&UpdateActivation.ReadTarget(previewLink)==second,"previous version retained");
            File.WriteAllText(second,"tampered");
            Reject(delegate{PreviewInstall.Stage(other,root,next);});
            Check(File.ReadAllText(second)=="tampered","no overwrite of mismatching file");
            File.WriteAllText(second,"synthetic next");
            UpdateActivation.WriteLink(previewLink,source);
            Reject(delegate{PreviewInstall.Install(other,root,programs,next);});
            Check(UpdateActivation.ReadTarget(previewLink)==source,"existing unrelated shortcut retained");
            Check(File.ReadAllText(source)=="synthetic first","source untouched");
            Console.WriteLine("PASS: "+count+" graphical-preview-install core assertions");return 0;
        }
        finally{Directory.Delete(dir,true);}
    }
}
