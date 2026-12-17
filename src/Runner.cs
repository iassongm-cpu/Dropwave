using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace Dropwave
{
    public static class Tools
    {
        public static readonly string DirectoryPath = Path.Combine(
            Path.GetDirectoryName(typeof(Tools).Assembly.Location), "tools");
        static string Find(string name)
        {
            var path = Path.Combine(DirectoryPath, name + ".exe");
            if (File.Exists(path)) return path;
            foreach (string dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
            {
                try
                {
                    string folder = dir.Trim().Trim('"');
                    if (!Path.IsPathRooted(folder)) continue;
                    path = Path.Combine(folder, name + ".exe");
                    if (File.Exists(path)) return path;
                }
                catch (ArgumentException) { }
            }
            return null;
        }

        public static string YtDlp { get; } = Find("yt-dlp");
        public static string Ffmpeg { get; } = Find("ffmpeg");
        public static string Ffprobe { get; } = Find("ffprobe");
        public static string Deno { get; } = Find("deno");

        public static void Check()
        {
            if (YtDlp == null || Ffmpeg == null || Ffprobe == null || Deno == null)
                throw new FileNotFoundException("A download component is missing. Restore the tools folder next to Dropwave.exe and reopen the app.");
        }
    }

    // A job covers yt-dlp and its children (including the bundled Python process,
    // FFmpeg and Deno), so cancelling a download also stops their file handles.
    sealed class ChildJob : SafeHandleZeroOrMinusOneIsInvalid
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Limits
        {
            public long ProcessTime, JobTime;
            public uint Flags;
            public UIntPtr MinSet, MaxSet;
            public uint Processes;
            public UIntPtr Affinity;
            public uint Priority, Scheduling;
            public ulong Reads, Writes, Other, ReadBytes, WriteBytes, OtherBytes;
            public UIntPtr ProcessMemory, JobMemory, PeakProcessMemory, PeakJobMemory;
        }

        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr CreateJobObject(IntPtr security, string name);
        [DllImport("kernel32", SetLastError = true)]
        static extern bool SetInformationJobObject(ChildJob job, int what, ref Limits limits, int size);
        [DllImport("kernel32", SetLastError = true)]
        static extern bool AssignProcessToJobObject(ChildJob job, IntPtr process);
        [DllImport("kernel32")]
        static extern bool TerminateJobObject(ChildJob job, uint exitCode);
        [DllImport("kernel32")]
        static extern bool CloseHandle(IntPtr handle);
        protected override bool ReleaseHandle() => CloseHandle(handle);
        public ChildJob() : base(true)
        {
            SetHandle(CreateJobObject(IntPtr.Zero, null));
            var limits = new Limits { Flags = 0x2000 }; // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
            if (IsInvalid || !SetInformationJobObject(this, 9, ref limits, Marshal.SizeOf(limits)))
                throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        public void Track(Process p)
        {
            if (!AssignProcessToJobObject(this, p.Handle) && !p.HasExited)
            {
                int error = Marshal.GetLastWin32Error();
                try { p.Kill(); } catch (InvalidOperationException) { }
                throw new Win32Exception(error);
            }
        }
        public void Stop() => TerminateJobObject(this, 1);
    }

    public static class Runner
    {
        // Windows native argv escaping, including backslashes before quotes.
        internal static string Quote(string value)
        {
            var b = new StringBuilder("\"");
            int slashes = 0;
            foreach (char ch in value)
            {
                if (ch == '\\') { slashes++; continue; }
                b.Append('\\', ch == '"' ? 2 * slashes + 1 : slashes);
                b.Append(ch);
                slashes = 0;
            }
            return b.Append('\\', slashes * 2).Append('"').ToString();
        }

        public static Task<int> RunAsync(string executable, IEnumerable<string> args, string workingDirectory,
            Action<string> stdout, Action<string> stderr, CancellationToken token)
        {
            return Task.Run(() =>
            {
                token.ThrowIfCancellationRequested();
                var info = new ProcessStartInfo(executable, string.Join(" ", args.Select(Quote)))
                {
                    WorkingDirectory = workingDirectory, UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
                };
                info.EnvironmentVariables["PATH"] = Tools.DirectoryPath + ";" + info.EnvironmentVariables["PATH"];
                info.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
                using var job = new ChildJob();
                using var process = new Process { StartInfo = info };
                Exception readError = null;
                void OnData(Action<string> receive, string line)
                {
                    if (line == null || receive == null) return;
                    try { receive(line); }
                    catch (Exception ex) { Interlocked.CompareExchange(ref readError, ex, null); job.Stop(); }
                }
                process.OutputDataReceived += (_, e) => OnData(stdout, e.Data);
                process.ErrorDataReceived += (_, e) => OnData(stderr, e.Data);
                process.Start();
                job.Track(process);
                using var registration = token.Register(job.Stop);
                process.StandardInput.Close();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                process.WaitForExit(); // also drains both asynchronous readers
                token.ThrowIfCancellationRequested();
                if (readError != null) throw readError;
                return process.ExitCode;
            }, token);
        }
    }
}
