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
        if(args.Length==1 && args[0]=="--synthetic-owned-wait"){Thread.Sleep(30000);return 0;}
        if(args.Length==1 && args[0]=="--synthetic-owned-descendant")
        {
            using(var child=Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,"--synthetic-owned-wait"){UseShellExecute=false}))
            {
                if(child==null)return 1;
            }
            return 0;
        }
        if(args.Length==1 && args[0]=="--synthetic-exit")return 17;
        if(args.Length==1 && args[0]=="--synthetic-control-exit")return unchecked((int)0xC000013AU);
        if(args.Length==1 && args[0]=="--synthetic-delayed-exit"){Thread.Sleep(2600);return 23;}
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
            var early=new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,"--synthetic-exit"){UseShellExecute=false,WorkingDirectory=dir};
            System.Threading.Tasks.Task<int?> observation;
            Check(DiagnosticRunner.StartInteractiveObserved(early,out observation)>0,"observed interactive process identity");
            Check(observation.Wait(8000)&&observation.Result==17,"exact early exit status captured");
            var interrupted=new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,"--synthetic-control-exit"){UseShellExecute=false,WorkingDirectory=dir};
            Check(DiagnosticRunner.StartInteractiveObserved(interrupted,out observation)>0,"observe control-exit fixture");
            Check(observation.Wait(8000)&&observation.Result.HasValue&&DiagnosticRunner.IsConsoleControlExit(observation.Result.Value),"Windows control exit distinguished");
            Check(DiagnosticRunner.DescribeInteractiveExit(unchecked((int)0xC000013AU)).Contains("initiator unknown"),"do not attribute control exit to user");
            Check(!DiagnosticRunner.IsConsoleControlExit(17)&&!DiagnosticRunner.IsConsoleControlExit(0),"ordinary exits distinct");
            using(var observerCancellation=new CancellationTokenSource())
            {
                var delayed=new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,"--synthetic-delayed-exit"){UseShellExecute=false,WorkingDirectory=dir};
                System.Threading.Tasks.Task<int?> lifetime;
                Check(DiagnosticRunner.StartInteractiveTracked(delayed,observerCancellation.Token,out lifetime)>0,"tracked process identity");
                Check(lifetime.Wait(8000)&&lifetime.Result==23,"capture exit after startup window");
                int pid2=DiagnosticRunner.StartInteractiveTracked(delayed,observerCancellation.Token,out lifetime);
                using(var child=Process.GetProcessById(pid2))
                {
                    observerCancellation.Cancel();
                    Check(lifetime.Wait(2000)&&lifetime.Result==null,"cancel observation only");
                    Check(!child.HasExited,"cancelling observation did not terminate child");
                    Check(child.WaitForExit(8000),"child completed independently");
                }
            }
            var ownedPsi=new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,"--synthetic-owned-wait"){UseShellExecute=false,WorkingDirectory=dir};
            using(var first=DiagnosticRunner.StartOwnedInteractive(ownedPsi,CancellationToken.None))
            using(var firstProcess=Process.GetProcessById(first.ProcessId))
            using(var second=DiagnosticRunner.StartOwnedInteractive(ownedPsi,CancellationToken.None))
            using(var secondProcess=Process.GetProcessById(second.ProcessId))
            {
                Check(first.IsRootRunning&&second.IsRootRunning,"independent owned sessions start");
                Check(!first.WaitForRootExit(100),"bounded wait does not stop running root");
                Check(first.IsRootRunning&&second.IsRootRunning,"wait leaves both sessions active");
                bool invalidWait=false;
                try{first.WaitForRootExit(5001);}catch(ArgumentOutOfRangeException){invalidWait=true;}
                Check(invalidWait,"unbounded shutdown wait rejected");
                using(var cancelled=new CancellationTokenSource())
                {
                    cancelled.Cancel();
                    bool rejected=false;
                    try{using(var unexpected=DiagnosticRunner.StartOwnedInteractive(ownedPsi,cancelled.Token)){}}
                    catch(OperationCanceledException){rejected=true;}
                    Check(rejected,"cancelled start rejected");
                }
                Thread.Sleep(2600);
                Check(first.IsRootRunning&&second.IsRootRunning,"owned sessions outlive startup observation");
                first.Dispose();
                Check(firstProcess.WaitForExit(8000),"explicit disposal terminates first owned root");
                Check(!first.IsRootRunning&&second.IsRootRunning,"first disconnect leaves second session running");
                first.Dispose();
                Check(second.IsRootRunning,"repeated disconnect is isolated");
                second.Dispose();
                Check(secondProcess.WaitForExit(8000),"second owned root terminates independently");
            }
            var naturalPsi=new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,"--synthetic-delayed-exit"){UseShellExecute=false,WorkingDirectory=dir};
            using(var natural=DiagnosticRunner.StartOwnedInteractive(naturalPsi,CancellationToken.None))
            {
                Check(natural.WaitForRootExit(5000),"natural root exit observed");
                Check(!natural.IsRootRunning,"natural exit is not reported running");
            }
            using(var registry=new DiagnosticRunner.OwnedCliRegistry())
            {
                var codexOne=registry.Start("codex",ownedPsi,CancellationToken.None);
                var codexTwo=registry.Start("codex",ownedPsi,CancellationToken.None);
                var claudeOne=registry.Start("claude",ownedPsi,CancellationToken.None);
                using(var independent=DiagnosticRunner.StartOwnedInteractive(ownedPsi,CancellationToken.None))
                using(var firstRoot=Process.GetProcessById(codexOne.ProcessId))
                using(var secondRoot=Process.GetProcessById(codexTwo.ProcessId))
                using(var claudeRoot=Process.GetProcessById(claudeOne.ProcessId))
                {
                    Check(registry.RunningRoots("codex")==2&&registry.RunningRoots("claude")==1,"registry separates providers");
                    registry.Disconnect("codex");
                    Check(firstRoot.WaitForExit(8000)&&secondRoot.WaitForExit(8000),"all selected provider roots stopped");
                    Stopwatch exitAccounting=Stopwatch.StartNew();
                    while(registry.ActiveTrees("codex")!=0&&exitAccounting.ElapsedMilliseconds<8000)Thread.Sleep(25);
                    Check(registry.ActiveTrees("codex")==0,"owned accounting confirms selected jobs empty");
                    int observedExit;
                    Check(codexOne.TryGetRootExit(out observedExit)&&observedExit==1,"explicit termination retains exit evidence");
                    Check(registry.RunningRoots("codex")==0&&registry.RunningRoots("claude")==1,"other provider remains active");
                    Check(registry.Disconnect("codex"),"repeated disconnect confirms empty jobs");
                    Check(registry.ReapCompleted("codex")==2,"only confirmed empty selected jobs released");
                    Check(independent.IsRootRunning,"unregistered session not affected");
                    registry.Dispose();
                    Check(claudeRoot.WaitForExit(8000)&&independent.IsRootRunning,"registry close stops only owned sessions");
                    bool closedRejected=false;
                    try{registry.Start("codex",ownedPsi,CancellationToken.None);}catch(ObjectDisposedException){closedRejected=true;}
                    Check(closedRejected,"closed registry rejects new sessions");
                }
            }
            using(var registry=new DiagnosticRunner.OwnedCliRegistry())
            {
                var descendantPsi=new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,"--synthetic-owned-descendant"){UseShellExecute=false,WorkingDirectory=dir};
                var tree=registry.Start("codex",descendantPsi,CancellationToken.None);
                Check(tree.WaitForRootExit(5000),"root with live descendant exits");
                Check(!tree.IsRootRunning&&tree.HasActiveProcesses,"live descendant remains in owned job");
                Check(registry.ReapCompleted("codex")==0&&tree.HasActiveProcesses,"reaping never terminates live descendant");
                var finished=registry.Start("codex",naturalPsi,CancellationToken.None);
                Check(finished.WaitForRootExit(5000),"second root naturally exits");
                Stopwatch settle=Stopwatch.StartNew();
                while(finished.HasActiveProcesses&&settle.ElapsedMilliseconds<2000)Thread.Sleep(25);
                Check(registry.ReapCompleted("codex")==1&&tree.HasActiveProcesses,"only empty tree reaped");
                registry.Disconnect("codex");
                Stopwatch stoppedTree=Stopwatch.StartNew();
                while(tree.HasActiveProcesses&&stoppedTree.ElapsedMilliseconds<8000)Thread.Sleep(25);
                Check(!tree.HasActiveProcesses,"explicit cleanup confirms descendant exit before releasing handle");
                Check(registry.Disconnect("codex")&&registry.ReapCompleted("codex")==1,"confirmed empty descendant tree is released");
                Check(registry.ActiveTrees("codex")==0,"no active owned trees after cleanup");
            }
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
