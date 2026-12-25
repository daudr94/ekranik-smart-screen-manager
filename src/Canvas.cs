using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace Ekranik
{
    /// Podgląd ekranu, na którym elementy przesuwa się i skaluje myszą.
    public class Canvas : Ctl
    {
        public Theme Theme; public Element Sel; public DataView Data;
        public Action Picked, Before, Moved, Commit; public Action<Element, Point> Context;
        readonly Renderer rend = new Renderer { Editing = true }; Bitmap frame; int mode = -1; Point start; Rectangle orig; bool moved;
        readonly List<int> gx = new List<int>(), gy = new List<int>();
        public Canvas() { BackColor = Ui.Bg; SetStyle(ControlStyles.Selectable, true); TabStop = true; }
        public int NextMs { get { return rend.NextMs; } }
        protected override void Dispose(bool d) { if (d) { rend.Dispose(); if (frame != null) frame.Dispose(); } base.Dispose(d); }

        float Z { get { return Math.Max(.2f, Math.Min((Width - Ui.U(56)) / (float)Theme.Width, (Height - Ui.U(44)) / (float)Theme.Height)); } }
        PointF O { get { return new PointF((float)Math.Round((Width - Theme.Width * Z) / 2), (float)Math.Round((Height - Theme.Height * Z) / 2)); } }
        RectangleF Scr(Rectangle r) { return new RectangleF(O.X + r.X * Z, O.Y + r.Y * Z, r.Width * Z, r.Height * Z); }
        Point Pt(Point p) { return new Point((int)Math.Floor((p.X - O.X) / Z), (int)Math.Floor((p.Y - O.Y) / Z)); }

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
            if (Sel == null) return;
            var s = Scr(Sel.Rect);
            g.SmoothingMode = SmoothingMode.None;
            using (var p = new Pen(Color.FromArgb(200, 0, 0, 0), 3)) g.DrawRectangle(p, s.X, s.Y, s.Width, s.Height);
            using (var p = new Pen(Ui.Acc, 1.5f)) g.DrawRectangle(p, s.X, s.Y, s.Width, s.Height);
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
            if (Sel == null) return -1; var h = Handles(Scr(Sel.Rect)); float pad = Ui.U(3);
            for (int i = 0; i < h.Length; i++) if (RectangleF.Inflate(h[i], pad, pad).Contains(p)) return i;
            return -1;
        }
        Element At(Point p)
        {
            var q = Pt(p);
            for (int i = Theme.Items.Count - 1; i >= 0; i--)
            {
                var r = Theme.Items[i].Rect; if (r.Height < 10) r.Inflate(0, 5);
                if (r.Contains(q)) return Theme.Items[i];
            }
            return null;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e); Focus();
            int h = e.Button == MouseButtons.Left ? HandleAt(e.Location) : -1;
            if (h < 0)
            {
                var hit = At(e.Location);
                // kliknięcie w już zaznaczony element (np. leżący pod spodem) go nie odznacza
                if (!(Sel != null && Sel.Rect.Contains(Pt(e.Location)) && hit != null && Big(hit))) if (hit != Sel) { Sel = hit; Picked(); }
            }
            if (e.Button == MouseButtons.Right) { Invalidate(); Context(Sel, e.Location); return; }
            if (Sel != null) { mode = h >= 0 ? h : 10; start = e.Location; orig = Sel.Rect; moved = false; }
            Invalidate();
        }
        bool Big(Element x) { return x.W * x.H > Theme.Width * Theme.Height / 2; }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (mode < 0) { int h = HandleAt(e.Location); Cursor = h == 0 || h == 2 ? Cursors.SizeNWSE : h == 1 || h == 3 ? Cursors.SizeNESW : h == 4 ? Cursors.SizeWE : h == 5 ? Cursors.SizeNS : At(e.Location) != null ? Cursors.SizeAll : Cursors.Default; return; }
            if (!moved && Math.Abs(e.X - start.X) + Math.Abs(e.Y - start.Y) < 4) return;
            if (!moved) { moved = true; Before(); }
            int dx = (int)Math.Round((e.X - start.X) / Z), dy = (int)Math.Round((e.Y - start.Y) / Z);
            int l = orig.Left, t = orig.Top, r = orig.Right, b = orig.Bottom; bool all = mode == 10;
            if (all || mode == 0 || mode == 3) l += dx; if (all || mode == 1 || mode == 2 || mode == 4) r += dx;
            if (all || mode == 0 || mode == 1) t += dy; if (all || mode == 2 || mode == 3 || mode == 5) b += dy;
            gx.Clear(); gy.Clear();
            if ((ModifierKeys & Keys.Alt) == 0)
            {
                var ex = Edges(false); var ey = Edges(true); int s;
                if (all)
                {
                    s = Snap(ex, gx, l, r, (l + r) / 2); l += s; r += s; s = Snap(ey, gy, t, b, (t + b) / 2); t += s; b += s;
                }
                else
                {
                    if (mode == 0 || mode == 3) l += Snap(ex, gx, l); else if (mode != 5) r += Snap(ex, gx, r);
                    if (mode == 0 || mode == 1) t += Snap(ey, gy, t); else if (mode != 4) b += Snap(ey, gy, b);
                }
            }
            if (!all) { if (r - l < 4) { if (mode == 0 || mode == 3) l = r - 4; else r = l + 4; } if (b - t < 1) { if (mode == 0 || mode == 1) t = b - 1; else b = t + 1; } }
            // element zawsze zostaje choć trochę na ekranie
            if (all) { int w = r - l, h = b - t; l = Math.Max(8 - w, Math.Min(Theme.Width - 8, l)); t = Math.Max(4 - h, Math.Min(Theme.Height - 4, t)); r = l + w; b = t + h; }
            Sel.X = l; Sel.Y = t; Sel.W = r - l; Sel.H = b - t;
            Moved(); Invalidate();
        }
        List<int> Edges(bool y)
        {
            int full = y ? Theme.Height : Theme.Width; var a = new List<int> { 0, full / 2, full };
            foreach (var i in Theme.Items) if (i != Sel) { int p = y ? i.Y : i.X, s = y ? i.H : i.W; a.Add(p); a.Add(p + s / 2); a.Add(p + s); }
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
            base.OnMouseUp(e); bool m = moved; mode = -1; moved = false; gx.Clear(); gy.Clear(); Invalidate(); if (m) Commit();
        }
        protected override bool IsInputKey(Keys k) { var c = k & Keys.KeyCode; return c == Keys.Left || c == Keys.Right || c == Keys.Up || c == Keys.Down || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e); if (Sel == null) return; int s = e.Shift ? 10 : 1, dx = 0, dy = 0;
            if (e.KeyCode == Keys.Left) dx = -s; else if (e.KeyCode == Keys.Right) dx = s; else if (e.KeyCode == Keys.Up) dy = -s; else if (e.KeyCode == Keys.Down) dy = s; else return;
            Before(); Sel.X += dx; Sel.Y += dy; Moved(); Commit(); Invalidate(); e.Handled = true;
        }
    }
}
