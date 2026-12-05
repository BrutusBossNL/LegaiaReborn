using System;
using System.Diagnostics;
using System.IO;

namespace LegaiaReborn
{
    static class MysticsLaunch
    {
        public static Process Start(string directory, string textureIndex)
        {
            string executable = Path.Combine(directory, "Legaia2.exe");
            if (!File.Exists(executable)) throw new FileNotFoundException("Build Legaia 2 before starting it.", executable);
            var start = new ProcessStartInfo { FileName = executable, WorkingDirectory = directory, UseShellExecute = false };
            if (!String.IsNullOrEmpty(textureIndex))
            {
                if (!File.Exists(textureIndex)) throw new IOException("The selected texture index is missing. Update it in Mods.");
                start.EnvironmentVariables["PS2_TEX_OVERRIDES"] = textureIndex;
            }
            return Process.Start(start);
        }
    }
}
