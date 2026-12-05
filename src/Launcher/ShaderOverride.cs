using System;
using System.Collections.Specialized;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace LegaiaReborn
{
    static class ShaderOverride
    {
        public static string ReadPinned(string source, string filename, string hash)
        {
            string path = Path.Combine(source, @"ps2-native-recomp\runtime\src\gs\gpu", filename);
            if (!File.Exists(path) || new FileInfo(path).Length > 120000) return null;
            string text = File.ReadAllText(path).Replace("\r\n", "\n");
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "") == hash ? text : null;
        }

        public static string ReadModule(string filename)
        {
            using (var stream = typeof(ShaderOverride).Assembly.GetManifestResourceStream("LegaiaReborn." + filename))
            using (var reader = new StreamReader(stream))
                return reader.ReadToEnd().Replace("\r\n", "\n");
        }

        public static string Write(string destination, string filename, string shader)
        {
            string output = Path.Combine(destination, filename);
            if (File.Exists(output) && File.ReadAllText(output) == shader) return output;
            string temporary = output + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, shader, new UTF8Encoding(false));
                if (File.Exists(output)) File.Replace(temporary, output, null);
                else File.Move(temporary, output);
            }
            finally { File.Delete(temporary); }
            return output;
        }

        public static void Configure(StringDictionary environment, string key, string directory, string filename,
                                     Func<string, string, string> prepare, params string[] fallbackNames)
        {
            if (environment.ContainsKey(key)) return;
            try
            {
                string path = Path.Combine(directory, filename);
                if (!File.Exists(path)) path = prepare(directory, directory);
                foreach (string fallback in fallbackNames)
                {
                    if (path != null) break;
                    string legacy = Path.Combine(directory, fallback);
                    if (File.Exists(legacy)) path = legacy;
                }
                if (path != null) environment[key] = path;
            }
            // An optional shader leaves the built-in renderer available when its files cannot be accessed.
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
