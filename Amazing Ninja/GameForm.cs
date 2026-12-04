using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Amazing_Ninja
{
    /// <summary>
    /// The window: runs the game loop, forwards input and shows the frame.
    /// The game is drawn into a fixed 1280x720 back buffer which is then scaled to the
    /// window, so the layout is the same on every screen size.
    /// </summary>
    sealed class GameForm : Form
    {
        readonly Game game;
        readonly AutoPilot autopilot;
        readonly Timer timer = new Timer();
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly HashSet<Keys> held = new HashSet<Keys>();
        readonly Bitmap backBuffer = new Bitmap(Game.Width, Game.Height, PixelFormat.Format32bppPArgb);
        readonly Graphics backGraphics;
        double lastTime;
        int savedBest;
        bool timerPeriodSet;
        FormWindowState windowedState = FormWindowState.Maximized;

        public GameForm(SpriteBank sprites, bool autoplay)
        {
            savedBest = HighScore.Load();
            game = new Game(sprites, savedBest);
            if (autoplay) autopilot = new AutoPilot(game);

            Text = "Amazing Ninja";
            ClientSize = new Size(Game.Width, Game.Height);
            StartPosition = FormStartPosition.CenterScreen;
            WindowState = FormWindowState.Maximized;
            BackColor = Color.White;
            KeyPreview = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true);

            backGraphics = Graphics.FromImage(backBuffer);
            backGraphics.InterpolationMode = InterpolationMode.HighQualityBilinear;  // only used for the scaled UI images
            backGraphics.PixelOffsetMode = PixelOffsetMode.Half;
            backGraphics.CompositingQuality = CompositingQuality.HighSpeed;
            backGraphics.SmoothingMode = SmoothingMode.None;
            backGraphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

            // Ask Windows for a 1ms timer resolution so the ~60 FPS timer ticks evenly.
            try { timerPeriodSet = NativeMethods.timeBeginPeriod(1) == 0; }
            catch (Exception) { timerPeriodSet = false; }      // not on Windows (e.g. Mono on Linux)

            timer.Interval = 15;
            timer.Tick += OnTick;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            lastTime = clock.Elapsed.TotalSeconds;
            timer.Start();
        }

        void OnTick(object sender, EventArgs e)
        {
            double now = clock.Elapsed.TotalSeconds;
            float elapsed = (float)Math.Min(now - lastTime, 0.1);     // never jump more than 100ms
            lastTime = now;

            // Small equal sub-steps keep collisions and the jump arc exact at any frame rate.
            int steps = Math.Max(1, (int)Math.Ceiling(elapsed / (1f / 240f)));
            float step = elapsed / steps;
            for (int i = 0; i < steps; i++)
            {
                if (autopilot != null) autopilot.Think();
                game.Update(step);
            }

            if (game.Best > savedBest) { savedBest = game.Best; HighScore.Save(savedBest); }

            game.Draw(backGraphics);
            Invalidate();
        }

        Rectangle ViewRect()
        {
            var c = ClientSize;
            float scale = Math.Min(c.Width / (float)Game.Width, c.Height / (float)Game.Height);
            int w = (int)Math.Round(Game.Width * scale), h = (int)Math.Round(Game.Height * scale);
            return new Rectangle((c.Width - w) / 2, (c.Height - h) / 2, w, h);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var view = ViewRect();
            g.Clear(Color.White);
            bool oneToOne = view.Width == Game.Width && view.Height == Game.Height;
            g.InterpolationMode = oneToOne ? InterpolationMode.NearestNeighbor : InterpolationMode.Bilinear;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.CompositingMode = CompositingMode.SourceCopy;
            g.DrawImage(backBuffer, view);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Invalidate();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            bool firstPress = held.Add(e.KeyCode);       // ignore keyboard auto-repeat
            e.Handled = true;
            if (!firstPress) return;

            switch (e.KeyCode)
            {
                case Keys.Space:
                case Keys.Up:
                case Keys.W:
                    game.PressJump();
                    break;
                case Keys.Enter:
                case Keys.J:
                case Keys.F:
                    game.PressAttack();
                    break;
                case Keys.P:
                    game.TogglePause();
                    break;
                case Keys.Escape:
                    if (game.Screen == Screen.Playing) game.TogglePause();
                    else if (FormBorderStyle == FormBorderStyle.None) ToggleFullScreen();
                    else Close();
                    break;
                case Keys.F11:
                    ToggleFullScreen();
                    break;
            }
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            held.Remove(e.KeyCode);
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            held.Clear();
            if (game.Screen == Screen.Playing && !game.Paused && autopilot == null) game.TogglePause();
        }

        protected override bool IsInputKey(Keys keyData)
        {
            return true;     // let arrows, Enter and Space reach OnKeyDown
        }

        protected override bool ProcessDialogKey(Keys keyData)
        {
            return false;    // stop Enter/Space being treated as "click the default button"
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            var view = ViewRect();
            if (view.Width == 0 || view.Height == 0) return;
            var p = new Point((int)((e.X - view.X) * Game.Width / (float)view.Width),
                              (int)((e.Y - view.Y) * Game.Height / (float)view.Height));
            if (game.Screen == Screen.Title)
            {
                var r = game.PlayButtonRect;
                r.Inflate(10, 10);
                if (r.Contains(p)) game.PressStart();
            }
            else if (game.Screen == Screen.GameOver)
            {
                game.PressStart();
            }
        }

        void ToggleFullScreen()
        {
            if (FormBorderStyle == FormBorderStyle.None)
            {
                FormBorderStyle = FormBorderStyle.Sizable;
                WindowState = windowedState;
            }
            else
            {
                windowedState = WindowState;
                WindowState = FormWindowState.Normal;      // needed for borderless to cover the taskbar
                FormBorderStyle = FormBorderStyle.None;
                WindowState = FormWindowState.Maximized;
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            timer.Stop();
            if (timerPeriodSet) NativeMethods.timeEndPeriod(1);
            base.OnFormClosed(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timer.Dispose();
                backGraphics.Dispose();
                backBuffer.Dispose();
            }
            base.Dispose(disposing);
        }

        static class NativeMethods
        {
            [DllImport("winmm.dll")] public static extern uint timeBeginPeriod(uint period);
            [DllImport("winmm.dll")] public static extern uint timeEndPeriod(uint period);
        }
    }

    /// <summary>Best score, kept between sessions in %AppData%\AmazingNinja.</summary>
    static class HighScore
    {
        static string FilePath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AmazingNinja", "best.txt"); }
        }

        public static int Load()
        {
            try { int v; return File.Exists(FilePath) && int.TryParse(File.ReadAllText(FilePath).Trim(), out v) ? v : 0; }
            catch (Exception) { return 0; }
        }

        public static void Save(int best)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllText(FilePath, best.ToString());
            }
            catch (Exception) { /* not worth crashing the game over */ }
        }
    }
}

namespace Amazing_Ninja
{
    /// <summary>Lets the computer play (start with --autoplay). Handy for demos and smoke tests.</summary>
    sealed class AutoPilot
    {
        readonly Game game;
        public AutoPilot(Game game) { this.game = game; }
        public void Think() { game.AutoPlayThink(); }
    }
}
