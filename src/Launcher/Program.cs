using System;
using System.Drawing;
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
            Application.Run(new Launcher());
        }
    }
    sealed class Launcher : Form
    {
        const string LauncherStatus = "Inspect a PS2 disc image or open the original Windows runtime trial.";
        readonly Button inspect = new Button { Text = "Select and inspect your ISO", AutoSize = true };
        readonly Button openTrial = new Button { Text = "Play runtime trial", AutoSize = true };
        readonly Label status = new Label { Dock = DockStyle.Fill, ForeColor = Color.FromArgb(203, 169, 85) };
        readonly TrialPanel trial = new TrialPanel { Dock = DockStyle.Fill, Visible = false };
        readonly GamepadInput gamepad = new GamepadInput(AppDomain.CurrentDomain.BaseDirectory);
        readonly Timer padTimer = new Timer { Interval = 20 };
        Direction padDirection;
        int nextPadMove;
        readonly Panel content = new Panel { Dock = DockStyle.Fill };
        readonly TextBox report = new TextBox { Multiline = true, ReadOnly = true, Dock = DockStyle.Fill,
            ScrollBars = ScrollBars.Vertical, BackColor = Color.FromArgb(22, 23, 24), ForeColor = Color.Gainsboro };
        readonly ProgressBar progress = new ProgressBar { Dock = DockStyle.Bottom, Visible = false, Style = ProgressBarStyle.Marquee };
        public Launcher()
        {
            Text = "Legaia II Reborn | Native Recompilation";
            ClientSize = new Size(850, 680);
            MinimumSize = new Size(680, 600);
            BackColor = Color.FromArgb(15, 16, 17);
            ForeColor = Color.Gainsboro;
            Font = new Font("Segoe UI", 11);
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 5, ColumnCount = 1, Padding = new Padding(24) };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 190));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            var logo = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom };
            using (var stream = typeof(Launcher).Assembly.GetManifestResourceStream("LegaiaReborn.logo.png"))
            using (var image = Image.FromStream(stream)) logo.Image = new Bitmap(image);
            layout.Controls.Add(logo, 0, 0);
            status.Text = LauncherStatus;
            layout.Controls.Add(status, 0, 1);
            inspect.Click += Inspect;
            openTrial.Click += delegate { ShowTrial(!trial.Visible); };
            trial.StateChanged += delegate { UpdateTrialStatus(); };
            Deactivate += delegate { trial.ClearInput(); padDirection = Direction.None; };
            padTimer.Tick += delegate { PollController(); };
            Disposed += delegate { padTimer.Dispose(); gamepad.Dispose(); };
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill };
            buttons.Controls.Add(inspect);
            buttons.Controls.Add(openTrial);
            layout.Controls.Add(buttons, 0, 2);
            report.Text = "Disc and ELF inspection is available. PS2 translation and game runtime integration are pending.\r\n\r\nYour game files stay on this PC. Hashing reads the full image and may take a few minutes.";
            content.Controls.Add(report);
            content.Controls.Add(trial);
            layout.Controls.Add(content, 0, 3);
            layout.Controls.Add(progress, 0, 4);
            Controls.Add(layout);
        }
        void ShowTrial(bool show)
        {
            report.Visible = !show;
            trial.Visible = show;
            padTimer.Enabled = show && gamepad.Ready;
            openTrial.Text = show ? "Back to launcher" : "Play runtime trial";
            inspect.Visible = !show;
            if (show)
            {
                UpdateTrialStatus();
                trial.Focus();
            }
            else
            {
                trial.ClearInput();
                gamepad.ClosePad();
                padDirection = Direction.None;
                status.Text = LauncherStatus;
            }
        }

        void UpdateTrialStatus()
        {
            status.Text = trial.Complete
                ? "Trial complete. Press R to play again."
                : (trial.Remaining == 0 ? "Gate open. Reach the green square." : "Collect the gold cells to open the gate. Remaining: " + trial.Remaining)
                    + "\nMove with arrows, WASD, D-pad or left stick. Restart with R or Start.";
            status.Text += "\n" + gamepad.Status + (gamepad.MappingError == null ? "" : " " + gamepad.MappingError);
        }

        void PollController()
        {
            string previousStatus = gamepad.Status;
            bool restart;
            Direction direction = gamepad.Poll(out restart);
            if (previousStatus != gamepad.Status) UpdateTrialStatus();
            if (Form.ActiveForm != this) return;
            if (restart) trial.ResetTrial();
            int now = Environment.TickCount;
            if (direction != Direction.None && (direction != padDirection || unchecked(now - nextPadMove) >= 0))
            {
                trial.MoveWithController(direction);
                nextPadMove = unchecked(now + 115);
            }
            padDirection = direction;
        }
        async void Inspect(object sender, EventArgs e)
        {
            using (var dialog = new OpenFileDialog { Filter = "PlayStation 2 disc image (*.iso)|*.iso", CheckFileExists = true })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                inspect.Enabled = false;
                openTrial.Enabled = false;
                progress.Visible = true;
                report.Text = "Reading disc metadata and calculating SHA-256...";
                try
                {
                    DiscReport result = await Task.Run(() => DiscInspector.Inspect(dialog.FileName));
                    if (!IsDisposed) report.Text = result.ToString();
                }
                catch (Exception error)
                {
                    if (!IsDisposed) report.Text = "Inspection failed: " + error.Message;
                }
                finally
                {
                    if (!IsDisposed) { inspect.Enabled = true; openTrial.Enabled = true; progress.Visible = false; }
                }
            }
        }
    }
}
