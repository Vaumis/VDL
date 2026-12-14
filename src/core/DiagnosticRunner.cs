using System;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Runtime.InteropServices;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace VaumisDevLauncher
{
    internal sealed class ProbeResult
    {
        internal int ExitCode = -1;
        internal string Output = "";
        internal string StandardOutput; // null only for older synthetic fixtures or no captured stream
        internal bool TimedOut;
        internal bool OutputComplete;
    }
    internal static class DiagnosticRunner
    {
        // Kill only our own diagnostic process tree, never a user's interactive session.
        // Job assignment is atomic at process creation; no uncontained fallback.
        [DllImport("kernel32.dll", SetLastError=true)] private static extern IntPtr CreateJobObject(IntPtr attributes, string name);
        [DllImport("kernel32.dll", SetLastError=true)] private static extern bool SetInformationJobObject(IntPtr job, int kind, IntPtr data, uint length);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll",SetLastError=true)] private static extern bool TerminateJobObject(IntPtr job,uint exitCode);
        [StructLayout(LayoutKind.Sequential)] private struct JobAccounting
        {
            public long TotalUserTime,TotalKernelTime,ThisPeriodTotalUserTime,ThisPeriodTotalKernelTime;
            public uint TotalPageFaultCount,TotalProcesses,ActiveProcesses,TotalTerminatedProcesses;
        }
        [DllImport("kernel32.dll",SetLastError=true)]
        private static extern bool QueryInformationJobObject(IntPtr job,int kind,out JobAccounting data,uint length,IntPtr returned);
        [StructLayout(LayoutKind.Sequential)] private struct BasicLimits
        {
            public long PerProcessUserTimeLimit, PerJobUserTimeLimit;
            public uint LimitFlags;
            public UIntPtr MinimumWorkingSetSize, MaximumWorkingSetSize;
            public uint ActiveProcessLimit;
            public UIntPtr Affinity;
            public uint PriorityClass, SchedulingClass;
        }
        [StructLayout(LayoutKind.Sequential)] private struct IoCounters { public ulong A,B,C,D,E,F; }
        [StructLayout(LayoutKind.Sequential)] private struct ExtendedLimits
        {
            public BasicLimits Basic;
            public IoCounters Io;
            public UIntPtr ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed;
        }
        private static IntPtr OpenJob()
        {
            IntPtr job = CreateJobObject(IntPtr.Zero, null);
            if (job == IntPtr.Zero) throw new InvalidOperationException("Diagnostic job creation failed.");
            ExtendedLimits limits = new ExtendedLimits();
            limits.Basic.LimitFlags = 0x2000; // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
            int size = Marshal.SizeOf(typeof(ExtendedLimits));
            IntPtr buffer = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(limits, buffer, false);
                if (!SetInformationJobObject(job, 9, buffer, (uint)size))
                    throw new InvalidOperationException("Diagnostic job configuration failed.");
                return job;
            }
            catch { CloseHandle(job); throw; }
            finally { Marshal.FreeHGlobal(buffer); }
        }
        [StructLayout(LayoutKind.Sequential)] private struct SecurityAttributes
        {
            public int Length; public IntPtr Descriptor;
            [MarshalAs(UnmanagedType.Bool)] public bool Inherit;
        }
        [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] private struct StartupInfo
        {
            public int Size;
            public string Reserved, Desktop, Title;
            public uint X,Y,XSize,YSize,XChars,YChars,Fill,Flags;
            public ushort ShowWindow, ReservedSize;
            public IntPtr Reserved2, Input, Output, Error;
        }
        [StructLayout(LayoutKind.Sequential)] private struct StartupInfoEx { public StartupInfo Info; public IntPtr Attributes; }
        [StructLayout(LayoutKind.Sequential)] private struct ProcessInfo { public IntPtr Process, Thread; public uint Id, ThreadId; }
        [DllImport("kernel32.dll", SetLastError=true)] private static extern bool CreatePipe(out IntPtr read, out IntPtr write, ref SecurityAttributes attributes, uint size);
        [DllImport("kernel32.dll", SetLastError=true)] private static extern bool SetHandleInformation(IntPtr handle, uint mask, uint flags);
        [DllImport("kernel32.dll", SetLastError=true, CharSet=CharSet.Unicode)] private static extern IntPtr CreateFile(string name, uint access, uint share, ref SecurityAttributes attributes, uint disposition, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError=true)] private static extern bool InitializeProcThreadAttributeList(IntPtr list, int count, int flags, ref IntPtr size);
        [DllImport("kernel32.dll", SetLastError=true)] private static extern bool UpdateProcThreadAttribute(IntPtr list, uint flags, IntPtr attribute, IntPtr value, IntPtr size, IntPtr previous, IntPtr returned);
        [DllImport("kernel32.dll")] private static extern void DeleteProcThreadAttributeList(IntPtr list);
        [DllImport("kernel32.dll", SetLastError=true, CharSet=CharSet.Unicode)] private static extern bool CreateProcessW(string application, StringBuilder command, IntPtr processAttributes, IntPtr threadAttributes, bool inherit, uint flags, IntPtr environment, string directory, ref StartupInfoEx startup, out ProcessInfo result);
        [DllImport("kernel32.dll", SetLastError=true)] private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
        [DllImport("kernel32.dll", SetLastError=true)] private static extern bool GetExitCodeProcess(IntPtr process, out uint exit);
        private static void Close(ref IntPtr handle)
        {
            if (handle != IntPtr.Zero && handle != new IntPtr(-1)) CloseHandle(handle);
            handle = IntPtr.Zero;
        }
        private static void Require(bool result, string operation)
        {
            if (!result) throw new InvalidOperationException(operation + " failed (Win32 " + Marshal.GetLastWin32Error() + ").");
        }
        private sealed class Capture
        {
            private readonly object gate = new object();
            private readonly StringBuilder stdout = new StringBuilder(), stderr = new StringBuilder();
            private bool truncated;
            private long revision;
            internal long Revision { get { lock(gate)return revision; } }
            private void Append(char[] buffer,int n,bool error)
            {
                lock(gate)
                {
                    int take=Math.Min(n,Math.Max(0,24000-stdout.Length-stderr.Length));
                    (error?stderr:stdout).Append(buffer,0,take);
                    if(take!=n)truncated=true;
                    if(take>0)revision++;
                }
            }
            internal bool Drain(IntPtr handle, bool error,bool live=false)
            {
                try
                {
                    using (var safe = new SafeFileHandle(handle, true))
                    using (var stream = new FileStream(safe, FileAccess.Read, 4096, false))
                    using (var reader = new StreamReader(stream, Encoding.UTF8, true, 4096))
                    {
                        char[] buffer = new char[2048];
                        int n;
                        if(live)
                        {
                            int ch; n=0;
                            while((ch=reader.Read())!=-1)
                            {
                                buffer[n++]=(char)ch;
                                if(ch=='\r'||ch=='\n'||n==buffer.Length){Append(buffer,n,error);n=0;}
                            }
                            if(n>0)Append(buffer,n,error);
                        }
                        else while ((n = reader.Read(buffer, 0, buffer.Length)) != 0)Append(buffer,n,error);
                    }
                    return true;
                }
                catch (IOException) { return false; }
                catch (ObjectDisposedException) { return false; }
            }
            internal ProbeResult Result(int exit, bool complete)
            {
                lock (gate)
                {
                    return new ProbeResult { ExitCode = exit,
                        StandardOutput = stdout.ToString(),
                        Output = stdout.ToString() + (stdout.Length + stderr.Length < 24000 ? "\n" : "") + stderr.ToString(),
                        OutputComplete = complete && !truncated };
                }
            }
        }
        private static IntPtr EnvironmentBlock(ProcessStartInfo psi)
        {
            var entries = new List<string>();
            foreach (DictionaryEntry item in psi.EnvironmentVariables)
            {
                string key = (string)item.Key, value = (string)item.Value;
                if (key.IndexOf('=') >= 0 || key.IndexOf('\0') >= 0 || (value ?? "").IndexOf('\0') >= 0)
                    throw new ArgumentException("Invalid child environment.");
                entries.Add(key + "=" + value);
            }
            entries.Sort(StringComparer.OrdinalIgnoreCase);
            return Marshal.StringToHGlobalUni(String.Join("\0", entries.ToArray()) + "\0\0");
        }
        [DllImport("kernel32.dll", EntryPoint="CreateProcessW", SetLastError=true, CharSet=CharSet.Unicode)]
        private static extern bool CreateInteractiveProcess(string application, StringBuilder command, IntPtr processAttributes, IntPtr threadAttributes, bool inherit, uint flags, IntPtr environment, string directory, ref StartupInfo startup, out ProcessInfo result);

        // Independent interactive console: no diagnostic job and no inherited pipe handles.
        // Closing the launcher must not end the user's development session.
        internal static bool IsConsoleControlExit(int exit)
        {return unchecked((uint)exit)==0xC000013AU;}
        internal static string DescribeInteractiveExit(int exit)
        {
            if(exit==0)return "normal exit";
            if(IsConsoleControlExit(exit))return "Windows console control exit (0xC000013A); initiator unknown";
            return "nonzero exit";
        }
        internal static int StartInteractive(ProcessStartInfo psi)
        {
            Task<int?> unused;
            return StartInteractiveCore(psi,false,false,CancellationToken.None,out unused);
        }
        internal static int StartInteractiveObserved(ProcessStartInfo psi,out Task<int?> earlyExit)
        {return StartInteractiveCore(psi,true,false,CancellationToken.None,out earlyExit);}
        internal static int StartInteractiveTracked(ProcessStartInfo psi,CancellationToken token,out Task<int?> exit)
        {return StartInteractiveCore(psi,true,true,token,out exit);}
        private static int StartInteractiveCore(ProcessStartInfo psi,bool observe,bool trackLifetime,CancellationToken token,out Task<int?> earlyExit)
        {
            earlyExit=null;
            token.ThrowIfCancellationRequested();
            if (psi == null || !Path.IsPathRooted(psi.FileName) || !File.Exists(psi.FileName))
                throw new ArgumentException("Absolute executable required.");
            if (!Directory.Exists(psi.WorkingDirectory) || psi.UseShellExecute ||
                psi.RedirectStandardInput || psi.RedirectStandardOutput || psi.RedirectStandardError)
                throw new ArgumentException("Interactive process requires an existing project and no redirected handles.");
            IntPtr env = IntPtr.Zero;
            ProcessInfo proc = new ProcessInfo();
            try
            {
                env = EnvironmentBlock(psi);
                var startup = new StartupInfo { Size = Marshal.SizeOf(typeof(StartupInfo)) };
                // CREATE_NEW_CONSOLE | CREATE_UNICODE_ENVIRONMENT
                if(!CreateInteractiveProcess(psi.FileName, new StringBuilder("\"" + psi.FileName + "\" " + psi.Arguments),
                    IntPtr.Zero, IntPtr.Zero, false, 0x00000410, env, psi.WorkingDirectory, ref startup, out proc))
                    throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(),"Interactive console creation failed.");
                if(observe)
                {
                    // Observe this exact process handle, not a potentially reused PID.
                    // Closing our observation handle never terminates an interactive session.
                    IntPtr observed=proc.Process;
                    earlyExit=Task.Factory.StartNew<int?>(delegate
                    {
                        try
                        {
                            uint wait;
                            do
                            {
                                if(token.IsCancellationRequested)return null;
                                wait=WaitForSingleObject(observed,trackLifetime?250U:2000U);
                            }while(trackLifetime&&wait==258);
                            if(wait==258)return null;
                            Require(wait==0,"interactive start observation");
                            uint exit;Require(GetExitCodeProcess(observed,out exit),"interactive exit status");
                            return unchecked((int)exit);
                        }
                        finally{CloseHandle(observed);}
                    },CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
                    proc.Process=IntPtr.Zero;
                }
                return checked((int)proc.Id);
            }
            finally
            {
                Close(ref proc.Thread); Close(ref proc.Process);
                if (env != IntPtr.Zero) Marshal.FreeHGlobal(env);
            }
        }

        // Separate opt-in ownership API. Existing independent interactive launch paths are unchanged.
        // The job has no elapsed-time limit; disposal explicitly ends only the owned tree.
        internal sealed class OwnedInteractiveSession : IDisposable
        {
            private readonly object gate = new object();
            private IntPtr job, process;
            internal readonly int ProcessId;
            internal OwnedInteractiveSession(IntPtr ownedJob, IntPtr ownedProcess, int id)
            { job=ownedJob; process=ownedProcess; ProcessId=id; }
            internal bool IsRootRunning
            {
                get
                {
                    lock(gate)
                    {
                        if(process==IntPtr.Zero)return false;
                        uint result=WaitForSingleObject(process,0);
                        if(result==258)return true;
                        Require(result==0,"owned interactive observation");
                        return false;
                    }
                }
            }
            // Exit evidence comes from the original owned handle, never from PID lookup.
            internal bool TryGetRootExit(out int exitCode)
            {
                lock(gate)
                {
                    exitCode=0;
                    if(process==IntPtr.Zero)return false;
                    uint wait=WaitForSingleObject(process,0);
                    if(wait==258)return false;
                    Require(wait==0,"owned interactive exit observation");
                    uint exit;
                    Require(GetExitCodeProcess(process,out exit),"owned interactive exit status");
                    exitCode=unchecked((int)exit);
                    return true;
                }
            }
            internal int ActiveProcessCount
            {
                get
                {
                    lock(gate)
                    {
                        if(job==IntPtr.Zero)return 0;
                        JobAccounting accounting;
                        Require(QueryInformationJobObject(job,1,out accounting,(uint)Marshal.SizeOf(typeof(JobAccounting)),IntPtr.Zero),"owned job accounting");
                        return checked((int)accounting.ActiveProcesses);
                    }
                }
            }
            internal bool HasActiveProcesses { get { return ActiveProcessCount!=0; } }
            // Explicit termination keeps the owned job handle available for subsequent
            // accounting. Closing a handle alone cannot prove that all processes exited.
            internal void RequestTermination()
            {
                lock(gate)
                {
                    if(job==IntPtr.Zero||!HasActiveProcesses)return;
                    Require(TerminateJobObject(job,1),"owned job termination");
                }
            }
            // Wait for the official client to finish naturally after the user requests exit.
            // No console control event is broadcast and no other process is addressed by PID.
            // This observes the root only; descendants remain owned until explicit cleanup.
            internal bool WaitForRootExit(int milliseconds)
            {
                if(milliseconds<0||milliseconds>5000)throw new ArgumentOutOfRangeException("milliseconds");
                lock(gate)
                {
                    if(process==IntPtr.Zero)return true;
                    uint result=WaitForSingleObject(process,(uint)milliseconds);
                    if(result==258)return false;
                    Require(result==0,"owned interactive exit wait");
                    return true;
                }
            }
            public void Dispose()
            {
                lock(gate)
                {
                    Close(ref job); Close(ref process);
                }
            }
        }

        // Own only sessions created through this registry. No external process lookup.
        internal sealed class OwnedCliRegistry : IDisposable
        {
            private readonly object gate=new object();
            private readonly List<OwnedInteractiveSession> codex=new List<OwnedInteractiveSession>();
            private readonly List<OwnedInteractiveSession> claude=new List<OwnedInteractiveSession>();
            private bool closed;
            private List<OwnedInteractiveSession> Select(string client)
            {
                if(client=="codex")return codex;
                if(client=="claude")return claude;
                throw new ArgumentException("Unknown CLI client.","client");
            }
            internal OwnedInteractiveSession Start(string client,ProcessStartInfo psi,CancellationToken token)
            {
                lock(gate)
                {
                    if(closed)throw new ObjectDisposedException("OwnedCliRegistry");
                    var sessions=Select(client);
                    var session=StartOwnedInteractive(psi,token);
                    try{sessions.Add(session);return session;}
                    catch{session.Dispose();throw;}
                }
            }
            internal int RunningRoots(string client)
            {
                lock(gate)
                {
                    int count=0;
                    foreach(var session in Select(client))if(session.IsRootRunning)count++;
                    return count;
                }
            }
            internal int ActiveTrees(string client)
            {
                lock(gate)
                {
                    int count=0;
                    foreach(var session in Select(client))if(session.HasActiveProcesses)count++;
                    return count;
                }
            }
            internal int ActiveProcesses(string client)
            {
                lock(gate)
                {
                    int count=0;
                    foreach(var session in Select(client))count=checked(count+session.ActiveProcessCount);
                    return count;
                }
            }
            // Never reap based on root exit alone: a live descendant may still own work.
            internal int ReapCompleted(string client)
            {
                lock(gate)
                {
                    var sessions=Select(client);
                    int removed=0;
                    for(int i=sessions.Count-1;i>=0;i--)
                    {
                        if(sessions[i].HasActiveProcesses)continue;
                        sessions[i].Dispose();sessions.RemoveAt(i);removed++;
                    }
                    return removed;
                }
            }
            private static void Stop(List<OwnedInteractiveSession> sessions)
            {
                foreach(var session in sessions)session.Dispose();
                sessions.Clear();
            }
            // Explicit forceful cleanup only, after the caller has handled user confirmation.
            internal bool Disconnect(string client)
            {
                lock(gate)
                {
                    var sessions=Select(client);
                    Exception failure=null;
                    foreach(var session in sessions)
                    {
                        try{session.RequestTermination();}
                        catch(Exception ex){if(failure==null)failure=ex;}
                    }
                    if(failure!=null)throw new InvalidOperationException("One or more owned termination requests could not be confirmed.",failure);
                    // Only the timer/reaper releases handles once job accounting is empty.
                    // Do not wait on the UI thread, and do not touch another provider.
                    foreach(var session in sessions)if(session.HasActiveProcesses)return false;
                    return true;
                }
            }
            public void Dispose()
            {
                lock(gate)
                {
                    closed=true;
                    Stop(codex);Stop(claude);
                }
            }
        }

        internal static OwnedInteractiveSession StartOwnedInteractive(ProcessStartInfo psi,CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if(psi==null||!Path.IsPathRooted(psi.FileName)||!File.Exists(psi.FileName))
                throw new ArgumentException("Absolute executable required.");
            if(!Directory.Exists(psi.WorkingDirectory)||psi.UseShellExecute||
                psi.RedirectStandardInput||psi.RedirectStandardOutput||psi.RedirectStandardError)
                throw new ArgumentException("Interactive process requires an existing project and no redirected handles.");
            IntPtr job=IntPtr.Zero,list=IntPtr.Zero,jobs=IntPtr.Zero,env=IntPtr.Zero;
            bool listReady=false;
            ProcessInfo proc=new ProcessInfo();
            try
            {
                job=OpenJob();
                IntPtr bytes=IntPtr.Zero;
                InitializeProcThreadAttributeList(IntPtr.Zero,1,0,ref bytes);
                if(bytes==IntPtr.Zero)throw new InvalidOperationException("Startup attributes unavailable.");
                list=Marshal.AllocHGlobal(bytes);
                Require(InitializeProcThreadAttributeList(list,1,0,ref bytes),"owned startup attributes");
                listReady=true;
                jobs=Marshal.AllocHGlobal(IntPtr.Size);Marshal.WriteIntPtr(jobs,job);
                Require(UpdateProcThreadAttribute(list,0,new IntPtr(0x0002000D),jobs,new IntPtr(IntPtr.Size),IntPtr.Zero,IntPtr.Zero),"owned creation-time job assignment");
                var startup=new StartupInfoEx{Attributes=list};
                startup.Info.Size=Marshal.SizeOf(typeof(StartupInfoEx));
                env=EnvironmentBlock(psi);
                token.ThrowIfCancellationRequested();
                // EXTENDED_STARTUPINFO_PRESENT | CREATE_NEW_CONSOLE | CREATE_UNICODE_ENVIRONMENT
                Require(CreateProcessW(psi.FileName,new StringBuilder("\""+psi.FileName+"\" "+psi.Arguments),
                    IntPtr.Zero,IntPtr.Zero,false,0x00080410,env,psi.WorkingDirectory,ref startup,out proc),"owned interactive creation");
                token.ThrowIfCancellationRequested();
                var result=new OwnedInteractiveSession(job,proc.Process,checked((int)proc.Id));
                job=IntPtr.Zero;proc.Process=IntPtr.Zero;
                return result;
            }
            finally
            {
                Close(ref job);Close(ref proc.Thread);Close(ref proc.Process);
                if(listReady)DeleteProcThreadAttributeList(list);
                foreach(IntPtr memory in new IntPtr[]{list,jobs,env})if(memory!=IntPtr.Zero)Marshal.FreeHGlobal(memory);
            }
        }

        internal static ProbeResult Run(ProcessStartInfo psi, int timeout, CancellationToken token)
        {return Run(psi,timeout,token,null);}
        // Optional observer receives only a bounded in-memory snapshot; callers must classify before displaying anything.
        internal static ProbeResult Run(ProcessStartInfo psi, int timeout, CancellationToken token,Action<string> observe)
        {
            if (timeout <= 0) throw new ArgumentOutOfRangeException("timeout");
            if (!Path.IsPathRooted(psi.FileName) || !File.Exists(psi.FileName)) throw new ArgumentException("Absolute executable required.");
            token.ThrowIfCancellationRequested();
            Stopwatch clock = Stopwatch.StartNew();
            IntPtr job = IntPtr.Zero, readOut = IntPtr.Zero, writeOut = IntPtr.Zero, readErr = IntPtr.Zero, writeErr = IntPtr.Zero, input = IntPtr.Zero;
            IntPtr list = IntPtr.Zero, handles = IntPtr.Zero, jobs = IntPtr.Zero, env = IntPtr.Zero;
            bool listReady = false;
            ProcessInfo proc = new ProcessInfo();
            try
            {
                job = OpenJob();
                var sa = new SecurityAttributes { Length=Marshal.SizeOf(typeof(SecurityAttributes)), Inherit=true };
                Require(CreatePipe(out readOut, out writeOut, ref sa, 0), "stdout pipe");
                Require(SetHandleInformation(readOut, 1, 0), "stdout inheritance");
                Require(CreatePipe(out readErr, out writeErr, ref sa, 0), "stderr pipe");
                Require(SetHandleInformation(readErr, 1, 0), "stderr inheritance");
                input = CreateFile("NUL", 0x80000000, 3, ref sa, 3, 0, IntPtr.Zero);
                Require(input != new IntPtr(-1), "stdin NUL");
                IntPtr bytes = IntPtr.Zero;
                InitializeProcThreadAttributeList(IntPtr.Zero, 2, 0, ref bytes);
                if (bytes == IntPtr.Zero) throw new InvalidOperationException("Startup attributes unavailable.");
                list = Marshal.AllocHGlobal(bytes);
                Require(InitializeProcThreadAttributeList(list, 2, 0, ref bytes), "startup attributes");
                listReady = true;
                handles = Marshal.AllocHGlobal(3 * IntPtr.Size);
                Marshal.WriteIntPtr(handles, 0, input); Marshal.WriteIntPtr(handles, IntPtr.Size, writeOut); Marshal.WriteIntPtr(handles, 2*IntPtr.Size, writeErr);
                jobs = Marshal.AllocHGlobal(IntPtr.Size); Marshal.WriteIntPtr(jobs, job);
                Require(UpdateProcThreadAttribute(list, 0, new IntPtr(0x00020002), handles, new IntPtr(3*IntPtr.Size), IntPtr.Zero, IntPtr.Zero), "handle allowlist");
                Require(UpdateProcThreadAttribute(list, 0, new IntPtr(0x0002000D), jobs, new IntPtr(IntPtr.Size), IntPtr.Zero, IntPtr.Zero), "creation-time job assignment");
                var startup = new StartupInfoEx { Attributes=list };
                startup.Info.Size=Marshal.SizeOf(typeof(StartupInfoEx)); startup.Info.Flags=0x100;
                startup.Info.Input=input; startup.Info.Output=writeOut; startup.Info.Error=writeErr;
                env=EnvironmentBlock(psi);
                token.ThrowIfCancellationRequested();
                // EXTENDED_STARTUPINFO_PRESENT | CREATE_UNICODE_ENVIRONMENT | CREATE_NO_WINDOW
                Require(CreateProcessW(psi.FileName, new StringBuilder("\""+psi.FileName+"\" "+psi.Arguments), IntPtr.Zero, IntPtr.Zero, true, 0x08080400, env, psi.WorkingDirectory, ref startup, out proc), "isolated process creation");
                Close(ref writeOut); Close(ref writeErr); Close(ref input); Close(ref proc.Thread);
                var capture = new Capture();
                IntPtr o = readOut, e = readErr;
                Task<bool> a = Task.Factory.StartNew(delegate { return capture.Drain(o, false,observe!=null); }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
                readOut = IntPtr.Zero;
                Task<bool> b = Task.Factory.StartNew(delegate { return capture.Drain(e, true,observe!=null); }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
                readErr = IntPtr.Zero;
                long lastRevision=-1,nextObservation=0;
                while (true)
                {
                    token.ThrowIfCancellationRequested();
                    if(observe!=null&&clock.ElapsedMilliseconds>=nextObservation)
                    {
                        nextObservation=clock.ElapsedMilliseconds+500;
                        long revision=capture.Revision;
                        if(revision!=lastRevision){lastRevision=revision;observe(capture.Result(-1,false).Output);}
                    }
                    long remaining = timeout - clock.ElapsedMilliseconds;
                    if (remaining <= 0) return new ProbeResult { TimedOut=true };
                    uint result = WaitForSingleObject(proc.Process, (uint)Math.Min(100, remaining));
                    if (result == 0) break;
                    if (result != 258) throw new InvalidOperationException("Diagnostic process wait failed.");
                }
                uint exit;
                Require(GetExitCodeProcess(proc.Process, out exit), "exit status");
                // Closing the non-inherited job kills descendants before waiting for pipe EOF.
                Close(ref job);
                bool drained = Task.WaitAll(new Task[] { a,b }, 1500);
                token.ThrowIfCancellationRequested();
                ProbeResult final=capture.Result(unchecked((int)exit), drained && a.Result && b.Result);
                if(observe!=null)observe(final.Output);
                return final;
            }
            finally
            {
                Close(ref job); Close(ref proc.Thread); Close(ref proc.Process);
                Close(ref readOut); Close(ref readErr); Close(ref writeOut); Close(ref writeErr); Close(ref input);
                if (listReady) DeleteProcThreadAttributeList(list);
                foreach (IntPtr memory in new IntPtr[] { list, handles, jobs, env }) if (memory != IntPtr.Zero) Marshal.FreeHGlobal(memory);
            }
        }
    }
}
