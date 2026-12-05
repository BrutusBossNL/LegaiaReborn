using System;
using System.IO;
using System.Text;

namespace LegaiaReborn
{
    sealed class LauncherStore
    {
        public readonly string Root;
        public string Builds { get { return Path.Combine(Root, "inputs"); } }
        public string SavePath { get { return Path.Combine(Root, "trial.sav"); } }
        string SettingsPath { get { return Path.Combine(Root, "settings.txt"); } }
        public string IsoPath = "";
        public string BuilderPath = "";
        public bool ControllerEnabled = true;

        public LauncherStore() : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LegaiaReborn", "local"))
        {
        }

        internal LauncherStore(string root) { Root = root; }

        public void ReadSettings()
        {
            if (!File.Exists(SettingsPath)) return;
            string[] fields = ReadSmall(SettingsPath, 65536).Split('\n');
            bool legacy = fields.Length == 3 && fields[0] == "launcher-1";
            bool current = fields.Length == 4 && fields[0] == "launcher-2";
            if ((!legacy && !current) || (fields[1] != "1" && fields[1] != "0"))
                throw new InvalidDataException("Launcher settings are invalid.");
            ControllerEnabled = fields[1] == "1";
            IsoPath = fields[2];
            if (current) BuilderPath = fields[3];
        }

        public void SaveSettings() { Write(SettingsPath, "launcher-2\n" + (ControllerEnabled ? "1" : "0") + "\n" + IsoPath + "\n" + BuilderPath); }
        public void SaveTrial(string value) { Write(SavePath, value); }
        public string LoadTrial() { return ReadSmall(SavePath, 256); }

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
