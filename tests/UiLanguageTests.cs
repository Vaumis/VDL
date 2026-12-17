using System;
using VaumisDevLauncher;
internal static class UiLanguageTests
{
    private static int Main()
    {
        if(!UiLanguage.Supported("en")||!UiLanguage.Supported("fa")||!UiLanguage.Supported("de")||UiLanguage.Supported("other"))return 1;
        if(!UiLanguage.IsRtl("fa")||UiLanguage.IsRtl("de"))return 2;
        if(UiLanguage.Translate("fa","Settings")!="تنظیمات")return 3;
        if(UiLanguage.Translate("de","Update")!="Aktualisieren")return 4;
        if(UiLanguage.Translate("en","Update")!="Update")return 5;
        if(UiLanguage.Translate("fa","HTTP 403; curl exit 0")!="HTTP 403; curl exit 0")return 6;
        if(!UiLanguage.Translate("fa","Version 2.4.7 found. Installation requires trusted publisher enrollment.").Contains("نسخه 2.4.7"))return 7;
        if(!UiLanguage.Translate("fa","Installed • Model access not tested").Contains("نصب شده"))return 8;
        if(!UiLanguage.Format("de","Installed version {0}","2.4.6").Contains("Installierte Version 2.4.6"))return 9;
        if(UiLanguage.Translate("fa","System route • Not verified")=="System route • Not verified")return 10;
        int count=10;
        string[] codes=UiLanguage.LanguageCodes(),names=UiLanguage.LanguageNames();
        if(codes.Length!=16||names.Length!=codes.Length)return 11;count++;
        foreach(string code in codes)
        {
            if(UiLanguage.CodeAt(UiLanguage.Index(code))!=code||!UiLanguage.Supported(code))return 12;count++;
            foreach(string brandKey in new[]{"VDL update","Preview installed. Open VDL (Preview) from the Start menu."})
            {
                string branded=UiLanguage.Translate(code,brandKey);
                if(!UiLanguage.HasTranslation(code,brandKey)||!branded.Contains("VDL")||branded.Contains("VAUMIS"))return 28;count++;
            }
            if(UiLanguage.IsRtl(code)!=(code=="fa"||code=="ar"||code=="he"))return 13;count++;
            if(String.IsNullOrWhiteSpace(UiLanguage.Translate(code,"Settings"))||String.IsNullOrWhiteSpace(UiLanguage.Translate(code,"Update")))return 14;count++;
            if(!UiLanguage.Format(code,"Installed version {0}","2.4.7").Contains("2.4.7"))return 15;count++;
            if(UiLanguage.Translate(code,"HTTP 403; curl exit 0")!="HTTP 403; curl exit 0")return 16;count++;
            if(code!="en"&&UiLanguage.Translate(code,"Version 2.4.7 found. Installation requires trusted publisher enrollment.")=="Version 2.4.7 found. Installation requires trusted publisher enrollment.")return 17;count++;
        }
        string[] catalog=UiLanguage.TranslationKeys();
        if(catalog.Length<265||UiLanguage.InternationalKeyCount!=catalog.Length)return 18;count++;
        foreach(string code in codes)foreach(string key in catalog)
        {
            string localized=UiLanguage.Translate(code,key);
            if(String.IsNullOrWhiteSpace(localized)||!UiLanguage.HasTranslation(code,key)){Console.WriteLine("Missing translation: "+code+" / "+key);return 24;}
            count++;
        }
        if(UiLanguage.Translate("fa","System route • Not verified")!="مسیر شبکه سیستم • تأیید نشده")return 19;count++;
        foreach(string code in codes){if(code!="en"&&UiLanguage.Translate(code,"Copy diagnostic report")=="Copy diagnostic report")return 20;count++;}
        foreach(string code in codes)foreach(string key in new[]{"Ready to build.","Choose your tool and start developing.","Switch theme","Connection summary","Selected tool","Select this tool","Checking environment","Network settings need attention","Readiness checks passed","Review check results","Operation in progress","System: follows the configured Windows route.","System uses different routes for the required endpoints. One CLI environment cannot preserve them.","System route could not be determined.","Check & launch CLI","Desktop uses its own network settings. CLI checks are separate.","Desktop does not inherit the manual CLI proxy.","Not checked","Check failed — see diagnostics","Desktop found; connection not verified.","HTTP and WebSocket verified; model not tested.","WebSocket or HTTP not confirmed.","HTTPS and local sign-in verified; model not tested.","Network request timed out. Review diagnostic details.","Public website check failed; official Codex readiness not confirmed.","Repair and recheck","Allow isolated repair of the existing official npm package? Account and original installation are preserved.","Live diagnostic activity","Starting a new readiness check.","Checking repair eligibility","Validating recovered client","Checking official Desktop registration","Opening official Desktop","Check Codex Desktop","Check Codex CLI","Open Codex CLI","Check Claude Code","Open Claude Code","Checking Windows network access","Configured local proxy is unavailable.","Windows network check failed; Desktop session not verified.","Windows HTTPS verified; Desktop session not verified.","CLI console interrupted; source unknown.","Install Claude Code","Installing official Claude Code","Official installation failed; no alternate source attempted.","Installation completed; checking installed client.","Install official Claude Code using Windows App Installer and accept its package and source agreements? The Windows network route is unchanged. An access denial stops installation.","Windows app repair","Checking Windows package health","Desktop package or registration needs attention."})
        {if(code!="en"&&UiLanguage.Translate(code,key)==key)return 21;count++;}
        foreach(string code in codes)foreach(string key in new[]{"Connect","Connecting…","Network connected","Connection unconfirmed","Connection failed","Sign-in unconfirmed","Not installed","Installing…","Cancelling…","Check network settings","Installation failed"})
        {if(code!="en"&&UiLanguage.Translate(code,key)==key)return 22;count++;}
        if(UiLanguage.Translate("fa","Network connected")!="شبکه متصل است")return 23;count++;
        // These are actual controls and status messages introduced by the managed
        // preview. Catalog enumeration alone cannot find missing source keys.
        foreach(string code in codes)foreach(string key in new[]{
            "Claude CLI","Claude Code CLI","Claude Desktop","Select Claude CLI","Select Claude Code CLI","Check Claude Desktop","Open Claude CLI","Open Claude Code CLI","Open Claude Desktop","Disconnect","Stop Desktop monitoring",
            "Checking installation","Checking registered Desktop identity","Checking Desktop package integrity","Opening registered Claude Desktop",
            "Package present; supported Desktop registration not confirmed.","Registered Store package integrity verified; Code access and connectivity not tested.","Desktop registration found; package integrity not confirmed.",
            "Desktop monitoring stopped. Close the official app to end its connection.","Desktop monitoring stopped. An already-issued Windows activation may still complete.",
            "CLI termination requested; waiting for owned process exit.","CLI termination not confirmed. Retry Disconnect or exit the owned console.",
            "All launcher-owned CLI processes ended; other sessions unchanged.","All observed launcher-owned CLI processes ended.","CLI root ended; owned descendants remain active.",
            "claude.ai HTTP 403; API host responded. CLI account/model access unverified.","claude.ai HTTP 403; API host responded. Desktop session/model access unverified.",
            "Cancelled; an issued Windows activation may still complete.",
            "Exit active work in the official client first. Disconnect will stop all remaining launcher-owned processes for this CLI.",
            "Exit active work in the official clients first. Closing the launcher will stop remaining launcher-owned CLI processes.",
            "Windows opens Claude Desktop using its own network settings. Verify Code access in the official app. Existing sessions are not restarted. Open the app?"})
        {
            if(!UiLanguage.HasTranslation(code,key)){Console.WriteLine("Missing preview translation: "+code+" / "+key);return 25;}
            if(code!="en"&&key!="Claude CLI"&&key!="Claude Code CLI"&&key!="Claude Desktop"&&UiLanguage.Translate(code,key)==key)return 26;
            count++;
        }
        if(UiLanguage.Translate("fa","Disconnect")!="قطع اتصال"||UiLanguage.Translate("fa","Stop Desktop monitoring")=="Stop Desktop monitoring")return 27;count++;
        const string routeChanged="Windows route changed. Check again to confirm the new route.";
        foreach(string code in codes)
        {
            if(!UiLanguage.HasTranslation(code,routeChanged)||(code!="en"&&UiLanguage.Translate(code,routeChanged)==routeChanged))
            {Console.WriteLine("Missing route-change guidance: "+code);return 29;}
            count++;
        }
        Console.WriteLine("PASS: "+count+" localization assertions");return 0;
    }
}
