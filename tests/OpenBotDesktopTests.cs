using System;
using System.IO;
using System.Threading;
using VaumisDevLauncher;

internal static class OpenBotDesktopTests
{
    private static int count;
    private static void Check(bool ok, string text)
    {
        if (!ok) throw new Exception(text);
        count++;
    }

    private static string Signer(string value)
    { return Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(value)); }

    private static int Main()
    {
        string before = Environment.GetEnvironmentVariable("HTTPS_PROXY");
        string url = "http://127.0.0.1:38765/";
        var route = RouteProfile.Select("Manual", url, null);
        var app = OpenBotDesktop.LaunchInfo(route);
        Check(app.FileName == Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs", "OpenBot", "OpenBot.exe"), "standard installation only");
        Check(!app.UseShellExecute && app.Arguments == "" && app.WorkingDirectory == Path.GetDirectoryName(app.FileName),
            "no shell, project path or arguments");
        Check(app.EnvironmentVariables["HTTPS_PROXY"] == url && app.EnvironmentVariables["HTTP_PROXY"] == url, "selected proxy");
        Check(app.EnvironmentVariables["NO_PROXY"] == "localhost,127.0.0.1,::1", "loopback stays local");
        var direct = OpenBotDesktop.LaunchInfo(RouteProfile.Select("Direct", "", null));
        foreach (string key in new[] { "HTTP_PROXY", "HTTPS_PROXY", "ALL_PROXY", "WS_PROXY", "WSS_PROXY", "NODE_OPTIONS",
            "ELECTRON_RUN_AS_NODE", "NODE_TLS_REJECT_UNAUTHORIZED", "SSLKEYLOGFILE" })
            Check(direct.EnvironmentVariables[key] == null, "clean child: " + key);
        Check(app.EnvironmentVariables["HTTPS_PROXY"] == url && Environment.GetEnvironmentVariable("HTTPS_PROXY") == before,
            "isolated launch environments");
        var sig = new ProbeResult { ExitCode = 0, OutputComplete = true, StandardOutput = Signer(OpenBotDesktop.Publisher) };
        Check(OpenBotDesktop.Trusted(sig), "expected signer");
        sig.StandardOutput = Signer(OpenBotDesktop.Publisher + " Impostor");
        Check(!OpenBotDesktop.Trusted(sig), "reject partial match");
        sig.StandardOutput = Signer("SYNTHETIFY LABS");
        Check(OpenBotDesktop.Trusted(sig), "short signer");
        sig.ExitCode = 1;
        Check(!OpenBotDesktop.Trusted(sig), "signature validation failure");
        sig.ExitCode = 0; sig.TimedOut = true;
        Check(!OpenBotDesktop.Trusted(sig), "timeout");
        sig.TimedOut = false; sig.OutputComplete = false;
        Check(!OpenBotDesktop.Trusted(sig), "truncated result");
        var probe = WindowsCurlProbe.Create(new Uri(OpenBotDesktop.Catalog), new Uri(url));
        Check(!probe.Arguments.Contains("--head") && !probe.Arguments.Contains("--location") &&
            probe.Arguments.Contains("--output NUL") && probe.Arguments.Contains(url), "public GET on selected route");
        foreach (string other in new[] { "http://openrouter.ai/api/v1/models", "https://openrouter.ai/api/v1/chat/completions",
            "https://openrouter.ai/api/v1/models?x=1", "https://example.org/api/v1/models" })
        {
            bool rejected = false;
            try { WindowsCurlProbe.Create(new Uri(other), null); } catch (ArgumentException) { rejected = true; }
            Check(rejected, "catalog allowlist");
        }
        foreach (int code in new[] { 200, 301, 401, 403, 404, 429, 500 })
            Check(OpenBotDesktop.CatalogReady(new HttpsProbe(code, 200, 0, "")) == (code == 200), "strict HTTP status");
        Check(!OpenBotDesktop.CatalogReady(new HttpsProbe(200, 200, 60, "")), "transport failure");
        bool cancelled = false;
        try { using (OpenBotDesktop.Check("System", "", true, null, new CancellationToken(true))) { } }
        catch (OperationCanceledException) { cancelled = true; }
        Check(cancelled, "cancel before discovery");
        Console.WriteLine("PASS: OpenBot desktop (" + count + " assertions)");
        return 0;
    }
}
