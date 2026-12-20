// Konfetti – jeder Mausklick auf dem ganzen PC wird zur kleinen Party.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class Program
{
    public static int Style;          // 0 Konfetti, 1 Herzen, 2 Sterne, 3 Comic, 4 Feuerwerk, 5 Zufall
    public static bool Sound = true;
    public static bool Paused;
    public static readonly string[] Styles = { "Konfetti", "Herzen", "Sterne", "Comic", "Feuerwerk", "Zufall" };

    [STAThread]
    static void Main()
    {
        UI.Init();
        string[] args = Environment.GetCommandLineArgs();
        int snap = Array.IndexOf(args, "--snapshot");
        if (snap > 0) { Snapshot(args[snap + 1]); return; }
        Application.Run(new Settings());
    }

    // Bild für die README: vier Klicks mitten in der Party.
    static void Snapshot(string path)
    {
        int w = UI.P(980), h = UI.P(420);
        using (Bitmap img = new Bitmap(w, h))
        {
            using (Graphics g = Graphics.FromImage(img))
            {
                using (LinearGradientBrush bg = new LinearGradientBrush(new Rectangle(0, 0, w, h), Color.FromArgb(40, 30, 70), Color.FromArgb(18, 18, 28), 90f)) g.FillRectangle(bg, 0, 0, w, h);
                int[] styles = { 0, 3, 1, 4 };
                float[] times = { 0.5f, 0.35f, 0.55f, 0.5f };
                for (int i = 0; i < 4; i++)
                {
                    Point at = new Point((int)(w * (0.14 + i * 0.24)), (int)(h * (i % 2 == 0 ? 0.55 : 0.48)));
                    Burst b = new Burst(at, styles[i]);
                    for (float t = 0; t < times[i]; t += 1 / 60f) b.Step(1 / 60f);
                    g.DrawImage(b.FrameBitmap, at.X - b.FrameBitmap.Width / 2, at.Y - b.FrameBitmap.Height / 2);
                    b.Dispose();
                }
            }
            img.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        }
    }
}

// Fängt Mausklicks systemweit ab (nur die Position, sonst nichts).
static class MouseHook
{
    delegate IntPtr Proc(int code, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, Proc p, IntPtr mod, uint tid);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string name);
    [StructLayout(LayoutKind.Sequential)] struct MSLL { public int X, Y, Data, Flags, Time; public IntPtr Extra; }

    static IntPtr hook;
    static Proc keep;
    public static event Action<Point, bool> Clicked;

    public static void Start()
    {
        keep = Callback;
        hook = SetWindowsHookEx(14, keep, GetModuleHandle(null), 0);
    }

    public static void Stop() { if (hook != IntPtr.Zero) UnhookWindowsHookEx(hook); hook = IntPtr.Zero; }

    static IntPtr Callback(int code, IntPtr w, IntPtr l)
    {
        if (code >= 0)
        {
            int msg = w.ToInt32();
            if (msg == 0x0201 || msg == 0x0204)
            {
                MSLL d = (MSLL)Marshal.PtrToStructure(l, typeof(MSLL));
                if (Clicked != null) Clicked(new Point(d.X, d.Y), msg == 0x0204);
            }
        }
        return CallNextHookEx(hook, code, w, l);
    }
}

class Piece
{
    public float X, Y, VX, VY, Rot, VRot, Size, Life, Max;
    public int Kind;
    public Color C;
    public string Word;
    public List<PointF> Trail;
}

class Burst : LayeredForm
{
    static readonly Random R = new Random();
    static readonly string[] Words = { "Klick!", "Bämm!", "Zack!", "Wow!", "Puff!", "Boing!", "Yeah!", "Kawumm!", "Hui!", "Plopp!", "Wusch!", "Krass!" };
    static readonly Color[] Party =
    {
        Color.FromArgb(255, 89, 94), Color.FromArgb(255, 202, 58), Color.FromArgb(138, 201, 38),
        Color.FromArgb(25, 130, 196), Color.FromArgb(106, 76, 147), Color.FromArgb(255, 146, 76), Color.FromArgb(255, 105, 180)
    };

    readonly List<Piece> pieces = new List<Piece>();
    readonly int size, ox, oy, style;
    readonly Stopwatch clock = Stopwatch.StartNew();
    float last;
    public bool Finished;

    public Burst(Point at, int style)
    {
        ClickThrough = true;
        this.style = style;
        size = UI.P(style == 4 ? 520 : 440);
        ox = at.X - size / 2; oy = at.Y - size / 2;
        Bounds = new Rectangle(ox, oy, size, size);
        float u = UI.S, c = size / 2f;
        if (style == 3)
        {
            pieces.Add(new Piece { X = c, Y = c, Max = 1.1f, Word = Words[R.Next(Words.Length)], Rot = R.Next(-14, 14), C = Party[R.Next(Party.Length)] });
            for (int i = 0; i < 10; i++) pieces.Add(Make(c, c, 0, u));
        }
        else if (style == 4)
        {
            float hue = R.Next(360);
            for (int i = 0; i < 70; i++)
            {
                double a = Math.PI * 2 * i / 70 + R.NextDouble() * 0.05;
                float sp = (float)(5.5 + R.NextDouble() * 1.5) * u;
                pieces.Add(new Piece { X = c, Y = c, VX = (float)Math.Cos(a) * sp, VY = (float)Math.Sin(a) * sp, Max = 1.4f, Kind = 9, C = UI.Hsv(hue + R.Next(-25, 25), 0.75f, 1f), Size = 3 * u, Trail = new List<PointF>() });
            }
        }
        else for (int i = 0; i < 70; i++) pieces.Add(Make(c, c, style, u));
    }

    static Piece Make(float x, float y, int style, float u)
    {
        double a = -Math.PI / 2 + (R.NextDouble() - 0.5) * Math.PI * 1.5;
        float sp = (float)(3 + R.NextDouble() * 7) * u;
        return new Piece
        {
            X = x, Y = y, VX = (float)Math.Cos(a) * sp, VY = (float)Math.Sin(a) * sp - 2 * u,
            Rot = R.Next(360), VRot = R.Next(-15, 15), Size = (float)(5 + R.NextDouble() * 6) * u,
            Max = (float)(1.1 + R.NextDouble() * 0.6), Kind = style == 0 ? R.Next(3) : style == 1 ? 3 : 4,
            C = Party[R.Next(Party.Length)]
        };
    }

    // Wird vom gemeinsamen Takt aufgerufen.
    public void Step()
    {
        if (Finished) return;
        float now = (float)clock.Elapsed.TotalSeconds, dt = Math.Min(0.05f, now - last);
        last = now;
        Step(dt);
    }

    public void Step(float dt)
    {
        float u = UI.S, k = dt * 60f;
        bool alive = false;
        Graphics g = BeginFrame(size, size);
        UI.Hq(g);
        foreach (Piece p in pieces)
        {
            p.Life += dt;
            if (p.Life > p.Max) continue;
            alive = true;
            float fade = Math.Min(1f, (p.Max - p.Life) / 0.35f);
            if (p.Word != null) { DrawWord(g, p, fade); continue; }
            if (p.Kind == 9)
            {
                p.Trail.Add(new PointF(p.X, p.Y));
                if (p.Trail.Count > 8) p.Trail.RemoveAt(0);
                p.VX *= (float)Math.Pow(0.94, k); p.VY = p.VY * (float)Math.Pow(0.94, k) + 0.12f * u * k;
            }
            else
            {
                p.VX *= (float)Math.Pow(0.985, k);
                p.VY += 0.28f * u * k;
                p.Rot += p.VRot * k;
            }
            p.X += p.VX * k; p.Y += p.VY * k;
            DrawPiece(g, p, fade, u);
        }
        EndFrame(g, ox, oy);
        if (!alive) Finished = true;
    }

    static void DrawPiece(Graphics g, Piece p, float fade, float u)
    {
        Color c = Color.FromArgb((int)(255 * fade), p.C);
        using (SolidBrush b = new SolidBrush(c))
        {
            if (p.Kind == 9)
            {
                for (int i = 1; i < p.Trail.Count; i++)
                    using (Pen pen = new Pen(Color.FromArgb((int)(fade * 200 * i / p.Trail.Count), p.C), p.Size * i / p.Trail.Count) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        g.DrawLine(pen, p.Trail[i - 1], p.Trail[i]);
                g.FillEllipse(b, p.X - p.Size, p.Y - p.Size, p.Size * 2, p.Size * 2);
                return;
            }
            GraphicsState st = g.Save();
            g.TranslateTransform(p.X, p.Y);
            g.RotateTransform(p.Rot);
            float s = p.Size;
            // Flattern: eine Achse wird mit der Zeit gestaucht, wie echtes Papier.
            g.ScaleTransform(1f, 0.35f + 0.65f * Math.Abs((float)Math.Sin(p.Life * 9 + p.Rot)));
            if (p.Kind == 0) g.FillRectangle(b, -s / 2, -s, s, s * 2);
            else if (p.Kind == 1) g.FillEllipse(b, -s / 2, -s / 2, s, s);
            else if (p.Kind == 2) g.FillPolygon(b, new[] { new PointF(0, -s), new PointF(s * 0.9f, s * 0.6f), new PointF(-s * 0.9f, s * 0.6f) });
            else if (p.Kind == 3)
            {
                using (GraphicsPath h = Heart(s * 1.4f)) g.FillPath(b, h);
            }
            else using (GraphicsPath st5 = Star(s * 1.3f)) g.FillPath(b, st5);
            g.Restore(st);
        }
    }

    static GraphicsPath Heart(float s)
    {
        GraphicsPath p = new GraphicsPath();
        p.AddBezier(0, s * 0.35f, -s * 1.1f, -s * 0.35f, -s * 0.45f, -s * 1.05f, 0, -s * 0.45f);
        p.AddBezier(0, -s * 0.45f, s * 0.45f, -s * 1.05f, s * 1.1f, -s * 0.35f, 0, s * 0.35f);
        p.CloseFigure();
        return p;
    }

    static GraphicsPath Star(float r)
    {
        PointF[] pts = new PointF[10];
        for (int i = 0; i < 10; i++)
        {
            double a = -Math.PI / 2 + i * Math.PI / 5;
            float rr = i % 2 == 0 ? r : r * 0.45f;
            pts[i] = new PointF((float)Math.Cos(a) * rr, (float)Math.Sin(a) * rr);
        }
        GraphicsPath p = new GraphicsPath();
        p.AddPolygon(pts);
        return p;
    }

    void DrawWord(Graphics g, Piece p, float fade)
    {
        float u = UI.S, t = p.Life / p.Max;
        float pop = t < 0.15f ? t / 0.15f * 1.25f : t < 0.25f ? 1.25f - (t - 0.15f) / 0.1f * 0.25f : 1f;
        GraphicsState st = g.Save();
        g.TranslateTransform(p.X, p.Y - t * 30 * u);
        g.RotateTransform(p.Rot);
        g.ScaleTransform(pop, pop);
        using (GraphicsPath path = new GraphicsPath())
        using (FontFamily ff = new FontFamily("Segoe UI Black"))
        {
            path.AddString(p.Word, ff, 0, 54 * u, new PointF(0, 0), StringFormat.GenericTypographic);
            RectangleF bb = path.GetBounds();
            using (Matrix m = new Matrix()) { m.Translate(-bb.X - bb.Width / 2, -bb.Y - bb.Height / 2); path.Transform(m); }
            // Comic-Explosion dahinter
            PointF[] burst = new PointF[24];
            for (int i = 0; i < 24; i++)
            {
                double a = i * Math.PI / 12;
                float rr = (i % 2 == 0 ? 1f : 0.72f) * (bb.Width * 0.72f);
                burst[i] = new PointF((float)Math.Cos(a) * rr, (float)Math.Sin(a) * rr * 0.62f);
            }
            using (SolidBrush yb = new SolidBrush(Color.FromArgb((int)(255 * fade), 255, 226, 70))) g.FillPolygon(yb, burst);
            using (Pen bp = new Pen(Color.FromArgb((int)(255 * fade), 30, 20, 40), 3 * u) { LineJoin = LineJoin.Round }) g.DrawPolygon(bp, burst);
            using (Pen outline = new Pen(Color.FromArgb((int)(255 * fade), 30, 20, 40), 7 * u) { LineJoin = LineJoin.Round }) g.DrawPath(outline, path);
            using (SolidBrush fill = new SolidBrush(Color.FromArgb((int)(255 * fade), p.C))) g.FillPath(fill, path);
        }
        g.Restore(st);
    }
}

class Settings : Form
{
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);

    static readonly Random R = new Random();
    readonly List<Burst> bursts = new List<Burst>();
    readonly Timer frame = new Timer { Interval = 15 };
    readonly NotifyIcon tray = new NotifyIcon();
    readonly Btn[] cards = new Btn[6];
    readonly Btn soundBtn = new Btn(""), pauseBtn = new Btn(""), hideBtn = new Btn("Im Hintergrund weiterlaufen lassen");
    bool reallyQuit;

    public Settings()
    {
        Text = "Konfetti";
        Icon = UI.AppIcon();
        BackColor = UI.Bg;
        ClientSize = new Size(UI.P(560), UI.P(430));
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;
        KeyPreview = true;

        for (int i = 0; i < 6; i++)
        {
            int idx = i;
            Btn b = new Btn(Program.Styles[i]) { Size = new Size(UI.P(156), UI.P(54)), Font = UI.F(11, true) };
            b.Location = new Point(UI.P(28) + (i % 3) * UI.P(170), UI.P(120) + (i / 3) * UI.P(66));
            b.Click += delegate { Program.Style = idx; UpdateUi(); };
            cards[i] = b;
            Controls.Add(b);
        }
        soundBtn.Size = pauseBtn.Size = new Size(UI.P(240), UI.P(44));
        soundBtn.Location = new Point(UI.P(28), UI.P(272));
        pauseBtn.Location = new Point(UI.P(292), UI.P(272));
        soundBtn.Click += delegate { Program.Sound = !Program.Sound; UpdateUi(); };
        pauseBtn.Click += delegate { TogglePause(); };
        hideBtn.Accent = Color.FromArgb(108, 92, 231);
        hideBtn.Size = new Size(UI.P(504), UI.P(48));
        hideBtn.Location = new Point(UI.P(28), UI.P(336));
        hideBtn.Click += delegate { HideToTray(); };
        Controls.AddRange(new Control[] { soundBtn, pauseBtn, hideBtn });

        tray.Icon = Icon; tray.Text = "Konfetti"; tray.Visible = !UI.Test;
        ContextMenuStrip m = new ContextMenuStrip { Font = UI.F(10, false), ShowImageMargin = false };
        m.Items.Add("Einstellungen", null, delegate { ShowAgain(); });
        m.Items.Add("Pause an/aus  (Strg+Alt+K)", null, delegate { TogglePause(); });
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add("Beenden", null, delegate { reallyQuit = true; Close(); });
        tray.ContextMenuStrip = m;
        tray.DoubleClick += delegate { ShowAgain(); };

        MouseHook.Clicked += delegate(Point p, bool right) { BeginInvoke((Action)(() => Pop(p))); };
        MouseHook.Start();
        frame.Tick += delegate { Animate(); };
        frame.Start();
        UpdateUi();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        UI.Dark(this);
        RegisterHotKey(Handle, 1, 0x0002 | 0x0001, (uint)Keys.K);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0312) TogglePause();
        base.WndProc(ref m);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) HideToTray();
        base.OnKeyDown(e);
    }

    void TogglePause()
    {
        Program.Paused = !Program.Paused;
        tray.Text = Program.Paused ? "Konfetti (Pause)" : "Konfetti";
        UpdateUi();
    }

    void HideToTray()
    {
        Hide();
        if (!UI.Test) tray.ShowBalloonTip(3000, "Konfetti läuft weiter", "Klick einfach irgendwo hin. Beenden: Rechtsklick auf das Symbol hier unten.", ToolTipIcon.Info);
    }

    void ShowAgain() { Show(); WindowState = FormWindowState.Normal; Activate(); }

    void UpdateUi()
    {
        for (int i = 0; i < 6; i++) cards[i].Accent = i == Program.Style ? Color.FromArgb(255, 120, 80) : Color.Empty;
        soundBtn.Text = Program.Sound ? "Ton: an" : "Ton: aus";
        pauseBtn.Text = Program.Paused ? "Pausiert – weiter" : "Pause";
        Invalidate(true);
    }

    void Pop(Point p)
    {
        if (Program.Paused) return;
        int style = Program.Style == 5 ? R.Next(5) : Program.Style;
        if (bursts.Count >= 14) { bursts[0].Close(); bursts.RemoveAt(0); }
        Burst b = new Burst(p, style);
        b.Show();
        bursts.Add(b);
        if (Program.Sound) Synth.Play(style == 4 ? Bang() : Synth.Pop());
    }

    void Animate()
    {
        for (int i = bursts.Count - 1; i >= 0; i--)
        {
            bursts[i].Step();
            if (bursts[i].Finished) { bursts[i].Close(); bursts.RemoveAt(i); }
        }
    }

    static float[] Bang()
    {
        float[] s = Synth.Buf(0.6);
        float lp = 0;
        for (int i = 0; i < s.Length; i++)
        {
            lp += (Synth.Noise() - lp) * 0.25f;
            double t = (double)i / Synth.Rate;
            s[i] = (float)(lp * Math.Exp(-t * 7) + Math.Sin(t * 2 * Math.PI * 60) * Math.Exp(-t * 12) * 0.5);
        }
        return s;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!reallyQuit && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; HideToTray(); return; }
        MouseHook.Stop();
        UnregisterHotKey(Handle, 1);
        tray.Visible = false;
        base.OnFormClosing(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics; UI.Hq(g);
        float u = UI.S;
        using (LinearGradientBrush bg = new LinearGradientBrush(ClientRectangle, Color.FromArgb(44, 26, 48), UI.Bg, 90f)) g.FillRectangle(bg, ClientRectangle);
        using (Font f = UI.F(20, true)) using (SolidBrush b = new SolidBrush(UI.Text)) g.DrawString("Konfetti", f, b, 24 * u, 22 * u);
        using (Font f = UI.F(10.5f, false)) using (SolidBrush b = new SolidBrush(UI.Dim))
            g.DrawString("Jeder Klick auf deinem PC wird zur Party. Probier's gleich hier aus.\nWähle, was fliegen soll:", f, b, 27 * u, 64 * u);
        using (Font f = UI.F(9, false)) using (SolidBrush b = new SolidBrush(Color.FromArgb(100, 100, 125)))
            g.DrawString("Strg + Alt + K  schaltet Pause an und aus.   Schließen = läuft im Hintergrund weiter.", f, b, 27 * u, 398 * u);
    }
}
