using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class LauncherSetup
{
    const string Name = "Legaia Reborn";

    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            if (args.Length == 1 && args[0] == "--verify-package")
            {
                using (var stream = Payload()) return stream.ReadByte() == 'M' && stream.ReadByte() == 'Z' ? 0 : 1;
            }
            string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs", "LegaiaReborn");
            if (MessageBox.Show("Install or update the launcher here?\n\n" + directory, Name + " Setup",
                MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return 0;
            Directory.CreateDirectory(directory);
            string executable = Path.Combine(directory, "LegaiaReborn.exe");
            Install(executable, Payload());
            foreach (string file in new[] { "LICENSE", "THIRD_PARTY_NOTICES.md" })
                Install(Path.Combine(directory, file), Assembly.GetExecutingAssembly().GetManifestResourceStream(file));
            CreateShortcut(executable, directory);
            MessageBox.Show("Installed. Open Legaia Reborn from the Start menu.", Name + " Setup");
            return 0;
        }
        catch (Exception error)
        {
            if (args.Length == 0) MessageBox.Show(error.Message, Name + " Setup", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }

    static Stream Payload() { return Assembly.GetExecutingAssembly().GetManifestResourceStream("LegaiaReborn.exe"); }

    static void Install(string destination, Stream resource)
    {
        string temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (resource)
            using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                resource.CopyTo(file);
            if (File.Exists(destination)) File.Replace(temporary, destination, null);
            else File.Move(temporary, destination);
        }
        finally { File.Delete(temporary); }
    }

    static void CreateShortcut(string executable, string directory)
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        try
        {
            string shortcutPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Name + ".lnk");
            dynamic shortcut = shell.CreateShortcut(shortcutPath);
            try
            {
                shortcut.TargetPath = executable;
                shortcut.WorkingDirectory = directory;
                shortcut.IconLocation = executable + ",0";
                shortcut.Save();
            }
            finally { Marshal.FinalReleaseComObject(shortcut); }
        }
        finally { Marshal.FinalReleaseComObject(shell); }
    }
}
