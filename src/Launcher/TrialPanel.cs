using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace LegaiaReborn
{
    sealed class TrialPanel : Control
    {
        readonly RuntimeTrial trial = new RuntimeTrial();
        readonly List<Keys> held = new List<Keys>();
        readonly Timer movement = new Timer { Interval = 115 };
        public event EventHandler StateChanged;
        public int Remaining { get { return trial.Remaining; } }
        public bool Complete { get { return trial.Complete; } }
        public string SaveTrial() { return trial.Save(); }

        public void LoadTrial(string data)
        {
            trial.Load(data);
            ClearInput();
            NotifyChange();
        }

        public TrialPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            AccessibleName = "Runtime trial game board";
            BackColor = Color.FromArgb(21, 21, 25);
            movement.Tick += delegate { if (held.Count > 0) Step(DirectionFor(held[held.Count - 1])); };
        }

        public void ResetTrial()
        {
            ClearInput();
            trial.Reset();
            NotifyChange();
        }

        public void MoveWithController(Direction direction)
        {
            if (held.Count == 0) Step(direction);
        }

        public void ClearInput()
        {
            movement.Stop();
            held.Clear();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            ClearInput();
            base.OnLostFocus(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            base.OnMouseDown(e);
        }

        static Direction DirectionFor(Keys key)
        {
            switch (key)
            {
                case Keys.Up: case Keys.W: return Direction.Up;
                case Keys.Down: case Keys.S: return Direction.Down;
                case Keys.Left: case Keys.A: return Direction.Left;
                case Keys.Right: case Keys.D: return Direction.Right;
                default: return Direction.None;
            }
        }

        protected override bool IsInputKey(Keys keyData)
        {
            return DirectionFor(keyData & Keys.KeyCode) != Direction.None || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            Direction direction = DirectionFor(e.KeyCode);
            if (e.Modifiers == Keys.None && e.KeyCode == Keys.R)
            {
                ResetTrial();
                e.Handled = true;
            }
            else if (e.Modifiers == Keys.None && direction != Direction.None)
            {
                if (!held.Contains(e.KeyCode) && !trial.Complete)
                {
                    held.Add(e.KeyCode);
                    Step(direction);
                    if (held.Count > 0) { movement.Stop(); movement.Start(); }
                }
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            held.Remove(e.KeyCode);
            if (held.Count == 0) movement.Stop();
            base.OnKeyUp(e);
        }

        void Step(Direction direction)
        {
            if (!trial.Move(direction)) return;
            if (trial.Complete) ClearInput();
            NotifyChange();
        }

        void NotifyChange()
        {
            Invalidate();
            var changed = StateChanged;
            if (changed != null) changed(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            int size = Math.Min((ClientSize.Width - 16) / trial.Width, (ClientSize.Height - 16) / trial.Height);
            if (size < 4) return;
            int left = (ClientSize.Width - size * trial.Width) / 2;
            int top = (ClientSize.Height - size * trial.Height) / 2;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var floor = new SolidBrush(Color.FromArgb(45, 50, 59)))
            using (var wall = new SolidBrush(Color.FromArgb(86, 93, 112)))
            using (var cell = new SolidBrush(Color.FromArgb(243, 184, 69)))
            using (var gate = new SolidBrush(trial.Remaining == 0 ? Color.MediumSeaGreen : Color.IndianRed))
            using (var player = new SolidBrush(Color.FromArgb(119, 223, 249)))
            {
                for (int y = 0; y < trial.Height; y++)
                    for (int x = 0; x < trial.Width; x++)
                    {
                        int px = left + x * size, py = top + y * size;
                        char tile = trial.TileAt(x, y);
                        e.Graphics.FillRectangle(tile == '#' ? wall : floor, px, py, size - 1, size - 1);
                        if (tile == '*') e.Graphics.FillEllipse(cell, px + size / 3, py + size / 3, size / 3, size / 3);
                        if (tile == 'G') e.Graphics.FillRectangle(gate, px + size / 4, py + size / 4, size / 2, size / 2);
                    }
                e.Graphics.FillEllipse(player, left + trial.X * size + size / 6,
                    top + trial.Y * size + size / 6, size * 2 / 3, size * 2 / 3);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) movement.Dispose();
            base.Dispose(disposing);
        }
    }
}
