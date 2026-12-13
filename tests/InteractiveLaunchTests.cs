using System;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Runtime.InteropServices;
using VaumisDevLauncher;

internal static class InteractiveLaunchTests
{
    [DllImport("kernel32.dll")] private static extern uint GetConsoleCP();
    private static int count;
    private static void Check(bool yes,string message) { if(!yes) throw new Exception(message); count++; }
    private static int Main(string[] args)
    {
        if(args.Length==1 && args[0]=="--synthetic-child")
        {
            string target=Path.Combine(Environment.CurrentDirectory,"child-result.txt");
            File.WriteAllText(target, (GetConsoleCP()!=0 ? "console" : "no-console")+"|"+Environment.GetEnvironmentVariable("VAUMIS_TEST_ONLY"));
            return 0;
        }
        string dir=Path.Combine(Path.GetTempPath(),"vaumis-interactive-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var psi=new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,"--synthetic-child") { UseShellExecute=false, WorkingDirectory=dir };
            string before=Environment.GetEnvironmentVariable("VAUMIS_TEST_ONLY");
            psi.EnvironmentVariables["VAUMIS_TEST_ONLY"]="child-only";
            int pid=DiagnosticRunner.StartInteractive(psi);
            Check(pid>0,"new process identity");
            string result=Path.Combine(dir,"child-result.txt");
            Stopwatch watch=Stopwatch.StartNew();
            while(!File.Exists(result) && watch.ElapsedMilliseconds<8000) Thread.Sleep(50);
            Check(File.Exists(result),"synthetic interactive child started in selected folder");
            string value="";
            while(watch.ElapsedMilliseconds<8000)
            {
                try { value=File.ReadAllText(result); if(value.Length>0) break; }
                catch(IOException) {}
                Thread.Sleep(50);
            }
            Check(value=="console|child-only","console and scoped environment received");
            Check(Environment.GetEnvironmentVariable("VAUMIS_TEST_ONLY")==before,"parent environment preserved");
            psi.RedirectStandardOutput=true;
            bool denied=false;
            try { DiagnosticRunner.StartInteractive(psi); } catch(ArgumentException) { denied=true; }
            Check(denied,"interactive redirected handles rejected");
            // The child can write its result before Windows releases its working directory.
            // Wait only for this synthetic process; it is never a real development session.
            try
            {
                using(var child=Process.GetProcessById(pid))
                    Check(child.WaitForExit(8000),"synthetic child exited");
            }
            catch(ArgumentException){Check(true,"synthetic child already exited");}
            Console.WriteLine("PASS: "+count+" interactive-launch assertions");
            return 0;
        }
        finally
        {
            Stopwatch cleanup=Stopwatch.StartNew();
            while(true)
            {
                try{Directory.Delete(dir,true);break;}
                catch(IOException){if(cleanup.ElapsedMilliseconds>=8000)throw;Thread.Sleep(100);}
                catch(UnauthorizedAccessException){if(cleanup.ElapsedMilliseconds>=8000)throw;Thread.Sleep(100);}
            }
        }
    }
}
