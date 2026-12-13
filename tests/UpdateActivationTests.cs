using System;
using System.IO;
using VaumisDevLauncher;
internal static class UpdateActivationTests
{
    private static int count;
    private static void Check(bool yes,string msg){if(!yes)throw new Exception(msg);count++;}
    [STAThread] private static int Main()
    {
        string basePath=Path.Combine(Path.GetTempPath(),"vaumis-activation-"+Guid.NewGuid().ToString("N"));
        string root=Path.Combine(basePath,"versions"), links=Path.Combine(basePath,"programs");
        string old=Path.Combine(root,new string('a',64),ReleaseUpdate.FileName);
        string next=Path.Combine(root,new string('b',64),ReleaseUpdate.FileName);
        string foreign=Path.Combine(basePath,"other.exe");
        string link=Path.Combine(links,UpdateActivation.ShortcutName);
        Directory.CreateDirectory(Path.GetDirectoryName(old));Directory.CreateDirectory(Path.GetDirectoryName(next));Directory.CreateDirectory(links);
        File.WriteAllText(old,"old");File.WriteAllText(next,"new");File.WriteAllText(foreign,"foreign");
        try
        {
            Check(UpdateActivation.IsManagedTarget(root,next),"managed content-addressed target");
            Check(!UpdateActivation.IsManagedTarget(root,foreign),"unrelated target refused");
            Check(!UpdateActivation.IsManagedTarget(root,Path.Combine(root,"other",ReleaseUpdate.FileName)),"non-hash version directory refused");
            bool called=false;
            UpdateActivation.SwitchAndStart(root,links,old,old,delegate{called=true;});
            Check(called&&UpdateActivation.ReadTarget(link)==old,"initial shortcut creation");
            called=false;
            UpdateActivation.SwitchAndStart(root,links,old,next,delegate{called=true;});
            Check(called&&UpdateActivation.ReadTarget(link)==next&&File.Exists(old),"persistent side-by-side upgrade");
            Check(UpdateActivation.IconMatches(UpdateActivation.ReadIconLocation(link),next),"shortcut uses explicit current executable icon");
            Check(!UpdateActivation.IconMatches(old+",0",next)&&!UpdateActivation.IconMatches(next+",1",next),"stale or wrong icon rejected");
            bool rejected=false;
            try{UpdateActivation.SwitchAndStart(root,links,next,old,delegate{throw new InvalidOperationException("synthetic start failure");});}
            catch(InvalidOperationException){rejected=true;}
            Check(rejected&&UpdateActivation.ReadTarget(link)==next,"rollback shortcut on start failure");
            File.Delete(link);
            rejected=false;
            try{UpdateActivation.SwitchAndStart(root,links,old,next,delegate{throw new InvalidOperationException("synthetic start failure");});}
            catch(InvalidOperationException){rejected=true;}
            Check(rejected&&!File.Exists(link),"new shortcut removed on failed activation");
            UpdateActivation.WriteLink(link,foreign);
            rejected=false;called=false;
            try{UpdateActivation.SwitchAndStart(root,links,old,next,delegate{called=true;});}catch(InvalidOperationException){rejected=true;}
            Check(rejected&&!called&&UpdateActivation.ReadTarget(link)==foreign,"unrelated shortcut preserved");
            Check(File.ReadAllText(old)=="old"&&File.ReadAllText(next)=="new","versions never deleted or executed in tests");
            Console.WriteLine("PASS: "+count+" update-activation assertions");return 0;
        }
        finally{Directory.Delete(basePath,true);}
    }
}
