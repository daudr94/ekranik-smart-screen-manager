using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Auxel
{
    /// Nagłówek folderu na liście motywów. Zestaw otwiera się kliknięciem, zwykły folder zwija; strzałka zwija każdy.
    public class SetHead : Ctl
    {
        public readonly ThemeSet Set; readonly App app; readonly Action open, fold; readonly string name; readonly int count; readonly bool closed;
        public SetHead(App a, ThemeSet s, string title, int n, bool isClosed, int w, Action onOpen, Action onFold) { app = a; Set = s; name = title; count = n; closed = isClosed; open = onOpen; fold = onFold; Width = w; Height = Ui.U(48); Cursor = Cursors.Hand; }
        protected override void OnMouseClick(MouseEventArgs e) { base.OnMouseClick(e); if (e.Button != MouseButtons.Left) return; if (open == null || e.X > Width - Ui.U(30)) fold(); else open(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Ui.Quality(g); bool on = Set != null && app.Auto == Set; Ui.Box(g, new RectangleF(0, 0, Width, Height), Ui.U(7), Over ? Ui.Hover : Ui.Field);
            float x = Ui.U(10), y = Ui.U(12), w = Ui.U(18), tw = Width - Ui.U(68); var c = on ? Ui.Good : Ui.Dim; string sub = on ? app.AutoState : Set != null ? L.T("Automatyka wyłączona") : L.T("Motywów: ") + count;
            Ui.Box(g, new RectangleF(x, y, w * .5f, Ui.U(6)), Ui.U(2), c); Ui.Box(g, new RectangleF(x, y + Ui.U(3), w, Ui.U(11)), Ui.U(2), c);
            Ui.Text(g, Renderer.Fit(g, name, Ui.F(15, true), tw), Ui.F(15, true), Ui.Ink, new RectangleF(Ui.U(36), Ui.U(5), tw + 4, Ui.U(20))); Ui.Text(g, Renderer.Fit(g, sub, Ui.F(13), tw), Ui.F(13), c, new RectangleF(Ui.U(36), Ui.U(24), tw + 4, Ui.U(18)));
            using (var p = new Pen(Ui.Dim, Ui.U(1) + .5f)) { float ax = Width - Ui.U(16), ay = Height / 2f, d = Ui.U(4); g.DrawLines(p, closed ? new[] { new PointF(ax - d / 2, ay - d), new PointF(ax + d / 2, ay), new PointF(ax - d / 2, ay + d) } : new[] { new PointF(ax - d, ay - d / 2), new PointF(ax, ay + d / 2), new PointF(ax + d, ay - d / 2) }); }
        }
    }

    /// Warunek na liście: pole z lewej włącza go i wyłącza, reszta otwiera ustawienia, a zielona kropka mówi, że jest teraz spełniony.
    public class RuleChip : Ctl
    {
        public readonly Rule Rule; public bool Lit; readonly Action edit, flip; bool overBox;
        int Zone { get { return Ui.U(34); } }
        public RuleChip(Rule r, int max, Action onEdit, Action onFlip)
        {
            Rule = r; edit = onEdit; flip = onFlip; Text = r.Text(); Height = Ui.U(32); Width = Math.Min(max, Zone + Ui.TextW(Text, Ui.F(15)) + Ui.U(48)); Cursor = Cursors.Hand; SetStyle(ControlStyles.Selectable, true); TabStop = true;
        }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); bool b = e.X < Zone; if (b != overBox) { overBox = b; Invalidate(); } }
        protected override void OnMouseClick(MouseEventArgs e) { base.OnMouseClick(e); if (e.Button != MouseButtons.Left) return; if (e.X < Zone) flip(); else edit(); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space) flip(); else if (e.KeyCode == Keys.Enter) edit(); base.OnKeyDown(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Ui.Quality(g); Ui.Box(g, new RectangleF(0, 0, Width, Height), Ui.U(6), Over && !overBox ? Ui.Hover : Ui.Field); float s = Ui.U(17), x = Ui.U(10), y = (Height - s) / 2f;
            bool on = !Rule.Off;
            if (on) { Ui.Box(g, new RectangleF(x, y, s, s), Ui.U(4), Ui.Acc); using (var p = new Pen(Ui.AccInk, Ui.U(2))) g.DrawLines(p, new[] { new PointF(x + s * .24f, y + s * .52f), new PointF(x + s * .43f, y + s * .7f), new PointF(x + s * .77f, y + s * .32f) }); }
            else using (var r = Renderer.Round(new RectangleF(x + 1, y + 1, s - 2, s - 2), Ui.U(4))) using (var p = new Pen(Over && overBox ? Ui.Ink : Ui.Dim, Ui.U(1) + .5f)) g.DrawPath(p, r);
            float right = Width - Ui.U(26); Ui.Text(g, Renderer.Fit(g, Text, Ui.F(15), right - Zone), Ui.F(15), on ? Ui.Ink : Ui.Dim, new RectangleF(Zone, 0, right - Zone + 4, Height));
            float cx = Width - Ui.U(15), d = Ui.U(9); if (on && Lit) using (var b = new SolidBrush(Ui.Good)) g.FillEllipse(b, cx - d / 2, Height / 2f - d / 2, d, d); else using (var p = new Pen(Color.FromArgb(on ? 255 : 90, Ui.Dim), 1)) g.DrawEllipse(p, cx - d / 2 + .5f, Height / 2f - d / 2 + .5f, d - 1, d - 1);
            FocusRing(g, Ui.U(6));
        }
    }

    /// Mała miniatura motywu.
    public class Mini : Ctl
    {
        Bitmap pic; public Mini(Theme t, int w, int h)
        {
            Size = new Size(w, h); if (t == null) return;
            lock (Auxel.Renderer.Gdi)
            {
                using (var b = new Bitmap(t.Width, t.Height))
                {
                    using (var r = new Renderer { Still = true }) using (var g = Graphics.FromImage(b)) r.Draw(g, t, MainForm.Demo);
                    float k = Math.Min((float)w / t.Width, (float)h / t.Height); int pw = (int)(t.Width * k), ph = (int)(t.Height * k); pic = new Bitmap(pw, ph);
                    using (var g = Graphics.FromImage(pic)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.DrawImage(b, new Rectangle(0, 0, pw, ph)); }
                }
            }
        }
        protected override void Dispose(bool d) { if (d && pic != null) { pic.Dispose(); pic = null; } base.Dispose(d); }
        protected override void OnPaint(PaintEventArgs e) { if (pic != null) e.Graphics.DrawImage(pic, (Width - pic.Width) / 2, (Height - pic.Height) / 2, pic.Width, pic.Height); }
    }

    /// Okno zestawu: lista motywów sprawdzana od góry i warunki, kiedy je pokazać.
    public class SetForm : Form
    {
        readonly App app; readonly ThemeSet set; readonly Timer tm = new Timer { Interval = 500 }; Lbl now; readonly List<RuleChip> lights = new List<RuleChip>(); readonly Panel body; public bool Removed, Twin, Reset;
        static int U(int v) { return Ui.U(v); }
        const int W = 640;
        // ---------- pokaz: po kolei każdy motyw zestawu, z powodem, dla którego by się pojawił ----------
        readonly Timer walk = new Timer { Interval = 5000 }; Btn show; int step = -1;
        List<KeyValuePair<Theme, Case>> Stops() { return set.All.SelectMany(c => c.Themes.Select(id => new KeyValuePair<Theme, Case>(Find(id), c))).Where(p => p.Key != null && (p.Value == set.Rest || p.Value.Live.Count > 0)).ToList(); }
        void Tour() { if (step >= 0) { Stop(); return; } step = 0; show.Text = L.T("Zatrzymaj"); walk.Start(); Now(); }
        void Stop() { step = -1; walk.Stop(); show.Text = L.T("Pokaz"); app.Tour(null); Live(); }
        void Step() { step++; if (step >= Stops().Count) Stop(); else Now(); }
        void Now()
        {
            var all = Stops(); if (step >= all.Count) { Stop(); return; } var p = all[step]; app.Tour(p.Key);
            string why = p.Value == set.Rest ? L.T("W pozostałych przypadkach") : string.Join(p.Value.Any ? L.T(" lub ") : " + ", p.Value.Live.Select(r => r.Text()).ToArray());
            now.Tint = Ui.Acc; now.Text = L.T("Pokaz ") + (step + 1) + "/" + all.Count + ": " + p.Key.Title + "  ·  " + why;
        }
        public SetForm(App a, ThemeSet s)
        {
            app = a; set = s; Text = L.T("Zestaw motywów"); Icon = App.AppIcon(); BackColor = Ui.Side; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false; AutoScaleMode = AutoScaleMode.None; Ui.DarkTitle(this); KeyPreview = true; KeyDown += (q, e) => { if (e.KeyCode == Keys.Escape) { e.Handled = true; Close(); } };
            int h = Math.Min(U(680), Screen.FromPoint(Cursor.Position).WorkingArea.Height - U(60)), x = U(22), w = U(W); ClientSize = new Size(w + 2 * x, h);
            var name = new Field(set.Title, v => { set.Name = v; app.SetsChanged(); }) { Bounds = new Rectangle(x, U(18), U(330), U(32)) }; Controls.Add(name);
            Toggle au = null; au = new Toggle(L.T("Przełączaj automatycznie"), app.Auto == set, v => { app.SetAuto(v ? set : null); }) { Bounds = new Rectangle(x + w - U(260), U(19), U(260), U(30)) }; Controls.Add(au);
            now = new Lbl("", 15) { Tint = Ui.Good, Bounds = new Rectangle(x, U(58), w, U(24)) }; Controls.Add(now);
            body = new Panel { BackColor = Ui.Side, AutoScroll = true, Bounds = new Rectangle(x, U(88), w + U(18), h - U(88) - U(60)) }; Ui.DarkScroll(body); Controls.Add(body);
            Btn add = null; add = new Btn(L.T("Dodaj motyw z warunkiem"), () => Pick(add, t => { set.Cases.Add(new Case { Themes = { app.CopyInto(set, t).Id } }); Changed(); })) { Bounds = new Rectangle(x, h - U(48), U(200), U(34)) }; Controls.Add(add);
            show = new Btn(L.T("Pokaz"), Tour) { Bounds = new Rectangle(x + U(206), h - U(48), U(84), U(34)) }; Controls.Add(show);
            Controls.Add(new Btn(L.T("Powiel"), () => { Twin = true; Close(); }) { Bounds = new Rectangle(x + U(296), h - U(48), U(88), U(34)) });
            if (set.IsTemplate) Controls.Add(new Btn(L.T("Przywróć wzór"), () => { if (MessageBox.Show(this, L.T("Przywrócić wzór? Zmiany w nim przepadną."), "Auxel", MessageBoxButtons.OKCancel) != DialogResult.OK) return; Reset = true; Close(); }) { Quiet = true, Bounds = new Rectangle(x + U(388), h - U(48), U(126), U(34)) });
            else Controls.Add(new Btn(L.T("Usuń zestaw"), () => { if (!app.AskDrop(this, set)) return; Removed = true; Close(); }) { Quiet = true, Bounds = new Rectangle(x + U(388), h - U(48), U(126), U(34)) });
            Controls.Add(new Btn(L.T("Gotowe"), Close) { Primary = true, Bounds = new Rectangle(x + w - U(120), h - U(48), U(120), U(34)) });
            app.Inspect(set, true); tm.Tick += (s2, e) => Live(); tm.Start(); walk.Tick += (s2, e) => Step(); FormClosed += (s2, e) => { tm.Dispose(); walk.Dispose(); app.Tour(null); app.Inspect(set, false); }; Build(); Live();
        }
        void Changed() { app.Tidy(set); app.SetsChanged(); BeginInvoke((Action)Build); }
        void Pick(Control under, Action<Theme> got) { var m = new DarkMenu(); Choices(m, null, null, got); m.Under(under); }
        /// Najpierw motywy tego zestawu, potem domyślne i własne. Te spoza zestawu trafiają do niego jako kopie.
        void Choices(DarkMenu m, ToolStripMenuItem at, string current, Action<Theme> got)
        {
            foreach (var t in app.InFolder(set.Id)) { var x = t; m.Item(t.Title, () => got(x), t.Id == current, at); }
            var a = m.Item(L.T("Kopia domyślnego"), null, false, at); foreach (var t in app.InFolder(null)) { var x = t; m.Item(t.Title, () => got(x), false, a); }
            var mine = app.InFolder(""); if (mine.Count > 0) { var b = m.Item(L.T("Kopia z Moich motywów"), null, false, at); foreach (var t in mine) { var x = t; m.Item(t.Title, () => got(x), false, b); } }
        }
        Theme Find(string id) { return app.Themes.FirstOrDefault(t => t.Id == id); }

        void Live()
        {
            var f = app.Facts; if (f == null) return; foreach (var l in lights) { bool c = l.Rule.Now(f, false); if (l.Lit != c) { l.Lit = c; l.Invalidate(); } }
            if (step >= 0) return;
            var best = set.Cases.FirstOrDefault(c => c.Live.Count > 0 && c.Themes.Any(t => Find(t) != null) && (c.Any ? c.Live.Any(r => r.Now(f, false)) : c.Live.All(r => r.Now(f, false))));
            var pick = best ?? set.Rest; var th = pick.Themes.Select(Find).Where(t => t != null).ToList(); string s = th.Count == 0 ? L.T("Teraz nic nie pasuje, więc motyw się nie zmieni.") : L.T("Teraz pasuje: ") + string.Join(", ", th.Select(t => t.Title).ToArray());
            if (now.Text != s) { now.Text = s; now.Tint = th.Count == 0 ? Ui.Bad : Ui.Good; }
        }

        void Build()
        {
            if (IsDisposed) return; int at = -body.AutoScrollPosition.Y; body.SuspendLayout(); body.AutoScrollPosition = Point.Empty; var old = body.Controls.Cast<Control>().ToArray(); body.Controls.Clear(); lights.Clear(); int y = 0;
            if (set.IsTemplate) { var l = new Lbl(L.T("To wzór, który zawsze tu jest. Pokaz przejdzie po kolei przez wszystkie motywy. Powiel zrobi z niego Twój własny zestaw."), 14) { Wrap = true, Tint = Ui.Ink }; int h = l.Fit(U(W)); l.Bounds = new Rectangle(0, y, U(W), h); body.Controls.Add(l); y += h + U(10); }
            for (int i = 0; i < set.Cases.Count; i++) y = One(set.Cases[i], i, y); y = One(set.Rest, -1, y);
            var used = set.All.SelectMany(c => c.Themes).Select(Find).Where(t => t != null).ToList();
            if (used.Any(t => t.Portrait) && used.Any(t => !t.Portrait)) { var l = new Lbl(L.T("Uwaga: w zestawie są motywy poziome i pionowe. Ekran stoi w jednej pozycji, więc część będzie obrócona."), 14) { Wrap = true, Tint = Ui.Bad }; int h = l.Fit(U(W)); l.Bounds = new Rectangle(0, y, U(W), h); body.Controls.Add(l); y += h + U(8); }
            if (set.Cases.Any(c => c.Rules.Count > 0)) { body.Controls.Add(new Lbl(L.T("Pole z lewej włącza warunek, kliknięcie nazwy otwiera ustawienia. Zielona kropka: teraz spełniony."), 14) { Wrap = true, Bounds = new Rectangle(0, y + U(4), U(W), U(38)) }); y += U(44); }
            var ends = new Lbl(L.T("Start i koniec tego zestawu"), 16, true) { Tint = Ui.Ink, Bounds = new Rectangle(0, y + U(8), U(W), U(24)) }; body.Controls.Add(ends); y += U(38);
            foreach (bool b in new[] { false, true })
            {
                bool bye = b; int x = bye ? U(W / 2 + 6) : 0; body.Controls.Add(new Lbl(bye ? L.T("Na koniec") : L.T("Na start"), 14) { Bounds = new Rectangle(x, y, U(W / 2 - 6), U(20)) }); Btn d = null; string auto = L.T("Domyślnie"); d = new Btn(app.GreetName(app.LinkOf(App.KeyOf(set.Id), bye), auto), () => { var m = new DarkMenu(); app.GreetMenu(m, null, bye, app.LinkOf(App.KeyOf(set.Id), bye), "", auto, id => { app.SetLink(App.KeyOf(set.Id), bye, id); BeginInvoke((Action)Build); }); m.Under(d); }) { Left = true, Arrow = true, Bounds = new Rectangle(x, y + U(22), U(W / 2 - 6), U(34)) }; body.Controls.Add(d);
            }
            y += U(66); body.ResumeLayout(); body.AutoScrollPosition = new Point(0, at); foreach (var o in old) o.Dispose(); Live();
        }
        static string Span(int s) { return s < 60 ? s + L.T(" s") : s / 60 + " min" + (s % 60 == 0 ? "" : " " + s % 60 + L.T(" s")); }
        int One(Case c, int i, int y)
        {
            bool rest = i < 0; body.Controls.Add(new Ctl { BackColor = Ui.Line, Bounds = new Rectangle(0, y, U(W), 1) }); y += U(12); int top = y;
            if (!rest) body.Controls.Add(new Lbl((i + 1).ToString(), 15) { Al = StringAlignment.Center, Bounds = new Rectangle(0, y + U(18), U(20), U(20)) });
            var th = c.Themes.Select(Find).Where(t => t != null).ToList(); int mw = U(84), mh = U(56);
            for (int k = 0; k < Math.Min(2, th.Count); k++) body.Controls.Add(new Mini(th[k], mw, mh) { Location = new Point(U(26) + k * (mw + U(6)), y) });
            int rx = U(212), rw = U(W) - rx - (rest ? 0 : U(100)); var f = new FlowLayoutPanel { BackColor = Ui.Side, WrapContents = true, Margin = Padding.Empty };
            Action<Control> put = q => { q.Margin = new Padding(0, 0, U(6), U(6)); f.Controls.Add(q); }; Action brk = () => { if (f.Controls.Count > 0) f.SetFlowBreak(f.Controls[f.Controls.Count - 1], true); };
            if (rest) { put(new Lbl(L.T("W pozostałych przypadkach"), 15, true) { Tint = Ui.Ink, Size = new Size(rw - U(8), U(22)) }); brk(); }
            foreach (var id in c.Themes.ToList())
            {
                var t = Find(id); if (t == null) continue; string q = id; Btn b = null;
                b = new Btn(t.Title, () => { var m = new DarkMenu(); var sub = m.Item(L.T("Zmień na"), null); Choices(m, sub, q, z => { if (z.Id != q && c.Themes.Contains(z.Id)) return; c.Themes[c.Themes.IndexOf(q)] = app.CopyInto(set, z).Id; Changed(); }); if (c.Themes.Count > 1 || rest) m.Item(L.T("Usuń"), () => { c.Themes.Remove(q); Changed(); }); m.Under(b); }) { Arrow = true, Left = true }; b.Width = Math.Min(rw - U(8), b.Width + U(18)); put(b);
            }
            Btn more = null; more = new Btn(L.T("+ Motyw"), () => Pick(more, t => { if (!c.Themes.Contains(t.Id)) c.Themes.Add(app.CopyInto(set, t).Id); Changed(); })) { Quiet = true }; put(more); brk();
            if (th.Count > 1)
            {
                Func<string> say = () => L.T("Na zmianę co ") + Span(c.Every); var l = new Lbl(say(), 14) { Size = new Size(U(170), U(26)) };
                put(l); put(new Slider(3, 120, Math.Max(3, c.Every / 5), v => { c.Every = v * 5; l.Text = say(); }) { Width = rw - U(190), Done = v => app.SetsChanged() }); brk();
            }
            if (!rest)
            {
                foreach (var r in c.Rules) { var rr = r; var b = new RuleChip(r, rw - U(8), () => Edit(c, rr), () => { rr.Off = !rr.Off; Changed(); }); put(b); lights.Add(b); }
                Btn plus = null; plus = new Btn(L.T("+ Warunek"), () =>
                {
                    var m = new DarkMenu(); foreach (When k in Enum.GetValues(typeof(When))) { var kk = k; m.Item(RuleForm.KindName(k), () => { var r = Rule.New(kk); c.Rules.Add(r); if (kk == When.Music || kk == When.Game) Changed(); else Edit(c, r); }); } m.Under(plus);
                }) { Quiet = c.Live.Count > 0, Primary = c.Live.Count == 0 }; put(plus);
                if (c.Live.Count > 1) put(new Btn(c.Any ? L.T("wystarczy dowolny") : L.T("wymagane wszystkie"), () => { c.Any = !c.Any; Changed(); }) { Quiet = true });
                if (c.Live.Count == 0) { brk(); put(new Lbl(L.T("Bez włączonego warunku ten motyw się nie pokaże."), 14) { Tint = Ui.Bad, Size = new Size(rw - U(8), U(20)) }); }
            }
            int fh = f.GetPreferredSize(new Size(rw, 0)).Height; f.Bounds = new Rectangle(rx, y, rw, fh); body.Controls.Add(f);
            if (!rest)
            {
                int bx = U(W) - U(96); Action<int> move = d => { set.Cases.Remove(c); set.Cases.Insert(i + d, c); Changed(); };
                body.Controls.Add(new Btn("↑", () => move(-1)) { Quiet = true, Enabled = i > 0, Bounds = new Rectangle(bx, y, U(30), U(30)) }); body.Controls.Add(new Btn("↓", () => move(1)) { Quiet = true, Enabled = i < set.Cases.Count - 1, Bounds = new Rectangle(bx + U(32), y, U(30), U(30)) });
                body.Controls.Add(new Btn("×", () => { set.Cases.Remove(c); Changed(); }) { Quiet = true, Bounds = new Rectangle(bx + U(64), y, U(30), U(30)) });
            }
            return Math.Max(top + mh, y + fh) + U(10);
        }
        void Edit(Case c, Rule r) { using (var f = new RuleForm(app, r)) { f.ShowDialog(this); if (f.Removed) c.Rules.Remove(r); } Changed(); }
    }

    public class RuleForm : Form
    {
        readonly App app; readonly Rule r; public bool Removed; readonly Timer tm = new Timer { Interval = 500 }; Lbl live; int y; static int U(int v) { return Ui.U(v); }
        public RuleForm(App a, Rule rule)
        {
            app = a; r = rule; Text = L.T("Warunek"); Icon = App.AppIcon(); BackColor = Ui.Side; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false; AutoScaleMode = AutoScaleMode.None; Ui.DarkTitle(this); KeyPreview = true; KeyDown += (q, e) => { if (e.KeyCode == Keys.Escape) { e.Handled = true; Close(); } };
            tm.Tick += (s, e) => Live(); tm.Start(); FormClosed += (s, e) => tm.Dispose(); Build();
        }
        public static string KindName(When k) { switch (k) { case When.Music: return L.T("Gra muzyka"); case When.Game: return L.T("Gram w grę"); case When.Load: return L.T("Obciążenie lub temperatura"); case When.App: return L.T("Wybrane programy"); case When.Time: return L.T("Godziny i dni"); default: return L.T("Nowa wiadomość"); } }
        void Put(Control c, int h, int x = 0, int w = 0) { c.SetBounds(U(22) + x, y, w > 0 ? w : U(400), h); Controls.Add(c); }
        void Label(string s) { y += U(4); Put(new Lbl(s, 14), U(18)); y += U(21); }
        void Note(string s) { var l = new Lbl(s, 14) { Wrap = true }; int h = l.Fit(U(400)); Put(l, h); y += h + U(8); }
        void Slide(string name, int min, int max, int v, string suffix, Action<int> set) { y += U(4); var l = new Lbl(name + ": " + v + suffix, 14); Put(l, U(18)); y += U(20); Put(new Slider(min, max, Math.Max(min, Math.Min(max, v)), x => { l.Text = name + ": " + x + suffix; set(x); app.SetsChanged(false); }), U(26)); y += U(32); }
        void Front(string text) { Put(new Toggle(text, r.Front, v => { r.Front = v; app.SetsChanged(false); }), U(30)); y += U(36); }
        void Again() { app.SetsChanged(false); BeginInvoke((Action)(() => { var old = Controls.Cast<Control>().ToArray(); Controls.Clear(); Build(); foreach (var o in old) o.Dispose(); })); }
        /// Przycisk z listą wybranych programów; otwiera okno z polami wyboru.
        void Chooser(string title, string window, Func<string> get, Action<string> set)
        {
            Label(title); string n = Rule.Names(get()); Put(new Btn(n == "" ? L.T("Wybierz…") : n, () => { using (var f = new PickForm(window, Rule.Keys(get()), k => { set(string.Join("|", k.ToArray())); app.SetsChanged(false); })) f.ShowDialog(this); Again(); }) { Left = true, Arrow = true }, U(32)); y += U(40);
        }

        void Build()
        {
            y = U(16); Btn kind = null; kind = new Btn(KindName(r.Kind), () => { var m = new DarkMenu(); foreach (When k in Enum.GetValues(typeof(When))) { var kk = k; m.Item(KindName(k), () => { var n = Rule.New(kk); r.Kind = kk; r.Source = n.Source; r.Seconds = n.Seconds; Again(); }, k == r.Kind); } m.Under(kind); }) { Left = true, Arrow = true }; Put(kind, U(32)); y += U(42);
            switch (r.Kind)
            {
                case When.Music:
                    Note(L.T("Liczy się każdy odtwarzacz, który Windows pokazuje przy suwaku głośności, także film w przeglądarce.")); Slide(L.T("Znika po pauzie dłuższej niż"), 5, 300, r.Seconds, L.T(" s"), v => r.Seconds = v); break;
                case When.Game:
                    Note(L.T("Gry z tego komputera Auxel zna sam: ze Steama, Epic Games, GOG, Ubisoft, Xbox i z listy gier Windows. Inne rozpoznaje po pełnym ekranie i pracy karty graficznej."));
                    Front(L.T("Tylko gdy gra jest na wierzchu"));
                    Chooser(L.T("Zawsze traktuj jako grę"), L.T("Zawsze traktuj jako grę"), () => app.Sets.Games, v => app.Sets.Games = v); Chooser(L.T("Nigdy nie traktuj jako gry"), L.T("Nigdy nie traktuj jako gry"), () => app.Sets.NotGames, v => app.Sets.NotGames = v); Note(L.T("Obie listy działają we wszystkich zestawach.")); break;
                case When.Load:
                    Label(L.T("Odczyt")); Btn src = null; var so = Sources.Get(r.Source); src = new Btn(so == null ? "" : so.Name, () => { var m = new DarkMenu(); foreach (var id in new[] { "gpu.load", "gpu.temp", "cpu.load", "cpu.temp", "ram.load" }) { var q = id; m.Item(Sources.Get(id).Name, () => { r.Source = q; Again(); }, r.Source == q); } m.Under(src); }) { Left = true, Arrow = true }; Put(src, U(32)); y += U(38);
                    if (r.Source == "cpu.temp" && !(Admin.IsAdmin && Admin.PawnIo)) Note(L.T("Włącz ten odczyt w Ustawieniach, jednym przyciskiem."));
                    Slide(L.T("Od wartości"), 10, 100, r.Value, so == null ? "" : " " + so.Unit, v => r.Value = v); Slide(L.T("Utrzymuje się przez"), 1, 60, r.Seconds, L.T(" s"), v => r.Seconds = v); Note(L.T("Motyw znika, gdy wartość spadnie wyraźnie poniżej progu na 20 s.")); break;
                case When.App:
                    Chooser(L.T("Wystarczy dowolny z zaznaczonych"), L.T("Wybierz programy"), () => r.Source, v => r.Source = v); Front(L.T("Tylko gdy jest na wierzchu")); break;
                case When.Time:
                    Label(L.T("Od i do, np. 22:00 i 7:00")); Lbl bad = null; Action check = () => { int q; bool ok = Rule.Clock(r.From, out q) && Rule.Clock(r.To, out q); bad.Text = ok ? "" : L.T("Wpisz godzinę w postaci 22:00."); };
                    Put(new Field(r.From, v => { r.From = v.Trim(); check(); app.SetsChanged(false); }), U(32), 0, U(120)); Put(new Field(r.To, v => { r.To = v.Trim(); check(); app.SetsChanged(false); }), U(32), U(130), U(120)); bad = new Lbl("", 14) { Tint = Ui.Bad }; Put(bad, U(32), U(260), U(140)); bad.Wrap = true; y += U(40); check();
                    Label(L.T("Dni")); for (int i = 0; i < 7; i++) { int k = i; Put(new Btn(L.T(Rule.DayNames[i]), () => { r.Days ^= 1 << k; if (r.Days == 0) r.Days = 1 << k; Again(); }) { Primary = (r.Days >> i & 1) == 1 }, U(32), i * U(58), U(52)); } y += U(42); break;
                default:
                    Label(L.T("Aplikacja")); Btn ap = null; ap = new Btn(r.Source == "" ? L.T("Dowolna") : Alerts.Label(r.Source), () => { var m = new DarkMenu(); foreach (var id in new[] { "", "messenger", "slack", "discord" }) { var q = id; m.Item(id == "" ? L.T("Dowolna") : Alerts.Label(id), () => { r.Source = q; Again(); }, r.Source == q); } m.Under(ap); }) { Left = true, Arrow = true }; Put(ap, U(32)); y += U(38);
                    Slide(L.T("Pokazuj przez"), 5, 120, r.Seconds, L.T(" s"), v => r.Seconds = v); break;
            }
            y += U(4); live = new Lbl("", 14) { Wrap = true }; Put(live, U(38)); y += U(46);
            Put(new Btn(L.T("Usuń warunek"), () => { Removed = true; Close(); }) { Quiet = true }, U(34), 0, U(150)); Put(new Btn(L.T("Gotowe"), Close) { Primary = true }, U(34), U(250), U(150)); y += U(50); ClientSize = new Size(U(444), y); Live();
        }
        void Live()
        {
            var f = app.Facts; if (f == null || live == null || live.IsDisposed) return; bool on = r.Now(f, false); string s = on ? L.T("Teraz spełniony") : L.T("Teraz niespełniony"); double v;
            if (r.Kind == When.Load && f.Nums.TryGetValue(r.Source, out v)) s += ": " + (double.IsNaN(v) ? L.T("brak odczytu") : Math.Round(v) + " " + Sources.Get(r.Source).Unit);
            var o = app.FactsOther; if ((r.Kind == When.Game || r.Kind == When.App) && o != null && o.Front != "") { double gl; s = L.T("Ostatnio na wierzchu: ") + o.Front + ". " + (r.Kind == When.App ? "" : (o.Game ? L.T("To gra.") : L.T("To nie gra.")) + (o.Nums.TryGetValue("gpu.load", out gl) && !double.IsNaN(gl) ? L.T(" Karta: ") + Math.Round(gl) + "%" + (o.Full ? L.T(", pełny ekran") : L.T(", w oknie")) : "")); }
            if (live.Text != s) live.Text = s; live.Tint = on ? Ui.Good : Ui.Dim;
        }
    }
}
