using System;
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
        readonly TextBox report = Box(true);
        readonly ProgressBar progress = new ProgressBar { Dock = DockStyle.Fill, Visible = false, Style = ProgressBarStyle.Marquee };
        Button inspect, export, browse, load;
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
            var page = Page("Play", "Legaia 2 native build: unavailable", 52, 94, 0);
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
            var page = Page("Build", "Prepare local PS2 build input from your disc image.", 38, 35, 54, 43, 0, 22);
            page.Controls.Add(Caption("Disc image (.iso)", TextColor), 0, 2);
            iso.AccessibleName = "Disc image path";
            page.Controls.Add(iso, 0, 3);
            browse = ActionButton("Browse…", Browse);
            inspect = ActionButton("Inspect ISO", delegate { ProcessIso(false); });
            export = ActionButton("Prepare build input", delegate { ProcessIso(true); });
            page.Controls.Add(Actions(browse, inspect, export), 0, 4);
            page.Controls.Add(Caption("Boot ELF export available  ·  Native translation and linking pending", Gold), 0, 5);
            report.Text = "Select a local ISO to inspect it or prepare boot.elf and its hash manifest.";
            report.AccessibleName = "Build result";
            page.Controls.Add(report, 0, 6);
            page.Controls.Add(progress, 0, 7);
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
            progress.Visible = value;
        }

        void SaveSettings()
        {
            store.IsoPath = iso.Text.Trim();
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
            if (disposing) { padTimer.Dispose(); gamepad.Dispose(); }
            base.Dispose(disposing);
            if (disposing && windowIcon != null) windowIcon.Dispose();
        }
    }
}
