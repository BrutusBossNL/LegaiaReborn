using System;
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
        public string Profile = GraphicsProfile.FullHd;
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
            bool v4 = fields.Length == 6 && fields[0] == "launcher-4";
            if (v4 || (fields.Length == 5 && fields[0] == "launcher-3"))
            {
                IsoPath = fields[1];
                BuilderPath = fields[2];
                if (fields[3] == "Stable" || fields[3] == "Preview" || fields[3] == "Experimental") Channel = fields[3];
                TextureIndex = fields[4];
                Profile = v4 && fields[5] == GraphicsProfile.Original ? GraphicsProfile.Original : GraphicsProfile.FullHd;
            }
            else if ((fields.Length == 3 && fields[0] == "launcher-1") ||
                     (fields.Length == 4 && fields[0] == "launcher-2"))
            {
                IsoPath = fields[2];
                if (fields.Length == 4) BuilderPath = fields[3];
            }
            else throw new InvalidDataException("Launcher settings are invalid.");
        }

        public void SaveSettings() { Write(SettingsPath, "launcher-4\n" + IsoPath + "\n" + BuilderPath + "\n" + Channel + "\n" + TextureIndex + "\n" + Profile); }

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
