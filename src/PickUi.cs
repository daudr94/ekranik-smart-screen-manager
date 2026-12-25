using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Ekranik
{
    /// Długa lista z polami wyboru i nagłówkami. Rysuje tylko to, co widać.
    public class CheckList : Ctl
    {
        public class Row { public string Text, Side = "", Key; public bool Head { get { return Key == null; } } }
        List<Row> rows = new List<Row>(); public Func<string, bool> Checked; public Action<string> Flip; int top, at = -1; bool drag; int H { get { return Ui.U(32); } }
        public CheckList() { SetStyle(ControlStyles.Selectable, true); TabStop = true; BackColor = Ui.Bg; }
        public void Put(List<Row> r, bool home) { rows = r; if (home) { top = 0; at = -1; } Move(0); Invalidate(); }
        int Most { get { return Math.Max(0, rows.Count * H + Ui.U(8) - Height); } }
        new void Move(int d) { top = Math.Max(0, Math.Min(Most, top + d)); Invalidate(); }
        protected override void OnResize(EventArgs e) { base.OnResize(e); Move(0); }
        public void Wheel(int d) { Move(-Math.Sign(d) * 3 * H); }
        protected override void OnMouseWheel(MouseEventArgs e) { Wheel(e.Delta); base.OnMouseWheel(e); }
        bool Bar(int x) { return Most > 0 && x > Width - Ui.U(14); }
        int Thumb { get { return Math.Max(Ui.U(30), (int)((long)Height * Height / (Height + Most))); } }
        void To(int y) { top = 0; Move((int)((long)Most * Math.Max(0, y - Thumb / 2) / Math.Max(1, Height - Thumb))); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e); Focus(); if (e.Button != MouseButtons.Left) return; if (Bar(e.X)) { drag = true; To(e.Y); return; }
            int i = (e.Y + top - Ui.U(4)) / H; if (i >= 0 && i < rows.Count && !rows[i].Head) { at = i; Flip(rows[i].Key); Invalidate(); }
        }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (drag) { To(e.Y); return; } int i = (e.Y + top - Ui.U(4)) / H; Cursor = !Bar(e.X) && i >= 0 && i < rows.Count && !rows[i].Head ? Cursors.Hand : Cursors.Default; }
        protected override void OnMouseUp(MouseEventArgs e) { drag = false; base.OnMouseUp(e); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Up || k == Keys.Down || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            int d = e.KeyCode == Keys.Up ? -1 : e.KeyCode == Keys.Down ? 1 : 0;
            if (d != 0) { int i = at + d; while (i >= 0 && i < rows.Count && rows[i].Head) i += d; if (i >= 0 && i < rows.Count) { at = i; int y = i * H + Ui.U(4); if (y < top + H) Move(y - H - top); else if (y + H > top + Height) Move(y + H - top - Height); Invalidate(); } e.Handled = true; }
            if (e.KeyCode == Keys.Space && at >= 0 && at < rows.Count && !rows[at].Head) { Flip(rows[at].Key); Invalidate(); e.Handled = true; }
            base.OnKeyDown(e);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Ui.Quality(g); Ui.Box(g, new RectangleF(0, 0, Width, Height), Ui.U(6), Ui.Bg); int right = Width - Ui.U(Most > 0 ? 18 : 10);
            for (int i = Math.Max(0, (top - Ui.U(4)) / H); i < rows.Count; i++)
            {
                float y = i * H + Ui.U(4) - top; if (y > Height) break; var r = rows[i]; if (r.Head) { Ui.Text(g, r.Text, Ui.F(13, true), Ui.Dim, new RectangleF(Ui.U(12), y + Ui.U(4), right - Ui.U(12), H - Ui.U(4))); continue; }
                if (i == at && Focused) Ui.Box(g, new RectangleF(Ui.U(4), y + 1, right - Ui.U(4), H - 2), Ui.U(5), Ui.Field); float s = Ui.U(17), x = Ui.U(12), t = y + (H - s) / 2;
                if (Checked(r.Key)) { Ui.Box(g, new RectangleF(x, t, s, s), Ui.U(4), Ui.Acc); using (var p = new Pen(Ui.AccInk, Ui.U(2))) g.DrawLines(p, new[] { new PointF(x + s * .24f, t + s * .52f), new PointF(x + s * .43f, t + s * .7f), new PointF(x + s * .77f, t + s * .32f) }); }
                else using (var q = Renderer.Round(new RectangleF(x + 1, t + 1, s - 2, s - 2), Ui.U(4))) using (var p = new Pen(Ui.Dim, Ui.U(1) + .5f)) g.DrawPath(p, q);
                float left = Ui.U(40), side = Math.Min((right - left) * .42f, Renderer.Measure(g, r.Side, Ui.F(13)) + 2), w = right - left - side - Ui.U(10);
                Ui.Text(g, Renderer.Fit(g, r.Text, Ui.F(15), w), Ui.F(15), Ui.Ink, new RectangleF(left, y, w + 2, H)); if (r.Side != "") Ui.Text(g, Renderer.Fit(g, r.Side, Ui.F(13), side), Ui.F(13), Ui.Dim, new RectangleF(right - side - Ui.U(4), y, side + 2, H), StringAlignment.Far);
            }
            if (Most > 0) Ui.Box(g, new RectangleF(Width - Ui.U(9), (Height - Thumb) * (top / (float)Most), Ui.U(5), Thumb), Ui.U(2), drag ? Ui.Dim : Ui.Hover);
        }
    }

    /// Wybór wielu programów naraz: gry z komputera, działające programy, menu Start albo plik wskazany ręcznie.
    public class PickForm : Form
    {
        readonly List<string> keys; readonly HashSet<string> atStart; readonly Action<List<string>> changed; readonly CheckList list = new CheckList(); readonly Field find; readonly Lbl count;
        List<Library.Entry> games, running = new List<Library.Entry>(), programs = new List<Library.Entry>(), hidden = new List<Library.Entry>(); bool reading = true; static int U(int v) { return Ui.U(v); }
        public PickForm(string title, List<string> picked, Action<List<string>> onChange)
        {
            keys = picked; atStart = new HashSet<string>(picked); changed = onChange; games = Library.Games; Text = title; Icon = App.AppIcon(); BackColor = Ui.Side; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false; AutoScaleMode = AutoScaleMode.None; Ui.DarkTitle(this); KeyPreview = true;
            KeyDown += (q, e) => { if (e.KeyCode == Keys.Escape) { e.Handled = true; Close(); } }; int h = Math.Min(U(620), Screen.FromPoint(Cursor.Position).WorkingArea.Height - U(80)); ClientSize = new Size(U(500), h);
            var l = new Lbl(L.T("Szukaj albo wpisz nazwę programu"), 14); l.SetBounds(U(20), U(14), U(460), U(18)); find = new Field("", v => Fill(true)); find.SetBounds(U(20), U(36), U(460), U(32));
            find.Box.MouseWheel += (s, e) => list.Wheel(e.Delta); list.SetBounds(U(20), U(80), U(460), h - U(80) - U(62)); list.Checked = k => keys.Contains(k); list.Flip = Flip;
            count = new Lbl("", 14); var file = new Btn(L.T("Wskaż plik…"), File) { Quiet = true }; file.SetBounds(U(20), h - U(48), U(130), U(34)); count.SetBounds(U(160), h - U(48), U(180), U(34)); var ok = new Btn(L.T("Gotowe"), Close) { Primary = true }; ok.SetBounds(U(350), h - U(48), U(130), U(34));
            Controls.AddRange(new Control[] { l, find, list, file, count, ok }); Fill(true);
            Shown += (s, e) => Library.Later(() =>
            {
                var run = Library.Running(out hidden); Send(() => running = run); var g = Library.Refresh(true); Send(() => games = g);
                List<Library.Entry> p; try { p = Library.Programs(); } catch (Exception x) { Log.Add(x); p = programs; } Send(() => { programs = p; reading = false; });
            });
        }
        void Send(Action a) { try { BeginInvoke((Action)(() => { a(); if (!IsDisposed) Fill(false); })); } catch { } } // okno mogło się już zamknąć
        void Flip(string k) { if (!keys.Remove(k)) keys.Add(k); changed(keys); Count(); if (find.Box.Text != "" && !Known.Any(e => e.Key == k)) { find.Put(""); atStart.Add(k); Fill(true); } }
        IEnumerable<Library.Entry> Known { get { return games.Concat(running).Concat(programs).Concat(hidden); } }
        void Count() { count.Text = keys.Count == 0 ? "" : L.T("Zaznaczone: ") + keys.Count; }
        void File()
        {
            using (var d = new OpenFileDialog { Filter = L.T("Programy") + "|*.exe", Multiselect = true, Title = Text }) { if (d.ShowDialog(this) != DialogResult.OK) return; foreach (var f in d.FileNames) { string k = f.ToLowerInvariant(); if (!keys.Contains(k)) keys.Add(k); atStart.Add(k); } }
            changed(keys); find.Put(""); Fill(true);
        }
        void Fill(bool home)
        {
            string q = find.Box.Text.Trim(); var rows = new List<CheckList.Row>(); var used = new HashSet<string>(); int n = 0;
            Action<string, IEnumerable<Library.Entry>> add = (head, l) =>
            {
                var a = l.Where(e => !used.Contains(e.Key) && (q == "" || (e.Name + " " + Library.Short(e.Key)).IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0)).OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase).ToList(); if (a.Count == 0) return; n += a.Count;
                rows.Add(new CheckList.Row { Text = head }); foreach (var e in a) { used.Add(e.Key); bool now = e.Path == null && games.Contains(e) && running.Any(p => Library.Hit(e.Key, p.Path, p.Key)); rows.Add(new CheckList.Row { Text = e.Name, Key = e.Key, Side = now ? e.Group + " · " + L.T("działa") : e.Group != "" ? e.Group : e.Key == e.Name.ToLowerInvariant() ? "" : Facts.Exe(Library.Short(e.Key)) + ".exe" }); }
            };
            add(L.T("Wybrane"), atStart.Select(k => Known.FirstOrDefault(e => e.Key == k) ?? new Library.Entry { Name = Library.Short(k), Key = k, Group = "" }).ToList());
            add(L.T("Uruchomione teraz"), running.Where(p => !games.Any(e => Library.Hit(e.Key, p.Path, p.Key)))); add(L.T("Gry na tym komputerze"), games); add(L.T("Programy z menu Start"), programs); if (q != "") add(L.T("Działają w tle"), hidden);
            string typed = Facts.Exe(q); if (typed != "" && !Known.Any(e => Facts.Exe(Library.Short(e.Key)) == typed) && !keys.Contains(typed)) { rows.Add(new CheckList.Row { Text = L.T("Spoza listy") }); rows.Add(new CheckList.Row { Text = typed + ".exe", Key = typed }); }
            if (reading) rows.Add(new CheckList.Row { Text = L.T("Szukam programów…") }); list.Put(rows, home); Count();
        }
    }
}
