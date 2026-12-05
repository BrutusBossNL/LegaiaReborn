using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace LegaiaReborn
{
    static class GraphicsProfile
    {
        public const string FullHd = "full-hd";
        public const string Original = "original";

        public static string Name(string profile) { return profile == Original ? "Original" : "Full HD"; }

        public static string ChangeSettings(string current, string profile)
        {
            bool original = profile == Original;
            var video = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "resolution", original ? "640x480" : "1920x1080" },
                { "aspect", original ? "4:3" : "16:9" },
                { "filter", original ? "crisp" : "sharp_edges" },
                { "fsr", "off" },
                { "ssaa", "off" },
                { "text", original ? "0" : "2" },
                { "anti_blur", original ? "off" : "on" }
            };
            string newline = current.Contains("\r\n") ? "\r\n" : "\n";
            string[] lines = current.Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
            var found = new HashSet<string>(StringComparer.Ordinal);
            var output = new StringBuilder();
            foreach (string line in lines)
            {
                int equals = line.IndexOf('=');
                string key = equals > 0 ? line.Substring(0, equals).Trim() : "";
                string value;
                if (video.TryGetValue(key, out value))
                {
                    if (found.Add(key)) output.Append(key).Append(" = ").Append(value).Append(newline);
                }
                else if (line.Length != 0 || current.Length != 0) output.Append(line).Append(newline);
            }
            foreach (var item in video)
                if (!found.Contains(item.Key)) output.Append(item.Key).Append(" = ").Append(item.Value).Append(newline);
            return output.ToString();
        }

        public static void Apply(string directory, string profile)
        {
            var userdata = new DirectoryInfo(Path.Combine(directory, "userdata"));
            userdata.Create();
            string path = Path.Combine(userdata.FullName, "settings.ini");
            if ((userdata.Attributes & FileAttributes.ReparsePoint) != 0 ||
                (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0))
                throw new IOException("Graphics profiles require a local Mystics settings file.");
            string original = "";
            if (File.Exists(path))
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var reader = new StreamReader(stream, new UTF8Encoding(false, true)))
                {
                    if (stream.Length > 65536) throw new InvalidDataException("Mystics settings file is too large.");
                    original = reader.ReadToEnd();
                }
            }
            string updated = ChangeSettings(original, profile);
            if (updated == original) return;
            string temporary = Path.Combine(userdata.FullName, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(stream, new UTF8Encoding(false))) writer.Write(updated);
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
            }
            finally { File.Delete(temporary); }
        }
    }
}
