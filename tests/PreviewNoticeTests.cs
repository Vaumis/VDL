using System;
using VaumisDevLauncher;
internal static class PreviewNoticeTests
{
    private static int count;
    private static void Check(bool ok,string message){if(!ok)throw new Exception(message);count++;}
    private static void Reject(Action action)
    {bool denied=false;try{action();}catch(FormatException){denied=true;}catch(InvalidOperationException){denied=true;}Check(denied,"unsafe metadata rejected");}
    private static int Main()
    {
        string hash=new string('a',64),commit=new string('b',40);
        string json="{\"channel\":\"unsigned-preview\",\"version\":\"2.4.9\",\"sha256\":\""+hash+"\",\"source_commit\":\""+commit+"\",\"run_id\":47149563950,\"artifact_id\":15748682980,\"expires_utc\":\"2026-12-10T16:22:46Z\"}";
        var now=new DateTime(2026,12,3,0,0,0,DateTimeKind.Utc);
        var current=new Version(2,4,8,0);
        Check(PreviewNotice.Endpoint=="https://raw.githubusercontent.com/Vaumis/VDL/develop/route-session-guard/docs/public-preview-channel.json","canonical public preview manifest endpoint");
        var p=PreviewNotice.Parse(json,current,now);
        Check(p.Version==new Version(2,4,9,0)&&p.Digest==hash,"newer version and hash");
        Check(p.DownloadPage=="https://github.com/Vaumis/VDL/actions/runs/47149563950/artifacts/15748682980","fixed artifact origin");
        Check(p.EvidencePage=="https://github.com/Vaumis/VDL/actions/runs/47149563950","fixed evidence origin");
        Check(p.CanOpen(now,false)&&!p.CanOpen(now,true),"busy guard");
        Check(!p.CanOpen(p.ExpiresUtc,false),"expired artifact blocked");
        Check(PreviewNotice.Parse(json,p.Version,now)==null,"equal version");
        Check(PreviewNotice.Parse(json,new Version(3,0,0,0),now)==null,"older version");
        Reject(delegate{PreviewNotice.Parse(json,current,p.ExpiresUtc);});
        Reject(delegate{PreviewNotice.Parse(json.Replace(hash,"bad"),current,now);});
        Reject(delegate{PreviewNotice.Parse(json.Replace(commit,"bad"),current,now);});
        Reject(delegate{PreviewNotice.Parse(json.Replace("unsigned-preview","stable"),current,now);});
        Reject(delegate{PreviewNotice.Parse(json.Replace("2.4.9","02.4.9"),current,now);});
        Reject(delegate{PreviewNotice.Parse(json.Replace("47149563950","-1"),current,now);});
        Reject(delegate{PreviewNotice.Parse(json.TrimEnd('}')+",\"url\":\"https://example.invalid\"}",current,now);});
        Reject(delegate{PreviewNotice.Parse(json.Replace("2026-12-10T16:22:46Z","tomorrow"),current,now);});
        string publicJson=json.Replace("unsigned-preview","unsigned-public-preview").Replace("artifact_id","release_id");
        var release=PreviewNotice.Parse(publicJson,current,now);
        Check(release.IsPublicRelease&&release.Release==15748682980&&release.Artifact==0,"public release identity");
        Check(!p.IsPublicRelease&&p.Release==0,"legacy notice retained");
        Check(release.DownloadPage=="https://github.com/Vaumis/VDL/releases/tag/v2.4.9-preview","public versioned release page, no Actions login required");
        Check(release.EvidencePage==p.EvidencePage&&release.Digest==hash,"public checksum and build evidence retained");
        Check(PreviewNotice.Parse(publicJson,release.Version,now)==null,"public equal version");
        Reject(delegate{PreviewNotice.Parse(publicJson,current,release.ExpiresUtc);});
        Reject(delegate{PreviewNotice.Parse(publicJson.Replace("release_id","artifact_id"),current,now);});
        Reject(delegate{PreviewNotice.Parse(publicJson.Replace("15748682980","0"),current,now);});
        Reject(delegate{PreviewNotice.Parse(publicJson.TrimEnd('}')+",\"url\":\"https://example.invalid\"}",current,now);});
        Console.WriteLine("PASS: "+count+" unsigned-preview notice assertions");return 0;
    }
}
