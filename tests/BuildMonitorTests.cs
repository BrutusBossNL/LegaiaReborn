using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using LegaiaReborn;

static class BuildMonitorTests
{
    public static void Run()
    {
        string directory = Path.Combine(Path.GetTempPath(), "PS2 build & test " + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string script = Path.Combine(directory, BuildMonitor.ScriptName);
        string log = Path.Combine(directory, "build.log");
        try
        {
            File.WriteAllText(script, "@echo off\r\necho building\r\n" +
                ":wait\r\nif not exist release.txt goto wait\r\n" +
                "echo compiler error 1>&2\r\npause >nul\r\nexit /b 19\r\n");
            var lines = new ConcurrentQueue<string>();
            using (var firstLine = new ManualResetEventSlim())
            {
                var result = Task.Run(() => BuildMonitor.Run(directory, log, line =>
                {
                    lines.Enqueue(line);
                    if (line == "building") firstLine.Set();
                }));
                bool receivedDuringBuild;
                try { receivedDuringBuild = firstLine.Wait(5000) && !result.IsCompleted; }
                finally { File.WriteAllText(Path.Combine(directory, "release.txt"), "continue"); }
                if (!result.Wait(5000) || result.Result != 19 || !receivedDuringBuild ||
                    !Array.Exists(lines.ToArray(), line => line.TrimEnd() == "[stderr] compiler error") ||
                    !File.ReadAllText(log).Contains("[stderr] compiler error"))
                    throw new Exception("Build monitoring lost live output, logging, stderr or exit status.");
            }
            File.WriteAllText(script, "@echo off\r\necho finished\r\nexit /b 0\r\n");
            if (BuildMonitor.Run(directory, log, line => { }) != 0 || !File.ReadAllText(log).Contains("finished"))
                throw new Exception("Build monitoring did not report a successful retry.");
            Console.WriteLine("PASS build monitor live output, stderr, log, pause, failure status and retry");
        }
        finally
        {
            File.Delete(Path.Combine(directory, "release.txt"));
            File.Delete(log);
            File.Delete(script);
            Directory.Delete(directory);
        }
    }
}
