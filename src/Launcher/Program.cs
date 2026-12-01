using System;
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
            Application.Run(new Launcher());
        }
    }
    sealed class Launcher : Form
    {
        readonly Button inspect = new Button { Text = "Select and inspect your ISO", AutoSize = true };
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
            layout.Controls.Add(new Label { Text = "A forgotten legend. A new beginning.\nWindows foundation 0.1.0 - game build not available yet.", AutoSize = true,
                ForeColor = Color.FromArgb(203, 169, 85) }, 0, 1);
            inspect.Click += Inspect;
            layout.Controls.Add(inspect, 0, 2);
            report.Text = "1. Disc / ELF inspection: available\r\n2. Function analysis: planned\r\n3. C++ generation: planned\r\n4. Runtime and native linking: planned\r\n5. Gameplay validation: planned\r\n\r\nYour game files stay on this PC. Nothing is uploaded.\r\nThe full image is hashed, which may take a few minutes.";
            layout.Controls.Add(report, 0, 3);
            layout.Controls.Add(progress, 0, 4);
            Controls.Add(layout);
        }
        async void Inspect(object sender, EventArgs e)
        {
            using (var dialog = new OpenFileDialog { Filter = "PlayStation 2 disc image (*.iso)|*.iso", CheckFileExists = true })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                inspect.Enabled = false;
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
                    if (!IsDisposed) { inspect.Enabled = true; progress.Visible = false; }
                }
            }
        }
    }
}
