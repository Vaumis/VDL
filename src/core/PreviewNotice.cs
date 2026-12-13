using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
namespace VaumisDevLauncher
{
    internal sealed class PreviewNotice
    {
        internal const string Endpoint="https://raw.githubusercontent.com/Vaumis/vaumis-dev-launcher/develop/route-session-guard/docs/preview-channel.json";
        private const string Repo="https://github.com/Vaumis/vaumis-dev-launcher";
        internal readonly Version Version;
        internal readonly string Digest, Commit;
        internal readonly long Run, Artifact;
        internal readonly DateTime ExpiresUtc;
        internal string DownloadPage {get{return Repo+"/actions/runs/"+Run.ToString(CultureInfo.InvariantCulture)+"/artifacts/"+Artifact.ToString(CultureInfo.InvariantCulture);}}
        internal string EvidencePage {get{return Repo+"/actions/runs/"+Run.ToString(CultureInfo.InvariantCulture);}}
        private PreviewNotice(Version version,string digest,string commit,long run,long artifact,DateTime expires)
        {Version=version;Digest=digest;Commit=commit;Run=run;Artifact=artifact;ExpiresUtc=expires;}
        private static string Field(Dictionary<string,object> data,string key)
        {object v;return data.TryGetValue(key,out v)?v as string:null;}
        private static long Id(Dictionary<string,object> data,string key)
        {
            object v;
            if(!data.TryGetValue(key,out v)||!(v is int||v is long)||Convert.ToInt64(v)<=0)throw new FormatException("Invalid preview ID.");
            return Convert.ToInt64(v);
        }
        internal static PreviewNotice Parse(string json,Version current,DateTime utcNow)
        {
            if(String.IsNullOrEmpty(json)||json.Length>4096)throw new FormatException("Invalid preview metadata length.");
            var s=new JavaScriptSerializer{MaxJsonLength=4096,RecursionLimit=8};
            var data=s.DeserializeObject(json) as Dictionary<string,object>;
            if(data==null||Field(data,"channel")!="unsigned-preview"||data.Count!=7)throw new FormatException("Unexpected preview metadata.");
            string version=Field(data,"version"),digest=Field(data,"sha256"),commit=Field(data,"source_commit");
            if(version==null||!Regex.IsMatch(version,@"\A(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\z")||
                !ReleaseUpdate.IsHex(digest)||commit==null||!Regex.IsMatch(commit,@"\A[0-9a-f]{40}\z"))
                throw new FormatException("Invalid preview identity.");
            DateTime expires;
            if(!DateTime.TryParseExact(Field(data,"expires_utc"),"yyyy-MM-ddTHH:mm:ss'Z'",CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out expires))
                throw new FormatException("Invalid preview expiry.");
            long run=Id(data,"run_id"),artifact=Id(data,"artifact_id");
            Version v=Version.Parse(version+".0");
            if(v.CompareTo(current)<=0)return null;
            if(expires<=utcNow)throw new InvalidOperationException("Preview artifact has expired.");
            return new PreviewNotice(v,digest,commit,run,artifact,expires);
        }
        internal bool CanOpen(DateTime utcNow,bool busy)
        {return !busy&&utcNow<ExpiresUtc;}
    }
}
