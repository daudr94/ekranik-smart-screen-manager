using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace Auxel
{
    /// Podgląd ekranu, na którym elementy przesuwa się i skaluje myszą.
    public class Canvas : Ctl
    {
        public Theme Theme; public DataView Data;
        /// Zaznaczone elementy. Sel to jedyny zaznaczony element (null, gdy żaden albo kilka); przypisanie zaznacza całą jego grupę.
        public readonly List<Element> Sels = new List<Element>();
        public Element Sel { get { return Sels.Count == 1 ? Sels[0] : null; } set { Sels.Clear(); if (value != null) Sels.AddRange(Family(value)); } }
        public Action Picked, Before, Moved, Commit; public Action<Point> Context;
        const int Slide = 10, Band = 20;
        readonly Renderer rend = new Renderer { Editing = true }; Bitmap frame; int mode = -1; Point start, last; Rectangle orig; bool moved, scaled, altHeld;
        List<Element> from = new List<Element>(); List<Element> bandKeep = new List<Element>(); Rectangle band;
        readonly List<int> gx = new List<int>(), gy = new List<int>();
        public Canvas() { BackColor = Ui.Bg; SetStyle(ControlStyles.Selectable, true); TabStop = true; }
        public void PlayIn() { rend.Play2(Theme); Invalidate(); }
        public int NextMs { get { return rend.NextMs; } }
        protected override void Dispose(bool d) { if (d) { rend.Dispose(); if (frame != null) frame.Dispose(); } base.Dispose(d); }

        float Z { get { return Math.Max(.2f, Math.Min((Width - Ui.U(56)) / (float)Theme.Width, (Height - Ui.U(44)) / (float)Theme.Height)); } }
        PointF O { get { return new PointF((float)Math.Round((Width - Theme.Width * Z) / 2), (float)Math.Round((Height - Theme.Height * Z) / 2)); } }
        RectangleF Scr(Rectangle r) { return new RectangleF(O.X + r.X * Z, O.Y + r.Y * Z, r.Width * Z, r.Height * Z); }
        Point Pt(Point p) { return new Point((int)Math.Floor((p.X - O.X) / Z), (int)Math.Floor((p.Y - O.Y) / Z)); }

        public List<Element> Family(Element x) { return x.Group == 0 ? new List<Element> { x } : Theme.Items.Where(i => i.Group == x.Group).ToList(); }
        public Rectangle Bounds2 { get { return Around(Sels); } }
        static Rectangle Around(List<Element> l) { var r = l[0].Rect; foreach (var i in l) r = Rectangle.Union(r, i.Rect); return r; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; if (Theme == null) return;
            if (frame == null || frame.Width != Theme.Width || frame.Height != Theme.Height) { if (frame != null) frame.Dispose(); frame = new Bitmap(Theme.Width, Theme.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb); }
            using (var f = Graphics.FromImage(frame)) rend.Draw(f, Theme, Data);
            Ui.Quality(g); var r = Scr(new Rectangle(0, 0, Theme.Width, Theme.Height)); float m = Ui.U(9);
            Ui.Box(g, new RectangleF(r.X - m, r.Y - m, r.Width + 2 * m, r.Height + 2 * m), Ui.U(9), Color.FromArgb(9, 10, 11));
            g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(frame, r);
            if (gx.Count + gy.Count > 0)
                using (var p = new Pen(Ui.Acc, 1)) { foreach (int x in gx) g.DrawLine(p, O.X + x * Z, r.Y, O.X + x * Z, r.Bottom); foreach (int y in gy) g.DrawLine(p, r.X, O.Y + y * Z, r.Right, O.Y + y * Z); }
            if (mode == Band && moved)
            {
                var q = new RectangleF(band.X, band.Y, band.Width, band.Height);
                using (var b = new SolidBrush(Color.FromArgb(36, Ui.Acc))) g.FillRectangle(b, q); using (var p = new Pen(Ui.Acc, 1)) g.DrawRectangle(p, q.X, q.Y, q.Width, q.Height);
            }
            if (Sels.Count == 0) return;
            g.SmoothingMode = SmoothingMode.None;
            if (Sels.Count > 1) foreach (var i in Sels) { var q = Scr(i.Rect); using (var p = new Pen(Color.FromArgb(150, 0, 0, 0), 3)) g.DrawRectangle(p, q.X, q.Y, q.Width, q.Height); using (var p = new Pen(Color.FromArgb(190, Ui.Acc), 1)) g.DrawRectangle(p, q.X, q.Y, q.Width, q.Height); }
            var s = Scr(Bounds2);
            using (var p = new Pen(Color.FromArgb(200, 0, 0, 0), 3)) g.DrawRectangle(p, s.X, s.Y, s.Width, s.Height);
            using (var p = new Pen(Ui.Acc, 1.5f)) { if (Sels.Count > 1) p.DashStyle = DashStyle.Dash; g.DrawRectangle(p, s.X, s.Y, s.Width, s.Height); }
            g.SmoothingMode = SmoothingMode.AntiAlias;
            foreach (var h in Handles(s)) { using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, h); using (var p = new Pen(Ui.Acc, 2)) g.DrawEllipse(p, h.X, h.Y, h.Width, h.Height); }
        }
        static RectangleF[] Handles(RectangleF s)
        {   // 0 lewy górny, 1 prawy górny, 2 prawy dolny, 3 lewy dolny, 4 prawy bok, 5 dół
            float d = Ui.U(10); Func<float, float, RectangleF> H = (x, y) => new RectangleF(x - d / 2, y - d / 2, d, d);
            return new[] { H(s.X, s.Y), H(s.Right, s.Y), H(s.Right, s.Bottom), H(s.X, s.Bottom), H(s.Right, s.Y + s.Height / 2), H(s.X + s.Width / 2, s.Bottom) };
        }
        int HandleAt(Point p)
        {
            if (Sels.Count == 0) return -1; var h = Handles(Scr(Bounds2)); float pad = Ui.U(3);
            for (int i = 0; i < h.Length; i++) if (RectangleF.Inflate(h[i], pad, pad).Contains(p)) return i;
            return -1;
        }
        Element At(Point p)
        {
            var q = Pt(p);
            for (int i = Theme.Items.Count - 1; i >= 0; i--)
            {
                if (Theme.Items[i].Locked) continue; var r = Theme.Items[i].Rect; if (r.Height < 10) r.Inflate(0, 5);
                if (r.Contains(q)) return Theme.Items[i];
            }
            return null;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e); Focus(); if (mode >= 0) return; // drugi przycisk w trakcie przeciągania
            bool add = (ModifierKeys & (Keys.Control | Keys.Shift)) != 0 && e.Button == MouseButtons.Left;
            int h = e.Button == MouseButtons.Left && !add ? HandleAt(e.Location) : -1; Element hit = null;
            if (h < 0)
            {
                hit = At(e.Location);
                if (add)
                {   // Ctrl lub Shift dokłada element (z całą grupą) do zaznaczenia albo go z niego zdejmuje
                    if (hit != null) { var f = Family(hit); if (f.All(Sels.Contains)) Sels.RemoveAll(f.Contains); else Sels.AddRange(f.Where(x => !Sels.Contains(x))); Picked(); Invalidate(); return; }
                }
                else if (e.Clicks == 2 && hit != null && hit.Group != 0 && e.Button == MouseButtons.Left) { Sels.Clear(); Sels.Add(hit); Picked(); } // dwuklik: jeden element z grupy
                // kliknięcie w już zaznaczony element (np. leżący pod spodem) go nie odznacza
                else if (!(hit != null && (Sels.Contains(hit) || Big(hit) && Sels.Any(x => x.Rect.Contains(Pt(e.Location))))))
                {
                    bool inside = Sel != null && Sel.Group != 0 && hit != null && hit.Group == Sel.Group; // praca wewnątrz grupy trwa
                    if (hit != null || Sels.Count > 0) { Sel = hit; if (inside) { Sels.Clear(); Sels.Add(hit); } Picked(); }
                }
            }
            if (e.Button == MouseButtons.Right) { Invalidate(); Context(e.Location); return; }
            if (e.Button != MouseButtons.Left) return;
            start = last = e.Location; moved = scaled = false;
            if (h < 0 && hit == null) { mode = Band; bandKeep = Sels.ToList(); band = Rectangle.Empty; }
            else if (Sels.Count > 0) { mode = h >= 0 ? h : Slide; orig = Bounds2; from = Sels.Select(x => x.Copy()).ToList(); }
            Invalidate();
        }
        bool Big(Element x) { return x.W * x.H > Theme.Width * Theme.Height / 2; }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (mode < 0) { int h = HandleAt(e.Location); Cursor = h == 0 || h == 2 ? Cursors.SizeNWSE : h == 1 || h == 3 ? Cursors.SizeNESW : h == 4 ? Cursors.SizeWE : h == 5 ? Cursors.SizeNS : At(e.Location) != null ? Cursors.SizeAll : Cursors.Default; return; }
            last = e.Location; if (!moved && Math.Abs(e.X - start.X) + Math.Abs(e.Y - start.Y) < 4) return;
            if (mode == Band)
            {
                moved = true; band = Rectangle.FromLTRB(Math.Min(start.X, last.X), Math.Min(start.Y, last.Y), Math.Max(start.X, last.X), Math.Max(start.Y, last.Y));
                var a = Pt(band.Location); var z = Pt(new Point(band.Right, band.Bottom)); var q = Rectangle.FromLTRB(a.X, a.Y, z.X + 1, z.Y + 1);
                // tło na pół ekranu wchodzi do zaznaczenia tylko wtedy, gdy ramka obejmie je całe
                var got = Theme.Items.Where(i => Big(i) ? q.Contains(i.Rect) : q.IntersectsWith(i.Rect)).SelectMany(Family).Concat(bandKeep).ToList();
                Sels.Clear(); Sels.AddRange(Theme.Items.Where(got.Contains)); Invalidate(); return;
            }
            if (!moved) { moved = true; Before(); }
            Drag();
        }

        /// Liczy położenie od stanu z początku przeciągania, więc proporcje nie rozjeżdżają się od zaokrągleń.
        void Drag()
        {
            bool alt = (ModifierKeys & Keys.Alt) != 0, free = (ModifierKeys & Keys.Control) != 0; if (alt) altHeld = true;
            int dx = (int)Math.Round((last.X - start.X) / Z), dy = (int)Math.Round((last.Y - start.Y) / Z);
            int l = orig.Left, t = orig.Top, r = orig.Right, b = orig.Bottom; bool all = mode == Slide, west = mode == 0 || mode == 3, north = mode == 0 || mode == 1;
            if (all || west) l += dx; if (all || mode == 1 || mode == 2 || mode == 4) r += dx;
            if (all || north) t += dy; if (all || mode == 2 || mode == 3 || mode == 5) b += dy;
            gx.Clear(); gy.Clear(); var ex = Edges(false); var ey = Edges(true); int s;
            if (all)
            {
                if (!free) { s = Snap(ex, gx, l, r, (l + r) / 2); l += s; r += s; s = Snap(ey, gy, t, b, (t + b) / 2); t += s; b += s; }
                // element zawsze zostaje choć trochę na ekranie
                int w = r - l, h = b - t; l = Math.Max(8 - w, Math.Min(Theme.Width - 8, l)); t = Math.Max(4 - h, Math.Min(Theme.Height - 4, t));
                for (int i = 0; i < Sels.Count; i++) { var e = Sels[i]; Restore(e, from[i]); e.X = from[i].X + l - orig.X; e.Y = from[i].Y + t - orig.Y; }
            }
            else if (alt)
            {
                // jedna skala dla obu boków: ruch myszy rzutowany na przekątną, przeciwny róg stoi w miejscu
                double W = orig.Width, H = orig.Height, k = mode == 4 ? (r - l) / W : mode == 5 ? (b - t) / H : ((r - l) * W + (b - t) * H) / (W * W + H * H);
                double min = Math.Max(4 / W, 1 / H), max = Math.Max(1, Math.Min(2.0 * Theme.Width / W, 2.0 * Theme.Height / H)); k = Math.Max(Math.Min(1, min), Math.Min(max, k));
                if (!free)
                {
                    int px = (int)Math.Round(west ? orig.Right - W * k : orig.Left + W * k), py = (int)Math.Round(north ? orig.Bottom - H * k : orig.Top + H * k);
                    int sx = mode == 5 ? 0 : Snap(ex, gx, px), sy = mode == 4 || sx != 0 || gx.Count > 0 ? 0 : Snap(ey, gy, py);
                    if (gx.Count > 0) k = (west ? orig.Right - px - sx : px + sx - orig.Left) / W; else if (gy.Count > 0) k = (north ? orig.Bottom - py - sy : py + sy - orig.Top) / H;
                }
                double nw = W * k, nh = H * k, nx = west ? orig.Right - nw : mode == 5 ? orig.X + (W - nw) / 2 : orig.X, ny = north ? orig.Bottom - nh : mode == 4 ? orig.Y + (H - nh) / 2 : orig.Y;
                Fit(nx, ny, k, k, k);
            }
            else
            {
                if (!free)
                {
                    if (west) l += Snap(ex, gx, l); else if (mode != 5) r += Snap(ex, gx, r);
                    if (north) t += Snap(ey, gy, t); else if (mode != 4) b += Snap(ey, gy, b);
                }
                if (r - l < 4) { if (west) l = r - 4; else r = l + 4; } if (b - t < 1) { if (north) t = b - 1; else b = t + 1; }
                double kx = (r - l) / (double)orig.Width, ky = (b - t) / (double)orig.Height;
                // pojedyncze pole zmienia tylko ramkę; w grupie napisy muszą zmaleć razem z nią, bo inaczej by się nie zmieściły
                Fit(l, t, kx, ky, Sels.Count > 1 ? Math.Min(kx, ky) : 1);
            }
            Moved(); Invalidate();
        }
        static void Restore(Element e, Element o) { e.X = o.X; e.Y = o.Y; e.W = o.W; e.H = o.H; e.Size = o.Size; e.Thickness = o.Thickness; e.Radius = o.Radius; }
        void Fit(double x, double y, double kx, double ky, double k)
        {
            for (int i = 0; i < Sels.Count; i++)
            {
                var e = Sels[i]; var o = from[i]; Func<double, int> R = v => (int)Math.Round(v);
                int l = R(x + (o.X - orig.X) * kx), t = R(y + (o.Y - orig.Y) * ky), r = R(x + (o.X + o.W - orig.X) * kx), b = R(y + (o.Y + o.H - orig.Y) * ky);
                e.X = l; e.Y = t; e.W = Math.Max(1, r - l); e.H = Math.Max(1, b - t); e.Size = o.Size; e.Thickness = o.Thickness; e.Radius = o.Radius; if (k == 1) continue;
                if (o.Kind == Kind.Text || o.Kind == Kind.Value || o.Kind == Kind.Calendar) e.Size = Math.Max(Math.Min(o.Size, 8), Math.Min(300, R(o.Size * k)));
                if (o.Kind == Kind.Ring || o.Kind == Kind.Panel) e.Thickness = Math.Max(1, R(o.Thickness * k));
                if (o.Radius > 0) e.Radius = Math.Max(1, R(o.Radius * k)); if (e.Size != o.Size || e.Thickness != o.Thickness || e.Radius != o.Radius) scaled = true;
            }
        }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); altHeld = false; }
        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e); if (e.KeyCode != Keys.Menu) return;
            if (mode >= 0 && mode < Slide && moved) Drag();
            if (altHeld || mode >= 0) { e.Handled = true; altHeld = false; } // puszczony Alt nie otwiera menu okna
        }
        List<int> Edges(bool y)
        {
            int full = y ? Theme.Height : Theme.Width; var a = new List<int> { 0, full / 2, full };
            foreach (var i in Theme.Items) if (!Sels.Contains(i)) { int p = y ? i.Y : i.X, s = y ? i.H : i.W; a.Add(p); a.Add(p + s / 2); a.Add(p + s); }
            return a;
        }
        static int Snap(List<int> to, List<int> guide, params int[] mine)
        {
            int best = 99, at = 0;
            foreach (int m in mine) foreach (int t in to) if (Math.Abs(t - m) < Math.Abs(best)) { best = t - m; at = t; }
            if (Math.Abs(best) > 4) return 0; guide.Add(at); return best;
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e); if (e.Button != MouseButtons.Left || mode < 0) return;
            bool m = moved, z = scaled, picked = mode == Band; mode = -1; moved = scaled = false; gx.Clear(); gy.Clear(); Invalidate();
            if (picked) { if (m) Picked(); } else if (m) { Commit(); if (z) Picked(); }
        }
        protected override bool IsInputKey(Keys k) { var c = k & Keys.KeyCode; return c == Keys.Left || c == Keys.Right || c == Keys.Up || c == Keys.Down || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e); if (e.KeyCode == Keys.Menu && mode >= 0) { e.Handled = true; altHeld = true; if (mode < Slide && moved) Drag(); return; }
            if (Sels.Count == 0 || mode >= 0) return; int s = e.Shift ? 10 : 1, dx = 0, dy = 0;
            if (e.KeyCode == Keys.Left) dx = -s; else if (e.KeyCode == Keys.Right) dx = s; else if (e.KeyCode == Keys.Up) dy = -s; else if (e.KeyCode == Keys.Down) dy = s; else return;
            Before(); foreach (var x in Sels) { x.X += dx; x.Y += dy; } Moved(); Commit(); Invalidate(); e.Handled = true;
        }
    }
}
