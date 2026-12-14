using System;
using VaumisDevLauncher;
internal static class ReleaseUpdateTests
{
    private static int count;
    private static void Check(bool yes,string msg){if(!yes)throw new Exception(msg);count++;}
    private static void Reject(Action a){bool bad=false;try{a();}catch(FormatException){bad=true;}Check(bad,"invalid release rejected");}
    private static string Json(string tag,string url,string digest,string size,bool preview)
    {
        return "{\"tag_name\":\""+tag+"\",\"draft\":false,\"prerelease\":"+(preview?"true":"false")+",\"assets\":[{\"name\":\"VAUMIS-Dev-Launcher.exe\",\"state\":\"uploaded\",\"browser_download_url\":\""+url+"\",\"digest\":\""+digest+"\",\"size\":"+size+"}]}";
    }
    private static int Main()
    {
        string pin=new string('a',64), url="https://github.com/Vaumis/VDL/releases/download/v2.5.0/VAUMIS-Dev-Launcher.exe";
        string json=Json("v2.5.0",url,"sha256:"+pin,"1024",false);
        var old=new Version(2,4,0,0);
        Check(ReleaseUpdate.Api=="https://api.github.com/repos/Vaumis/VDL/releases/latest","canonical release API after repository rename");
        Reject(delegate{ReleaseUpdate.Parse(Json("v2.5.0",url.Replace("/VDL/","/vaumis-dev-launcher/"),"sha256:"+pin,"1024",false),old);});
        var next=ReleaseUpdate.Parse(json,old);
        Check(next.Version==new Version(2,5,0,0)&&next.Digest==pin&&next.Size==1024,"valid stable candidate");
        Check(ReleaseUpdate.Parse(json,new Version(2,5,0,0))==null,"equal version not update");
        Check(ReleaseUpdate.Parse(json,new Version(3,0,0,0))==null,"downgrade refused");
        Reject(delegate{ReleaseUpdate.Parse(Json("v2.5.0",url,"sha256:"+pin,"1024",true),old);});
        Reject(delegate{ReleaseUpdate.Parse(Json("v2.5.0-preview",url,"sha256:"+pin,"1024",false),old);});
        Reject(delegate{ReleaseUpdate.Parse(Json("v2.5.0","https://example.org/a.exe","sha256:"+pin,"1024",false),old);});
        Reject(delegate{ReleaseUpdate.Parse(Json("v2.5.0",url,"sha256:bad","1024",false),old);});
        Reject(delegate{ReleaseUpdate.Parse(Json("v2.5.0",url,"sha256:"+pin,"999999999",false),old);});
        Reject(delegate{ReleaseUpdate.Parse(Json("v2.5.0",url,"sha256:"+pin,"0",false),old);});
        Reject(delegate{ReleaseUpdate.Parse(json.Replace("\"draft\":false","\"draft\":true"),old);});
        Reject(delegate{ReleaseUpdate.Parse(new string('x',20001),old);});
        var result=new ProbeResult{ExitCode=0,OutputComplete=true,Output="VAUMIS_SIGNER:"+pin};
        Check(ReleaseUpdate.AcceptSignature(result,pin),"matching synthetic verification marker");
        Check(!ReleaseUpdate.AcceptSignature(result,""),"empty trust refused");
        Check(!ReleaseUpdate.AcceptSignature(result,new string('b',64)),"wrong publisher refused");
        result.ExitCode=11;Check(!ReleaseUpdate.AcceptSignature(result,pin),"invalid Authenticode refused");
        result.ExitCode=0;result.OutputComplete=false;Check(!ReleaseUpdate.AcceptSignature(result,pin),"incomplete signature result refused");
        Check(!ReleaseUpdate.TrustConfigured,"preview trust intentionally not enrolled");
        bool blocked=false;
        try{ReleaseUpdate.DownloadAndStage(next,null,System.Threading.CancellationToken.None);}catch(InvalidOperationException){blocked=true;}
        Check(blocked,"unsigned preview cannot download and stage");
        Console.WriteLine("PASS: "+count+" release-update assertions");return 0;
    }
}
