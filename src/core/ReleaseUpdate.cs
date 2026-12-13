using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace VaumisDevLauncher
{
    internal sealed class ReleaseCandidate
    {
        internal readonly Version Version;
        internal readonly string Url, Digest;
        internal readonly long Size;
        internal ReleaseCandidate(Version version, string url, string digest, long size)
        { Version=version; Url=url; Digest=digest; Size=size; }
    }

    internal static class ReleaseUpdate
    {
        internal const string Api = "https://api.github.com/repos/Vaumis/vaumis-dev-launcher/releases/latest";
        private const string Prefix = "https://github.com/Vaumis/vaumis-dev-launcher/releases/download/";
        internal const string FileName = "VAUMIS-Dev-Launcher.exe";
        internal const long MaxAsset = 64L*1024*1024;
        // Independently enrolled SHA-256 of the publisher certificate. Empty in previews.
        // Never learn this value from downloaded release metadata or a user-entered URL.
        internal static readonly string PublisherPin = "";
        internal static bool TrustConfigured { get { return IsHex(PublisherPin); } }
        internal static Version Current { get { return typeof(ReleaseUpdate).Assembly.GetName().Version; } }
        internal static bool IsHex(string value)
        { return value!=null && Regex.IsMatch(value,@"\A[0-9a-f]{64}\z",RegexOptions.CultureInvariant); }

        private static string Text(Dictionary<string,object> d,string key)
        {
            object v;
            return d.TryGetValue(key,out v)?v as string:null;
        }
        private static bool FlagFalse(Dictionary<string,object> d,string key)
        {
            object v; return d.TryGetValue(key,out v) && v is bool && !(bool)v;
        }
        internal static ReleaseCandidate Parse(string json, Version current)
        {
            if(String.IsNullOrEmpty(json)||json.Length>20000) throw new FormatException("Invalid release metadata length.");
            var serializer=new JavaScriptSerializer { MaxJsonLength=20000, RecursionLimit=20 };
            var obj=serializer.DeserializeObject(json) as Dictionary<string,object>;
            if(obj==null || !FlagFalse(obj,"draft") || !FlagFalse(obj,"prerelease"))
                throw new FormatException("Only published stable releases are accepted.");
            string tag=Text(obj,"tag_name");
            if(tag==null || !Regex.IsMatch(tag,@"\Av(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\z"))
                throw new FormatException("Unexpected release version.");
            Version v=Version.Parse(tag.Substring(1)+".0");
            if(v.CompareTo(current)<=0) return null;
            object raw;
            if(!obj.TryGetValue("assets",out raw)||!(raw is object[])) throw new FormatException("Release assets missing.");
            ReleaseCandidate found=null;
            foreach(object item in (object[])raw)
            {
                var asset=item as Dictionary<string,object>;
                if(asset==null||Text(asset,"name")!=FileName) continue;
                if(found!=null) throw new FormatException("Ambiguous executable asset.");
                string url=Text(asset,"browser_download_url"), digest=Text(asset,"digest");
                if(url!=Prefix+tag+"/"+FileName || digest==null || !digest.StartsWith("sha256:",StringComparison.Ordinal) || !IsHex(digest.Substring(7)) || Text(asset,"state")!="uploaded")
                    throw new FormatException("Unexpected executable asset metadata.");
                object size;
                if(!asset.TryGetValue("size",out size)||!(size is int||size is long))
                    throw new FormatException("Missing executable size.");
                long n=Convert.ToInt64(size);
                if(n<=0||n>MaxAsset) throw new FormatException("Executable size outside allowed bounds.");
                found=new ReleaseCandidate(v,url,digest.Substring(7),n);
            }
            if(found==null) throw new FormatException("Stable executable asset not found.");
            return found;
        }

        private static string Quote(string value)
        {
            if(value==null||value.IndexOfAny(new[]{'"','\r','\n','\0'})>=0||value.EndsWith("\\",StringComparison.Ordinal))
                throw new ArgumentException("Invalid update argument.");
            return "\""+value+"\"";
        }
        private static ProcessStartInfo Curl(RouteProfile route,string arguments)
        {
            var psi=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"curl.exe"),
                "-q --silent --fail --proto =https --connect-timeout 8 "+route.CurlRouteArguments+" "+arguments)
            { UseShellExecute=false, WorkingDirectory=Environment.SystemDirectory };
            route.Apply(psi);
            foreach(string n in new[]{"CURL_CA_BUNDLE","SSL_CERT_FILE","SSL_CERT_DIR","SSLKEYLOGFILE"})
                psi.EnvironmentVariables.Remove(n);
            return psi;
        }
        internal static ReleaseCandidate Check(RouteProfile route,CancellationToken token)
        {
            var psi=Curl(route,"--max-time 20 --max-filesize 20000 --user-agent VAUMIS-Dev-Launcher --header \"Accept: application/vnd.github+json\" --write-out \"\\nVAUMIS_STATUS:%{http_code}\" "+Quote(Api));
            ProbeResult r=DiagnosticRunner.Run(psi,25000,token);
            if(r.TimedOut||!r.OutputComplete) throw new InvalidOperationException("Release check timed out or output was incomplete.");
            string output=r.Output.Trim();
            if(r.ExitCode==22&&output=="VAUMIS_STATUS:404") return null;
            const string marker="\nVAUMIS_STATUS:200";
            if(r.ExitCode!=0||!output.EndsWith(marker,StringComparison.Ordinal))
                throw new InvalidOperationException("Release metadata request failed (curl "+r.ExitCode+").");
            return Parse(output.Substring(0,output.Length-marker.Length),Current);
        }

        internal static PreviewNotice CheckPreview(RouteProfile route,CancellationToken token)
        {
            var psi=Curl(route,"--max-time 20 --max-filesize 4096 --header \"Cache-Control: no-cache\" --user-agent VAUMIS-Dev-Launcher --write-out \"\\nVAUMIS_STATUS:%{http_code}\" "+Quote(PreviewNotice.Endpoint));
            ProbeResult r=DiagnosticRunner.Run(psi,25000,token);
            if(r.TimedOut||!r.OutputComplete)throw new InvalidOperationException("Update check timed out or output was incomplete.");
            const string marker="\nVAUMIS_STATUS:200";
            string output=r.Output.Trim();
            if(r.ExitCode!=0){Match status=Regex.Match(output,@"VAUMIS_STATUS:([0-9]{3})\z");throw new InvalidOperationException("Update request failed: HTTP "+(status.Success?status.Groups[1].Value:"unknown")+", curl "+r.ExitCode+".");}
            if(!output.EndsWith(marker,StringComparison.Ordinal))throw new InvalidOperationException("Preview metadata unavailable.");
            return PreviewNotice.Parse(output.Substring(0,output.Length-marker.Length),Current,DateTime.UtcNow);
        }
        internal static string HashFile(string path)
        {
            using(var sha=SHA256.Create())
            using(var file=File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(file)).Replace("-","").ToLowerInvariant();
        }
        internal static bool AcceptSignature(ProbeResult result,string pin)
        {
            return IsHex(pin)&&result!=null&&!result.TimedOut&&result.OutputComplete&&result.ExitCode==0&&
                result.Output.Trim()=="VAUMIS_SIGNER:"+pin;
        }
        private static ProcessStartInfo SignatureCommand(string path)
        {
            string encodedPath=Convert.ToBase64String(Encoding.UTF8.GetBytes(path));
            string script="$ErrorActionPreference='Stop';$p=[Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('"+encodedPath+"'));"+
                "$s=Get-AuthenticodeSignature -LiteralPath $p;"+
                "if($s.Status -ne 'Valid' -or $s.SignatureType -ne 'Authenticode' -or !$s.SignerCertificate -or !$s.TimeStamperCertificate){exit 11};"+
                "$h=[Security.Cryptography.SHA256]::Create();try{$hex=[BitConverter]::ToString($h.ComputeHash($s.SignerCertificate.RawData)).Replace('-','').ToLowerInvariant();Write-Output ('VAUMIS_SIGNER:'+$hex)}finally{$h.Dispose()}";
            return new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),
                "-NoLogo -NoProfile -NonInteractive -EncodedCommand "+Convert.ToBase64String(Encoding.Unicode.GetBytes(script)))
            { UseShellExecute=false, WorkingDirectory=Environment.SystemDirectory };
        }
        internal static string VersionRoot
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VAUMIS","DevLauncher","versions"); }
        }
        internal static bool VerifyStaged(ReleaseCandidate candidate,string path,CancellationToken token)
        {
            if(!TrustConfigured||candidate==null||candidate.Version.CompareTo(Current)<=0||!File.Exists(path)||
                new FileInfo(path).Length!=candidate.Size||HashFile(path)!=candidate.Digest)return false;
            if(!AcceptSignature(DiagnosticRunner.Run(SignatureCommand(path),30000,token),PublisherPin))return false;
            FileVersionInfo info=FileVersionInfo.GetVersionInfo(path);
            return info.ProductName=="VAUMIS Dev Launcher"&&new Version(info.FileMajorPart,info.FileMinorPart,info.FileBuildPart,info.FilePrivatePart)==candidate.Version;
        }
        internal static string DownloadAndStage(ReleaseCandidate candidate,RouteProfile route,CancellationToken token)
        {
            if(!TrustConfigured) throw new InvalidOperationException("Publisher trust has not been enrolled. Installation is disabled.");
            if(candidate==null||candidate.Version.CompareTo(Current)<=0||!IsHex(candidate.Digest)||
                candidate.Url!=Prefix+"v"+candidate.Version.ToString(3)+"/"+FileName||candidate.Size<=0||candidate.Size>MaxAsset)
                throw new ArgumentException("Unacceptable update candidate.");
            string root=VersionRoot;
            string staging=Path.Combine(root,"staging-"+Guid.NewGuid().ToString("N"));
            string version=Path.Combine(root,candidate.Digest);
            string file=Path.Combine(staging,FileName), target=Path.Combine(version,FileName);
            Directory.CreateDirectory(staging);
            try
            {
                // HTTPS redirects are necessary for GitHub's CDN. No credentials, curlrc or protocol fallback.
                var psi=Curl(route,"--location --max-redirs 4 --proto-redir =https --max-time 120 --max-filesize "+candidate.Size+
                    " --output "+Quote(file)+" "+Quote(candidate.Url));
                ProbeResult result=DiagnosticRunner.Run(psi,125000,token);
                token.ThrowIfCancellationRequested();
                if(result.TimedOut||result.ExitCode!=0||!File.Exists(file)||new FileInfo(file).Length!=candidate.Size||HashFile(file)!=candidate.Digest)
                    throw new InvalidOperationException("Update download failed integrity verification.");
                if(!AcceptSignature(DiagnosticRunner.Run(SignatureCommand(file),30000,token),PublisherPin))
                    throw new InvalidOperationException("Update publisher signature or timestamp was not verified.");
                FileVersionInfo info=FileVersionInfo.GetVersionInfo(file);
                if(info.ProductName!="VAUMIS Dev Launcher"||new Version(info.FileMajorPart,info.FileMinorPart,info.FileBuildPart,info.FilePrivatePart)!=candidate.Version)
                    throw new InvalidOperationException("Update product or version mismatch.");
                token.ThrowIfCancellationRequested();
                Directory.CreateDirectory(version);
                if(!File.Exists(target)) File.Move(file,target);
                if(new FileInfo(target).Length!=candidate.Size||HashFile(target)!=candidate.Digest||
                    !AcceptSignature(DiagnosticRunner.Run(SignatureCommand(target),30000,token),PublisherPin))
                    throw new InvalidOperationException("Staged update failed verification.");
                return target;
            }
            finally
            {
                if(File.Exists(file)) File.Delete(file);
                if(Directory.Exists(staging)) Directory.Delete(staging,false);
            }
        }
    }
}
