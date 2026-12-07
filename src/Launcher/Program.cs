using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using Process = System.Diagnostics.Process;
using ProcessStartInfo = System.Diagnostics.ProcessStartInfo;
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
        static int Main(string[] args)
        {
            SetCurrentProcessExplicitAppUserModelID("LegaiaReborn.Launcher");
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                var store = new LauncherStore();
                if (args.Length == 1 && args[0] == "--recomp-play")
                {
                    if (!LauncherStore.IsManaged) throw new InvalidOperationException("This mode requires RecompLauncher.");
                    store.ReadSettings();
                    using (var game = MysticsLaunch.Start(store.PlayDirectory, store.TextureIndex, store.Profile, store.TerrainEnabled, store.LightingEnabled, store.ModDisc))
                    {
                        game.WaitForExit();
                        return game.ExitCode;
                    }
                }
                using (var launcher = new Launcher(store)) Application.Run(launcher);
                return 0;
            }
            catch (Exception error)
            {
                if (!LauncherStore.IsManaged) MessageBox.Show(error.Message, "Legaia II Reborn");
                return 1;
            }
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
        readonly Icon windowIcon;
        readonly Label playStatus = Caption("", Muted);
        readonly Label saveStatus = Caption("", Muted);
        readonly Label settingsStatus = Caption("", Muted);
        readonly Label modsStatus = Caption("", Muted);
        readonly Label textureStatus = Caption("", Muted);
        readonly Label modDiscStatus = Caption("", Muted);
        readonly CheckBox terrainDetail = new CheckBox { Text = "Enhanced materials and sprite edges", Dock = DockStyle.Fill,
            ForeColor = TextColor, BackColor = Canvas, Margin = Padding.Empty };
        readonly CheckBox sceneLighting = new CheckBox { Text = "Scene contrast, glow and sky tone", Dock = DockStyle.Fill,
            ForeColor = TextColor, BackColor = Canvas, Margin = Padding.Empty };
        readonly Label updatesStatus = Caption("", Muted);
        readonly ComboBox channel = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
        readonly TextBox iso = Box(false);
        readonly TextBox builder = Box(false);
        readonly TextBox destination = Box(false);
        readonly ListBox buildLibrary = new ListBox { Dock = DockStyle.Fill, BackColor = Surface,
            ForeColor = TextColor, HorizontalScrollbar = true, IntegralHeight = false, AccessibleName = "Installed builds" };
        readonly Label libraryStatus = Caption("", Muted);
        readonly TextBox report = Box(true);
        readonly Label buildStatus = Caption("Mystics builds from the ISO in its disc folder.", Gold);
        readonly Timer logTimer = new Timer { Interval = 125 };
        readonly Timer playTimer = new Timer { Interval = 350 };
        readonly ConcurrentQueue<string> pendingLog = new ConcurrentQueue<string>();
        readonly ProgressBar progress = new ProgressBar { Dock = DockStyle.Fill, Visible = false, Style = ProgressBarStyle.Marquee };
        Button inspect, export, browse, playGame, startBuild, chooseBuilder, checkUpdates, openPackage, fullHd, originalGraphics, chooseTexture;
        Button chooseDestination, addBuild, activateBuild, removeBuild;
        string packageUrl;
        bool busy;
        string currentPage;
        Process gameProcess;
        bool gameWindowOpened;
        string gameLaunchStatus;

        public Launcher() : this(new LauncherStore()) { }

        internal Launcher(LauncherStore store)
        {
            this.store = store;
            playTimer.Tick += delegate { UpdatePlayStatus(); };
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
            if (LauncherStore.IsManaged) builder.Text = Path.Combine(store.Root, "Mystics");
            else if (builder.Text.Length == 0)
            {
                string stagedBuilder = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                    @"..\..\local\providers\mystics-v0.1.2\source\Mystics-windows"));
                if (File.Exists(Path.Combine(stagedBuilder, BuildMonitor.ScriptName))) builder.Text = stagedBuilder;
            }
            if (!LauncherStore.IsManaged && !store.HasBuildLibrary && IsPlayable(builder.Text))
                store.AddInstallation(builder.Text);
            if (!LauncherStore.IsManaged) pages.Add("Builds", BuildsPage());
            pages.Add("Settings", SettingsPage());
            pages.Add("Mods", ModsPage());
            pages.Add("Updates", UpdatesPage());
            foreach (string name in new[] { "Play", "Build", "Builds", "Saves", "Mods", "Updates", "Settings" })
            {
                if (!pages.ContainsKey(name)) continue;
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
            var page = Page("Play", "Launch your local Legaia 2 Windows build.", 52, 94, 0);
            playGame = ActionButton("Play Legaia 2", PlayGame);
            playGame.BackColor = Gold;
            playGame.ForeColor = Canvas;
            var chooseBuild = LauncherStore.IsManaged ? ActionButton("Go to Build", delegate { Navigate("Build"); }) :
                ActionButton("Manage builds", delegate { Navigate("Builds"); });
            page.Controls.Add(Actions(playGame, chooseBuild), 0, 2);
            page.Controls.Add(playStatus, 0, 3);
            return page;
        }

        Control BuildPage()
        {
            var page = Page("Build", "Build from Mystics source and install into a folder of your choice.", 26, 29, 48, 26, 29, 26, 29, 48, 40, 0, 20);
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
            page.Controls.Add(Caption("Build installation folder", TextColor), 0, 7);
            destination.ReadOnly = true;
            destination.AccessibleName = "Build installation folder";
            page.Controls.Add(destination, 0, 8);
            chooseBuilder = ActionButton("Choose source", ChooseBuilder);
            chooseDestination = ActionButton("Install location", ChooseDestination);
            startBuild = ActionButton("Build and install", StartBuild);
            startBuild.BackColor = Gold;
            startBuild.ForeColor = Canvas;
            page.Controls.Add(Actions(chooseBuilder, chooseDestination, startBuild), 0, 9);
            page.Controls.Add(buildStatus, 0, 10);
            report.Text = "The build can install Windows build tools through WinGet. Build output appears here.";
            report.AccessibleName = "Build log";
            if (LauncherStore.IsManaged)
            {
                chooseBuilder.Enabled = chooseDestination.Enabled = startBuild.Enabled = false;
                buildStatus.Text = "Managed Play uses a prepared build in the RecompLauncher data folder.";
            }
            page.Controls.Add(report, 0, 11);
            page.Controls.Add(progress, 0, 12);
            return page;
        }

        Control BuildsPage()
        {
            var page = Page("Builds", "Set the build that opens when you press Play.", 52, 0, 64);
            addBuild = ActionButton("Add existing", AddExistingBuild);
            activateBuild = ActionButton("Set active", ActivateBuild);
            removeBuild = ActionButton("Remove from list", RemoveBuild);
            var create = ActionButton("New build", delegate { Navigate("Build"); });
            page.Controls.Add(Actions(addBuild, activateBuild, removeBuild, create), 0, 2);
            buildLibrary.FormattingEnabled = true;
            buildLibrary.Format += delegate(object sender, ListControlConvertEventArgs e)
            {
                string path = (string)e.ListItem;
                e.Value = (path == store.ActiveInstallation ? "Active  |  " : "") + path;
            };
            buildLibrary.SelectedIndexChanged += delegate { RefreshBuildActions(); };
            page.Controls.Add(buildLibrary, 0, 3);
            page.Controls.Add(libraryStatus, 0, 4);
            return page;
        }

        Control SavesPage()
        {
            var page = Page("Saves", "Open the memory card folder for the active build.", 58, 60, 0);
            var open = ActionButton("Open saves folder", delegate
            {
                string path = GamePath(@"userdata\saves");
                if (path == null || !Directory.Exists(path)) { saveStatus.Text = "No Mystics saves folder found."; return; }
                OpenTarget(path, saveStatus);
            });
            page.Controls.Add(Actions(open), 0, 2);
            page.Controls.Add(saveStatus, 0, 3);
            return page;
        }

        Control SettingsPage()
        {
            var page = Page("Settings", "Launcher preferences are stored on this PC.", 46, 48, 62, 0);
            page.Controls.Add(Caption("Local data folder", Muted), 0, 2);
            var location = Box(false);
            location.ReadOnly = true;
            location.Text = store.Root;
            page.Controls.Add(location, 0, 3);
            page.Controls.Add(settingsStatus, 0, 4);
            page.Controls.Add(Actions(ActionButton("Save settings", SaveSettings)), 0, 5);
            return page;
        }

        Control ModsPage()
        {
            var page = Page("Mods", "Choose the graphics and local mods for your next session.", 30, 50, 34, 30, 30, 27, 49, 42, 27, 49, 50, 0);
            page.Controls.Add(Caption("Built-in graphics presets", TextColor), 0, 2);
            fullHd = ActionButton("Full HD (Default)", delegate { SelectGraphics(GraphicsProfile.FullHd); });
            originalGraphics = ActionButton("Original", delegate { SelectGraphics(GraphicsProfile.Original); });
            page.Controls.Add(Actions(fullHd, originalGraphics), 0, 3);
            page.Controls.Add(modsStatus, 0, 4);
            BindGraphicsOption(terrainDetail, () => store.TerrainEnabled, enabled => store.TerrainEnabled = enabled);
            BindGraphicsOption(sceneLighting, () => store.LightingEnabled, enabled => store.LightingEnabled = enabled);
            page.Controls.Add(terrainDetail, 0, 5);
            page.Controls.Add(sceneLighting, 0, 6);
            page.Controls.Add(Caption("Optional HD texture pack", TextColor), 0, 7);
            chooseTexture = ActionButton("Choose texture index", ChooseTextureIndex);
            page.Controls.Add(Actions(chooseTexture, ActionButton("Clear override", delegate { SetTextureIndex(""); })), 0, 8);
            page.Controls.Add(textureStatus, 0, 9);
            page.Controls.Add(Caption("Optional modded disc image", TextColor), 0, 10);
            page.Controls.Add(Actions(ActionButton("Choose modded ISO", ChooseModDisc),
                ActionButton("Use build disc", delegate { SetModDisc(""); })), 0, 11);
            page.Controls.Add(modDiscStatus, 0, 12);
            return page;
        }

        void BindGraphicsOption(CheckBox option, Func<bool> read, Action<bool> write)
        {
            option.Checked = read();
            option.CheckedChanged += delegate
            {
                bool previous = read();
                if (option.Checked == previous) return;
                write(option.Checked);
                try { PersistSettings(); }
                catch (Exception error)
                {
                    write(previous);
                    option.Checked = previous;
                    modsStatus.Text = error.Message;
                }
            };
        }

        Control UpdatesPage()
        {
            var page = Page("Updates", "Select a Windows launcher package channel.", 40, 54, 90, 0);
            channel.Items.AddRange(new[] { "Stable", "Preview", "Experimental" });
            channel.SelectedItem = store.Channel;
            channel.AccessibleName = "Update channel";
            channel.SelectedIndexChanged += delegate
            {
                store.Channel = (string)channel.SelectedItem;
                packageUrl = null;
                openPackage.Enabled = false;
                try { PersistSettings(); updatesStatus.Text = store.Channel + " selected."; }
                catch (Exception error) { updatesStatus.Text = error.Message; }
            };
            page.Controls.Add(Actions(channel), 0, 2);
            checkUpdates = ActionButton("Check for package", CheckUpdates);
            openPackage = ActionButton("Open on GitHub", delegate { OpenTarget(packageUrl, updatesStatus); });
            openPackage.Enabled = false;
            if (LauncherStore.IsManaged)
            {
                channel.Enabled = checkUpdates.Enabled = false;
                updatesStatus.Text = "RecompLauncher manages package updates.";
            }
            page.Controls.Add(Actions(checkUpdates, openPackage), 0, 3);
            page.Controls.Add(updatesStatus, 0, 4);
            return page;
        }

        void Navigate(string page)
        {
            if (currentPage != null) pages[currentPage].Visible = false;
            currentPage = page;
            pages[page].Visible = true;
            foreach (var item in navigation)
            {
                item.Value.BackColor = item.Key == page ? Gold : Surface;
                item.Value.ForeColor = item.Key == page ? Canvas : TextColor;
            }
            if (page == "Saves")
            {
                string save = GamePath(@"userdata\saves\legaia2.ps2");
                saveStatus.Text = save != null && File.Exists(save) ? save : "No local Mystics memory card found.";
            }
            if (page == "Mods") RefreshMods();
            if (page == "Builds") RefreshBuildLibrary(store.ActiveInstallation);
            if (page == "Play") RefreshPlay();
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
            startBuild.Enabled = chooseBuilder.Enabled = !value && !LauncherStore.IsManaged;
            chooseDestination.Enabled = !value && !LauncherStore.IsManaged;
            progress.Visible = value;
            if (!LauncherStore.IsManaged) RefreshBuildActions();
            RefreshPlay();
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

        void ChooseDestination()
        {
            using (var dialog = new FolderBrowserDialog
            {
                Description = "Choose or create an empty folder for the compiled Legaia 2 build.",
                SelectedPath = destination.Text,
                ShowNewFolderButton = true
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    destination.Text = BuildInstallation.ValidateDestination(dialog.SelectedPath);
                    buildStatus.Text = "Ready to build and install into the selected folder.";
                }
                catch (Exception error) { buildStatus.Text = error.Message; }
            }
        }

        void RefreshBuildLibrary(string selected)
        {
            buildLibrary.BeginUpdate();
            try
            {
                buildLibrary.Items.Clear();
                foreach (string item in store.Installations) buildLibrary.Items.Add(item);
                buildLibrary.SelectedIndex = store.FindInstallation(selected);
            }
            finally { buildLibrary.EndUpdate(); }
            RefreshBuildActions();
        }

        void RefreshBuildActions()
        {
            string selected = buildLibrary.SelectedItem as string;
            bool ready = IsPlayable(selected);
            addBuild.Enabled = !busy;
            activateBuild.Enabled = !busy && ready && selected != store.ActiveInstallation;
            removeBuild.Enabled = !busy && selected != null;
            libraryStatus.Text = store.ActiveInstallation.Length == 0 ? "No active build." :
                "Active build: " + store.ActiveInstallation;
            if (selected != null && !ready) libraryStatus.Text += "\nSelected build is unavailable.";
        }

        void AddExistingBuild()
        {
            using (var dialog = new FolderBrowserDialog
            {
                Description = "Choose a completed local build containing Legaia2.exe.",
                ShowNewFolderButton = false
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                if (!IsPlayable(dialog.SelectedPath)) { libraryStatus.Text = "Legaia2.exe was not found in that folder."; return; }
                SaveBuildLibrary(delegate { return store.AddInstallation(dialog.SelectedPath); });
            }
        }

        void ActivateBuild()
        {
            string selected = buildLibrary.SelectedItem as string;
            if (!IsPlayable(selected)) { RefreshBuildActions(); return; }
            SaveBuildLibrary(delegate { return store.ActiveInstallation = selected; });
        }

        void RemoveBuild()
        {
            string selected = buildLibrary.SelectedItem as string;
            if (selected == null) return;
            SaveBuildLibrary(delegate
            {
                store.Installations.Remove(selected);
                if (store.ActiveInstallation == selected)
                    store.ActiveInstallation = store.Installations.Find(IsPlayable) ?? "";
                return store.ActiveInstallation;
            });
        }

        bool SaveBuildLibrary(Func<string> change)
        {
            string active = store.ActiveInstallation;
            var previous = store.Installations.ToArray();
            string selected;
            try
            {
                selected = change();
                PersistSettings();
            }
            catch (Exception error)
            {
                store.ActiveInstallation = active;
                store.Installations.Clear();
                store.Installations.AddRange(previous);
                RefreshBuildLibrary(active);
                libraryStatus.Text = error.Message;
                return false;
            }
            RefreshBuildLibrary(selected);
            RefreshPlay();
            return true;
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
            string installFolder = destination.Text;
            if (installFolder.Length == 0)
            {
                ChooseDestination();
                installFolder = destination.Text;
                if (installFolder.Length == 0) return;
            }
            string logPath = Path.Combine(store.Root, "logs", "mystics-build.log");
            SetBusy(true);
            buildStatus.Text = "Mystics build running…";
            report.Text = "Build log: " + logPath + "\r\n\r\n";
            logTimer.Start();
            string result;
            try
            {
                int exitCode = await Task.Run(delegate
                {
                    BuildInstallation.CheckGameIsClosed();
                    BuildInstallation.ValidateDestination(installFolder);
                    string disc = BuildInstallation.DiscImage(directory);
                    int code = BuildMonitor.Run(directory, logPath, QueueBuildLine);
                    if (code == 0)
                    {
                        QueueBuildLine("Installing runtime files into " + installFolder);
                        BuildInstallation.Install(directory, installFolder, disc);
                    }
                    return code;
                });
                if (exitCode != 0) result = "Build failed with exit code " + exitCode + ".";
                else
                {
                    bool registered = SaveBuildLibrary(delegate { return store.AddInstallation(installFolder); });
                    destination.Clear();
                    result = registered ? "Build installed at " + installFolder :
                        "Build installed at " + installFolder + ". Use Builds > Add existing to register it.";
                }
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
            try { PersistSettings(); settingsStatus.Text = "Settings saved."; }
            catch (Exception error) { settingsStatus.Text = error.Message; }
        }

        void PersistSettings()
        {
            store.IsoPath = iso.Text.Trim();
            store.BuilderPath = builder.Text;
            store.SaveSettings();
        }

        string GamePath(string relativePath)
        {
            string directory = store.PlayDirectory;
            return directory.Length == 0 ? null : Path.Combine(directory, relativePath);
        }

        static bool IsPlayable(string directory)
        {
            return !String.IsNullOrEmpty(directory) && File.Exists(Path.Combine(directory, BuildInstallation.GameExecutable));
        }

        void RefreshPlay()
        {
            string executable = GamePath(BuildInstallation.GameExecutable);
            bool ready = executable != null && File.Exists(executable);
            playGame.Enabled = !busy && ready && gameProcess == null;
            if (gameProcess != null) return;
            playStatus.Text = busy ? "Wait for the build operation to finish." :
                ready ? GraphicsProfile.Name(store.Profile) + " graphics\n" + executable :
                LauncherStore.IsManaged ? "RecompLauncher has not prepared a playable build." :
                "Set an available build as active in Builds to enable Play.";
        }

        void PlayGame()
        {
            if (busy || gameProcess != null) return;
            string executable = GamePath(BuildInstallation.GameExecutable);
            if (executable == null || !File.Exists(executable)) { RefreshPlay(); return; }
            try
            {
                gameProcess = MysticsLaunch.Start(store.PlayDirectory, store.TextureIndex, store.Profile,
                    store.TerrainEnabled, store.LightingEnabled, store.ModDisc);
                gameLaunchStatus = store.ModDisc.Length == 0 ?
                    "Started Legaia 2 with " + GraphicsProfile.Name(store.Profile) + " graphics." :
                    "Started Legaia 2 with " + Path.GetFileName(store.ModDisc) + ".";
                gameWindowOpened = false;
                playGame.Enabled = false;
                playStatus.Text = "Opening Legaia 2…";
                playTimer.Start();
            }
            catch (Exception error) { playStatus.Text = error.Message; }
        }

        void UpdatePlayStatus()
        {
            if (gameProcess.HasExited)
            {
                int exitCode = gameProcess.ExitCode;
                gameProcess.Dispose();
                gameProcess = null;
                playTimer.Stop();
                RefreshPlay();
                playStatus.Text = gameWindowOpened && exitCode == 0 ? "Legaia 2 closed." :
                    "Legaia 2 exited with code " + exitCode + ". See the game logs in userdata\\logs.";
            }
            else if (!gameWindowOpened)
            {
                gameProcess.Refresh();
                if (gameProcess.MainWindowHandle == IntPtr.Zero) return;
                gameWindowOpened = true;
                playStatus.Text = gameLaunchStatus;
            }
        }

        void ChooseTextureIndex()
        {
            using (var dialog = new OpenFileDialog { Filter = "Mystics texture index (textures_index.tsv)|textures_index.tsv", CheckFileExists = true })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                if (!String.Equals(Path.GetFileName(dialog.FileName), "textures_index.tsv", StringComparison.OrdinalIgnoreCase))
                {
                    modsStatus.Text = "Choose textures_index.tsv from a Mystics-compatible texture pack.";
                    return;
                }
                SetTextureIndex(dialog.FileName);
            }
        }

        void SetTextureIndex(string path)
        {
            store.TextureIndex = path;
            try { PersistSettings(); RefreshMods(); }
            catch (Exception error) { modsStatus.Text = error.Message; }
        }

        void ChooseModDisc()
        {
            using (var dialog = new OpenFileDialog { Filter = "Local disc image (*.iso)|*.iso", CheckFileExists = true })
            {
                if (dialog.ShowDialog(this) == DialogResult.OK) SetModDisc(dialog.FileName);
            }
        }

        void SetModDisc(string path)
        {
            string previous = store.ModDisc;
            store.ModDisc = path;
            try { PersistSettings(); RefreshMods(); }
            catch (Exception error)
            {
                store.ModDisc = previous;
                modDiscStatus.Text = error.Message;
            }
        }

        void RefreshMods()
        {
            bool original = store.Profile == GraphicsProfile.Original;
            fullHd.BackColor = original ? Surface : Gold;
            fullHd.ForeColor = original ? TextColor : Canvas;
            originalGraphics.BackColor = original ? Gold : Surface;
            originalGraphics.ForeColor = original ? Canvas : TextColor;
            chooseTexture.Enabled = !original;
            terrainDetail.Enabled = !original;
            sceneLighting.Enabled = !original;
            modsStatus.Text = original ? "640 x 480, 4:3, original sampling and textures." :
                "1920 x 1080 output, widescreen, smoother edges, and sharper text.";
            textureStatus.Text = original ? "Texture overrides are paused in Original." :
                store.TextureIndex.Length == 0 ? "Using Mystics' texture settings." : store.TextureIndex;
            modDiscStatus.Text = store.ModDisc.Length == 0 ? "Using the active build's disc." : store.ModDisc;
        }

        void SelectGraphics(string profile)
        {
            string previous = store.Profile;
            store.Profile = profile;
            try { PersistSettings(); RefreshMods(); }
            catch (Exception error) { store.Profile = previous; modsStatus.Text = error.Message; }
        }

        async void CheckUpdates()
        {
            string selected = store.Channel;
            packageUrl = null;
            openPackage.Enabled = false;
            checkUpdates.Enabled = false;
            channel.Enabled = false;
            updatesStatus.Text = "Looking for " + selected + " packages…";
            try
            {
                packageUrl = await Task.Run(() => UpdateCatalog.FindPackage(selected));
                if (IsDisposed) return;
                openPackage.Enabled = packageUrl != null;
                updatesStatus.Text = packageUrl == null ? "No " + selected + " launcher package is available." :
                    selected + " package available. Open GitHub to download it.";
            }
            catch (Exception error) { if (!IsDisposed) updatesStatus.Text = "Package check failed: " + error.Message; }
            finally { if (!IsDisposed) { checkUpdates.Enabled = true; channel.Enabled = true; } }
        }

        static void OpenTarget(string target, Label status)
        {
            if (String.IsNullOrEmpty(target)) return;
            try { using (Process.Start(new ProcessStartInfo { FileName = target, UseShellExecute = true })) { } }
            catch (Exception error) { status.Text = error.Message; }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                logTimer.Dispose();
                playTimer.Dispose();
                if (gameProcess != null) gameProcess.Dispose();
            }
            base.Dispose(disposing);
            if (disposing && windowIcon != null) windowIcon.Dispose();
        }
    }
}
