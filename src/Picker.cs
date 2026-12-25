using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Ekranik
{
    /// Kolor jako odcień, nasycenie, jasność i krycie. Odcień nie ginie, gdy kolor zrobi się szary.
    public class Hsva
    {
        public double H, S, V, A = 1;
        public static Hsva From(Color c, double keepHue = 0)
        {
            double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0, mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)), d = mx - mn, h = keepHue;
            if (d > 0) { h = mx == r ? (g - b) / d : mx == g ? 2 + (b - r) / d : 4 + (r - g) / d; h *= 60; if (h < 0) h += 360; }
            return new Hsva { H = h, S = mx > 0 ? d / mx : 0, V = mx, A = c.A / 255.0 };
        }
        public static Color Rgb(double h, double s, double v, double a)
        {
            Func<double, int> f = n => { double k = (n + h / 60) % 6; return (int)Math.Round(255 * (v - v * s * Math.Max(0, Math.Min(1, Math.Min(k, 4 - k))))); };
            return Color.FromArgb((int)Math.Round(a * 255), f(5), f(3), f(1));
        }
        public Color Color { get { return Rgb(H, S, V, A); } }

        public static string Hex(Color c) { return "#" + (c.ToArgb() & 0xFFFFFF).ToString("X6") + (c.A < 255 ? c.A.ToString("X2") : ""); }
        /// Zapis jak w sieci: RGB, RGBA, RRGGBB, RRGGBBAA, z # albo bez.
        public static bool TryHex(string s, int alpha, out Color c)
        {
            c = Color.Black; s = (s ?? "").Trim().TrimStart('#'); uint v;
            if (s.Length == 3 || s.Length == 4) s = string.Concat(s.Select(x => new string(x, 2)));
            if ((s.Length != 6 && s.Length != 8) || !uint.TryParse(s, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out v)) return false;
            if (s.Length == 6) v = v << 8 | (uint)alpha;
            c = Color.FromArgb((int)(v & 255), (int)(v >> 24), (int)(v >> 16 & 255), (int)(v >> 8 & 255)); return true;
        }
        /// Szachownica pod kolorem przezroczystym.
        public static void Checker(Graphics g, Rectangle r, int cell)
        {
            using (var a = new SolidBrush(Color.FromArgb(0x8A, 0x8F, 0x96))) using (var b = new SolidBrush(Color.FromArgb(0x5A, 0x5F, 0x66)))
                for (int y = r.Y, j = 0; y < r.Bottom; y += cell, j++) for (int x = r.X, i = 0; x < r.Right; x += cell, i++)
                    g.FillRectangle((i + j) % 2 == 0 ? a : b, x, y, Math.Min(cell, r.Right - x), Math.Min(cell, r.Bottom - y));
        }
    }

    /// Pole nasycenia i jasności.
    class Square : Ctl
    {
        public Hsva C; public Action Changed; Bitmap bmp; double drawn = -1;
        public Square() { SetStyle(ControlStyles.Selectable, true); TabStop = true; Cursor = Cursors.Cross; }
        protected override void Dispose(bool d) { if (d && bmp != null) bmp.Dispose(); base.Dispose(d); }
        void Make()
        {
            if (bmp != null && drawn == C.H && bmp.Width == Width && bmp.Height == Height) return;
            if (bmp != null) bmp.Dispose(); bmp = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb); drawn = C.H;
            var top = Hsva.Rgb(C.H, 1, 1, 1); var line = new int[Width];
            var l = bmp.LockBits(new Rectangle(0, 0, Width, Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            for (int y = 0; y < Height; y++)
            {
                double v = 1 - y / (Height - 1.0);
                for (int x = 0; x < Width; x++) { double s = x / (Width - 1.0); line[x] = unchecked((int)0xFF000000) | (int)((255 + (top.R - 255) * s) * v) << 16 | (int)((255 + (top.G - 255) * s) * v) << 8 | (int)((255 + (top.B - 255) * s) * v); }
                Marshal.Copy(line, 0, new IntPtr(l.Scan0.ToInt64() + (long)y * l.Stride), Width);
            }
            bmp.UnlockBits(l);
        }
        void At(Point p) { C.S = Math.Max(0, Math.Min(1, p.X / (Width - 1.0))); C.V = 1 - Math.Max(0, Math.Min(1, p.Y / (Height - 1.0))); Invalidate(); Changed(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); At(e.Location); }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (Down) At(e.Location); }
        protected override bool IsInputKey(Keys k) { var c = k & Keys.KeyCode; return c == Keys.Left || c == Keys.Right || c == Keys.Up || c == Keys.Down || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            double d = e.Shift ? .1 : .01, s = C.S, v = C.V;
            if (e.KeyCode == Keys.Left) s -= d; else if (e.KeyCode == Keys.Right) s += d; else if (e.KeyCode == Keys.Up) v += d; else if (e.KeyCode == Keys.Down) v -= d; else { base.OnKeyDown(e); return; }
            C.S = Math.Max(0, Math.Min(1, s)); C.V = Math.Max(0, Math.Min(1, v)); Invalidate(); Changed(); e.Handled = true;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Make(); g.DrawImageUnscaled(bmp, 0, 0); Ui.Quality(g);
            float r = Ui.U(7), x = Math.Max(r, Math.Min(Width - r, (float)C.S * Width)), y = Math.Max(r, Math.Min(Height - r, (1 - (float)C.V) * Height));
            using (var b = new SolidBrush(Color.FromArgb(255, C.Color))) g.FillEllipse(b, x - r, y - r, 2 * r, 2 * r);
            using (var p = new Pen(Color.FromArgb(150, 0, 0, 0), 4)) g.DrawEllipse(p, x - r, y - r, 2 * r, 2 * r); using (var p = new Pen(Color.White, 2)) g.DrawEllipse(p, x - r, y - r, 2 * r, 2 * r);
            FocusRing(g, 1);
        }
    }

    /// Pasek odcienia albo krycia.
    class Strip : Ctl
    {
        public Hsva C; public bool Alpha; public Action Changed;
        public Strip() { SetStyle(ControlStyles.Selectable, true); TabStop = true; Cursor = Cursors.Hand; }
        double K { get { return Alpha ? C.A : C.H / 360; } set { value = Math.Max(0, Math.Min(1, value)); if (Alpha) C.A = value; else C.H = Math.Min(359.99, value * 360); Invalidate(); Changed(); } }
        float R { get { return Height / 2f; } }
        void At(int x) { K = (x - R) / (Width - 2 * R); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); At(e.X); }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (Down) At(e.X); }
        protected override bool IsInputKey(Keys k) { var c = k & Keys.KeyCode; return c == Keys.Left || c == Keys.Right || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e) { double d = (Alpha ? .01 : 1 / 360.0) * (e.Shift ? 10 : 1); if (e.KeyCode == Keys.Left) K -= d; else if (e.KeyCode == Keys.Right) K += d; else base.OnKeyDown(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Ui.Quality(g); var r = new Rectangle(0, Ui.U(3), Width, Height - Ui.U(6));
            using (var p = Renderer.Round(r, r.Height / 2f))
            {
                var st = g.Save(); g.SetClip(p); if (Alpha) Hsva.Checker(g, r, Ui.U(6));
                using (var b = new LinearGradientBrush(new RectangleF(R - 1, 0, Width - 2 * R + 2, Height), Color.Black, Color.White, 0f))
                {
                    var c = Hsva.Rgb(C.H, C.S, C.V, 1); int n = 7;
                    b.InterpolationColors = Alpha ? new ColorBlend { Positions = new[] { 0f, 1f }, Colors = new[] { Color.FromArgb(0, c), c } }
                        : new ColorBlend { Positions = Enumerable.Range(0, n).Select(i => i / 6f).ToArray(), Colors = Enumerable.Range(0, n).Select(i => Hsva.Rgb(i * 60 % 360, 1, 1, 1)).ToArray() };
                    g.FillRectangle(b, R, r.Y, Width - 2 * R, r.Height);
                }
                using (var b = new SolidBrush(Alpha ? Color.FromArgb(0, 0, 0, 0) : Hsva.Rgb(0, 1, 1, 1))) g.FillRectangle(b, 0, r.Y, R + 1, r.Height);
                using (var b = new SolidBrush(Alpha ? Hsva.Rgb(C.H, C.S, C.V, 1) : Hsva.Rgb(0, 1, 1, 1))) g.FillRectangle(b, Width - R - 1, r.Y, R + 1, r.Height);
                g.Restore(st);
            }
            float q = R - 1, x = R + (float)K * (Width - 2 * R);
            using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, x - q, R - q, 2 * q, 2 * q);
            var dot = Alpha ? Color.FromArgb(255, Col.Mix(Color.FromArgb(0x72, 0x77, 0x7E), Hsva.Rgb(C.H, C.S, C.V, 1), C.A)) : Hsva.Rgb(C.H, 1, 1, 1); float i2 = Ui.U(3);
            using (var b = new SolidBrush(dot)) g.FillEllipse(b, x - q + i2, R - q + i2, 2 * (q - i2), 2 * (q - i2));
            using (var p = new Pen(Focused ? Ui.Acc : Color.FromArgb(110, 0, 0, 0), Focused ? 2 : 1)) g.DrawEllipse(p, x - q, R - q, 2 * q, 2 * q);
        }
    }

    /// Rząd próbek do kliknięcia.
    class Chips : Ctl
    {
        readonly List<Color> cs; readonly Action<Color> pick; int hot = -1; public const int N = 10; readonly ToolTip tip = new ToolTip();
        public Chips(IEnumerable<Color> c, Action<Color> a) { cs = c.ToList(); pick = a; Cursor = Cursors.Hand; }
        protected override void Dispose(bool d) { if (d) tip.Dispose(); base.Dispose(d); }
        float Step { get { return (Width + Ui.U(6)) / (float)N; } }
        public int Fit(int w) { return (int)Math.Ceiling((cs.Count + N - 1) / N * ((w + Ui.U(6)) / (float)N)); }
        int At(Point p) { int i = (int)(p.X / Step) + (int)(p.Y / Step) * N; return i >= 0 && i < cs.Count && p.X >= 0 && (int)(p.X / Step) < N ? i : -1; }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); int i = At(e.Location); if (i == hot) return; hot = i; tip.SetToolTip(this, i < 0 ? "" : Hsva.Hex(cs[i])); Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { hot = -1; base.OnMouseLeave(e); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); int i = At(e.Location); if (i >= 0) pick(cs[i]); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Ui.Quality(g); float s = Step - Ui.U(6);
            for (int i = 0; i < cs.Count; i++) Swatch(g, new RectangleF(i % N * Step, i / N * Step, s, s), cs[i], i == hot);
        }
        public static void Swatch(Graphics g, RectangleF r, Color c, bool hot)
        {
            r = RectangleF.Inflate(r, -1, -1);
            using (var p = Renderer.Round(r, Ui.U(5)))
            {
                if (c.A < 255) { var st = g.Save(); g.SetClip(p); Hsva.Checker(g, Rectangle.Ceiling(r), Ui.U(5)); g.Restore(st); }
                using (var b = new SolidBrush(c)) g.FillPath(b, p);
                using (var n = new Pen(hot ? Color.White : Color.FromArgb(70, 255, 255, 255), hot ? 2 : 1)) g.DrawPath(n, p);
            }
        }
    }

    /// Poprzedni kolor obok nowego. Kliknięcie poprzedniego przywraca go.
    class Compare : Ctl
    {
        public Color Old, New; public Action Back;
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); if (e.X < Width / 2) Back(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Ui.Quality(g); var r = new Rectangle(0, 0, Width, Height);
            using (var p = Renderer.Round(r, Ui.U(6)))
            {
                var st = g.Save(); g.SetClip(p); Hsva.Checker(g, r, Ui.U(6)); using (var b = new SolidBrush(Old)) g.FillRectangle(b, 0, 0, Width / 2, Height); using (var b = new SolidBrush(New)) g.FillRectangle(b, Width / 2, 0, Width - Width / 2, Height); g.Restore(st);
            }
        }
    }

    public class ColorPicker : Form
    {
        static readonly string[] Palette = { "#FFFFFF", "#D9DEE3", "#9AA3AD", "#5B646E", "#2B3138", "#101418", "#000000", "#F5E9D3", "#C9A46A", "#7A4B2A",
                                             "#FF5A4F", "#FF8A5C", "#FFB13D", "#F7DC4B", "#A6E36E", "#3FC98A", "#4FD6C2", "#4FA8FF", "#8B7BFF", "#FF7AC0" };
        readonly Hsva c; readonly Color start; readonly Action<Color> live; readonly bool alpha; readonly Square sq; readonly Strip hue, al; readonly Compare cmp; readonly Field hex; readonly NumField r, g, b, op; bool quiet;
        public Color Result { get { return alpha ? c.Color : Color.FromArgb(255, c.Color); } }
        static int U(int v) { return Ui.U(v); }

        public ColorPicker(string title, Color col, bool withAlpha, IEnumerable<Color> theme, IEnumerable<Color> recent, Action<Color> onLive)
        {
            alpha = withAlpha; start = alpha ? col : Color.FromArgb(255, col); live = onLive; c = Hsva.From(start);
            Text = title; Icon = App.AppIcon(); BackColor = Ui.Side; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false; AutoScaleMode = AutoScaleMode.None; StartPosition = FormStartPosition.Manual; KeyPreview = true; Ui.DarkTitle(this);
            int w = U(310), x = U(16), y = U(16), gap = U(8);
            sq = new Square { C = c, Bounds = new Rectangle(x, y, w, U(170)), Changed = () => Push(null) }; y += U(180);
            hue = new Strip { C = c, Bounds = new Rectangle(x, y, w, U(22)), Changed = () => { sq.Invalidate(); Push(null); } }; y += U(28);
            Controls.Add(sq); Controls.Add(hue);
            if (alpha) { al = new Strip { C = c, Alpha = true, Bounds = new Rectangle(x, y, w, U(22)), Changed = () => Push(null) }; Controls.Add(al); y += U(28); }
            y += U(4);
            cmp = new Compare { Old = start, New = start, Bounds = new Rectangle(x, y, U(64), U(32)), Back = () => Take(start), Cursor = Cursors.Hand }; Controls.Add(cmp);
            hex = new Field(Hsva.Hex(start), s => { Color n; if (!quiet && Hsva.TryHex(s, start.A == 0 ? 255 : (int)Math.Round(c.A * 255), out n)) { Load(n); Push(hex); } }) { Bounds = new Rectangle(x + U(72), y, U(130), U(32)) }; Controls.Add(hex);
            hex.Box.LostFocus += (s, e) => hex.Put(Hsva.Hex(Result));
            Controls.Add(new Btn(L.T("Pipeta"), Pipette) { Bounds = new Rectangle(x + U(210), y, w - U(210), U(32)) }); y += U(40);
            int nw = alpha ? U(60) : (w - 2 * gap) / 3;
            r = Num("R", start.R, 255, x, y, nw, v => Rgb()); g = Num("G", start.G, 255, x + nw + gap, y, nw, v => Rgb()); b = Num("B", start.B, 255, x + 2 * (nw + gap), y, nw, v => Rgb());
            if (alpha) op = Num(L.T("Krycie"), Pct, 100, x + 3 * (nw + gap), y, w - 3 * (nw + gap), v => { if (quiet) return; c.A = v / 100.0; Push(op); });
            y += U(42);
            y = Group(L.T("W tym motywie"), theme, x, y, w); y = Group(L.T("Ostatnio używane"), recent, x, y, w); y = Group(L.T("Paleta"), Palette.Select(p => Col.Parse(p)), x, y, w);
            y += U(4); int bw = (w - gap) / 2;
            Controls.Add(new Btn(L.T("Anuluj"), () => { DialogResult = DialogResult.Cancel; Close(); }) { Bounds = new Rectangle(x, y, bw, U(34)) }); Controls.Add(new Btn(L.T("Gotowe"), Ok) { Primary = true, Bounds = new Rectangle(x + bw + gap, y, bw, U(34)) });
            ClientSize = new Size(w + 2 * x, y + U(34) + x);
        }
        int Pct { get { return (int)Math.Round(c.A * 100); } }
        void Ok() { DialogResult = DialogResult.OK; Close(); }
        NumField Num(string l, int v, int max, int x, int y, int w, Action<int> a) { var n = new NumField(l, v, 0, max, a) { Bounds = new Rectangle(x, y, w, U(32)) }; Controls.Add(n); return n; }
        int Group(string t, IEnumerable<Color> cs, int x, int y, int w)
        {
            var l = cs.Distinct().Take(20).ToList(); if (l.Count == 0) return y;
            Controls.Add(new Lbl(t, 14) { Bounds = new Rectangle(x, y, w, U(18)) }); y += U(22); var ch = new Chips(l, Take); ch.Bounds = new Rectangle(x, y, w, ch.Fit(w)); Controls.Add(ch); return y + ch.Height + U(6);
        }
        void Load(Color n) { var h = Hsva.From(n, c.H); c.H = h.H; c.S = h.S; c.V = h.V; if (alpha) c.A = h.A; }
        void Take(Color n) { Load(n); Push(null); }
        void Rgb() { if (quiet) return; int x, y, z; if (!int.TryParse(r.Box.Text, out x) || !int.TryParse(g.Box.Text, out y) || !int.TryParse(b.Box.Text, out z)) return; Load(Color.FromArgb((int)Math.Round(c.A * 255), Math.Min(255, x), Math.Min(255, y), Math.Min(255, z))); Push(r); }
        /// from: pole, w którym użytkownik właśnie pisze, nie jest nadpisywane.
        void Push(object from)
        {
            quiet = true; var n = Result;
            if (from != hex) hex.Put(Hsva.Hex(n));
            if (from != r) { r.Show(n.R); g.Show(n.G); b.Show(n.B); }
            if (op != null && from != op) op.Show(Pct);
            quiet = false; sq.Invalidate(); hue.Invalidate(); if (al != null) al.Invalidate(); cmp.New = n; cmp.Invalidate(); live(n);
        }
        protected override bool ProcessCmdKey(ref Message m, Keys k)
        {
            if (k == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); return true; }
            if (k == Keys.Enter && !(ActiveControl is Btn)) { Ok(); return true; }
            return base.ProcessCmdKey(ref m, k);
        }
        void Pipette()
        {
            var at = Location; Location = new Point(-30000, -30000); Application.DoEvents(); Thread.Sleep(150); // okno znika, żeby nie zasłaniało kolorów
            try { using (var d = new Dropper()) if (d.ShowDialog(this) == DialogResult.OK) Take(Color.FromArgb(alpha ? Math.Max(1, (int)Math.Round(c.A * 255)) : 255, d.Picked)); }
            catch (Exception e) { Log.Add(e); }
            finally { Location = at; Activate(); sq.Focus(); }
        }
    }

    /// Pobieranie koloru z dowolnego miejsca ekranu komputera, z lupą.
    class Dropper : Form
    {
        readonly Bitmap shot; readonly Rectangle all = SystemInformation.VirtualScreen; Point p; public Color Picked;
        public Dropper()
        {
            shot = new Bitmap(all.Width, all.Height, PixelFormat.Format32bppRgb); using (var g = Graphics.FromImage(shot)) g.CopyFromScreen(all.Location, Point.Empty, all.Size);
            FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; Bounds = all; TopMost = true; ShowInTaskbar = false; Cursor = Cursors.Cross; AutoScaleMode = AutoScaleMode.None; KeyPreview = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); p = new Point(Cursor.Position.X - all.X, Cursor.Position.Y - all.Y);
        }
        protected override void Dispose(bool d) { if (d) shot.Dispose(); base.Dispose(d); }
        static int Z { get { return Ui.U(9); } } const int N = 11;
        Rectangle Lens(Point q) { int s = Z * N, w = s, h = s + Ui.U(30), o = Ui.U(22); int x = q.X + o + w > Width ? q.X - o - w : q.X + o, y = q.Y + o + h > Height ? q.Y - o - h : q.Y + o; return new Rectangle(x, y, w, h); }
        Color Pix(int x, int y) { return x >= 0 && y >= 0 && x < shot.Width && y < shot.Height ? Color.FromArgb(255, shot.GetPixel(x, y)) : Color.Black; }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); var a = Lens(p); p = e.Location; a = Rectangle.Union(a, Lens(p)); a.Inflate(4, 4); Invalidate(a); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { Picked = Pix(e.X, e.Y); DialogResult = DialogResult.OK; } else DialogResult = DialogResult.Cancel; }
        protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel; }
        protected override void OnPaint(PaintEventArgs e)
        {
            lock (Ekranik.Renderer.Gdi)
            {
                var g = e.Graphics; g.DrawImage(shot, e.ClipRectangle, e.ClipRectangle, GraphicsUnit.Pixel);
                var l = Lens(p); int s = Z * N;
                for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) using (var b = new SolidBrush(Pix(p.X + i - N / 2, p.Y + j - N / 2))) g.FillRectangle(b, l.X + i * Z, l.Y + j * Z, Z, Z);
                using (var b = new SolidBrush(Ui.Side)) g.FillRectangle(b, l.X, l.Y + s, l.Width, l.Height - s);
                using (var n = new Pen(Color.Black, 3)) g.DrawRectangle(n, l.X + N / 2 * Z, l.Y + N / 2 * Z, Z, Z); using (var n = new Pen(Color.White, 1)) g.DrawRectangle(n, l.X + N / 2 * Z, l.Y + N / 2 * Z, Z, Z);
                using (var n = new Pen(Ui.Ink, 2)) g.DrawRectangle(n, l);
                Ui.Quality(g); Ui.Text(g, Hsva.Hex(Pix(p.X, p.Y)), Ui.F(15), Ui.Ink, new RectangleF(l.X, l.Y + s, l.Width, l.Height - s), StringAlignment.Center);
            }
        }
    }
}
