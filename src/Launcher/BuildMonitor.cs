using System;
using System.Diagnostics;
using System.IO;

namespace LegaiaReborn
{
    static class BuildMonitor
    {
        public const string ScriptName = "build-windows.bat";

        public static int Run(string directory, string logPath, Action<string> publish)
        {
            directory = Path.GetFullPath(directory);
            if (!File.Exists(Path.Combine(directory, ScriptName)))
                throw new FileNotFoundException("The selected directory does not contain " + ScriptName + ".");

            var start = new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe"),
                // The selected path is passed as a working directory, never as shell source.
                Arguments = "/d /s /c .\\" + ScriptName,
                WorkingDirectory = directory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                RedirectStandardInput = true
            };

            Directory.CreateDirectory(Path.GetDirectoryName(logPath));
            using (var file = new FileStream(logPath, FileMode.Create, FileAccess.Write, FileShare.Read))
            using (var writer = new StreamWriter(file) { AutoFlush = true })
            using (var process = new Process { StartInfo = start })
            {
                IOException logError = null;
                object gate = new object();
                Action<string> write = delegate(string line)
                {
                    if (line == null) return;
                    lock (gate)
                    {
                        if (logError == null)
                        {
                            try { writer.WriteLine(line); }
                            catch (IOException error) { logError = error; }
                        }
                        publish(line);
                    }
                };
                process.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e) { write(e.Data); };
                process.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e) { write(e.Data == null ? null : "[stderr] " + e.Data); };
                if (!process.Start()) throw new IOException("Unable to start the build script.");
                // Mystics pauses before exiting when double-clicked. EOF lets it return here.
                process.StandardInput.Close();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                process.WaitForExit();
                if (logError != null) publish("Build log could not be completed: " + logError.Message);
                return process.ExitCode;
            }
        }
    }
}
