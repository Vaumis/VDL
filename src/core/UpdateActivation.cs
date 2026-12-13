using System;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

namespace VaumisDevLauncher
{
    internal static class UpdateActivation
    {
        internal const string ShortcutName = "VDL.lnk";
        internal const string PreviewShortcutName = "VDL (Preview).lnk";
        private static bool Equal(string a,string b)
        {
            return String.Equals(Path.GetFullPath(a),Path.GetFullPath(b),StringComparison.OrdinalIgnoreCase);
        }
        internal static bool IsManagedTarget(string root,string path)
        {
            if(String.IsNullOrEmpty(path)||!Path.IsPathRooted(path))return false;
            string full=Path.GetFullPath(path);
            if(!Equal(full,path)||!String.Equals(Path.GetFileName(full),ReleaseUpdate.FileName,StringComparison.OrdinalIgnoreCase))return false;
            string parent=Path.GetDirectoryName(full);
            return ReleaseUpdate.IsHex(Path.GetFileName(parent)) && Equal(Path.GetDirectoryName(parent),root);
        }
        private static object Invoke(object obj,string name,BindingFlags flags,params object[] args)
        {
            return obj.GetType().InvokeMember(name,flags,null,obj,args);
        }
        internal static string ReadTarget(string link)
        {
            if(!File.Exists(link))return null;
            object shell=null,shortcut=null;
            try
            {
                shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
                shortcut=Invoke(shell,"CreateShortcut",BindingFlags.InvokeMethod,link);
                return (string)Invoke(shortcut,"TargetPath",BindingFlags.GetProperty);
            }
            finally
            {
                if(shortcut!=null)Marshal.FinalReleaseComObject(shortcut);
                if(shell!=null)Marshal.FinalReleaseComObject(shell);
            }
        }
        internal static string ReadIconLocation(string link)
        {
            object shell=null,shortcut=null;
            try
            {
                shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
                shortcut=Invoke(shell,"CreateShortcut",BindingFlags.InvokeMethod,link);
                return (string)Invoke(shortcut,"IconLocation",BindingFlags.GetProperty);
            }
            finally
            {
                if(shortcut!=null)Marshal.FinalReleaseComObject(shortcut);
                if(shell!=null)Marshal.FinalReleaseComObject(shell);
            }
        }
        internal static bool IconMatches(string location,string target)
        {
            if(String.IsNullOrEmpty(location))return false;
            int comma=location.LastIndexOf(',');
            return comma>0&&String.Equals(location.Substring(0,comma).Trim().Trim('"'),target,StringComparison.OrdinalIgnoreCase)&&location.Substring(comma+1).Trim()=="0";
        }
        internal static void WriteLink(string link,string target)
        {
            object shell=null,shortcut=null;
            try
            {
                shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
                shortcut=Invoke(shell,"CreateShortcut",BindingFlags.InvokeMethod,link);
                Invoke(shortcut,"TargetPath",BindingFlags.SetProperty,target);
                Invoke(shortcut,"WorkingDirectory",BindingFlags.SetProperty,Path.GetDirectoryName(target));
                Invoke(shortcut,"IconLocation",BindingFlags.SetProperty,target+",0");
                Invoke(shortcut,"Description",BindingFlags.SetProperty,"VDL");
                Invoke(shortcut,"Save",BindingFlags.InvokeMethod);
            }
            finally
            {
                if(shortcut!=null)Marshal.FinalReleaseComObject(shortcut);
                if(shell!=null)Marshal.FinalReleaseComObject(shell);
            }
        }
        // Caller verifies the staged binary. This function owns only the product shortcut.
        // Do not touch unrelated shortcut targets; preserve the previous executable.
        internal static void SwitchAndStart(string root,string programs,string current,string target,Action start,string shortcutName=ShortcutName)
        {
            if(shortcutName!=ShortcutName&&shortcutName!=PreviewShortcutName)throw new ArgumentException("Unexpected shortcut name.");
            if(start==null||!IsManagedTarget(root,target)||!File.Exists(target))
                throw new InvalidOperationException("Invalid staged update location.");
            Directory.CreateDirectory(programs);
            string link=Path.Combine(programs,shortcutName);
            string temp=Path.Combine(programs,"VAUMIS-"+Guid.NewGuid().ToString("N")+".lnk");
            string backup=Path.Combine(programs,"VAUMIS-"+Guid.NewGuid().ToString("N")+".backup.lnk");
            bool switched=false,existing=false,started=false;
            // Serialize cooperating launcher instances in the current Windows session.
            using(var mutex=new Mutex(false,@"Local\VAUMIS-DevLauncher-UpdateActivation"))
            {
                bool acquired=false;
                try
                {
                    try{acquired=mutex.WaitOne(5000);}catch(AbandonedMutexException){acquired=true;}
                    if(!acquired)throw new InvalidOperationException("Another update activation is running.");
                    existing=File.Exists(link);
                    if(existing)
                    {
                        string old=ReadTarget(link);
                        if(String.IsNullOrEmpty(old)||(!Equal(old,current)&&!IsManagedTarget(root,old)))
                            throw new InvalidOperationException("Existing shortcut points outside the managed application; no change made.");
                    }
                    WriteLink(temp,target);
                    if(!Equal(ReadTarget(temp),target)||!IconMatches(ReadIconLocation(temp),target))throw new InvalidOperationException("Shortcut verification failed.");
                    if(existing)File.Replace(temp,link,backup);
                    else File.Move(temp,link);
                    switched=true;
                    start();
                    started=true;
                }
                finally
                {
                    try
                    {
                        if(switched&&!started)
                        {
                            if(existing)File.Replace(backup,link,null);
                            else File.Delete(link);
                        }
                        if(File.Exists(temp))File.Delete(temp);
                        if(started&&File.Exists(backup))File.Delete(backup);
                    }
                    finally{if(acquired)mutex.ReleaseMutex();}
                }
            }
        }
        internal static void Activate(ReleaseCandidate candidate,string target,CancellationToken token)
        {
            if(!ReleaseUpdate.TrustConfigured)throw new InvalidOperationException("Publisher trust not enrolled.");
            token.ThrowIfCancellationRequested();
            string root=ReleaseUpdate.VersionRoot;
            if(!IsManagedTarget(root,target)||!String.Equals(Path.GetFileName(Path.GetDirectoryName(target)),candidate.Digest,StringComparison.Ordinal)||
                !ReleaseUpdate.VerifyStaged(candidate,target,token))
                throw new InvalidOperationException("Update integrity changed before activation.");
            string current=Process.GetCurrentProcess().MainModule.FileName;
            SwitchAndStart(root,Environment.GetFolderPath(Environment.SpecialFolder.Programs),current,target,delegate
            {
                token.ThrowIfCancellationRequested();
                // Recheck the digest immediately before launching; no unverified fallback.
                if(ReleaseUpdate.HashFile(target)!=candidate.Digest)throw new InvalidOperationException("Staged update changed.");
                using(var child=Process.Start(new ProcessStartInfo(target){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(target)}))
                {if(child==null)throw new InvalidOperationException("New version did not start.");}
            });
        }
    }
}
