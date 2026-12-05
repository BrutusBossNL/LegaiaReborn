using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace LegaiaReborn
{
    static class BuildInstallation
    {
        public const string GameExecutable = "Legaia2.exe";
        static readonly string[] RequiredFiles = { GameExecutable, "standalone.ini", "SDL2.dll" };
        static readonly string[] OptionalFiles = { "dxcompiler.dll", "dxil.dll" };
        static readonly string[] Notices = {
            "ps2-native-recomp-MIT.txt", "mpeg-vlc-tables-NOTICE.txt", "SDL2-zlib.txt",
            "webgpu-headers-BSD-3-Clause.txt", "wgpu-native-Apache-2.0.txt", "wgpu-native-MIT.txt"
        };

        public static void CheckGameIsClosed()
        {
            Process[] running = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(GameExecutable));
            try
            {
                if (running.Length != 0) throw new IOException("Close the current Legaia 2 session before building.");
            }
            finally { foreach (Process game in running) game.Dispose(); }
        }

        public static string DiscImage(string source)
        {
            string folder = Path.Combine(source, "disc");
            string found = null;
            if (Directory.Exists(folder))
                foreach (string file in Directory.EnumerateFiles(folder, "*"))
                {
                    if (!String.Equals(Path.GetExtension(file), ".iso", StringComparison.OrdinalIgnoreCase)) continue;
                    if (found != null) throw new IOException("Keep only the ISO for this build in the Mystics disc folder.");
                    found = Path.GetFullPath(file);
                }
            if (found == null) throw new IOException("Place your ISO in the Mystics source's disc folder first.");
            return found;
        }

        public static string ValidateDestination(string destination)
        {
            if (!Path.IsPathRooted(destination)) throw new IOException("Choose a build installation folder.");
            var folder = new DirectoryInfo(destination);
            if (folder.Parent == null || File.Exists(folder.FullName))
                throw new IOException("Choose a new or empty folder for this build.");
            if (folder.Exists)
            {
                if ((folder.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Choose a regular folder for this build.");
                using (var entries = folder.EnumerateFileSystemInfos().GetEnumerator())
                    if (entries.MoveNext()) throw new IOException("Choose a new or empty folder for this build.");
            }
            return folder.FullName.TrimEnd(Path.DirectorySeparatorChar);
        }

        public static void Install(string source, string destination, string disc)
        {
            destination = ValidateDestination(destination);
            if (!Path.IsPathRooted(disc) || !File.Exists(disc)) throw new IOException("The build's ISO is unavailable.");
            string parent = Directory.GetParent(destination).FullName;
            Directory.CreateDirectory(parent);
            string staging = Path.Combine(parent, ".legaiabuild-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(staging);
            try
            {
                foreach (string file in RequiredFiles)
                    File.Copy(Path.Combine(source, file), Path.Combine(staging, file));
                foreach (string file in OptionalFiles)
                    CopyIfPresent(source, staging, file);
                string notices = Path.Combine(staging, "LICENSES");
                Directory.CreateDirectory(notices);
                foreach (string file in Notices)
                    CopyIfPresent(Path.Combine(source, "LICENSES"), notices, file);
                TerrainDetail.Prepare(source, staging);
                SceneLighting.Prepare(source, staging);

                string userdata = Path.Combine(staging, "userdata");
                Directory.CreateDirectory(userdata);
                File.WriteAllText(Path.Combine(userdata, "settings.ini"), "disc = " + disc + "\n", new UTF8Encoding(false));
                if (Directory.Exists(destination)) Directory.Delete(ValidateDestination(destination));
                Directory.Move(staging, destination);
            }
            finally
            {
                if (Directory.Exists(staging)) Directory.Delete(staging, true);
            }
        }

        static void CopyIfPresent(string source, string destination, string filename)
        {
            string path = Path.Combine(source, filename);
            if (File.Exists(path)) File.Copy(path, Path.Combine(destination, filename));
        }
    }
}
