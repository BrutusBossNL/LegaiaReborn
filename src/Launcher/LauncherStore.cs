using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace LegaiaReborn
{
    sealed class LauncherStore
    {
        public readonly string Root;
        public string Builds { get { return Path.Combine(Root, "inputs"); } }
        string SettingsPath { get { return Path.Combine(Root, "settings.txt"); } }
        public string IsoPath = "";
        public string BuilderPath = "";
        public string Channel = "Experimental";
        public string TextureIndex = "";
        public string ModDisc = "";
        public string Profile = GraphicsProfile.FullHd;
        public bool TerrainEnabled = true;
        public bool LightingEnabled = true;
        public readonly List<string> Installations = new List<string>();
        public string ActiveInstallation = "";
        public bool HasBuildLibrary { get; private set; }
        public string PlayDirectory { get { return IsManaged ? Path.Combine(Root, "Mystics") : ActiveInstallation; } }
        public static bool IsManaged { get { return Environment.GetEnvironmentVariable("RECOMPLAUNCHER") == "1"; } }

        public LauncherStore() : this(DefaultRoot())
        {
        }

        internal LauncherStore(string root) { Root = root; }

        static string DefaultRoot()
        {
            if (!IsManaged)
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LegaiaReborn", "local");
            string data = Environment.GetEnvironmentVariable("RECOMPLAUNCHER_DATA");
            if (String.IsNullOrWhiteSpace(data) || !Path.IsPathRooted(data))
                throw new IOException("RecompLauncher must supply an absolute data folder.");
            return Path.GetFullPath(data);
        }

        public void ReadSettings()
        {
            if (!File.Exists(SettingsPath)) return;
            string[] fields = ReadSmall(SettingsPath, 65536).Split('\n');
            bool v8 = fields.Length >= 10 && fields[0] == "launcher-8";
            bool v7 = v8 || (fields.Length >= 9 && fields[0] == "launcher-7");
            bool v6 = v7 || (fields.Length >= 8 && fields[0] == "launcher-6");
            bool v5 = v6 || (fields.Length >= 7 && fields[0] == "launcher-5");
            bool v4 = v5 || (fields.Length == 6 && fields[0] == "launcher-4");
            if (v4 || (fields.Length == 5 && fields[0] == "launcher-3"))
            {
                IsoPath = fields[1];
                BuilderPath = fields[2];
                if (fields[3] == "Stable" || fields[3] == "Preview" || fields[3] == "Experimental") Channel = fields[3];
                TextureIndex = fields[4];
                Profile = v4 && fields[5] == GraphicsProfile.Original ? GraphicsProfile.Original : GraphicsProfile.FullHd;
                if (v5)
                {
                    TerrainEnabled = !v6 || fields[6] != "off";
                    LightingEnabled = !v7 || fields[7] != "off";
                    ModDisc = v8 ? fields[8] : "";
                    int activeField = v8 ? 9 : v7 ? 8 : v6 ? 7 : 6;
                    Installations.Clear();
                    for (int i = activeField + 1; i < fields.Length; i++) AddInstallation(fields[i]);
                    int active = FindInstallation(fields[activeField]);
                    ActiveInstallation = active < 0 ? "" : Installations[active];
                }
            }
            else if ((fields.Length == 3 && fields[0] == "launcher-1") ||
                     (fields.Length == 4 && fields[0] == "launcher-2"))
            {
                IsoPath = fields[2];
                if (fields.Length == 4) BuilderPath = fields[3];
            }
            else throw new InvalidDataException("Launcher settings are invalid.");
            HasBuildLibrary = v5;
        }

        public int FindInstallation(string directory)
        {
            return Installations.FindIndex(path => String.Equals(path, directory, StringComparison.OrdinalIgnoreCase));
        }

        public string AddInstallation(string directory)
        {
            if (!Path.IsPathRooted(directory) || directory.IndexOfAny(new[] { '\r', '\n' }) >= 0)
                throw new IOException("Build folders must be absolute Windows paths.");
            var folder = new DirectoryInfo(directory);
            string path = folder.Parent == null ? folder.FullName : folder.FullName.TrimEnd(Path.DirectorySeparatorChar);
            int existing = FindInstallation(path);
            if (existing >= 0) return Installations[existing];
            Installations.Add(path);
            if (ActiveInstallation.Length == 0) ActiveInstallation = path;
            return path;
        }

        public void SaveSettings()
        {
            string contents = String.Join("\n", new[] {
                "launcher-8", IsoPath, BuilderPath, Channel, TextureIndex, Profile,
                TerrainEnabled ? "on" : "off", LightingEnabled ? "on" : "off", ModDisc, ActiveInstallation
            });
            if (Installations.Count != 0) contents += "\n" + String.Join("\n", Installations);
            if (Encoding.UTF8.GetByteCount(contents) > 65536) throw new IOException("Launcher preferences exceed their size limit.");
            Write(SettingsPath, contents);
            HasBuildLibrary = true;
        }

        static string ReadSmall(string path, int maxBytes)
        {
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (file.Length > maxBytes) throw new InvalidDataException("The local file exceeds its size limit.");
                using (var reader = new StreamReader(file, Encoding.UTF8, true)) return reader.ReadToEnd();
            }
        }

        void Write(string path, string value)
        {
            Directory.CreateDirectory(Root);
            string temporary = Path.Combine(Root, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(file, new UTF8Encoding(false))) writer.Write(value);
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
            }
            finally { File.Delete(temporary); }
        }
    }
}
