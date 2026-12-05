using System;
using System.Diagnostics;
using System.IO;

namespace LegaiaReborn
{
    static class MysticsLaunch
    {
        public static Process Start(string directory, string textureIndex, string profile, bool terrainEnabled)
        {
            string executable = Path.Combine(directory, "Legaia2.exe");
            if (!File.Exists(executable)) throw new FileNotFoundException("Build Legaia 2 before starting it.", executable);
            var start = new ProcessStartInfo { FileName = executable, WorkingDirectory = directory, UseShellExecute = false };
            bool original = profile == GraphicsProfile.Original;
            if (!original && !String.IsNullOrEmpty(textureIndex))
            {
                if (!File.Exists(textureIndex)) throw new IOException("The selected texture index is missing. Update it in Mods.");
                start.EnvironmentVariables["PS2_TEX_OVERRIDES"] = textureIndex;
            }
            // The standalone runtime derives the look and text filters from settings.ini.
            start.EnvironmentVariables["PS2_SCALE"] = original ? "1" : "4";
            start.EnvironmentVariables.Remove("PS2_LOOK");
            start.EnvironmentVariables.Remove("PS2_SHARP_2D");
            start.EnvironmentVariables.Remove("PS2_ANTI_BLUR");
            if (original)
            {
                start.EnvironmentVariables.Remove("PS2_GS_SHADER");
                start.EnvironmentVariables["PS2_TEX_OVERRIDES"] = "0";
                start.EnvironmentVariables["PS2_TEX_OVERRIDE_DIR"] = "0";
                start.EnvironmentVariables["PS2_WIDE_UI"] = "0";
            }
            else if (!String.IsNullOrEmpty(textureIndex)) start.EnvironmentVariables["PS2_TEX_OVERRIDE_DIR"] = "0";
            try { using (File.Open(executable, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { } }
            catch (IOException) { throw new IOException("Close the current Legaia 2 session before starting another graphics profile."); }
            if (terrainEnabled && !original && !start.EnvironmentVariables.ContainsKey("PS2_GS_SHADER"))
            {
                string shader = Path.Combine(directory, TerrainDetail.Filename);
                try
                {
                    if (!File.Exists(shader)) shader = TerrainDetail.Prepare(directory, directory);
                    if (shader != null) start.EnvironmentVariables["PS2_GS_SHADER"] = shader;
                }
                // A missing or unwritable optional shader leaves the built-in renderer in use.
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            GraphicsProfile.Apply(directory, profile);
            return Process.Start(start);
        }
    }
}
