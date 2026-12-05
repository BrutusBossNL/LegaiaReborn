using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class LauncherSetup
{
    const string Name = "Legaia Reborn";
    const string ExecutableName = "LegaiaReborn.exe";
    static string ShortcutPath { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Name + ".lnk"); } }

    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            if (args.Length == 1 && args[0] == "--verify-package")
            {
                using (var stream = Payload()) return stream.ReadByte() == 'M' && stream.ReadByte() == 'Z' ? 0 : 1;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var setup = new DestinationForm(PreviousLocation()))
                Application.Run(setup);
            return 0;
        }
        catch (Exception error)
        {
            if (args.Length == 0) MessageBox.Show(error.Message, Name + " Setup", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }

    static Stream Payload() { return Assembly.GetExecutingAssembly().GetManifestResourceStream(ExecutableName); }

    static string PreviousLocation()
    {
        string fallback = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "LegaiaReborn");
        if (!File.Exists(ShortcutPath)) return fallback;
        try
        {
            string executable = WithShortcut<string>(shortcut => (string)shortcut.TargetPath);
            if (Path.GetFileName(executable).Equals(ExecutableName, StringComparison.OrdinalIgnoreCase) && File.Exists(executable))
                return Path.GetDirectoryName(executable);
        }
        catch (COMException) { }
        return fallback;
    }

    static string InstallFiles(string directory)
    {
        if (!Path.IsPathRooted(directory) || Path.GetPathRoot(directory).Length < 3)
            throw new IOException("Enter an absolute installation folder.");
        directory = Path.GetFullPath(directory);
        if (String.Equals(directory, Path.GetPathRoot(directory), StringComparison.OrdinalIgnoreCase))
            throw new IOException("Choose a folder inside the drive.");
        Directory.CreateDirectory(directory);
        string executable = Path.Combine(directory, ExecutableName);
        if (File.Exists(executable))
        {
            try { using (File.Open(executable, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { } }
            catch (IOException) { throw new IOException("Close Legaia Reborn in the selected folder before updating it."); }
        }
        else if (File.Exists(Path.Combine(directory, "LICENSE")) || File.Exists(Path.Combine(directory, "THIRD_PARTY_NOTICES.md")))
            throw new IOException("Choose a folder without existing license files.");
        foreach (string file in new[] { "LICENSE", "THIRD_PARTY_NOTICES.md" })
            Install(Path.Combine(directory, file), Assembly.GetExecutingAssembly().GetManifestResourceStream(file));
        Install(executable, Payload());
        return executable;
    }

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

    static T WithShortcut<T>(Func<dynamic, T> action)
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        try
        {
            dynamic shortcut = shell.CreateShortcut(ShortcutPath);
            try { return action(shortcut); }
            finally { Marshal.FinalReleaseComObject(shortcut); }
        }
        finally { Marshal.FinalReleaseComObject(shell); }
    }

    sealed class DestinationForm : Form
    {
        readonly TextBox folder = new TextBox { Dock = DockStyle.Fill, AccessibleName = "Launcher installation folder" };
        readonly Label status = new Label { Dock = DockStyle.Fill, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };

        public DestinationForm(string previous)
        {
            Text = LauncherSetup.Name + " Installer";
            ClientSize = new Size(620, 196);
            MinimumSize = new Size(520, 232);
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = false;
            Font = new Font("Segoe UI", 10);
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18),
                ColumnCount = 2, RowCount = 4 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 31));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            var label = new Label { Text = "Launcher installation folder", Dock = DockStyle.Fill };
            layout.Controls.Add(label, 0, 0);
            layout.SetColumnSpan(label, 2);
            folder.Text = previous;
            layout.Controls.Add(folder, 0, 1);
            var browse = new Button { Text = "Browse...", AutoSize = true, Dock = DockStyle.Fill };
            browse.Click += delegate
            {
                using (var dialog = new FolderBrowserDialog
                {
                    Description = "Choose or create a folder for the Legaia Reborn launcher.",
                    SelectedPath = folder.Text,
                    ShowNewFolderButton = true
                })
                    if (dialog.ShowDialog(this) == DialogResult.OK) folder.Text = dialog.SelectedPath;
            };
            layout.Controls.Add(browse, 1, 1);
            layout.Controls.Add(status, 0, 2);
            layout.SetColumnSpan(status, 2);
            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
            var install = new Button { Text = "Install", AutoSize = true };
            var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
            cancel.Click += delegate { Close(); };
            install.Click += delegate
            {
                try
                {
                    string executable = InstallFiles(folder.Text.Trim());
                    WithShortcut<bool>(shortcut =>
                    {
                        shortcut.TargetPath = executable;
                        shortcut.WorkingDirectory = Path.GetDirectoryName(executable);
                        shortcut.IconLocation = executable + ",0";
                        shortcut.Save();
                        return true;
                    });
                    MessageBox.Show(this, "Installed. Open Legaia Reborn from the Start menu.", Text);
                    Close();
                }
                catch (Exception error) { status.Text = error.Message; }
            };
            actions.Controls.Add(cancel);
            actions.Controls.Add(install);
            layout.Controls.Add(actions, 0, 3);
            layout.SetColumnSpan(actions, 2);
            Controls.Add(layout);
            AcceptButton = install;
            CancelButton = cancel;
        }
    }
}
