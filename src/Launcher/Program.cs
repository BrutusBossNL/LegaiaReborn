using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace LegaiaReborn
{
    static class Program
    {
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SetCurrentProcessExplicitAppUserModelID(string appId);

        [STAThread]
        static void Main()
        {
            SetCurrentProcessExplicitAppUserModelID("LegaiaReborn.Launcher");
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var launcher = new Launcher()) Application.Run(launcher);
        }
    }

    sealed class Launcher : Form
    {
        static readonly Color Canvas = Color.FromArgb(17, 19, 25);
        static readonly Color Surface = Color.FromArgb(27, 31, 40);
        static readonly Color TextColor = Color.FromArgb(240, 240, 243);
        static readonly Color Muted = Color.FromArgb(179, 185, 199);
        static readonly Color Gold = Color.FromArgb(229, 188, 102);

        readonly LauncherStore store;
        readonly Panel content = new Panel { Dock = DockStyle.Fill };
        readonly Dictionary<string, Control> pages = new Dictionary<string, Control>();
        readonly Dictionary<string, Button> navigation = new Dictionary<string, Button>();
        readonly TrialPanel trial = new TrialPanel { Dock = DockStyle.Fill, Visible = false };
        readonly GamepadInput gamepad = new GamepadInput(AppDomain.CurrentDomain.BaseDirectory);
        readonly Timer padTimer = new Timer { Interval = 20 };
        readonly Icon windowIcon;
        readonly Label trialStatus = Caption("", Muted);
        readonly Label saveStatus = Caption("", Muted);
        readonly Label settingsStatus = Caption("", Muted);
        readonly TextBox iso = Box(false);
        readonly TextBox builder = Box(false);
        readonly TextBox report = Box(true);
        readonly Label buildStatus = Caption("Mystics builds from the ISO in its disc folder.", Gold);
        readonly Timer logTimer = new Timer { Interval = 125 };
        readonly ConcurrentQueue<string> pendingLog = new ConcurrentQueue<string>();
        readonly ProgressBar progress = new ProgressBar { Dock = DockStyle.Fill, Visible = false, Style = ProgressBarStyle.Marquee };
        Button inspect, export, browse, load, startBuild, chooseBuilder;
        bool busy;
        bool trialOpen;
        string currentPage;
        Direction padDirection;
        int nextPadMove;

        public Launcher() : this(new LauncherStore()) { }

        internal Launcher(LauncherStore store)
        {
            this.store = store;
            Text = "Legaia II Reborn";
            ClientSize = new Size(1020, 680);
            MinimumSize = new Size(820, 600);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Canvas;
            ForeColor = TextColor;
            Font = new Font("Segoe UI", 10F);
            using (var stream = typeof(Launcher).Assembly.GetManifestResourceStream("LegaiaReborn.icon.ico"))
                windowIcon = new Icon(stream);
            ShowIcon = true;
            Icon = windowIcon;

            var shell = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 1, ColumnCount = 2 };
            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 202));
            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            var sidebar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
                WrapContents = false, BackColor = Surface, Margin = Padding.Empty, Padding = new Padding(15, 20, 15, 12) };
            var logo = new PictureBox { Size = new Size(166, 112), SizeMode = PictureBoxSizeMode.Zoom,
                AccessibleName = "Legaia II Reborn" };
            using (var stream = typeof(Launcher).Assembly.GetManifestResourceStream("LegaiaReborn.logo.png"))
            using (var image = Image.FromStream(stream)) logo.Image = new Bitmap(image);
            logo.Disposed += delegate { logo.Image.Dispose(); };
            sidebar.Controls.Add(logo);

            pages.Add("Play", PlayPage());
            pages.Add("Build", BuildPage());
            pages.Add("Saves", SavesPage());
            try { store.ReadSettings(); }
            catch (Exception error) { settingsStatus.Text = error.Message; }
            iso.Text = store.IsoPath;
            builder.Text = store.BuilderPath;
            if (builder.Text.Length == 0)
            {
                string stagedBuilder = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                    @"..\..\local\providers\mystics-v0.1.2\source\Mystics-windows"));
                if (File.Exists(Path.Combine(stagedBuilder, BuildMonitor.ScriptName))) builder.Text = stagedBuilder;
            }
            pages.Add("Settings", SettingsPage());
            foreach (string name in new[] { "Play", "Build", "Saves", "Settings" })
            {
                string destination = name;
                var button = ActionButton(name, delegate { Navigate(destination); });
                button.AutoSize = false;
                button.Size = new Size(166, 43);
                button.TextAlign = ContentAlignment.MiddleLeft;
                navigation.Add(name, button);
                sidebar.Controls.Add(button);
                pages[name].Visible = false;
                content.Controls.Add(pages[name]);
            }
            shell.Controls.Add(sidebar, 0, 0);
            shell.Controls.Add(content, 1, 0);
            Controls.Add(shell);
            trial.StateChanged += delegate { RefreshTrialStatus(); };
            Deactivate += delegate { trial.ClearInput(); padDirection = Direction.None; };
            padTimer.Tick += delegate { PollController(); };
            logTimer.Tick += delegate { FlushBuildLog(); };
            FormClosing += delegate(object sender, FormClosingEventArgs e)
            {
                if (!busy) return;
                e.Cancel = true;
                Navigate("Build");
            };
            Navigate("Play");
        }

        static Label Caption(string text, Color color)
        {
            return new Label { Text = text, ForeColor = color, Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, Margin = new Padding(0, 2, 0, 2) };
        }

        static TextBox Box(bool multiline)
        {
            return new TextBox { Dock = DockStyle.Fill, Multiline = multiline, ReadOnly = multiline,
                ScrollBars = multiline ? ScrollBars.Vertical : ScrollBars.None,
                BorderStyle = BorderStyle.FixedSingle, BackColor = Surface, ForeColor = TextColor };
        }

        static Button ActionButton(string text, Action action)
        {
            var button = new Button { Text = text, AutoSize = true, BackColor = Surface, ForeColor = TextColor,
                FlatStyle = FlatStyle.Flat, MinimumSize = new Size(110, 40), Padding = new Padding(8, 0, 8, 0) };
            button.FlatAppearance.BorderColor = Color.FromArgb(61, 68, 84);
            if (action != null) button.Click += delegate { action(); };
            return button;
        }

        static TableLayoutPanel Page(string title, string subtitle, params int[] rows)
        {
            var page = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1,
                RowCount = rows.Length + 2, Padding = new Padding(31, 22, 30, 25), Margin = Padding.Empty };
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            page.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
            page.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            foreach (int row in rows)
                page.RowStyles.Add(row == 0 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.Absolute, row));
            var heading = Caption(title, TextColor);
            heading.Font = new Font("Segoe UI Semibold", 27F);
            page.Controls.Add(heading, 0, 0);
            page.Controls.Add(Caption(subtitle, Muted), 0, 1);
            return page;
        }

        static FlowLayoutPanel Actions(params Control[] controls)
        {
            var row = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, WrapContents = false };
            row.Controls.AddRange(controls);
            return row;
        }

        Control PlayPage()
        {
            var page = Page("Play", "Open a completed Mystics build from its output folder.", 52, 94, 0);
            var play = ActionButton("Play runtime trial", delegate { OpenTrial(false); });
            play.BackColor = Gold;
            play.ForeColor = Canvas;
            page.Controls.Add(Actions(play, ActionButton("Build status", delegate { Navigate("Build"); })), 0, 2);
            page.Controls.Add(trialStatus, 0, 3);
            page.Controls.Add(trial, 0, 4);
            return page;
        }

        Control BuildPage()
        {
            var page = Page("Build", "Inspect your PS2 disc or run the local Mystics build.", 31, 31, 51, 30, 31, 51, 36, 0, 20);
            page.Controls.Add(Caption("Disc image (.iso)", TextColor), 0, 2);
            iso.AccessibleName = "Disc image path";
            page.Controls.Add(iso, 0, 3);
            browse = ActionButton("Browse…", Browse);
            inspect = ActionButton("Inspect ISO", delegate { ProcessIso(false); });
            export = ActionButton("Prepare build input", delegate { ProcessIso(true); });
            page.Controls.Add(Actions(browse, inspect, export), 0, 4);
            page.Controls.Add(Caption("Mystics source folder", TextColor), 0, 5);
            builder.ReadOnly = true;
            builder.AccessibleName = "Mystics source folder";
            page.Controls.Add(builder, 0, 6);
            chooseBuilder = ActionButton("Choose Mystics folder", ChooseBuilder);
            startBuild = ActionButton("Start Mystics build", StartBuild);
            startBuild.BackColor = Gold;
            startBuild.ForeColor = Canvas;
            page.Controls.Add(Actions(chooseBuilder, startBuild), 0, 7);
            page.Controls.Add(buildStatus, 0, 8);
            report.Text = "The build can install Windows build tools through WinGet. Build output appears here.";
            report.AccessibleName = "Build log";
            page.Controls.Add(report, 0, 9);
            page.Controls.Add(progress, 0, 10);
            return page;
        }

        Control SavesPage()
        {
            var page = Page("Saves", "One local save slot for the original runtime trial.", 58, 60, 0);
            var save = ActionButton("Save progress", SaveTrial);
            load = ActionButton("Load and play", delegate { OpenTrial(true); });
            page.Controls.Add(Actions(save, load), 0, 2);
            page.Controls.Add(saveStatus, 0, 3);
            return page;
        }

        Control SettingsPage()
        {
            var page = Page("Settings", "Preferences are stored on this PC.", 54, 46, 48, 62, 0);
            var controller = new CheckBox { Text = "Enable controller input in the runtime trial",
                Checked = store.ControllerEnabled, Dock = DockStyle.Fill };
            controller.CheckedChanged += delegate
            {
                store.ControllerEnabled = controller.Checked;
                ApplyControllerSetting();
            };
            page.Controls.Add(controller, 0, 2);
            page.Controls.Add(Caption("Local data folder", Muted), 0, 3);
            var location = Box(false);
            location.ReadOnly = true;
            location.Text = store.Root;
            page.Controls.Add(location, 0, 4);
            page.Controls.Add(settingsStatus, 0, 5);
            page.Controls.Add(Actions(ActionButton("Save settings", SaveSettings)), 0, 6);
            return page;
        }

        void Navigate(string page)
        {
            if (page != "Play") trial.ClearInput();
            if (currentPage != null) pages[currentPage].Visible = false;
            currentPage = page;
            pages[page].Visible = true;
            foreach (var item in navigation)
            {
                item.Value.BackColor = item.Key == page ? Gold : Surface;
                item.Value.ForeColor = item.Key == page ? Canvas : TextColor;
            }
            if (page == "Saves") RefreshSaves(null);
            ApplyControllerSetting();
            if (page == "Play") RefreshTrialStatus();
        }

        void Browse()
        {
            using (var dialog = new OpenFileDialog { Filter = "PlayStation 2 disc image (*.iso)|*.iso", CheckFileExists = true })
            {
                if (dialog.ShowDialog(this) == DialogResult.OK) iso.Text = dialog.FileName;
            }
        }

        async void ProcessIso(bool prepare)
        {
            if (busy) return;
            string path = iso.Text.Trim();
            if (path.Length == 0) { report.Text = "Choose a PS2 ISO first."; return; }
            string destination = Path.Combine(store.Builds, Guid.NewGuid().ToString("N"));
            SetBusy(true);
            report.Text = "Reading and hashing the disc image…";
            try
            {
                DiscReport result = await Task.Run(delegate
                {
                    if (!prepare) return DiscInspector.Inspect(path);
                    Directory.CreateDirectory(store.Builds);
                    return DiscInspector.ExportBootElf(path, destination);
                });
                report.Text = prepare ? "Build input prepared at " + destination + "\r\n\r\n" + result : result.ToString();
            }
            catch (Exception error) { report.Text = "Could not read the ISO: " + error.Message; }
            finally { SetBusy(false); }
        }

        void SetBusy(bool value)
        {
            busy = value;
            inspect.Enabled = export.Enabled = browse.Enabled = iso.Enabled = !value;
            startBuild.Enabled = chooseBuilder.Enabled = !value;
            progress.Visible = value;
        }

        void ChooseBuilder()
        {
            using (var dialog = new FolderBrowserDialog
            {
                Description = "Select the extracted Mystics folder containing build-windows.bat.",
                SelectedPath = builder.Text,
                ShowNewFolderButton = false
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                if (!File.Exists(Path.Combine(dialog.SelectedPath, BuildMonitor.ScriptName)))
                {
                    buildStatus.Text = "Select the folder containing " + BuildMonitor.ScriptName + ".";
                    return;
                }
                builder.Text = dialog.SelectedPath;
                store.BuilderPath = builder.Text;
                store.IsoPath = iso.Text.Trim();
                try { store.SaveSettings(); buildStatus.Text = "Mystics builds from the ISO in its disc folder."; }
                catch (Exception error) { buildStatus.Text = "Folder set for this session. " + error.Message; }
            }
        }

        async void StartBuild()
        {
            if (busy) return;
            string directory = builder.Text;
            if (directory.Length == 0 || !File.Exists(Path.Combine(directory, BuildMonitor.ScriptName)))
            {
                buildStatus.Text = "Choose the extracted Mystics source folder first.";
                return;
            }
            string logPath = Path.Combine(store.Root, "logs", "mystics-build.log");
            string executable = Path.Combine(directory, "Legaia2.exe");
            SetBusy(true);
            buildStatus.Text = "Mystics build running…";
            report.Text = "Build log: " + logPath + "\r\n\r\n";
            logTimer.Start();
            string result;
            try
            {
                int exitCode = await Task.Run(delegate
                {
                    string disc = Path.Combine(directory, "disc");
                    if (!Directory.Exists(disc) || Directory.GetFiles(disc, "*.iso").Length == 0)
                        throw new IOException("Place your ISO in the Mystics disc folder first.");
                    return BuildMonitor.Run(directory, logPath, QueueBuildLine);
                });
                if (exitCode != 0) result = "Build failed with exit code " + exitCode + ".";
                else if (!File.Exists(executable)) result = "Build returned success, but Legaia2.exe is missing.";
                else result = "Build complete. Windows executable: " + executable;
            }
            catch (Exception error) { result = error.Message; }
            finally
            {
                logTimer.Stop();
                FlushBuildLog();
                SetBusy(false);
            }
            buildStatus.Text = result;
            report.AppendText("\r\n" + result + "\r\n");
        }

        void QueueBuildLine(string line)
        {
            pendingLog.Enqueue(line.Length > 4096 ? line.Substring(0, 4096) : line);
            string discarded;
            while (pendingLog.Count > 250) pendingLog.TryDequeue(out discarded);
        }

        void FlushBuildLog()
        {
            var batch = new System.Text.StringBuilder();
            string line;
            while (pendingLog.TryDequeue(out line)) batch.Append(line).Append("\r\n");
            if (batch.Length == 0) return;
            const int limit = 64000;
            if (batch.Length > limit) batch.Remove(0, batch.Length - limit);
            int excess = report.TextLength + batch.Length - limit;
            if (excess > 0) { report.Select(0, excess); report.SelectedText = ""; }
            report.AppendText(batch.ToString());
        }

        void SaveSettings()
        {
            store.IsoPath = iso.Text.Trim();
            store.BuilderPath = builder.Text;
            try { store.SaveSettings(); settingsStatus.Text = "Settings saved."; }
            catch (Exception error) { settingsStatus.Text = error.Message; }
        }

        void RefreshSaves(string message)
        {
            load.Enabled = File.Exists(store.SavePath);
            saveStatus.Text = message ?? (load.Enabled ? "A local trial save is available." : "This slot is empty.");
        }

        void SaveTrial()
        {
            if (!trialOpen) { RefreshSaves("Open the runtime trial before saving progress."); return; }
            try { store.SaveTrial(trial.SaveTrial()); RefreshSaves("Trial progress saved."); }
            catch (Exception error) { RefreshSaves(error.Message); }
        }

        void OpenTrial(bool restore)
        {
            try { if (restore) trial.LoadTrial(store.LoadTrial()); }
            catch (Exception error) { RefreshSaves(error.Message); return; }
            trialOpen = true;
            Navigate("Play");
            trial.Visible = true;
            trial.Focus();
        }

        void RefreshTrialStatus()
        {
            if (!trialOpen)
            {
                trialStatus.Text = "Runtime trial\nCollect three gold cells and reach the exit in this original Windows test scene.";
                return;
            }
            trialStatus.Text = (trial.Complete ? "Trial complete." : "Gold cells remaining: " + trial.Remaining) +
                "\nArrows / WASD / D-pad / left stick to move. R or Start to restart.\n" +
                (store.ControllerEnabled ? gamepad.Status : "Controller input is off.");
            if (store.ControllerEnabled && gamepad.MappingError != null) trialStatus.Text += "\n" + gamepad.MappingError;
        }

        void ApplyControllerSetting()
        {
            padTimer.Enabled = currentPage == "Play" && trialOpen && store.ControllerEnabled && gamepad.Ready;
            if (!padTimer.Enabled) { gamepad.ClosePad(); padDirection = Direction.None; }
        }

        void PollController()
        {
            string previous = gamepad.Status;
            bool restart;
            Direction direction = gamepad.Poll(out restart);
            if (previous != gamepad.Status) RefreshTrialStatus();
            if (ActiveForm != this) return;
            if (restart) trial.ResetTrial();
            int now = Environment.TickCount;
            if (direction != Direction.None && (direction != padDirection || unchecked(now - nextPadMove) >= 0))
            {
                trial.MoveWithController(direction);
                nextPadMove = unchecked(now + 115);
            }
            padDirection = direction;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { padTimer.Dispose(); logTimer.Dispose(); gamepad.Dispose(); }
            base.Dispose(disposing);
            if (disposing && windowIcon != null) windowIcon.Dispose();
        }
    }
}
