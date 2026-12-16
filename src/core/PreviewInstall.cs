using System;
using System.IO;
using System.Diagnostics;

namespace VaumisDevLauncher
{
    internal static class PreviewInstall
    {
        internal const string ShortcutName=UpdateActivation.PreviewShortcutName;
        internal static string Root {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VAUMIS","DevLauncher","preview-versions");}}
        private static void RejectLink(string path)
        {
            string current=Path.GetFullPath(path);
            while(!String.IsNullOrEmpty(current))
            {
                try{if((File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0)throw new InvalidOperationException("Reparse point refused.");}
                catch(FileNotFoundException){}
                catch(DirectoryNotFoundException){}
                current=Path.GetDirectoryName(current);
            }
        }
        private static void Verify(string path,string digest)
        {
            RejectLink(path);
            var info=new FileInfo(path);
            if(info.Length<=0||info.Length>ReleaseUpdate.MaxAsset||ReleaseUpdate.HashFile(path)!=digest)
                throw new InvalidOperationException("Preview executable hash mismatch.");
        }
        internal static string Stage(string source,string root,string digest)
        {
            if(!ReleaseUpdate.IsHex(digest))throw new ArgumentException("Expected SHA-256 required.");
            Verify(source,digest);
            RejectLink(root);Directory.CreateDirectory(root);RejectLink(root);
            string dir=Path.Combine(root,digest);RejectLink(dir);Directory.CreateDirectory(dir);RejectLink(dir);
            string target=Path.Combine(dir,ReleaseUpdate.FileName);RejectLink(target);
            if(!File.Exists(target))
            {
                string temp=Path.Combine(dir,Guid.NewGuid().ToString("N")+".tmp");
                try
                {
                    // Standard Windows file copy. Do not remove zone information or change execution policy.
                    File.Copy(source,temp,false);Verify(temp,digest);File.Move(temp,target);
                }
                finally{if(File.Exists(temp))File.Delete(temp);}
            }
            Verify(target,digest);return target;
        }
        internal static string Install(string source,string root,string programs,string digest)
        {
            string target=Stage(source,root,digest);
            UpdateActivation.SwitchAndStart(root,programs,source,target,delegate{Verify(target,digest);},ShortcutName);
            return target;
        }
        internal static bool MatchesDownloadedPreview(string name,string product,string description,string actual,Version expected,Version current)
        {
            return expected!=null&&current!=null&&expected.Build>=0&&expected>current&&
                String.Equals(name,ReleaseUpdate.FileName,StringComparison.OrdinalIgnoreCase)&&
                product=="VAUMIS Dev Launcher"&&description=="VDL"&&actual==expected.ToString(3)+".0";
        }
        internal static void InstallDownloaded(string source,string current,Version expected,string digest)
        {
            if(PackageIdentity.Detect()!=PackageChannel.Standalone||ReleaseUpdate.TrustConfigured)
                throw new InvalidOperationException("Standalone unsigned preview only.");
            if(!ReleaseUpdate.IsHex(digest))throw new ArgumentException("Expected SHA-256 required.");
            Verify(source,digest);
            var info=FileVersionInfo.GetVersionInfo(source);
            if(!MatchesDownloadedPreview(Path.GetFileName(source),info.ProductName,info.FileDescription,info.FileVersion,expected,ReleaseUpdate.Current))
                throw new InvalidOperationException("Unexpected preview executable or version.");
            string target=Stage(source,Root,digest);
            UpdateActivation.SwitchAndStart(Root,Environment.GetFolderPath(Environment.SpecialFolder.Programs),current,target,
                delegate{Verify(target,digest);},ShortcutName);
        }
        internal static void InstallCurrent(string source,string digest)
        {
            if(PackageIdentity.Detect()!=PackageChannel.Standalone)throw new InvalidOperationException("Standalone preview only.");
            var info=FileVersionInfo.GetVersionInfo(source);
            if(info.ProductName!="VAUMIS Dev Launcher"||info.FileVersion!=ReleaseUpdate.Current.ToString())
                throw new InvalidOperationException("Unexpected executable.");
            Install(source,Root,Environment.GetFolderPath(Environment.SpecialFolder.Programs),digest);
        }
    }
}
