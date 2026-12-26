using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Auxel
{
    /// Zakładki panelu.
    class Tabs : Ctl
    {
        readonly string[] names; public int At; readonly Action<int> act; int over = -1;
        public Tabs(string[] n, int at, Action<int> a) { names = n; At = at; act = a; SetStyle(ControlStyles.Selectable, true); TabStop = true; Cursor = Cursors.Hand; }
        int Hit(int x) { return Math.Max(0, Math.Min(names.Length - 1, x * names.Length / Math.Max(1, Width))); }
        protected override void OnMouseMove(MouseEventArgs e) { int h = Hit(e.X); if (h != over) { over = h; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { over = -1; base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e) { int h = Hit(e.X); if (h != At) { At = h; Invalidate(); act(h); } base.OnMouseClick(e); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e) { int n = At + (e.KeyCode == Keys.Left ? -1 : e.KeyCode == Keys.Right ? 1 : 0); if (n != At && n >= 0 && n < names.Length) { At = n; Invalidate(); act(n); } base.OnKeyDown(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Ui.Quality(g); float w = Width / (float)names.Length; using (var p = new Pen(Ui.Line, 1)) g.DrawLine(p, 0, Height - 1, Width, Height - 1);
            for (int i = 0; i < names.Length; i++) { Ui.Text(g, names[i], Ui.F(15, i == At), i == At ? Ui.Ink : i == over ? Ui.Ink : Ui.Dim, new RectangleF(i * w, 0, w, Height - Ui.U(4)), StringAlignment.Center); if (i == At) Ui.Box(g, new RectangleF(i * w + Ui.U(6), Height - Ui.U(3), w - Ui.U(12), Ui.U(3)), Ui.U(1), Ui.Acc); }
            FocusRing(g, Ui.U(4));
        }
    }

    /// Wiersz listy elementów: nazwa, oko i kłódka.
    class Layer : Ctl
    {
        readonly Element el; readonly Action pick, eye, look; bool overEye, overLock; readonly bool inner;
        public Layer(Element e, string name, Action pick, Action eye, Action look) { el = e; Text = name; inner = e.Group != 0; this.pick = pick; this.eye = eye; this.look = look; Cursor = Cursors.Hand; SetStyle(ControlStyles.Selectable, true); TabStop = true; }
        int S { get { return Ui.U(28); } }
        protected override void OnMouseMove(MouseEventArgs e) { bool l = e.X > Width - S, o = !l && e.X > Width - 2 * S; if (l != overLock || o != overEye) { overLock = l; overEye = o; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { overEye = overLock = false; base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e) { if (e.X > Width - S) { look(); Invalidate(); } else if (e.X > Width - 2 * S) { eye(); Invalidate(); } else pick(); base.OnMouseClick(e); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) pick(); base.OnKeyDown(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Ui.Quality(g); if (Over) Ui.Box(g, new RectangleF(0, 0, Width, Height), Ui.U(5), Ui.Field); float x = Ui.U(inner ? 18 : 8); if (inner) using (var p = new Pen(Ui.Hover, Ui.U(2))) g.DrawLine(p, Ui.U(8), 0, Ui.U(8), Height);
            Ui.Text(g, Renderer.Fit(g, Text, Ui.F(15), Width - 2 * S - x), Ui.F(15), el.Hidden ? Color.FromArgb(120, Ui.Dim) : Ui.Ink, new RectangleF(x, 0, Width - 2 * S - x, Height)); float k = Ui.S, cy = Height / 2f;
            using (var p = new Pen(overEye ? Ui.Ink : el.Hidden ? Ui.Acc : Over ? Ui.Dim : Color.FromArgb(90, Ui.Dim), 1.5f * k)) { float cx = Width - S * 1.5f; g.DrawArc(p, cx - 7 * k, cy - 4.5f * k, 14 * k, 11 * k, 205, 130); g.DrawArc(p, cx - 7 * k, cy - 6.5f * k, 14 * k, 11 * k, 25, 130); g.DrawEllipse(p, cx - 2 * k, cy - 2 * k, 4 * k, 4 * k); if (el.Hidden) g.DrawLine(p, cx - 6 * k, cy + 6 * k, cx + 6 * k, cy - 6 * k); }
            using (var p = new Pen(overLock ? Ui.Ink : el.Locked ? Ui.Acc : Over ? Ui.Dim : Color.FromArgb(90, Ui.Dim), 1.5f * k)) { float cx = Width - S * .5f; g.DrawRectangle(p, cx - 5 * k, cy - 1 * k, 10 * k, 7 * k); g.DrawArc(p, cx - 3.5f * k, cy - 6.5f * k, 7 * k, 9 * k, 180, el.Locked ? 180 : 130); }
        }
    }

    /// Lista ról z próbkami kolorów, rozwijana spod przycisku.
    class RoleList : Ctl
    {
        readonly string[] c; readonly int now; readonly Action<int> act; int over = -1; static int H { get { return Ui.U(30); } }
        public RoleList(string[] colors, int now, Action<int> a) { c = colors; this.now = now; act = a; BackColor = Ui.Field; Size = new Size(Ui.U(230), H * (Roles.Count + 1) + Ui.U(12)); Cursor = Cursors.Hand; }
        int Hit(int y) { return Math.Max(0, Math.Min(Roles.Count, (y - Ui.U(6)) / H)); }
        protected override void OnMouseMove(MouseEventArgs e) { int h = Hit(e.Y); if (h != over) { over = h; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseClick(MouseEventArgs e) { int h = Hit(e.Y); act(h == Roles.Count ? -1 : h); base.OnMouseClick(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Ui.Quality(g); for (int i = 0; i <= Roles.Count; i++)
            {
                var r = new RectangleF(Ui.U(4), Ui.U(6) + i * H, Width - Ui.U(8), H); if (i == over) Ui.Box(g, r, Ui.U(5), Ui.Hover); if (i == Roles.Count) { using (var p = new Pen(Ui.Hover, 1)) g.DrawLine(p, Ui.U(10), r.Y, Width - Ui.U(10), r.Y); Ui.Text(g, L.T("Inny kolor…"), Ui.F(15), Ui.Ink, new RectangleF(Ui.U(14), r.Y, r.Width, H)); continue; }
                Chips.Swatch(g, new RectangleF(Ui.U(14), r.Y + Ui.U(6), Ui.U(18), Ui.U(18)), Col.Parse(c[i]), i == now); Ui.Text(g, L.T(Roles.Names[i]), Ui.F(15, i == now), Ui.Ink, new RectangleF(Ui.U(42), r.Y, r.Width - Ui.U(40), H));
            }
        }
        public void Drop(Control under) { var h = new ToolStripControlHost(this) { Margin = Padding.Empty, Padding = Padding.Empty, AutoSize = false, Size = Size }; var d = new ToolStripDropDown { Padding = Padding.Empty, BackColor = Ui.Field }; d.Items.Add(h); Close = () => d.Close(); d.Show(under, new Point(under.Width - Width, under.Height + 2)); }
        public Action Close = () => { };
    }

    /// Paleta jako pasek kolorów z nazwą.
    class PaletteCard : Ctl
    {
        readonly string[] c; public bool Active; public PaletteCard(Roles.Ready1 p, Action a) { c = p.C; Text = p.Name; SetStyle(ControlStyles.Selectable, true); TabStop = true; Cursor = Cursors.Hand; Click += (s, e) => { var m = e as MouseEventArgs; if (m == null || m.Button == MouseButtons.Left) a(); }; }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) OnClick(EventArgs.Empty); base.OnKeyDown(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Ui.Quality(g); int h = Height - Ui.U(20); using (var p = Renderer.Round(new RectangleF(1, 1, Width - 2, h - 2), Ui.U(6)))
            {
                var st = g.Save(); g.SetClip(p); var order = new[] { Roles.Back, Roles.Card, Roles.Main, Roles.Second, Roles.Text }; float w = Width / (float)order.Length; for (int i = 0; i < order.Length; i++) using (var b = new SolidBrush(Col.Parse(c[order[i]]))) g.FillRectangle(b, i * w, 0, w + 1, h); g.Restore(st);
                using (var q = new Pen(Active ? Ui.Acc : Over || Focused ? Ui.Ink : Ui.Hover, Active ? Ui.U(2) : 1)) g.DrawPath(q, p);
            }
            Ui.Text(g, Renderer.Fit(g, Text, Ui.F(13), Width), Ui.F(13), Active ? Ui.Ink : Ui.Dim, new RectangleF(1, h, Width, Ui.U(20)));
        }
    }

    /// Prawy panel okna. U góry zawsze widać, co jest zaznaczone, niżej cztery zakładki, a w nich krótkie, podpisane działy.
    public partial class MainForm
    {
        int py; static int PW { get { return U(284); } } static int tabTheme, tabOne, tabMany;
        void Row(int h, params Control[] cs) { int n = cs.Length, gap = U(8), w = (PW - gap * (n - 1)) / n; for (int i = 0; i < n; i++) { cs[i].SetBounds(U(16) + i * (w + gap), py, w, h); right.Controls.Add(cs[i]); } py += h + U(8); }
        /// Dział z nagłówkiem i cienką linią nad nim.
        void Part_(string s) { if (py > U(20)) { py += U(8); right.Controls.Add(new Ctl { BackColor = Ui.Line, Bounds = new Rectangle(U(16), py, PW, 1) }); py += U(12); } Row(U(24), new Lbl(s, 16, true) { Tint = Ui.Ink }); }
        void Label(string s) { Row(U(18), new Lbl(s, 14)); py -= U(3); }
        void Note(string s) { var l = new Lbl(s, 13) { Wrap = true }; Row(l.Fit(PW), l); }
        void Set(string key, Action a) { Snapshot(key); a(); Changed(); }
        void Do(Action a) { Set(null, a); BuildProps(); }
        Btn Drop(string text, Action<DarkMenu> fill) { Btn b = null; b = new Btn(text, () => { var m = new DarkMenu(); fill(m); m.Under(b); }) { Left = true, Arrow = true }; return b; }
        void Flip(string s, bool on, Action<bool> set, bool again = true) { Row(U(30), new Toggle(s, on, v => { Set(null, () => set(v)); if (again) BeginInvokeSafe(BuildProps); })); }

        /// Podpis po lewej, wartość do wpisania po prawej, pod spodem suwak.
        void SlideRow(string name, int min, int max, int v, string suffix, Action<int> set)
        {
            var num = new NumField(suffix.Trim(), v, Math.Min(min, v), Math.Max(max, v), null) { After = true }; Slider sl = null; bool busy = false; Action<int> go = x => { Set(name, () => set(x)); };
            sl = new Slider(min, Math.Max(max, v), Math.Max(min, v), x => { if (busy) return; busy = true; num.Show(x); busy = false; go(x); }); num.Act = x => { if (busy) return; busy = true; sl.Value = x; sl.Invalidate(); busy = false; go(x); };
            var l = new Lbl(name, 14) { Wrap = true }; int nw = U(84), lh = Math.Max(U(26), l.Fit(PW - nw - U(8))); l.SetBounds(U(16), py + (lh == U(26) ? U(4) : 0), PW - nw - U(8), lh); right.Controls.Add(l); num.SetBounds(U(16) + PW - nw, py, nw, U(26)); right.Controls.Add(num); py += lh; Row(U(26), sl); py -= U(2);
        }
        /// Do czterech krótkich możliwości: wszystkie widać od razu. Więcej: lista rozwijana.
        void Pick(string label, string[] names, int now, Action<int> set, int from = 0)
        {
            if (label != null) Label(label); bool small = names.Length <= 4 && names.Sum(n => Ui.TextW(n, Ui.F(15)) + U(22)) <= PW && names.Max(n => Ui.TextW(n, Ui.F(15)) + U(10)) <= (PW - U(8) * (names.Length - 1)) / names.Length;
            if (small) { Row(U(32), names.Select((n, i) => (Control)new Btn(n, () => Do(() => set(i + from))) { Primary = now == i + from }).ToArray()); return; }
            Row(U(32), Drop(names[Math.Max(0, Math.Min(names.Length - 1, now - from))], m => { for (int i = 0; i < names.Length; i++) { int v = i + from; m.Item(names[i], () => Do(() => set(v)), now == v); } }));
        }
        void Pick(string label, int[] ids, string[] names, int now, Action<int> set) { int at = Math.Max(0, Array.IndexOf(ids, now)); Pick(label, names, at, v => set(ids[v])); }

        // ---------- kolory ----------

        /// Otwiera okno wyboru koloru z podglądem na żywo.
        void OpenPicker(string title, Func<string> get, Action<string> set, bool alpha)
        {
            Flush(); string old = get(); var c = Col.Parse(old); var used = (Roles.Of(T) ?? new string[0]).Select(x => Col.Parse(x)).ToList(); foreach (var p in Roles.Fields(T.Items)) used.Add(Col.Parse(Roles.Get(p.Key, p.Value))); Action<Color> show = n => { set(Col.Hex(n)); app.Edited(); canvas.Invalidate(); };
            using (var d = new ColorPicker(title, c, alpha, used, app.Cfg.Recent.Select(x => Col.Parse(x)), show))
            {
                var wa = Screen.FromControl(this).WorkingArea; var p = PointToScreen(new Point(right.Left, right.Top)); d.Location = new Point(Math.Max(wa.Left, Math.Min(wa.Right - d.Width, p.X + right.Width - d.Width)), Math.Max(wa.Top, Math.Min(wa.Bottom - d.Height, p.Y)));
                bool ok = d.ShowDialog(this) == DialogResult.OK; string res = Col.Hex(d.Result); set(old); if (ok && res != Col.Hex(c)) { app.Cfg.Recent.Remove(res); app.Cfg.Recent.Insert(0, res); if (app.Cfg.Recent.Count > 10) app.Cfg.Recent.RemoveRange(10, app.Cfg.Recent.Count - 10); Store.Save(app.Cfg); Set(null, () => set(res)); } else { app.Edited(); canvas.Invalidate(); }
            }
            BuildProps();
        }
        /// Wiersz koloru: podpis i przycisk z próbką. Kolor idzie z palety motywu albo jest własny.
        void Colour(string label, Element e, string field) { Colour(label, new[] { new KeyValuePair<Element, string>(e, field) }); }
        void Colour(string label, KeyValuePair<Element, string>[] at)
        {
            var e = at[0].Key; string f = at[0].Value; int role = Roles.Link(e, f); string now = Roles.Get(e, f); var c = Col.Parse(now == "" ? Col.Hex(Col.Mix(Col.Parse(e.Color), Col.Parse(e.Color3), .5)) : now); Btn b = null;
            b = new Btn(role >= 0 ? L.T(Roles.Names[role]) : L.T("Własny"), () =>
            {
                RoleList l = null; l = new RoleList(Roles.Of(T), role, k =>
                {
                    l.Close(); if (k >= 0) { BeginInvokeSafe(() => Do(() => { foreach (var p in at) { if (Roles.Get(p.Key, p.Value) == "") Roles.Put(p.Key, p.Value, "#FFFFFF"); Roles.Use(T, p.Key, p.Value, k); } })); return; }
                    BeginInvokeSafe(() => OpenPicker(label, () => Col.Hex(c), s => { foreach (var p in at) { int r = Roles.Link(p.Key, p.Value); if (r >= 0 && (Col.Parse(s).ToArgb() & 0xFFFFFF) != (Col.Parse(Roles.Of(T)[r]).ToArgb() & 0xFFFFFF)) Roles.SetLink(p.Key, p.Value, -1); Roles.Put(p.Key, p.Value, s); } }, true));
                }); l.Drop(b);
            }) { Chip = c, Arrow = true, Left = true }; int bw = U(150); var t = new Lbl(label, 15) { Tint = Ui.Ink }; t.SetBounds(U(16), py, PW - bw - U(8), U(32)); right.Controls.Add(t); b.SetBounds(U(16) + PW - bw, py, bw, U(32)); right.Controls.Add(b); py += U(38);
        }

        void PickImage(Action<string> set, bool folder)
        {
            if (folder) using (var d = new FolderBrowserDialog { Description = L.T("Wybierz folder ze zdjęciami") }) { if (d.ShowDialog(this) == DialogResult.OK) set(d.SelectedPath); }
            else using (var d = new OpenFileDialog { Filter = L.T("Obrazy i animacje|*.jpg;*.jpeg;*.png;*.bmp;*.gif") }) if (d.ShowDialog(this) == DialogResult.OK) set(d.FileName);
        }
        void SourceMenu(DarkMenu m, Element e, bool numbers)
        {
            foreach (var g in Sources.All.Where(s => !numbers || s.IsNumber).GroupBy(s => s.Group))
            {
                var p = m.Item(g.Key, null);
                foreach (var s in g) { var x = s; m.Item(s.Name, () => { Set(null, () => { e.Source = x.Id; if (x.Id == "countdown" && e.Until == "") e.Until = DateTime.Now.Year + 1 + "-01-01 00:00"; }); BuildProps(); }, e.Source == s.Id, p); }
            }
        }
        void BeginInvokeSafe(Action a) { if (IsHandleCreated) BeginInvoke(a); else a(); }
        /// Menu z listą miejsc, w których działa to powitanie: wszystkie motywy, zestawy i pojedyncze motywy.
        void GreetUse(DarkMenu m, ToolStripMenuItem at, Theme g, bool bye)
        {
            Action<string> flip = id => { app.SetLink(id, bye, app.LinkOf(id, bye) == g.Id ? "" : g.Id); BuildProps(); }; bool all = app.Default(bye) == g.Id; m.Item(L.T("Wszystkie, które nie mają własnego"), () => { app.SetDefault(bye, all ? "auto" : g.Id); BuildProps(); }, all, at);
            var sets = m.Item(L.T("Zestawy"), null, false, at); foreach (var s in app.Sets.Sets) { string id = App.KeyOf(s.Id); m.Item(s.Title, () => flip(id), app.LinkOf(id, bye) == g.Id, sets); }
            Action<string, string> folder = (id, name) => { var l = app.InFolder(id); if (l.Count == 0) return; var f = m.Item(name, null, false, at); foreach (var t in l) { string x = t.Id; m.Item(t.Title, () => flip(x), app.LinkOf(x, bye) == g.Id, f); } }; folder("", L.T("Moje motywy")); folder(null, L.T("Domyślne")); foreach (var s in app.Sets.Sets) folder(s.Id, s.Title);
        }
        void HearPick(Element e)
        {
            string now = e.Hear ?? ""; Action<string> set = v => { Set(null, () => e.Hear = v); BuildProps(); };
            Label(L.T("Słuchaj")); Row(U(32), Drop(now == "" ? L.T("Programu, który gra muzykę") : now == "*" ? L.T("Całego komputera") : Up(now), m =>
            {
                m.Item(L.T("Programu, który gra muzykę"), () => set(""), now == ""); m.Item(L.T("Całego komputera"), () => set("*"), now == "*"); var l = Players.Names(); if (now != "" && now != "*" && !l.Contains(now)) l.Add(now); if (l.Count > 0) m.Items.Add(new ToolStripSeparator()); foreach (var n in l) { string x = n; m.Item(Up(x), () => set(x), now == x); }
            }));
            bool lost; string real = app.Data.Heard(now, out lost); if (lost) Note(L.T("Nie udało się wydzielić dźwięku tego programu, więc widmo słucha całego komputera. Spróbuj wskazać program z listy.")); else if (now == "" && real != "" && real != "*") Note(L.T("Teraz słucham: ") + Up(real) + ".");
            Note(L.T("W przeglądarce słychać wszystkie karty naraz, bo Windows nie rozdziela kart. Nic nie jest nagrywane."));
        }
        void GreetProps()
        {
            var g = T; Part_(L.T("Gdzie się pokazuje"));
            foreach (bool b in new[] { false, true })
            {
                bool bye = b; var u = app.Uses(g.Id, bye).ToList(); Label(bye ? L.T("Na koniec") : L.T("Na start")); Btn d = null; d = new Btn(u.Count == 0 ? L.T("Nigdzie, wybierz…") : u.Count == 1 ? Up(u[0]) : L.T("Miejsc: ") + u.Count, () => { var m = new DarkMenu(); var root = m.Item("", null); GreetUse(m, root, g, bye); var l = root.DropDownItems.Cast<ToolStripItem>().ToArray(); m.Items.Clear(); m.Items.AddRange(l); m.Under(d); }) { Left = true, Arrow = true }; Row(U(32), d); if (u.Count > 1) Note(string.Join(", ", u.Take(6).ToArray()) + (u.Count > 6 ? "…" : ""));
                if (bye ? !app.Cfg.ByeOn : !app.Cfg.HelloOn) Note(bye ? L.T("Pożegnania są teraz wyłączone w Ustawieniach.") : L.T("Powitania są teraz wyłączone w Ustawieniach."));
            }
            bool end = App.IsBye(g); SlideRow(L.T("Czas na ekranie"), 2, 10, g.Sec > 0 ? g.Sec : end ? app.Cfg.ByeSec : app.Cfg.HelloSec, "s", v => g.Sec = v); Row(U(34), new Btn(L.T("Odtwórz na ekranie"), () => { Flush(); app.PlayGreeting(g); }) { Primary = true });
            if (end) Note(L.T("Przy wyłączaniu komputera Windows daje programom tylko kilka sekund, więc pożegnanie może trwać krócej.") + (T.BackImage != "" ? " " + L.T("Obraz w tle przesyła się do 3 s, dlatego lepiej sprawdza się jednolite tło.") : ""));
        }
        static string Up(string s) { return s == "" ? s : char.ToUpper(s[0], L.Culture) + s.Substring(1); }
        /// Start i koniec dla zwykłego motywu.
        void GreetPick()
        {
            string set = App.FolderOf(T); bool inSet = !string.IsNullOrEmpty(set); Part_(L.T("Start i koniec")); Note(L.T("Co pokazać przy uruchomieniu i zamykaniu Auxela, gdy na ekranie jest ten motyw."));
            foreach (bool b in new[] { false, true })
            {
                bool bye = b; string now = app.LinkOf(T.Id, bye), real = app.GreetOf(T, bye); Label(bye ? L.T("Na koniec") : L.T("Na start")); string auto = L.T("Domyślnie") + (now == "" ? ": " + app.GreetName(real ?? "-", "") : ""); Row(U(32), Drop(app.GreetName(now, auto), m => app.GreetMenu(m, null, bye, now, "", L.T("Domyślnie"), id => { app.SetLink(T.Id, bye, id); BuildProps(); })));
            }
            if (inSet) Row(U(32), new Btn(L.T("Tak samo w całym zestawie"), () => { foreach (bool bye in new[] { false, true }) { string id = app.LinkOf(T.Id, bye); foreach (var t in app.InFolder(set)) if (app.LinkOf(t.Id, bye) != "") app.SetLink(t.Id, bye, ""); app.SetLink(App.KeyOf(set), bye, id); } BuildProps(); }));
        }
        static string[] Ways { get { return new[] { L.T("Bez wejścia"), L.T("Pojawianie"), L.T("Wjazd z lewej"), L.T("Wjazd z prawej"), L.T("Wjazd z dołu"), L.T("Wjazd z góry"), L.T("Powiększenie"), L.T("Odsłanianie") }; } }
        void AlignRows(bool many)
        {
            Label(many ? L.T("Wyrównaj do siebie") : L.T("Wyrównaj do ekranu")); Row(U(30), new Btn(L.T("Lewo"), () => Line(0)), new Btn(L.T("Środek"), () => Line(1)), new Btn(L.T("Prawo"), () => Line(2))); Row(U(30), new Btn(L.T("Góra"), () => Line(3)), new Btn(L.T("Środek"), () => Line(4)), new Btn(L.T("Dół"), () => Line(5)));
            if (many && Units2().Count > 2) { Label(L.T("Równe odstępy")); Row(U(30), new Btn(L.T("W poziomie"), () => Spread(false)), new Btn(L.T("W pionie"), () => Spread(true))); }
        }

        static string KindName(Element e)
        {
            if (!string.IsNullOrEmpty(e.Name)) return e.Name; var s = Sources.Get(e.Source); string n = s == null ? "" : s.Name;
            switch (e.Kind)
            {
                case Kind.Text: return "„" + e.Shown + "”"; case Kind.Value: return n; case Kind.Bar: return L.T("Pasek: ") + n; case Kind.Ring: return L.T("Pierścień: ") + n; case Kind.Chart: return L.T("Wykres: ") + n; case Kind.Gauge: return L.T("Wskaźnik: ") + n; case Kind.Spectrum: return L.T("Widmo dźwięku");
                case Kind.Notify: return L.T("Wiadomości: ") + Alerts.Label(e.Source); case Kind.Clock: return L.T("Tarcza zegara"); case Kind.WeatherIcon: return L.T("Ikona pogody"); case Kind.Calendar: return L.T("Kalendarz"); case Kind.Cover: return L.T("Okładka albumu"); case Kind.Picture: return L.T("Obraz");
                default: return e.Style == 1 ? L.T("Ramka") : e.Style == 2 ? L.T("Pasy ostrzegawcze") : e.Style == 3 ? L.T("Linie") : e.Style == 4 ? L.T("Siatka w perspektywie") : e.W <= 3 || e.H <= 3 ? L.T("Linia") : Math.Abs(e.W - e.H) < 3 && e.Radius * 2 >= e.W - 2 ? L.T("Koło") : L.T("Prostokąt");
            }
        }
        static string KindTitle(Element e) { switch (e.Kind) { case Kind.Text: return L.T("Napis"); case Kind.Value: return e.Source == "time" ? L.T("Zegar") : L.T("Wartość"); case Kind.Bar: return L.T("Pasek"); case Kind.Ring: return L.T("Pierścień"); case Kind.Chart: return L.T("Wykres"); case Kind.Gauge: return L.T("Wskaźnik"); case Kind.Notify: return L.T("Wiadomości"); case Kind.Panel: return L.T("Kształt"); default: return KindName(new Element { Kind = e.Kind }); } }

        void BuildProps()
        {
            right.SuspendLayout(); right.AutoScrollPosition = Point.Empty; var old = right.Controls.Cast<Control>().Concat(hat.Controls.Cast<Control>()).ToArray(); right.Controls.Clear(); hat.Controls.Clear(); foreach (var o in old) { var q = o; BeginInvokeSafe(q.Dispose); }
            py = U(14); nx = ny = nw = nh = null; Roles.Ready(T); var e = canvas.Sel; bool many = canvas.Sels.Count > 1;
            string big = many ? CanGroup ? L.T("Zaznaczono: ") + canvas.Sels.Count : L.T("Klocek") : e == null ? T.Title : KindTitle(e), small = many ? CanGroup ? L.T("Zmiany dotyczą wszystkich naraz") : L.T("Elementów: ") + canvas.Sels.Count : e == null ? L.T("Cały motyw") : KindName(e);
            hat.Controls.Add(new Lbl(big, 20, true) { Tint = Ui.Ink, Bounds = new Rectangle(U(16), U(10), PW - U(88), U(28)) }); hat.Controls.Add(new Lbl(small, 14) { Bounds = new Rectangle(U(16), U(38), PW - U(4), U(20)) });
            if (many || e != null) hat.Controls.Add(new Btn(L.T("Motyw"), () => { canvas.Sel = null; BuildProps(); canvas.Invalidate(); }) { Bounds = new Rectangle(U(16) + PW - U(84), U(10), U(84), U(28)) });
            var names = many ? new[] { L.T("Wygląd"), L.T("Odczyty"), L.T("Ruch"), L.T("Układ") } : e == null ? new[] { L.T("Motyw"), L.T("Kolory"), L.T("Ruch"), L.T("Elementy") } : new[] { L.T("Treść"), L.T("Wygląd"), L.T("Ruch"), L.T("Układ") }; int at = many ? tabMany : e == null ? tabTheme : tabOne;
            hat.Controls.Add(new Tabs(names, at, v => { if (many) tabMany = v; else if (e == null) tabTheme = v; else tabOne = v; BeginInvokeSafe(BuildProps); }) { Bounds = new Rectangle(U(8), U(64), hat.Width - U(16), U(36)) });
            if (many) { if (at == 0) ManyLook(); else if (at == 1) ManySource(); else if (at == 2) ManyMotion(); else ManyPlace(); }
            else if (e == null) { if (at == 0) ThemeMain(); else if (at == 1) ThemeColours(); else if (at == 2) ThemeMotion(); else ThemeLayers(); }
            else { if (at == 0) OneContent(e); else if (at == 1) OneLook(e); else if (at == 2) OneMotion(e); else OnePlace(e); }
            right.Controls.Add(new Ctl { Bounds = new Rectangle(0, py, 1, U(12)) }); right.ResumeLayout();
        }

        // ---------- cały motyw ----------

        void ThemeMain()
        {
            if (T.Greeting) GreetProps(); Part_(L.T("Nazwa")); Row(U(32), new Field(T.Title, s => { Set("name", () => T.Name = s); foreach (var c in list.Controls.OfType<ThemeCard>()) c.Invalidate(); }));
            Part_(L.T("Ułożenie ekranu")); Row(U(34), new Btn(L.T("Poziomo"), () => Turn(false)) { Primary = !T.Portrait }, new Btn(L.T("Pionowo"), () => Turn(true)) { Primary = T.Portrait }); Note(L.T("Motyw pamięta osobno oba układy, więc zmiany w jednym nie psują drugiego."));
            string set = App.FolderOf(T); if (!string.IsNullOrEmpty(set) && set != App.GreetFolder && app.InFolder(set).Any(t => t.Portrait != T.Portrait)) Row(U(32), new Btn(L.T("Obróć tak cały zestaw"), () => { Flush(); app.TurnSet(T); BuildProps(); }));
            if (T.Alt != null && T.Alt.Count > 0) Row(U(32), new Btn(L.T("Ułóż ten układ od nowa"), () => { Snapshot(null); Arrange.Again(T); canvas.Sels.Clear(); Changed(); BuildProps(); Arrange_(); }));
            Row(U(30), new Toggle(L.T("Obróć o 180°"), app.Cfg.Flip, v => { app.Cfg.Flip = v; Store.Save(app.Cfg); app.Link.SetFlip(v); }));
            Part_(L.T("Obraz w tle")); Row(U(32), new Btn(T.BackImage == "" ? L.T("Wybierz obraz lub GIF") : Path.GetFileName(T.BackImage), () => PickImage(p => Do(() => T.BackImage = p), false))); if (T.BackImage != "") { SlideRow(L.T("Przyciemnienie"), 0, 90, T.Dim, "%", v => T.Dim = v); Row(U(32), new Btn(L.T("Usuń obraz tła"), () => Do(() => T.BackImage = ""))); }
            if (Renderer.IsAnimated(T.BackImage)) Note(L.T("Pełnoekranowa animacja odświeża się wolno, bo ekran ma powolne łącze. Mniejszy GIF jako element będzie płynniejszy.")); Flip(L.T("Tło z kolorów okładki"), T.CoverBack, v => T.CoverBack = v, false);
            if (!T.Greeting) GreetPick();
        }
        void Turn(bool tall) { if (T.Portrait == tall) return; Snapshot(null); canvas.Sels.Clear(); Arrange.Turn(T, tall); Changed(); BuildProps(); Arrange_(); }
        void Arrange_() { Place(); canvas.Invalidate(); }

        void ThemeColours()
        {
            Part_(L.T("Paleta motywu")); Note(L.T("Zmiana koloru tutaj przemaluje wszystko, co go używa.")); var c = Roles.Of(T);
            for (int i = 0; i < Roles.Count; i++)
            {
                if (i == Roles.Back2 && T.Back2 == "") continue; int k = i; var t = new Lbl(L.T(Roles.Names[i]), 15) { Tint = Ui.Ink }; int bw = U(150); t.SetBounds(U(16), py, PW - bw - U(8), U(32)); right.Controls.Add(t);
                var b = new Btn(c[i], () => OpenPicker(L.T(Roles.Names[k]), () => Roles.Of(T)[k], s => Roles.Set(T, k, s), false)) { Chip = Col.Parse(c[i]), Left = true }; b.SetBounds(U(16) + PW - bw, py, bw, U(32)); right.Controls.Add(b); py += U(38);
            }
            Flip(L.T("Przejście koloru w tle"), T.Back2 != "", v => T.Back2 = v ? Roles.Of(T)[Roles.Back2] : "");
            Part_(L.T("Gotowe palety")); var all = Roles.Gallery(app.Cfg.Palettes); int w = (PW - U(10)) / 2, h = U(56), n = 0;
            foreach (var p in all) { var q = p; var card = new PaletteCard(p, () => Do(() => Roles.Take(T, q))) { Active = p.C.Select(x => x.ToUpperInvariant()).SequenceEqual(c) || T.Palette > 0 && p.Family == T.Family && p.Index == T.Palette }; card.SetBounds(U(16) + n % 2 * (w + U(10)), py + n / 2 * (h + U(6)), w, h); if (p.Own != null) card.MouseClick += (s, e) => { if (e.Button != MouseButtons.Right) return; var m = new DarkMenu(); m.Item(L.T("Usuń paletę"), () => { app.Cfg.Palettes.Remove(q.Own); Store.Save(app.Cfg); BuildProps(); }); m.Show(Cursor.Position); }; right.Controls.Add(card); n++; } py += (n + 1) / 2 * (h + U(6)) + U(4);
            Row(U(32), new Btn(L.T("Zapisz obecną paletę…"), () => { string name = Ask(L.T("Nazwa palety"), T.Title); if (name == null) return; app.Cfg.Palettes.Insert(0, new SavedPalette { Name = name, Colors = T.Ink }); Store.Save(app.Cfg); BuildProps(); })); if (app.Cfg.Palettes.Count > 0) Note(L.T("Własną paletę usuniesz prawym przyciskiem myszy."));
        }
        void ThemeMotion()
        {
            if (Motion.Level < 2) Note(L.T("Animacje są ograniczone w Ustawieniach, w zakładce Animacje.")); Part_(L.T("Wejście motywu")); Pick(null, Ways, T.Enter, v => T.Enter = v);
            if (T.Enter > 0 || T.Items.Any(x => x.Enter > 0)) { SlideRow(L.T("Czas ruchu"), 100, 2000, T.EnterMs, "ms", v => T.EnterMs = v); SlideRow(L.T("Odstęp między elementami"), 0, 300, T.EnterGap, "ms", v => T.EnterGap = v); Pick(L.T("Kolejność"), new[] { L.T("Warstwami"), L.T("Z góry na dół"), L.T("Od lewej do prawej") }, T.EnterOrder, v => T.EnterOrder = v); Row(U(34), new Btn(L.T("Pokaż wejście"), () => canvas.PlayIn()) { Primary = true }); }
            Note(L.T("Zagra po każdej zmianie motywu. Pojedynczy element może mieć własne wejście.")); var floor = T.Items.Where(x => x.Kind == Kind.Panel && x.Style == 4).ToList(); if (floor.Count == 0) return;
            Part_(L.T("Tło")); Flip(L.T("Płynąca siatka w tle"), floor.Any(x => x.Move == 1), v => { foreach (var x in floor) x.Move = v ? 1 : 0; }, false); string home = App.FolderOf(T); if (!string.IsNullOrEmpty(home) && home != App.GreetFolder) Row(U(32), new Btn(L.T("Tak samo w całym zestawie"), () => app.FloorInSet(T))); Note(L.T("Siatka zajmuje dużo łącza. Bez jej ruchu widmo dźwięku jest płynniejsze."));
        }
        void ThemeLayers()
        {
            Part_(L.T("Elementy motywu")); Note(L.T("Kliknij nazwę, żeby zaznaczyć. Oko ukrywa element na ekranie, kłódka chroni przed przesunięciem. Wyżej na liście znaczy bliżej wierzchu.")); int drawn = 0;
            for (int i = T.Items.Count - 1; i >= 0; i--) { var x = T.Items[i]; Row(U(28), new Layer(x, KindName(x), () => { canvas.Sels.Clear(); canvas.Sels.Add(x); BuildProps(); canvas.Invalidate(); canvas.Focus(); }, () => Set(null, () => x.Hidden = !x.Hidden), () => Set(null, () => x.Locked = !x.Locked))); py -= U(7); drawn++; }
            if (drawn == 0) Note(L.T("Motyw jest pusty. Dodaj element albo gotowy klocek przyciskami pod podglądem.")); else py += U(8);
        }

        // ---------- jeden element ----------

        void OneContent(Element e)
        {
            var k = e.Kind; var src = Sources.Get(e.Source); bool num = Num(k); string s1 = L.T(" s").Trim();
            if (k == Kind.Text) { Part_(L.T("Tekst")); Row(U(32), new Field(e.Shown, s => Set("text", () => { e.Text = s; e.Own = true; }))); }
            if (k == Kind.Value || num)
            {
                Part_(L.T("Co pokazuje")); Row(U(34), Drop(src == null ? L.T("Wybierz") : src.Name, m => SourceMenu(m, e, num))); if ((e.Source == "cpu.temp" || e.Source == "cpu.power" || e.Source == "cpu.fan" || e.Source == "case.fan") && !(Admin.IsAdmin && Admin.PawnIo)) Note(L.T("Włącz ten odczyt w Ustawieniach, jednym przyciskiem."));
                if (k == Kind.Value && src != null && src.Unit != "") Flip(L.T("Pokaż jednostkę"), e.Unit, v => e.Unit = v, false);
            }
            if (k == Kind.Value && e.Source == "time") { Pick(L.T("Format godziny"), new[] { "24 h", "12 h" }, e.H12 ? 1 : 0, v => e.H12 = v == 1); if (e.H12) Flip(L.T("Pokaż AM/PM"), e.Unit, v => e.Unit = v, false); }
            if (k == Kind.Value && e.Source == "countdown") { Label(L.T("Data i godzina (rrrr-mm-dd gg:mm)")); Row(U(32), new Field(e.Until, v => { DateTime d; if (DateTime.TryParse(v, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out d)) Set("until", () => e.Until = v.Trim()); })); Pick(L.T("Pokazuj"), new[] { L.T("Dni i godziny"), L.T("Same dni"), L.T("Godziny, minuty, sekundy") }, e.Style, v => e.Style = v); }
            if (k == Kind.Chart) { Part_(L.T("Dodatkowe linie")); Extra(e, 2); Extra(e, 3); SlideRow(L.T("Pokazuje ostatnie"), 15, 90, e.Span, s1, v => e.Span = v); }
            if (k == Kind.WeatherIcon) { int n; int.TryParse(e.Source, out n); Part_(L.T("Dzień")); Pick(null, new[] { L.T("Teraz"), L.T("Jutro"), L.T("Za 2 dni"), L.T("Za 3 dni") }, n, v => e.Source = v.ToString()); }
            if (k == Kind.Notify) NotifyProps(e);
            if (k == Kind.Picture) { Part_(L.T("Plik lub folder")); if (e.Path != "") Note(Path.GetFileName(e.Path.TrimEnd('\\', '/'))); Row(U(32), new Btn(L.T("Obraz lub GIF"), () => PickImage(p => Do(() => e.Path = p), false)), new Btn(L.T("Folder zdjęć"), () => PickImage(p => Do(() => e.Path = p), true))); if (e.Path != "" && !Path.HasExtension(e.Path)) SlideRow(L.T("Zmiana zdjęcia co"), 5, 300, e.Seconds, s1, v => e.Seconds = v); }
            if (k == Kind.Spectrum) { Part_(L.T("Dźwięk")); SlideRow(L.T("Liczba pasm"), 4, 64, e.Segments > 0 ? e.Segments : 20, "", v => e.Segments = v); SlideRow(L.T("Czułość"), 30, 200, e.Gain, "%", v => e.Gain = v); HearPick(e); }
            if ((k == Kind.Text || k == Kind.Value) && (src == null || !src.IsNumber)) { Part_(L.T("Gdy tekst się nie mieści")); Pick(null, new[] { L.T("Pokazuj po kawałku"), L.T("Przewijaj płynnie"), L.T("Utnij") }, e.Overflow, v => e.Overflow = v); }
            if ((k == Kind.Value && src != null && src.IsNumber || num) && src != null && src.Max > 0)
            {
                Part_(L.T("Ostrzeżenie")); Flip(L.T("Ostrzegaj kolorem"), e.Warn > 0, v => e.Warn = v ? (int)(src.Max * .85) : 0);
                if (e.Warn > 0) { SlideRow(L.T("Od wartości"), 1, (int)Math.Max(100, src.Max), e.Warn, src.Unit == "°" ? "°C" : src.Unit, v => e.Warn = v); Colour(L.T("Kolor"), e, "WarnColor"); Pick(L.T("Dodatkowo"), new[] { L.T("Tylko kolor"), L.T("Pulsuje"), L.T("Miga"), L.T("Zmienia kolory na przemian") }, e.WarnFx, v => e.WarnFx = v); if (e.WarnFx > 0) SlideRow(L.T("Tempo"), 300, 3000, e.WarnMs, "ms", v => e.WarnMs = v); }
            }
            if (k == Kind.Panel) Note(L.T("Kształt niczego nie odczytuje. Wygląd ustawisz w zakładce Wygląd.")); if (k == Kind.Clock || k == Kind.Calendar || k == Kind.Cover) Note(L.T("Ten element sam wie, co pokazać. Wygląd ustawisz w zakładce Wygląd."));
        }
        static bool Num(Kind k) { return k == Kind.Bar || k == Kind.Ring || k == Kind.Chart || k == Kind.Gauge; }
        void Extra(Element e, int n)
        {
            string now = n == 2 ? e.Source2 : e.Source3; var s = Sources.Get(now); Action<string> put = v => { if (n == 2) e.Source2 = v; else e.Source3 = v; }; Label(n == 2 ? L.T("Druga linia") : L.T("Trzecia linia"));
            Row(U(32), Drop(s == null ? L.T("Brak") : s.Name, m => { m.Item(L.T("Brak"), () => Do(() => put("")), s == null); foreach (var g in Sources.All.Where(x => x.IsNumber).GroupBy(x => x.Group)) { var p = m.Item(g.Key, null); foreach (var x in g) { var q = x; m.Item(x.Name, () => Do(() => put(q.Id)), now == x.Id, p); } } })); if (s != null) Colour(L.T("Kolor linii"), e, n == 2 ? "Line2" : "Line3");
        }

        void OneLook(Element e)
        {
            var k = e.Kind; bool text = k == Kind.Text || k == Kind.Value, num = Num(k); var src = Sources.Get(e.Source);
            if (k == Kind.Panel) { Part_(L.T("Rodzaj")); Pick(null, new[] { L.T("Pełne"), L.T("Ramka"), L.T("Pasy ostrzegawcze"), L.T("Linie"), L.T("Siatka w perspektywie") }, e.Style, v => { e.Style = v; if (v == 1 && e.Thickness == 10) e.Thickness = 2; }); if (e.Style == 1) SlideRow(L.T("Grubość"), 1, 20, e.Thickness, "px", v => e.Thickness = v); }
            if (k == Kind.Chart) { Part_(L.T("Rodzaj wykresu")); Pick(null, new[] { L.T("Linia z wypełnieniem"), L.T("Sama linia"), L.T("Słupki") }, e.Style, v => e.Style = v); if (e.Style < 2) SlideRow(L.T("Grubość linii"), 1, 8, e.Line, "px", v => e.Line = v); }
            if (k == Kind.Gauge) { Part_(L.T("Wygląd wskaźnika")); Pick(null, new[] { L.T("Łuk i wskazówka"), L.T("Podziałka i wskazówka"), L.T("Sam łuk") }, e.Style, v => e.Style = v); }
            if (k == Kind.Spectrum) { Part_(L.T("Wygląd widma")); Pick(null, new[] { L.T("Słupki"), L.T("Słupki od środka"), L.T("Fala"), L.T("Diody") }, e.Style, v => e.Style = v); if (e.Style == 2) SlideRow(L.T("Grubość linii"), 1, 8, e.Line, "px", v => e.Line = v); if (e.Style == 0 || e.Style == 3) Flip(L.T("Opadające szczyty"), e.Peaks, v => e.Peaks = v); }
            if (text || k == Kind.Calendar)
            {
                Part_(L.T("Pismo")); Label(L.T("Czcionka")); Row(U(32), Drop(e.Font, m => { foreach (var f in Fonts.Names) { var x = f; m.Item(f, () => Do(() => e.Font = x), e.Font == f); } })); SlideRow(L.T("Wielkość"), 9, 180, e.Size, "px", v => { e.Size = v; if (text && e.H < v * 1.05) e.H = (int)(v * 1.05); ShowPos(); }); if (text) Pick(L.T("Wyrównanie"), new[] { L.T("Lewo"), L.T("Środek"), L.T("Prawo") }, e.Align, v => e.Align = v);
            }
            if (k == Kind.Ring || k == Kind.Gauge) { Part_(L.T("Kształt")); SlideRow(L.T("Grubość"), 3, 40, e.Thickness, "px", v => e.Thickness = v); SlideRow(L.T("Rozpiętość łuku"), 60, 360, e.Sweep > 0 ? e.Sweep : k == Kind.Ring ? 270 : 180, "°", v => e.Sweep = v); SlideRow(L.T("Podział na części (0 = ciągły)"), 0, 60, e.Segments, "", v => e.Segments = v); }
            if (k == Kind.Bar) { Part_(L.T("Kształt")); SlideRow(L.T("Podział na części (0 = ciągły)"), 0, 60, e.Segments, "", v => e.Segments = v); }
            if (k != Kind.Picture)
            {
                Part_(L.T("Kolory"));
                if (k == Kind.Notify) { Colour(L.T("Kółko z liczbą"), e, "WarnColor"); if (e.Sender) { Colour(L.T("Napisy"), e, "Color"); Colour(L.T("Tło"), e, "Color2"); } }
                else
                {
                    Colour(k == Kind.WeatherIcon ? L.T("Chmura") : num || k == Kind.Spectrum ? L.T("Wypełnienie") : L.T("Kolor"), e, "Color"); if (!text && !(k == Kind.Panel && e.Style < 2)) Colour(k == Kind.WeatherIcon ? L.T("Słońce") : k == Kind.Chart ? L.T("Siatka") : k == Kind.Panel && e.Style < 4 ? L.T("Pasy") : k == Kind.Calendar || k == Kind.Clock ? L.T("Dodatkowy") : L.T("Tło"), e, "Color2");
                    if (k == Kind.Clock || k == Kind.Calendar) Colour(k == Kind.Clock ? L.T("Sekundnik") : L.T("Dziś i niedziele"), e, "WarnColor"); if (k == Kind.Gauge && e.Style < 2) Colour(L.T("Wskazówka"), e, "Needle"); if (k == Kind.Spectrum && e.Peaks && (e.Style == 0 || e.Style == 3)) Colour(L.T("Szczyty"), e, "MoveColor");
                    if (text || num || k == Kind.Spectrum || k == Kind.Panel && e.Style < 2) GradProps(e, num || k == Kind.Value && src != null && src.IsNumber, text || k == Kind.Panel || k == Kind.Spectrum || k == Kind.Chart);
                    if (k != Kind.Cover && k != Kind.WeatherIcon) Pick(L.T("Kolor z okładki utworu"), new[] { L.T("Nie"), L.T("Główny kolor okładki"), L.T("Drugi kolor okładki"), L.T("Ciemny kolor okładki") }, e.CoverTint, v => e.CoverTint = v);
                }
            }
            if (k == Kind.Panel || k == Kind.Picture || k == Kind.Cover || k == Kind.Bar || k == Kind.Spectrum && e.Style == 0 || k == Kind.Notify && e.Sender) Corners(e);
            if (k == Kind.Value) { Part_(L.T("Płytki pod cyframi")); Flip(L.T("Płytka pod każdą cyfrą"), e.Card != "", v => { e.Card = v ? "#2A2F36" : ""; Roles.SetLink(e, "Card", -1); if (v) { Roles.Use(T, e, "Card", Roles.Card); if (e.Radius == 0) e.Radius = 6; } }); if (e.Card != "") { Colour(L.T("Płytka"), e, "Card"); SlideRow(L.T("Zaokrąglenie"), 0, 40, e.Radius, "px", v => e.Radius = v); } }
            if (text) { Part_(L.T("Cień i obrys")); SlideRow(L.T("Cień"), 0, 12, e.Shadow, "px", v => e.Shadow = v); if (e.Shadow > 0) Colour(L.T("Kolor cienia"), e, "ShadowColor"); SlideRow(L.T("Obrys"), 0, 6, e.Outline, "px", v => e.Outline = v); if (e.Outline > 0) Colour(L.T("Kolor obrysu"), e, "OutlineColor"); }
            Part_(L.T("Przezroczystość")); SlideRow(L.T("Krycie elementu"), 5, 100, e.Opacity, "%", v => e.Opacity = v);
        }
        void Corners(Element e)
        {
            bool solid = e.Kind != Kind.Spectrum; Part_(L.T("Rogi")); bool round = !e.Cut && e.Radius >= Math.Min(e.W, e.H) / 2 && e.Radius > 0; int now = e.Cut ? 2 : round ? 3 : e.Radius > 0 ? 1 : 0;
            Pick(null, solid ? new[] { L.T("Proste"), L.T("Okrągłe"), L.T("Ścięte"), L.T("Koło") } : new[] { L.T("Proste"), L.T("Okrągłe") }, solid ? now : Math.Min(1, e.Radius), v => { e.Cut = v == 2; int old = e.Radius >= 1000 || e.Radius == 0 ? 12 : e.Radius; if (v == 0) e.Radius = 0; else if (v == 3) { e.Radius = 1000; if (e.Kind != Kind.Bar) { int s = Math.Min(e.W, e.H); e.X += (e.W - s) / 2; e.Y += (e.H - s) / 2; e.W = e.H = s; } } else e.Radius = Math.Min(old, Math.Max(4, Math.Min(e.W, e.H) / 2 - 1)); });
            if (e.Radius > 0 && e.Radius < 1000) SlideRow(e.Cut ? L.T("Wielkość ścięcia") : L.T("Zaokrąglenie"), 0, Math.Max(20, Math.Min(e.W, e.H) / 2), e.Radius, "px", v => e.Radius = v);
        }
        void GradProps(Element e, bool byValue, bool both)
        {
            var id = new List<int> { 0, 1 }; if (both) id.Add(3); if (byValue) id.Add(2); var nm = new[] { L.T("Jeden kolor"), both ? L.T("Przejście w poziomie") : L.T("Przejście na długości"), L.T("Zależnie od wartości"), L.T("Przejście w pionie") }; Pick(L.T("Przejście kolorów"), id.ToArray(), id.Select(i => nm[i]).ToArray(), e.Grad, v => e.Grad = v); if (e.Grad == 0 || !id.Contains(e.Grad)) return;
            Flip(L.T("Kolor w środku"), e.Color4 != "", v => e.Color4 = v ? Col.Hex(Col.Mix(Col.Parse(e.Color), Col.Parse(e.Color3), .5)) : ""); if (e.Color4 != "") Colour(L.T("Środek"), e, "Color4"); Colour(L.T("Koniec"), e, "Color3");
        }

        void OneMotion(Element e)
        {
            var k = e.Kind; var src = Sources.Get(e.Source); bool text = k == Kind.Text || k == Kind.Value; if (Motion.Level < 2) Note(L.T("Animacje są ograniczone w Ustawieniach, w zakładce Animacje."));
            if (k == Kind.Bar || k == Kind.Ring || k == Kind.Gauge) { Part_(L.T("Zmiana wartości")); SlideRow(L.T("Płynne dochodzenie do wartości"), 0, 2000, e.Smooth, "ms", v => e.Smooth = v); }
            if (k == Kind.Value) { bool num = src != null && src.IsNumber; Part_(L.T("Zmiana cyfr")); Pick(null, new[] { L.T("Od razu"), L.T("Przewijanie"), L.T("Klapki"), L.T("Przenikanie") }.Concat(num ? new[] { L.T("Płynne liczenie") } : new string[0]).ToArray(), e.Digits, v => e.Digits = v); if (e.Digits > 0) SlideRow(L.T("Czas zmiany"), 100, 1500, e.DigitMs, "ms", v => e.DigitMs = v); }
            if (k == Kind.Chart) { Part_(L.T("Wykres")); Flip(L.T("Przesuwaj wykres płynnie"), e.Scroll, v => e.Scroll = v); if (e.Scroll) Note(L.T("Zmienia cały wykres wiele razy na sekundę, więc na fabrycznym programie ekranu może szarpać.")); }
            if (text)
            {
                Part_(L.T("Efekt napisu")); Pick(null, new[] { L.T("Brak"), L.T("Neonowa poświata"), L.T("Rozszczepienie barw"), L.T("Zakłócenia"), L.T("Pisanie na maszynie"), L.T("Odszyfrowywanie") }, e.Fx, v => { var o = T.Glitchy.Find(x => x != e && !x.Solo); e.Fx = v; if (v == 3) { if (!e.Solo && o != null) e.Seconds = o.Seconds; else if (e.Seconds == 20) e.Seconds = 8; } });
                if (e.Fx > 3) { SlideRow(L.T("Czas na znak"), 20, 300, e.FxMs, "ms", v => e.FxMs = v); SlideRow(L.T("Powtarzaj co (0 = tylko nowy tekst)"), 0, 120, e.Repeat, L.T(" s"), v => e.Repeat = v); }
                if (e.Fx == 3) { SlideRow(L.T("Zakłócenia co"), 3, 60, e.Seconds, L.T(" s"), v => { e.Seconds = v; if (!e.Solo) foreach (var x in T.Glitchy) if (!x.Solo) x.Seconds = v; }); if (T.Glitchy.Count > 1) Flip(L.T("Razem z innymi elementami"), !e.Solo, v => { e.Solo = !v; var o = T.Glitchy.Find(x => x != e && !x.Solo); if (v && o != null) e.Seconds = o.Seconds; }); }
            }
            Part_(L.T("Ciągły ruch")); MovePick(new List<Element> { e }); Part_(L.T("Wejście elementu")); EnterPick(new List<Element> { e });
        }
        /// Rodzaje ruchu, które pasują do wszystkich podanych elementów.
        void MovePick(List<Element> l)
        {
            var id = new List<int> { 0, 4 }; if (l.All(e => e.Kind == Kind.Panel && e.Style > 1)) id.Add(1); if (l.All(e => e.Kind == Kind.Panel || e.Kind == Kind.Cover || e.Kind == Kind.Picture || e.Kind == Kind.Bar)) { id.Add(2); id.Add(3); } if (l.All(e => e.Kind == Kind.WeatherIcon)) id.Add(5); var nm = new[] { L.T("Bez ruchu"), L.T("Płynący wzór"), L.T("Biegnące światło"), L.T("Błysk"), L.T("Oddychanie"), L.T("Żywa pogoda") }; var f = l[0]; int cur = id.Contains(f.Move) ? f.Move : 0;
            Pick(null, id.ToArray(), id.Select(i => nm[i]).ToArray(), cur, v => { foreach (var e in l) { e.Move = v; if (v == 5) e.MoveMs = 4000; else if (v == 4) e.MoveSize = 60; else if (v == 2) e.MoveSize = 25; } }); if (cur == 0) return;
            SlideRow(L.T("Czas jednego cyklu"), 300, 15000, f.MoveMs, "ms", v => { foreach (var e in l) e.MoveMs = v; }); if (cur > 1 && cur < 5) SlideRow(cur == 2 ? L.T("Długość światła") : cur == 3 ? L.T("Szerokość błysku") : L.T("Siła"), 5, 100, f.MoveSize, "%", v => { foreach (var e in l) e.MoveSize = v; });
            if (cur < 4) Flip(L.T("W przeciwną stronę"), f.MoveBack, v => { foreach (var e in l) e.MoveBack = v; }, false); if (cur == 2 || cur == 3) Colour(L.T("Kolor światła"), l.Select(e => new KeyValuePair<Element, string>(e, "MoveColor")).ToArray());
        }
        void EnterPick(List<Element> l)
        {
            var f = l[0]; Pick(null, new[] { L.T("Jak w motywie") }.Concat(Ways).ToArray(), f.Enter, v => { foreach (var e in l) e.Enter = v; }, -1); if (f.Enter == 0 || f.Enter < 0 && T.Enter == 0) return; SlideRow(L.T("Dodatkowe opóźnienie"), 0, 3000, f.EnterDelay, "ms", v => { foreach (var e in l) e.EnterDelay = v; }); Row(U(32), new Btn(L.T("Pokaż wejście"), () => canvas.PlayIn()));
        }
        void CondPick(List<Element> l)
        {
            var f = l[0]; Pick(null, new[] { L.T("Zawsze"), L.T("Gdy odczyt jest wysoki"), L.T("Gdy odczyt jest niski"), L.T("Gdy gra muzyka"), L.T("Gdy nic nie gra"), L.T("Podczas gry"), L.T("Poza grą") }, f.Cond, v => { foreach (var e in l) e.Cond = v; });
            if (f.Cond == 1 || f.Cond == 2) { var s = Sources.Get(f.CondSource); Row(U(32), Drop(s == null ? L.T("Wybierz") : s.Name, m => { foreach (var g in Sources.All.Where(x => x.IsNumber).GroupBy(x => x.Group)) { var p = m.Item(g.Key, null); foreach (var x in g) { var q = x; m.Item(x.Name, () => Do(() => { foreach (var e in l) e.CondSource = q.Id; }), f.CondSource == x.Id, p); } } })); SlideRow(f.Cond == 1 ? L.T("Od wartości") : L.T("Poniżej wartości"), 0, (int)Math.Max(100, s == null ? 100 : s.Max), f.CondValue, s == null ? "" : s.Unit == "°" ? "°C" : s.Unit, v => { foreach (var e in l) e.CondValue = v; }); }
            if (f.Cond > 0) Note(L.T("Na podglądzie ukryty element jest przygaszony, na ekranie znika całkiem."));
        }

        void OnePlace(Element e)
        {
            Part_(L.T("Położenie i rozmiar")); nx = new NumField("X", e.X, -480, 480, v => Set("x", () => e.X = v)); ny = new NumField("Y", e.Y, -480, 480, v => Set("y", () => e.Y = v)); nw = new NumField(L.T("Szer."), e.W, 1, 960, v => Set("w", () => e.W = v)); nh = new NumField(L.T("Wys."), e.H, 1, 960, v => Set("h", () => e.H = v)); Row(U(32), nx, ny); Row(U(32), nw, nh); AlignRows(false); Note(L.T("Alt przy przeciąganiu kropki zachowuje proporcje. Ctrl i kliknięcie zaznacza kilka elementów."));
            Part_(L.T("Kiedy widać")); CondPick(new List<Element> { e }); Flip(L.T("Ukryj na ekranie"), e.Hidden, v => e.Hidden = v, false); Orders(); Part_(L.T("Element")); Label(L.T("Nazwa na liście")); Row(U(32), new Field(e.Name, s => Set("nm", () => e.Name = s.Trim()))); Flip(L.T("Zablokuj położenie"), e.Locked, v => e.Locked = v, false);
            if (e.Group != 0) Row(U(32), new Btn(L.T("Cały klocek"), () => { canvas.Sel = e; BuildProps(); canvas.Invalidate(); canvas.Focus(); }), new Btn(L.T("Wyjmij z klocka"), Split)); Row(U(32), new Btn(L.T("Powiel"), Clone), new Btn(L.T("Usuń"), Delete));
        }
        void ShowPos() { var s = canvas.Sel; if (s == null || nx == null) return; nx.Show(s.X); ny.Show(s.Y); nw.Show(s.W); nh.Show(s.H); }
        void Orders() { Part_(L.T("Warstwa")); Row(U(32), new Btn(L.T("Wyżej"), () => Shift(1)), new Btn(L.T("Niżej"), () => Shift(-1))); Row(U(32), new Btn(L.T("Na wierzch"), () => Order(true)), new Btn(L.T("Pod spód"), () => Order(false))); }
        /// Przesuwa zaznaczenie o jedną warstwę.
        void Shift(int d)
        {
            var p = Picks; if (p.Count == 0) return; int at = d > 0 ? T.Items.IndexOf(p[p.Count - 1]) + 1 : T.Items.IndexOf(p[0]) - 1; if (at < 0 || at >= T.Items.Count) return; var next = T.Items[at]; Snapshot(null); T.Items.RemoveAll(p.Contains); int i = T.Items.IndexOf(next); T.Items.InsertRange(d > 0 ? i + 1 : i, p); Changed();
        }

        // ---------- kilka elementów ----------

        void ManyLook()
        {
            var l = Picks; var text = l.Where(e => e.Kind == Kind.Text || e.Kind == Kind.Value || e.Kind == Kind.Calendar).ToList(); if (l.Count == 0) return;
            Part_(L.T("Kolory")); Note(L.T("Kolory użyte w zaznaczeniu. Zmiana obejmie wszystkie miejsca, w których dany kolor występuje.")); var groups = Roles.Fields(l).Where(p => Roles.Get(p.Key, p.Value) != "").GroupBy(p => (Col.Parse(Roles.Get(p.Key, p.Value)).ToArgb() & 0xFFFFFF)).OrderByDescending(g => g.Count()).Take(8).ToList();
            foreach (var g in groups) { var at = g.ToArray(); var kinds = at.Select(p => p.Value == "WarnColor" ? L.T("Ostrzeżenie") : p.Value == "Needle" ? L.T("Wskazówka") : p.Value == "Color2" ? KindTitle(p.Key) + " (" + L.T("tło") + ")" : KindTitle(p.Key)).Distinct().ToList(); Colour(kinds[0] + (kinds.Count > 1 ? " +" + (kinds.Count - 1) : ""), at); }
            if (text.Count > 0) { Part_(L.T("Pismo")); Label(L.T("Czcionka")); var fs = text.Select(e => e.Font).Distinct().ToList(); Row(U(32), Drop(fs.Count == 1 ? fs[0] : L.T("Różne"), m => { foreach (var f in Fonts.Names) { var x = f; m.Item(f, () => Do(() => { foreach (var e in text) e.Font = x; }), fs.Count == 1 && fs[0] == f); } })); Row(U(32), new Btn(L.T("Mniejsze napisy"), () => Do(() => { foreach (var e in text) e.Size = Math.Max(9, (int)Math.Round(e.Size * .92)); })), new Btn(L.T("Większe napisy"), () => Do(() => { foreach (var e in text) { e.Size = Math.Min(180, Math.Max(e.Size + 1, (int)Math.Round(e.Size * 1.08))); } }))); }
            Part_(L.T("Przezroczystość")); SlideRow(L.T("Krycie elementów"), 5, 100, l[0].Opacity, "%", v => { foreach (var e in l) e.Opacity = v; });
        }
        static readonly string[][] Devs = { new[] { "cpu.load", "cpu.temp", "cpu.clock", "cpu.power", "cpu.fan" }, new[] { "gpu.load", "gpu.temp", "gpu.clock", "gpu.power", "gpu.fan" }, new[] { "ram.load", "ram.used", null, null, null } };
        static readonly string[][] DevNames = { new[] { "CPU", "cpu", "Procesor" }, new[] { "GPU", "gpu", "Karta graficzna" }, new[] { "RAM", "ram", "RAM" } };
        void ManySource()
        {
            var l = Picks.Where(e => e.Kind == Kind.Value || Num(e.Kind)).ToList(); if (l.Count == 0) { Note(L.T("W zaznaczeniu nie ma żadnych odczytów.")); return; }
            int dev = -1; for (int i = 0; i < 3 && dev < 0; i++) if (l.Any(e => e.Source == Devs[i][0])) dev = i; bool mixed = Enumerable.Range(0, 3).Count(i => l.Any(e => e.Source == Devs[i][0])) > 1;
            if (dev >= 0 && !mixed) { Part_(L.T("Podzespół")); Pick(null, new[] { L.T("Procesor"), L.T("Karta"), "RAM" }, dev, v => Swap(Picks, dev, v)); Note(L.T("Zmienia wszystkie odczyty i podpis naraz.")); }
            Part_(L.T("Odczyty")); foreach (var g in l.GroupBy(e => e.Source).ToList()) { var es = g.ToList(); var s = Sources.Get(g.Key); bool only = es.Any(e => Num(e.Kind)); Row(U(32), Drop(s == null ? L.T("Wybierz") : s.Name, m => { foreach (var q in Sources.All.Where(x => !only || x.IsNumber).GroupBy(x => x.Group)) { var p = m.Item(q.Key, null); foreach (var x in q) { var y = x; m.Item(x.Name, () => Do(() => { foreach (var e in es) e.Source = y.Id; }), x.Id == g.Key, p); } } })); }
        }
        public static void Swap(List<Element> l, int from, int to)
        {
            foreach (var e in l)
            {
                int i = Array.IndexOf(Devs[from], e.Source); if (i >= 0 && Devs[to][i] != null) { if (e.Source == "ram.used" || Devs[to][i] == "ram.used") e.Warn = 0; e.Source = Devs[to][i]; } if (e.Kind != Kind.Text) continue; string t = e.Text;
                int k = Array.IndexOf(DevNames[from], t); if (k < 0 && from == 1 && t == "Karta") k = 2; if (k >= 0) e.Text = DevNames[to][k]; else { string shown = e.Shown; for (int n = 0; n < 3; n++) if (shown == L.T(DevNames[from][n])) { e.Text = DevNames[to][n]; e.Own = false; break; } }
            }
        }
        void ManyMotion() { var l = Picks; if (l.Count == 0) return; Part_(L.T("Ciągły ruch")); MovePick(l); Part_(L.T("Wejście elementów")); EnterPick(l); }
        void ManyPlace()
        {
            var p = Picks; bool one = !CanGroup; Part_(L.T("Klocek")); if (one) Row(U(32), new Btn(L.T("Rozdziel na elementy"), Split)); else Row(U(32), new Btn(L.T("Połącz w klocek"), Join) { Primary = true }); Row(U(32), new Btn(L.T("Zapisz jako klocek…"), SavePart)); Note(one ? L.T("Dwuklik na podglądzie wybiera jeden element z klocka.") : L.T("Klocek przesuwa się i skaluje w całości. Zapisany dodasz potem do każdego motywu."));
            Part_(L.T("Kiedy widać")); CondPick(p); AlignRows(true); Orders(); Part_(L.T("Elementy")); for (int i = p.Count - 1; i >= 0; i--) { var x = p[i]; Row(U(28), new Layer(x, KindName(x), () => Solo(x), () => Set(null, () => x.Hidden = !x.Hidden), () => Set(null, () => x.Locked = !x.Locked))); py -= U(7); } py += U(10); Row(U(32), new Btn(L.T("Powiel"), Clone), new Btn(L.T("Usuń"), Delete));
        }

        // ---------- klocki i kreator ----------

        void SavePart()
        {
            var p = Picks; if (p.Count == 0) return; string name = Ask(L.T("Nazwa klocka"), p.Count == 1 ? KindName(p[0]) : L.T("Mój klocek")); if (name == null) return; var b = Arrange.Around(p); var t = new Theme { Id = Store.NewId(), Name = name, Ink = T.Ink, Back = T.Back, Items = p.Select(e => { var c = e.Copy(); c.X -= b.X; c.Y -= b.Y; c.Locked = false; return c; }).ToList() }; Store.SavePart(t); Say(L.T("Zapisano. Klocek znajdziesz w Gotowych klockach, w dziale Moje klocki."));
        }
        void AddPart() { Flush(); using (var f = new PartsForm(T)) { if (f.ShowDialog(this) != DialogResult.OK || f.Chosen == null) return; Snapshot(null); var l = f.Chosen.Into(T); canvas.Sels.Clear(); if (!f.Chosen.Scenery) canvas.Sels.AddRange(l); if (l.Count > 1) tabMany = 1; Changed(); BuildProps(); canvas.Focus(); } }
        void Wizard() { using (var f = new WizardForm()) if (f.ShowDialog(this) == DialogResult.OK && f.Result != null) AddTheme(f.Result); }
        /// Krótkie pytanie o nazwę.
        string Ask(string title, string now)
        {
            using (var f = new Form { Text = title, Icon = App.AppIcon(), BackColor = Ui.Side, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false, AutoScaleMode = AutoScaleMode.None, ClientSize = new Size(U(360), U(112)) })
            { Ui.DarkTitle(f); var b = new Field(now, null); b.SetBounds(U(18), U(18), U(324), U(34)); f.Controls.Add(b); var ok = new Btn(L.T("Zapisz"), () => f.DialogResult = DialogResult.OK) { Primary = true }; ok.SetBounds(U(222), U(64), U(120), U(34)); f.Controls.Add(ok); b.Box.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; f.DialogResult = DialogResult.OK; } if (e.KeyCode == Keys.Escape) f.DialogResult = DialogResult.Cancel; }; f.Shown += (s, e) => { b.Box.Focus(); b.Box.SelectAll(); }; string r = f.ShowDialog(this) == DialogResult.OK ? b.Box.Text.Trim() : ""; return r == "" ? null : r; }
        }

        void NotifyProps(Element e)
        {
            bool other = e.Source != "messenger" && e.Source != "slack" && e.Source != "discord"; Part_(L.T("Aplikacja"));
            Row(U(32), Drop(other ? L.T("Inna aplikacja") : Alerts.Label(e.Source), m => { foreach (var v in new[] { "messenger", "slack", "discord", "" }) { var x = v; m.Item(x == "" ? L.T("Inna aplikacja") : Alerts.Label(x), () => { Set(null, () => e.Source = x); BuildProps(); }, x == "" ? other : e.Source == x); } }));
            if (other) { Label(L.T("Nazwa z powiadomień, np. WhatsApp")); Row(U(32), new Field(e.Source, s => Set("app", () => e.Source = s.Trim()))); }
            var how = new[] { L.T("Zawsze"), L.T("Gdy są nieprzeczytane"), L.T("Tylko przez chwilę") }; Part_(L.T("Kiedy pokazywać"));
            Row(U(32), Drop(how[Math.Max(0, Math.Min(2, e.Show))], m => { for (int i = 0; i < 3; i++) { int v = i; m.Item(how[i], () => { Set(null, () => e.Show = v); BuildProps(); }, e.Show == v); } }));
            if (e.Show == 2) SlideRow(L.T("Znika po"), 2, 30, e.Seconds, L.T(" s"), v => e.Seconds = v);
            Row(U(30), new Toggle(L.T("Pokaż nadawcę"), e.Sender, v => { Set(null, () => { e.Sender = v; if (v && e.W < e.H * 2) { e.W = Math.Min(T.Width, e.H * 7 / 2); e.X = Math.Max(0, Math.Min(e.X, T.Width - e.W)); } else if (!v) e.W = e.H; }); BuildProps(); }));
            Part_(L.T("Ikona")); Row(U(32), new Btn(e.Path == "" ? L.T("Własny obrazek") : Path.GetFileName(e.Path), () => PickImage(p => { Set(null, () => e.Path = p); BuildProps(); }, false)), new Btn(L.T("Domyślna"), () => { Set(null, () => e.Path = ""); BuildProps(); }) { Enabled = e.Path != "" });
            Note(L.T("Liczy wiadomości, które przyszły, odkąd ostatnio otwierałeś aplikację."));
            Row(U(32), new Btn(L.T("Pokaż próbną wiadomość"), () => { app.Data.Alerts.Test(e.Source); app.Edited(); canvas.Invalidate(); }));
            Row(U(32), new Btn(L.T("Nie działa? Sprawdź, co widzę"), () => { using (var f = new AlertsForm(app, e.Source)) f.ShowDialog(this); }));
            if (app.Data.Alerts.Problem != null) { Note(L.T(app.Data.Alerts.Problem) + L.T(" Włącz dostęp aplikacji do powiadomień.")); Row(U(32), new Btn(L.T("Otwórz ustawienia Windows"), () => { try { Process.Start("ms-settings:privacy-notifications"); } catch (Exception x) { Log.Add(x); } })); }
            if (e.Source == "messenger") Note(L.T("Messenger działa dziś przez przeglądarkę, więc włącz powiadomienia dla messenger.com albo facebook.com, nie dla obu naraz."));
        }
    }
}
