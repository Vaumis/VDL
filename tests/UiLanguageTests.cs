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
            if(UiLanguage.IsRtl(code)!=(code=="fa"||code=="ar"||code=="he"))return 13;count++;
            if(String.IsNullOrWhiteSpace(UiLanguage.Translate(code,"Settings"))||String.IsNullOrWhiteSpace(UiLanguage.Translate(code,"Update")))return 14;count++;
            if(!UiLanguage.Format(code,"Installed version {0}","2.4.7").Contains("2.4.7"))return 15;count++;
            if(UiLanguage.Translate(code,"HTTP 403; curl exit 0")!="HTTP 403; curl exit 0")return 16;count++;
            if(code!="en"&&UiLanguage.Translate(code,"Version 2.4.7 found. Installation requires trusted publisher enrollment.")=="Version 2.4.7 found. Installation requires trusted publisher enrollment.")return 17;count++;
        }
        if(UiLanguage.InternationalKeyCount!=107)return 18;count++;
        Console.WriteLine("PASS: "+count+" localization assertions");return 0;
    }
}
