using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Ports;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;
namespace Auxel
{
    /// Pozycja na liście kategorii, z ikoną rysowaną kreskami.
    class NavBtn : Ctl
    {
        public bool Selected; readonly string icon;
        public NavBtn(string t, string icon, Action a) { Text = t; this.icon = icon; BackColor = Ui.Bg; SetStyle(ControlStyles.Selectable, true); TabStop = true; Cursor = Cursors.Hand; Click += (s, e) => a(); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Up || k == Keys.Down || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) OnClick(e);
            if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down) { var all = Parent.Controls.OfType<NavBtn>().OrderBy(x => x.Top).ToList(); int i = all.IndexOf(this) + (e.KeyCode == Keys.Up ? -1 : 1); if (i >= 0 && i < all.Count) { all[i].Focus(); all[i].OnClick(e); } }
            base.OnKeyDown(e);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Ui.Quality(g); if (Selected || Over) Ui.Box(g, new RectangleF(0, 0, Width, Height), Ui.U(6), Selected ? Ui.Field : Ui.Side);
            if (Selected) Ui.Box(g, new RectangleF(0, Height * .25f, Ui.U(3), Height * .5f), Ui.U(1), Ui.Acc);
            var ink = Selected ? Ui.Ink : Ui.Dim; float k = Ui.S; var st = g.Save(); g.TranslateTransform(Ui.U(14), Height / 2f - 9 * k); g.ScaleTransform(k, k);
            using (var p = new Pen(Selected ? Ui.Acc : Ui.Dim, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) Icon(g, p); g.Restore(st);
            Ui.Text(g, Text, Ui.F(15), ink, new RectangleF(Ui.U(44), 0, Width - Ui.U(50), Height)); if (!Selected) FocusRing(g, Ui.U(6));
        }
        /// Siatka 18 x 18.
        void Icon(Graphics g, Pen p)
        {
            switch (icon)
            {
                case "ekran": g.DrawRectangle(p, 1, 3, 16, 10); g.DrawLine(p, 6, 16.5f, 12, 16.5f); break;
                case "pogoda": g.DrawArc(p, 1, 7, 8, 8, 90, 180); g.DrawArc(p, 4, 2, 9, 9, 190, 170); g.DrawArc(p, 10, 7, 7, 8, 270, 180); g.DrawLine(p, 5, 15, 13.5f, 15); break;
                case "muzyka": g.DrawEllipse(p, 2, 12, 5, 4); g.DrawEllipse(p, 11, 10, 5, 4); g.DrawLines(p, new[] { new PointF(7, 14), new PointF(7, 4), new PointF(16, 2), new PointF(16, 12) }); break;
                case "powitanie": g.DrawEllipse(p, 1, 1, 16, 16); g.DrawArc(p, 5, 5, 8, 8, 20, 140); g.DrawLine(p, 6.5f, 6.5f, 6.5f, 7); g.DrawLine(p, 11.5f, 6.5f, 11.5f, 7); break;
                case "odczyty": g.DrawArc(p, 1, 3, 16, 16, 180, 180); g.DrawLine(p, 9, 11, 13, 6.5f); g.DrawLine(p, 1, 13.5f, 17, 13.5f); break;
                case "ruch": g.DrawArc(p, 1, 9, 8, 10, 180, 180); g.DrawArc(p, 9, -1, 8, 10, 0, 180); g.DrawLine(p, 9, 14, 9, 4); break;
                case "noc": g.DrawArc(p, 2, 2, 14, 14, 60, 250); g.DrawArc(p, 7, 0.5f, 10, 10, 80, 150); break;
                case "dane": g.DrawEllipse(p, 2, 1, 14, 5); g.DrawArc(p, 2, 6, 14, 5, 0, 180); g.DrawArc(p, 2, 11, 14, 5, 0, 180); g.DrawLine(p, 2, 3.5f, 2, 13.5f); g.DrawLine(p, 16, 3.5f, 16, 13.5f); break;
                case "skroty": g.DrawRectangle(p, 1, 4, 16, 10); foreach (var v in new[] { 4.5f, 7.5f, 10.5f, 13.5f }) g.DrawLine(p, v, 7.5f, v + .2f, 7.5f); g.DrawLine(p, 5.5f, 11, 12.5f, 11); break;
                case "uklad": g.DrawRectangle(p, 4, 4, 10, 10); foreach (var v in new[] { 6.5f, 11.5f }) { g.DrawLine(p, v, 1, v, 4); g.DrawLine(p, v, 14, v, 17); g.DrawLine(p, 1, v, 4, v); g.DrawLine(p, 14, v, 17, v); } break;
                case "diagnostyka": g.DrawLines(p, new[] { new PointF(1, 10), new PointF(5, 10), new PointF(7.5f, 3), new PointF(11, 15.5f), new PointF(13, 10), new PointF(17, 10) }); break;
                default: g.DrawEllipse(p, 1, 1, 16, 16); g.DrawLine(p, 9, 8.5f, 9, 13); g.DrawLine(p, 9, 5, 9, 5.2f); break;
            }
        }
    }

    /// Podstawowe [przełącznik] Zaawansowane.
    class ModeSwitch : Ctl
    {
        public bool On; readonly Action<bool> act;
        public ModeSwitch(bool on, Action<bool> a) { On = on; act = a; BackColor = Ui.Bg; SetStyle(ControlStyles.Selectable, true); TabStop = true; Cursor = Cursors.Hand; }
        protected override void OnClick(EventArgs e) { On = !On; Invalidate(); act(On); base.OnClick(e); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space) OnClick(e); base.OnKeyDown(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Ui.Quality(g); int w = Ui.U(32), h = Ui.U(18); string a = L.T("Podstawowe"), b = L.T("Zaawansowane"); var f = Ui.F(14); float wa = Renderer.Measure(g, a, f), wb = Renderer.Measure(g, b, f), gap = Ui.U(8), x = (Width - wa - wb - w - 2 * gap) / 2, y = (Height - h) / 2f;
            Ui.Text(g, a, f, On ? Ui.Dim : Ui.Ink, new RectangleF(x, 0, wa + 4, Height)); float sx = x + wa + gap; Ui.Box(g, new RectangleF(sx, y, w, h), h / 2f, On ? Ui.Acc : Ui.Hover);
            float d = h - Ui.U(6); using (var q = new SolidBrush(On ? Ui.AccInk : Ui.Ink)) g.FillEllipse(q, On ? sx + w - Ui.U(3) - d : sx + Ui.U(3), y + Ui.U(3), d, d); Ui.Text(g, b, f, On ? Ui.Ink : Ui.Dim, new RectangleF(sx + w + gap, 0, wb + 4, Height)); FocusRing(g, Ui.U(6));
        }
    }

    class Dot : Ctl { Color c = Ui.Dim; public void Set(Color v) { if (v != c) { c = v; Invalidate(); } } protected override void OnPaint(PaintEventArgs e) { Ui.Quality(e.Graphics); using (var b = new SolidBrush(c)) e.Graphics.FillEllipse(b, 0, 0, Width - 1, Height - 1); } }

    class Logo : Ctl
    {
        static Image img; protected override void OnPaint(PaintEventArgs e)
        {
            Ui.Quality(e.Graphics); if (img == null) using (var s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png")) using (var t = Image.FromStream(s)) img = new Bitmap(t);
            e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic; e.Graphics.DrawImage(img, new Rectangle(0, 0, Width, Height));
        }
    }

    public class SettingsForm : Form
    {
        class Page { public string Id, Name; public bool Deep; public Action Fill; }
        const int Nav = 236, Wide = 800, Tall = 620, Inner = 500; const string Repo = "https://github.com/daudr94/auxel-smart-screen";
        readonly App app; readonly Panel nav, body; readonly List<Page> pages; readonly System.Windows.Forms.Timer clock = new System.Windows.Forms.Timer { Interval = 400 }; readonly List<Action> live = new List<Action>(); int y; string at; static int U(int v) { return Ui.U(v); }

        public SettingsForm(App a, string open = null)
        {
            app = a; Text = L.T("Ustawienia"); Icon = App.AppIcon(); BackColor = Ui.Side; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false; AutoScaleMode = AutoScaleMode.None; KeyPreview = true; Ui.DarkTitle(this);
            var wa = Screen.FromPoint(Cursor.Position).WorkingArea; ClientSize = new Size(Math.Min(U(Wide), wa.Width - U(20)), Math.Min(U(Tall), wa.Height - U(60)));
            nav = new Panel { BackColor = Ui.Bg, Bounds = new Rectangle(0, 0, U(Nav), ClientSize.Height) }; body = new Panel { BackColor = Ui.Side, AutoScroll = true, Bounds = new Rectangle(U(Nav), 0, ClientSize.Width - U(Nav), ClientSize.Height) }; Ui.DarkScroll(body); Controls.Add(body); Controls.Add(nav);
            pages = new List<Page>
            {
                new Page { Id = "ekran", Name = L.T("Ekran"), Fill = ScreenPage }, new Page { Id = "ruch", Name = L.T("Animacje"), Fill = MotionPage }, new Page { Id = "noc", Name = L.T("Noc i bezczynność"), Fill = NightPage }, new Page { Id = "pogoda", Name = L.T("Pogoda"), Fill = WeatherPage }, new Page { Id = "muzyka", Name = L.T("Muzyka"), Fill = MusicPage }, new Page { Id = "powitanie", Name = L.T("Powitanie i pożegnanie"), Fill = HelloPage }, new Page { Id = "odczyty", Name = L.T("Odczyty i jednostki"), Fill = SensorPage },
                new Page { Id = "uklad", Name = L.T("Program ekranu"), Deep = true, Fill = ChipPage }, new Page { Id = "dane", Name = L.T("Własne dane i historia"), Deep = true, Fill = DataPage }, new Page { Id = "skroty", Name = L.T("Skróty klawiszowe"), Deep = true, Fill = KeysPage }, new Page { Id = "diagnostyka", Name = L.T("Diagnostyka"), Deep = true, Fill = DiagPage }, new Page { Id = "auxel", Name = L.T("O aplikacji"), Fill = AboutPage }
            };
            at = open ?? app.Cfg.SettingsPage; BuildNav(); Go(at); BuildNav(); Shown += (s, e) => nav.Controls.OfType<NavBtn>().First(b => b.Selected).Focus();
            clock.Tick += (s, e) => { foreach (var x in live.ToArray()) x(); }; clock.Start(); FormClosed += (s, e) => { clock.Dispose(); Store.Save(app.Cfg); }; KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };
        }

        // ---------- budowa ----------

        static void Clean(Control c) { var old = c.Controls.Cast<Control>().ToArray(); c.Controls.Clear(); foreach (var o in old) o.Dispose(); }
        void BuildNav()
        {
            Clean(nav); int top = U(14); bool deep = app.Cfg.Advanced;
            foreach (var p in pages) { if (p.Deep && !deep) continue; var q = p; var b = new NavBtn(p.Name, p.Id, () => { if (at != q.Id) Go(q.Id); }) { Selected = p.Id == at, Tag = p.Id }; b.SetBounds(U(10), top, U(Nav - 20), U(38)); nav.Controls.Add(b); top += U(42); }
            var m = new ModeSwitch(deep, v => { app.Cfg.Advanced = v; BeginInvoke((Action)(() => { bool lost = pages.First(x => x.Id == at).Deep && !v; if (lost) at = "ekran"; BuildNav(); Go(at); var sw = nav.Controls.OfType<ModeSwitch>().First(); sw.Focus(); })); }); m.SetBounds(U(6), nav.Height - U(48), U(Nav - 12), U(34)); nav.Controls.Add(m);
        }
        void Go(string id)
        {
            var p = pages.FirstOrDefault(x => x.Id == id && (!x.Deep || app.Cfg.Advanced)) ?? pages[0]; at = app.Cfg.SettingsPage = p.Id; foreach (var b in nav.Controls.OfType<NavBtn>()) { b.Selected = (string)b.Tag == at; b.Invalidate(); }
            live.Clear(); body.SuspendLayout(); body.AutoScrollPosition = Point.Empty; Clean(body); y = U(20); Put(new Lbl(p.Name, 22, true) { Tint = Ui.Ink }, U(30)); y += U(40); p.Fill(); body.AutoScrollMinSize = new Size(0, y + U(14)); body.ResumeLayout(); foreach (var x in live.ToArray()) x();
        }
        void Again() { if (IsHandleCreated && !IsDisposed) BeginInvoke((Action)(() => { if (!IsDisposed) Go(at); })); }
        void Put(Control c, int h, int x = 0, int w = 0) { c.SetBounds(U(32) + x, y, w > 0 ? w : U(Inner), h); body.Controls.Add(c); }
        void Head(string s) { y += U(14); Put(new Lbl(s, 16, true) { Tint = Ui.Ink }, U(24)); y += U(28); }
        Lbl Note(string s, bool strong = false) { var l = new Lbl(s, 14) { Wrap = true }; if (strong) l.Tint = Ui.Ink; int h = l.Fit(U(Inner)); Put(l, h); y += h + U(8); return l; }
        void Switch(string s, bool on, Action<bool> a) { Put(new Toggle(s, on, a), U(32)); y += U(36); }
        void Btns(params Btn[] b) { int x = 0; foreach (var q in b) { int w = Math.Max(U(120), q.Width + U(8)); Put(q, U(34), x, w); x += w + U(8); } y += U(44); }
        /// Wiersz „nazwa: wartość”, odświeżany na bieżąco.
        void Fact(string name, Func<string> val)
        {
            Put(new Lbl(name, 14), U(24), 0, U(190)); var v = new Lbl("", 14) { Tint = Ui.Ink }; Put(v, U(24), U(194), U(Inner - 194)); y += U(25);
            live.Add(() => { string t; try { t = val() ?? ""; } catch { t = ""; } if (t == "") t = "–"; if (v.Text != t) v.Text = t; });
        }
        /// Przebudowuje stronę, gdy zmieni się coś, od czego zależy jej wygląd (np. podłączono ekran).
        void Watch(Func<string> key) { string was = key(); live.Add(() => { if (key() == was) return; was = key(); Again(); }); }
        static void Open(string what) { try { Process.Start(new ProcessStartInfo(what) { UseShellExecute = true }); } catch (Exception e) { Log.Add(e); } }
        static string Num(double v, string f) { return v.ToString(f, L.Culture); }
        void Firmware() { using (var f = new ChipForm(app)) f.ShowDialog(this); Again(); }
        bool Older { get { return app.Link.Own && app.Link.ChipVer > 0 && app.Link.ChipVer < ChipForm.Newest; } }
        string StateText { get { var k = app.Link; return k.State == LinkState.Connected ? L.T("Połączony") : k.Detail != "" ? k.Detail : L.T("Szukam ekranu…"); } }
        string ChipName { get { return app.Link.ChipText == "" ? L.T("jeszcze nieznany") : app.Link.Own ? "Auxel " + app.Link.ChipVer : L.T("fabryczny"); } }

        // ---------- strony podstawowe ----------

        void ScreenPage()
        {
            var k = app.Link; bool waiting = !k.Own && k.State != LinkState.Connected && Isp.Waiting(); Watch(() => (k.State == LinkState.Connected) + " " + k.Own + k.Fast + k.ChipVer);
            var dot = new Dot(); dot.SetBounds(U(32), y + U(7), U(10), U(10)); body.Controls.Add(dot); var st = new Lbl("", 15) { Tint = Ui.Ink, Wrap = true }; int sh = StateText.Length > 60 ? 48 : 28; Put(st, U(sh), U(18), U(Inner - 18)); y += U(sh + 6);
            live.Add(() => { string t = StateText; if (st.Text != t) st.Text = t; dot.Set(k.State == LinkState.Connected ? Ui.Good : k.State == LinkState.Searching ? Ui.Dim : Ui.Bad); });
            if (waiting) { Note(L.T("Ekran czeka na wgranie programu.")); Btns(new Btn(L.T("Dokończ wgrywanie…"), Firmware) { Primary = true }); }
            else if (k.Own && !k.Fast && k.State != LinkState.Connected && k.ChipVer > 0) { Note(L.T("Program w ekranie działa, ale nie rozpoznał wyświetlacza.")); Btns(new Btn(L.T("Rozpoznaj wyświetlacz"), () => k.Relearn()) { Primary = true }); }
            else if (Older) { Note(L.T("Jest nowsza wersja programu ekranu. Obudowy nie trzeba otwierać.")); Btns(new Btn(L.T("Zobacz, co zrobić…"), Firmware) { Primary = true }); }
            var num = new Lbl(app.Bright + "%", 15) { Tint = Ui.Ink, Al = StringAlignment.Far }; Put(new Lbl(app.Night ? L.T("Jasność nocą") : L.T("Jasność"), 15) { Tint = Ui.Ink }, U(34), 0, U(120)); Put(num, U(34), U(Inner - 52), U(52));
            var bar = new Slider(5, 100, app.Bright, v => { app.Bright = v; num.Text = v + "%"; }) { Done = v => Store.Save(app.Cfg) }; Put(bar, U(34), U(130), U(Inner - 190)); y += U(40);
            Switch(L.T("Obróć o 180°"), app.Cfg.Flip, v => { app.Cfg.Flip = v; Store.Save(app.Cfg); k.SetFlip(v); });
            Head(L.T("Gdy obraz jest przesunięty albo pocięty")); Btns(new Btn(L.T("Zrestartuj ekran"), () => k.Reset()));
            if (!k.Own)
            {
                Head(L.T("Szybka zmiana motywu"));
                if (app.Cfg.FillBlack || app.Cfg.FillWhite)
                {
                    Switch(L.T("Zamaluj ekran przed zmianą motywu"), app.Cfg.FillOn, v => { app.Cfg.FillOn = v; Store.Save(app.Cfg); app.SetFill(); app.Edited(); Again(); });
                    if (app.Cfg.FillOn && app.Cfg.FillBlack) Switch(L.T("Bardzo ciemne tła jako czerń (najszybciej)"), app.Cfg.PureBlack, v => { app.Cfg.PureBlack = v; Store.Save(app.Cfg); app.SetFill(); app.Edited(); });
                    if (app.Cfg.Advanced) Btns(new Btn(L.T("Sprawdź ponownie, czy ekran to obsługuje"), FillTest));
                }
                else { Note(L.T("Ekran zamaluje się na chwilę na czarno i na biało, a program zapyta, czy to widać.")); Btns(new Btn(L.T("Włącz szybką zmianę motywu"), FillTest) { Primary = true }); }
            }
        }

        /// Wiersz z suwakiem: nazwa, suwak, wartość.
        void Slide(string name, int min, int max, int v, Func<int, string> say, Action<int> set)
        {
            var num = new Lbl(say(v), 15) { Tint = Ui.Ink, Al = StringAlignment.Far }; Put(new Lbl(name, 15) { Tint = Ui.Ink }, U(34), 0, U(210)); Put(num, U(34), U(Inner - 90), U(90));
            Put(new Slider(min, max, Math.Max(min, Math.Min(max, v)), x => { set(x); num.Text = say(x); app.Apply(); }) { Done = x => { Store.Save(app.Cfg); app.Shine(); } }, U(34), U(216), U(Inner - 312)); y += U(38);
        }
        void Choice(string[] names, int now, Action<int> set)
        {
            int w = (U(Inner) - U(8) * (names.Length - 1)) / names.Length, x = 0; for (int i = 0; i < names.Length; i++) { int n = i; Put(new Btn(names[i], () => { set(n); app.ApplyAll(); Again(); }) { Primary = now == i }, U(34), x, w); x += w + U(8); } y += U(44);
        }
        /// Pole tekstowe zapisywane w trakcie pisania.
        void Text2(string name, string v, Action<string> set, int width = 0) { Put(new Lbl(name, 15) { Tint = Ui.Ink }, U(34), 0, U(210)); Put(new Field(v, t => { set(t); app.Apply(); Store.Save(app.Cfg); }), U(34), U(216), width > 0 ? width : U(Inner - 216)); y += U(42); }
        void Hours(string name, string v, Action<string> set) { Text2(name, v, t => { int m; if (Rule.Clock(t, out m)) { set(t.Trim()); app.Shine(); } }, U(90)); }

        void MotionPage()
        {
            var c = app.Cfg; Note(L.T("Dotyczy wszystkich motywów. Konkretne animacje ustawiasz w edytorze, w części Ruch przy elemencie.")); Choice(new[] { L.T("Wyłączone"), L.T("Oszczędne"), L.T("Wszystkie") }, c.Motion, v => c.Motion = v);
            Note(c.Motion == 0 ? L.T("Nic się nie rusza, wartości zmieniają się od razu.") : c.Motion == 1 ? L.T("Zostają płynne wartości, zmiana cyfr i ostrzeżenia. Ozdoby stoją.") : L.T("Działa wszystko, co ustawisz w motywie."));
            if (c.Motion > 0) { Switch(L.T("Oszczędzaj procesor podczas gry"), c.MotionGame, v => { c.MotionGame = v; app.ApplyAll(); }); if (c.MotionGame) Note(L.T("Gdy grasz, ozdoby stoją, a ekran odświeża się najwyżej 6 razy na sekundę.")); }
            if (c.Motion > 0 && c.Advanced) { Slide(L.T("Najwięcej klatek na sekundę"), 5, 30, c.MotionFps, v => v.ToString(), v => c.MotionFps = v); Note(L.T("Więcej klatek to płynniejszy ruch i większe obciążenie procesora. Duże elementy i tak ogranicza szybkość kabla.")); }
        }

        void NightPage()
        {
            var c = app.Cfg; y -= U(14); Head(L.T("Jasność nocą")); Switch(L.T("Zmieniaj jasność o wybranych godzinach"), c.NightOn, v => { c.NightOn = v; app.ApplyAll(); Again(); });
            if (c.NightOn) { Hours(L.T("Od godziny"), c.NightFrom, v => c.NightFrom = v); Hours(L.T("Do godziny"), c.NightTo, v => c.NightTo = v); Slide(L.T("Jasność nocą"), 5, 100, c.NightBright, v => v + "%", v => c.NightBright = v); }
            Head(L.T("Gdy odejdziesz od komputera")); Switch(L.T("Po zablokowaniu Windows"), c.IdleLock, v => { c.IdleLock = v; app.ApplyAll(); Again(); });
            Slide(L.T("Po czasie bez ruchu"), 0, 120, c.IdleMin, v => v == 0 ? L.T("nigdy") : v + " min", v => { c.IdleMin = v; app.Edited(); });
            Slide(L.T("Co wtedy zrobić"), 0, 50, c.IdleDim, v => v == 0 ? L.T("zgaś") : v + "%", v => c.IdleDim = v); Switch(L.T("Nie wygaszaj, gdy gra muzyka, film albo gra"), c.IdleBusy, v => { c.IdleBusy = v; app.ApplyAll(); }); Note(L.T("Ekran wraca najdalej sekundę po ruchu myszą albo odblokowaniu Windows."));
        }

        void KeysPage()
        {
            Note(L.T("Kliknij pole i naciśnij klawisze, na przykład Ctrl + Alt + strzałka. Skróty działają w każdym programie. Esc czyści skrót.")); while (app.Cfg.HotKeys.Count < 4) app.Cfg.HotKeys.Add(0);
            for (int i = 0; i < 4; i++)
            {
                int n = i; Func<string> say = () => app.Cfg.HotKeys[n] == 0 ? L.T("brak") : HotKeys.Name(app.Cfg.HotKeys[n]); Put(new Lbl(L.T(App.KeyNames[i]), 15) { Tint = Ui.Ink }, U(34), 0, U(290)); KeyBtn b = null; b = new KeyBtn(say()); b.Got = k => { app.Cfg.HotKeys[n] = k; app.SetKeys(); Store.Save(app.Cfg); b.Text = say(); if (app.KeyBad[n]) MessageBox.Show(this, L.T("Ten skrót zajmuje już inny program. Wybierz inny."), "Auxel"); }; b.Wait = on => { if (on) app.PauseKeys(); else app.SetKeys(); b.Text = on ? L.T("Naciśnij klawisze…") : say(); }; Put(b, U(34), U(300), U(Inner - 300)); y += U(42);
            }
        }
        class KeyBtn : Btn
        {
            public Action<int> Got; public Action<bool> Wait; bool on; public KeyBtn(string t) : base(t, () => { }) { Click += (s, e) => { if (!on) { on = true; Wait(true); Focus(); } }; }
            protected override bool ProcessCmdKey(ref Message m, Keys k)
            {
                if (!on) return base.ProcessCmdKey(ref m, k); var c = k & Keys.KeyCode; if (c == Keys.ControlKey || c == Keys.Menu || c == Keys.ShiftKey || c == Keys.LWin || c == Keys.RWin) return true;
                if (c == Keys.Escape) { on = false; Got(0); Wait(false); return true; } if ((k & (Keys.Control | Keys.Alt)) == 0 && !(c >= Keys.F1 && c <= Keys.F24)) return true; on = false; Got((int)k); Wait(false); return true;
            }
            protected override void OnLostFocus(EventArgs e) { if (on) { on = false; Wait(false); } base.OnLostFocus(e); }
        }

        void DataPage()
        {
            var c = app.Cfg; y -= U(14); Head(L.T("Własne odczyty")); Note(L.T("Liczba albo tekst z pliku na dysku lub z adresu w sieci. W edytorze znajdziesz je w grupie Własne."));
            foreach (var o in c.Own.ToList())
            {
                var q = o; string err; lock (app.Feeds.Errors) app.Feeds.Errors.TryGetValue(o.Id, out err); Put(new Lbl(o.Name + "   " + (err ?? (o.Text ? app.Data.Str(o.Id) : double.IsNaN(app.Data.Num(o.Id)) ? "" : app.Data.Num(o.Id).ToString("0.##") + " " + o.Unit)), 15) { Tint = err == null ? Ui.Ink : Ui.Bad }, U(34), 0, U(Inner - 190)); Put(new Btn(L.T("Zmień"), () => EditOwn(q)), U(34), U(Inner - 182), U(87)); Put(new Btn(L.T("Usuń"), () => { c.Own.Remove(q); app.ApplyAll(); Again(); }), U(34), U(Inner - 87), U(87)); y += U(40);
            }
            Btns(new Btn(L.T("Dodaj odczyt…"), () => EditOwn(null)));
            Head(L.T("Historia odczytów")); Switch(L.T("Zapisuj odczyty do pliku CSV"), c.HistOn, v => { c.HistOn = v; if (v && c.HistIds.Count == 0) c.HistIds.AddRange(new[] { "cpu.load", "gpu.load", "gpu.temp", "ram.load" }); app.ApplyAll(); Again(); });
            if (c.HistOn)
            {
                Btn pick = null; pick = new Btn(L.T("Wybrane odczyty: ") + c.HistIds.Count, () => { var m = new DarkMenu(); foreach (var g in Sources.All.Where(s => s.IsNumber).GroupBy(s => s.Group)) { var p = m.Item(g.Key, null); foreach (var s in g) { var x = s; m.Item(s.Name, () => { if (!c.HistIds.Remove(x.Id)) c.HistIds.Add(x.Id); app.ApplyAll(); Again(); }, c.HistIds.Contains(s.Id), p); } } m.Under(pick); }) { Arrow = true, Left = true }; pick.Width += U(26); Btns(pick, new Btn(L.T("Otwórz folder"), () => { Directory.CreateDirectory(Feeds.HistDir); Open(Feeds.HistDir); }));
                Slide(L.T("Zapis co"), 1, 60, c.HistEvery, v => v + L.T(" s"), v => c.HistEvery = v); Slide(L.T("Usuwaj starsze niż"), 1, 365, c.HistDays, v => v + L.T(" dni"), v => c.HistDays = v); Note(L.T("Jeden plik na dzień, otworzysz go w Excelu. Temperatury są zawsze w °C."));
            }
            Head(L.T("Ping")); Text2(L.T("Adres do sprawdzania"), c.PingHost, v => c.PingHost = v.Trim() == "" ? "1.1.1.1" : v.Trim());
        }
        void EditOwn(OwnSource o) { using (var f = new OwnForm(o)) if (f.ShowDialog(this) == DialogResult.OK) { if (o == null) { int n = 1; while (app.Cfg.Own.Any(x => x.Id == "own." + n)) n++; f.Result.Id = "own." + n; app.Cfg.Own.Add(f.Result); } else app.Cfg.Own[app.Cfg.Own.IndexOf(o)] = f.Result; app.ApplyAll(); Again(); } }

        void SaveCopy()
        {
            using (var d = new SaveFileDialog { Filter = L.T("Kopia Auxela|*.zip"), DefaultExt = "zip", FileName = "Auxel-" + DateTime.Now.ToString("yyyy-MM-dd") + ".zip" }) if (d.ShowDialog(this) == DialogResult.OK) try { Store.Save(app.Cfg); App.SaveBackup(d.FileName); MessageBox.Show(this, L.T("Kopia zapisana."), "Auxel"); } catch (Exception e) { Log.Add(e); MessageBox.Show(this, e.Message, "Auxel"); }
        }
        void LoadCopy()
        {
            using (var d = new OpenFileDialog { Filter = L.T("Kopia Auxela|*.zip") })
            {
                if (d.ShowDialog(this) != DialogResult.OK || MessageBox.Show(this, L.T("Wczytać kopię? Zastąpi obecne ustawienia i motywy, a Auxel uruchomi się ponownie. Obecne pliki zostaną odłożone w folderze programu."), "Auxel", MessageBoxButtons.OKCancel) != DialogResult.OK) return;
                try { if (!app.Restore(d.FileName)) MessageBox.Show(this, L.T("Ten plik nie jest kopią Auxela."), "Auxel"); } catch (Exception e) { Log.Add(e); MessageBox.Show(this, e.Message, "Auxel"); }
            }
        }

        void WeatherPage()
        {
            var f = new Field(app.Cfg.City, null); Btn go = null; go = new Btn(L.T("Szukaj miasta"), () => Search(f.Box.Text, go)); Put(f, U(34), 0, U(Inner - 158)); Put(go, U(34), U(Inner - 150), U(150)); f.Box.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Search(f.Box.Text, go); } }; y += U(46);
            double t = app.Data.Num("weather.temp"); if (!double.IsNaN(t)) Note(L.T("Teraz: ") + Num(t, "0") + "°, " + app.Data.Str("weather.desc"), true);
            Note(L.T("Dane z serwisu Open-Meteo. Program wysyła tam tylko nazwę wyszukiwanego miasta i jego współrzędne."));
        }

        void MusicPage()
        {
            var c = app.Cfg; var d = app.Data; d.AskMusic(); app.MeetPlayers(); int known = c.MusicApps.Count; live.Add(() => { d.AskMusic(); app.MeetPlayers(); if (c.MusicApps.Count != known) { known = c.MusicApps.Count; Again(); } });
            y -= U(14); Head(L.T("Teraz gra")); Fact(L.T("Tytuł"), () => d.MusicFrom == "" ? L.T("Nic nie gra") : d.Str("music.title")); Fact(L.T("Wykonawca"), () => d.MusicFrom == "" ? "" : d.Str("music.artist")); Fact(L.T("Program"), () => d.MusicFrom); Fact(L.T("Czas utworu"), () => d.MusicFrom == "" ? "" : d.Str("music.time") == "" ? L.T("program go nie podaje") : d.Str("music.time")); Fact(L.T("Okładka"), () => d.MusicFrom == "" ? "" : d.Cover != null ? L.T("jest") : L.T("program jej nie podaje"));
            Head(L.T("Gdy gra kilka programów naraz")); string auto = L.T("Pokazuj ten, który ruszył ostatnio"); var one = c.MusicApps.FirstOrDefault(a => a.Id == c.MusicFirst); Btn b = null;
            b = new Btn(one == null ? auto : L.T("Pierwszeństwo: ") + one.Name, () => { var m = new DarkMenu(); m.Item(auto, () => { c.MusicFirst = ""; app.TellPlayers(); Again(); }, one == null); foreach (var a in c.MusicApps.Where(q => !q.Off)) { var x = a; m.Item(L.T("Pierwszeństwo: ") + a.Name, () => { c.MusicFirst = x.Id; app.TellPlayers(); Again(); }, one == a); } m.Under(b); }) { Left = true, Arrow = true }; Put(b, U(34)); y += U(42);
            Head(L.T("Z których programów brać muzykę")); foreach (var a in c.MusicApps) { var x = a; Switch(a.Name, !a.Off, v => { x.Off = !v; if (x.Off && c.MusicFirst == x.Id) c.MusicFirst = ""; app.TellPlayers(); Again(); }); }
            Note(c.MusicApps.Count == 0 ? L.T("Włącz muzykę w dowolnym programie, a pojawi się tutaj.") : L.T("Lista sama się uzupełnia, gdy muzykę włączy nowy program. Przeglądarka liczy się jako jeden program, niezależnie od strony."));
        }

        void HelloPage()
        {
            Switch(L.T("Powitanie przy starcie"), app.Cfg.HelloOn, v => { app.Cfg.HelloOn = v; Store.Save(app.Cfg); }); Switch(L.T("Pożegnanie przy zamykaniu"), app.Cfg.ByeOn, v => { app.Cfg.ByeOn = v; Store.Save(app.Cfg); });
            y += U(6); foreach (bool b in new[] { false, true })
            {
                bool bye = b; Put(new Lbl(bye ? L.T("Pożegnanie") : L.T("Powitanie"), 15) { Tint = Ui.Ink }, U(34), 0, U(150)); Btn d = null; d = new Btn(app.GreetName(app.Default(bye), L.T("Dopasowane do stylu motywu")), () => { var m = new DarkMenu(); app.GreetMenu(m, null, bye, app.Default(bye), "auto", L.T("Dopasowane do stylu motywu"), id => { app.SetDefault(bye, id); Again(); }); m.Under(d); }) { Left = true, Arrow = true }; Put(d, U(34), U(156), U(Inner - 156)); y += U(42);
            }
            Note(L.T("To ustawienie wspólne. Motyw lub zestaw może mieć własne: w głównym oknie, w zakładce Motyw, w dziale Start i koniec."));
            Note(L.T("Wygląd, napisy i czas zmienisz w głównym oknie, w folderze Start i koniec."));
        }

        void SensorPage()
        {
            y -= U(14); Head(L.T("Jednostki")); Switch(L.T("Temperatura w °F"), app.Cfg.Fahrenheit, v => { app.Cfg.Fahrenheit = v; app.ApplyAll(); }); Switch(L.T("Wiatr w milach na godzinę"), app.Cfg.Mph, v => { app.Cfg.Mph = v; app.ApplyAll(); }); Note(L.T("Progi ostrzeżeń w edytorze podajesz zawsze w °C."));
            Head(L.T("Temperatura procesora")); bool adm = Admin.IsAdmin, drv = Admin.PawnIo;
            if (adm && drv)
            {
                if (app.Cfg.CpuTemp) { Note(L.T("Włączona. Auxel działa jako administrator, bo Windows tego wymaga.")); Btns(new Btn(L.T("Wyłącz od następnego uruchomienia"), () => { app.DisableCpuTemp(); App.SetAdminMode(false); Again(); })); }
                else Note(L.T("Wyłączona od następnego uruchomienia. Sterownik PawnIO usuniesz w Ustawieniach Windows, w sekcji Aplikacje."));
            }
            else
            {
                Note(L.T("Do jej odczytu potrzebny jest sterownik PawnIO. Jeden przycisk zainstaluje go i uruchomi Auxel ponownie jako administrator. Windows zapyta o zgodę."));
                Btns(new Btn(L.T("Włącz temperaturę procesora"), () => { if (app.EnableCpuTemp()) { DialogResult = DialogResult.OK; Close(); app.Quit(false); } }) { Primary = true });
            }
            if (LiveData.SensorsOff) { Note(L.T("Odczyty karty graficznej są wyłączone, bo przy poprzednim uruchomieniu nie dokończyły się poprawnie.")); Btns(new Btn(L.T("Spróbuj ponownie po restarcie programu"), () => { LiveData.SensorsRetry(); LiveData.SensorsOff = false; Again(); })); }

            Head(L.T("Licznik FPS"));
            if (Admin.CanTrace) Note(L.T("Gotowy. Dodaj do motywu odczyt z grupy Gry. Pomiar rusza sam, gdy grasz."));
            else
            {
                Note(L.T("Windows pozwala mierzyć klatki tylko wybranym kontom. Jeden przycisk doda Twoje, a Windows zapyta o zgodę. Zadziała po ponownym zalogowaniu do Windows."));
                Btn fb = null; fb = new Btn(L.T("Włącz licznik FPS"), () =>
                {
                    fb.Enabled = false; string sid = System.Security.Principal.WindowsIdentity.GetCurrent().User.Value;
                    ThreadPool.QueueUserWorkItem(_ => { int r = App.ElevateWait("--fps " + sid); try { BeginInvoke((Action)(() => { if (fb.IsDisposed) return; fb.Text = r == 0 ? L.T("Gotowe. Zaloguj się ponownie do Windows") : L.T("Nie udało się. Spróbuj ponownie"); fb.Width = Math.Max(fb.Width, Ui.TextW(fb.Text, Ui.F(15)) + U(34)); fb.Enabled = r != 0; })); } catch { } });
                }) { Primary = true }; Btns(fb);
            }
            Note(L.T("Niektóre gry z ochroną przed oszustwami blokują pomiar. Wtedy zobaczysz kreskę."));
            if (app.Cfg.Advanced)
            {
                Note(L.T("Klatki liczy dołączony program PresentMon firmy Intel. Czyta zdarzenia Windows i nie zmienia nic w grze."));
                Note(L.T("Przy generowaniu klatek (DLSS, FSR, XeSS, AFMF) osobny odczyt pokazuje FPS samej gry. Gdy gra nie zdradza, które klatki są prawdziwe, widać w nim kreskę."));
            }
        }

        void AboutPage()
        {
            int top = y; Put(new Logo(), U(52), 0, U(52)); y = top + U(2); Put(new Lbl("Auxel " + Updater.Short(Updater.Mine), 18, true) { Tint = Ui.Ink }, U(24), U(68), U(Inner - 68)); y += U(26); Put(new Lbl(L.T("Motywy, odczyty i powiadomienia na małym ekranie USB."), 14), U(22), U(68), U(Inner - 68)); y = top + U(62);
            Head(L.T("Aktualizacje")); var ver = new Lbl("", 14); Btn chk = null; chk = new Btn(L.T("Sprawdź teraz"), () => { ver.Text = L.T("Sprawdzam…"); app.CheckUpdate(true, m => { if (!ver.IsDisposed) ver.Text = m == "" ? L.T("Jest nowa wersja.") : m; }); });
            Switch(L.T("Sprawdzaj nowe wersje automatycznie"), app.Cfg.AutoUpdate, v => { app.Cfg.AutoUpdate = v; Store.Save(app.Cfg); }); Put(chk, U(34), 0, U(150)); Put(ver, U(34), U(162), U(Inner - 162)); y += U(42);
            Head(L.T("Uruchamianie")); Toggle t = null; t = new Toggle(L.T("Uruchamiaj razem z Windows"), App.AutoStart, v => { if (!App.SetAutoStart(v)) { MessageBox.Show(this, L.T("Nie udało się zmienić tego ustawienia. Uruchom program jako administrator i spróbuj ponownie."), "Auxel"); t.On = App.AutoStart; t.Invalidate(); } }); Put(t, U(32)); y += U(38);
            Head(L.T("Kopia zapasowa")); Note(L.T("Ustawienia, zestawy i wszystkie Twoje motywy w jednym pliku.")); Btns(new Btn(L.T("Zapisz kopię…"), SaveCopy), new Btn(L.T("Wczytaj kopię…"), LoadCopy));
            Head(L.T("Projekt")); Note(L.T("Auxel jest darmowy i ma otwarty kod (GPL-3.0).")); Btns(new Btn(L.T("Strona projektu"), () => Open(Repo)), new Btn(L.T("Zgłoś problem"), () => Open(Repo + "/issues")), new Btn(L.T("Licencje"), () => Open(Repo + "/blob/main/LICENCJE.txt")));
        }

        // ---------- strony zaawansowane ----------

        void ChipPage()
        {
            var k = app.Link; Watch(() => k.Own + " " + k.Fast + k.ChipVer + (k.Tone > 0) + (k.ChipText == ""));
            Fact(L.T("W ekranie działa"), () => ChipName + (Older ? L.T(", jest nowszy: ") + ChipForm.Newest : "")); y += U(8);
            if (!k.Own) Note(L.T("Fabryczny program możesz zastąpić naszym. Jest dużo szybszy, ale zmiana jest nieodwracalna i robisz ją na własne ryzyko. Najpierw przeczytaj opis."));
            Btns(new Btn(L.T("Własny program ekranu…"), Firmware) { Primary = Older }, k.Own ? new Btn(L.T("Rozpoznaj wyświetlacz"), () => k.Relearn()) : new Btn(L.T("Sprawdź program"), () => k.Check()));
            if (!k.Own || !k.Fast) return;
            Head(L.T("Kolory i obraz")); Note(L.T("Zmień tylko wtedy, gdy obraz ma złe barwy albo jest odbity. Ekran zapamięta wybór."));
            if (k.Tone > 0)
            {
                var row = new List<Btn>(); for (int i = 1; i <= ScreenLink.Tones; i++) { int n = i; var b = new Btn(i.ToString(), () => { }) { Primary = k.Tone == i }; b.Click += (s, e) => { k.SetTone(n); foreach (var o in row) { o.Primary = o == b; o.Invalidate(); } }; row.Add(b); }
                Put(new Lbl(L.T("Zestaw barw"), 15) { Tint = Ui.Ink }, U(34), 0, U(190)); int x = U(Inner) - 5 * U(44) + U(6); foreach (var b in row) { Put(b, U(34), x, U(38)); x += U(44); } y += U(42);
            }
            Switch(L.T("Odwrócone kolory"), k.Look(0), v => k.SetLook(0)); Switch(L.T("Zamiana czerwonego z niebieskim"), k.Look(1), v => k.SetLook(1)); Switch(L.T("Odbicie lustrzane"), k.Look(2), v => k.SetLook(2));
        }

        void DiagPage()
        {
            var k = app.Link; Btn port = null; Func<string> pn = () => app.Cfg.Port == "auto" ? L.T("Port: wykrywaj sam") : L.T("Port: ") + app.Cfg.Port;
            foreach (var f in Facts()) Fact(f.Key, f.Value); y += U(8);
            port = new Btn(pn(), () => { var m = new DarkMenu(); foreach (var n in new[] { "auto" }.Concat(SerialPort.GetPortNames().Distinct().OrderBy(x => x))) { var p = n; m.Item(n == "auto" ? L.T("Wykrywaj sam") : n, () => { app.Cfg.Port = p; Store.Save(app.Cfg); k.SetPort(p); port.Text = pn(); }, app.Cfg.Port == n); } m.Under(port); }) { Left = true, Arrow = true }; port.Width += U(26);
            Btns(new Btn(L.T("Zmierz łącze"), () => k.Test()), port);
            var res = new Lbl(k.TestText ?? "", 14) { Wrap = true }; Put(res, U(36)); y += U(38); live.Add(() => { var t = k.TestText; if (t != null && t != res.Text) res.Text = t; });
            Head(L.T("Dziennik")); Btn copy = null; copy = new Btn(L.T("Kopiuj raport"), () => { try { Clipboard.SetText(Report()); copy.Text = L.T("Skopiowano"); } catch (Exception e) { Log.Add(e); } });
            Btns(copy, new Btn(L.T("Otwórz dziennik"), () => { try { if (!File.Exists(Log.File)) MessageBox.Show(this, L.T("Dziennik jest pusty. Program nie zapisał żadnych błędów."), "Auxel"); else Process.Start("notepad.exe", "\"" + Log.File + "\""); } catch { } }), new Btn(L.T("Folder z plikami"), () => Open(Store.Dir)));
            Note(L.T("Raport zawiera powyższe dane i koniec dziennika. Nic nie jest nigdzie wysyłane, możesz go wkleić do zgłoszenia."));
        }
        List<KeyValuePair<string, Func<string>>> Facts()
        {
            var k = app.Link; var r = new List<KeyValuePair<string, Func<string>>>(); Action<string, Func<string>> add = (n, v) => r.Add(new KeyValuePair<string, Func<string>>(n, v));
            add(L.T("Stan"), () => StateText); add(L.T("Program ekranu"), () => ChipName + (k.Own && k.Cause != "" ? ", " + L.T("start: ") + L.T(k.Cause) : ""));
            add(L.T("Gniazdo USB"), () => k.State == LinkState.Connected ? (k.PortName + " " + ScreenLink.Place).Trim() : "");
            add(L.T("Szybkość łącza"), () => k.State == LinkState.Connected ? L.T("około ") + Num(k.Rate / 1024, "0") + " KB/s" : ""); add(L.T("Ostatnia zmiana motywu"), () => k.LastWipe > 0 ? Num(k.LastWipe, "0.00") + " s" : "");
            add(L.T("Połączony od"), () => k.State == LinkState.Connected ? Ago(DateTime.UtcNow - k.Since) : ""); add(L.T("Połączeń w tej sesji"), () => k.Opens.ToString()); add(L.T("Wysłano"), () => Num(Interlocked.Read(ref k.Sent) / 1048576.0, "0.0") + " MB");
            var me = Process.GetCurrentProcess(); add(L.T("Auxel działa od"), () => Ago(DateTime.Now - me.StartTime)); add(L.T("Pamięć"), () => { me.Refresh(); return Num(me.PrivateMemorySize64 / 1048576.0, "0") + " MB"; }); return r;
        }
        static string Ago(TimeSpan t) { return t.TotalDays >= 1 ? string.Format(L.T("{0} d {1} godz."), (int)t.TotalDays, t.Hours) : t.TotalHours >= 1 ? string.Format(L.T("{0} godz. {1} min"), (int)t.TotalHours, t.Minutes) : (int)t.TotalMinutes + " min " + t.Seconds + " s"; }
        string Report()
        {
            var b = new StringBuilder(); b.AppendLine("Auxel " + Updater.Mine + ", " + Environment.OSVersion + ", " + L.Code + (Admin.IsAdmin ? ", admin" : "")); foreach (var f in Facts()) b.AppendLine(f.Key + ": " + f.Value()); b.AppendLine();
            try { foreach (var l in File.ReadLines(Log.File).Reverse().Take(80).Reverse()) b.AppendLine(l); } catch { }
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); return home == "" ? b.ToString() : b.ToString().Replace(home, "%USERPROFILE%"); // bez nazwy użytkownika
        }

        // ---------- działania ----------

        void FillTest()
        {
            if (app.Link.State != LinkState.Connected) { MessageBox.Show(this, L.T("Najpierw podłącz ekran."), "Auxel"); return; }
            try
            {
                app.Link.Hold(1); Thread.Sleep(1500); app.Cfg.FillBlack = MessageBox.Show(this, L.T("Spójrz na ekran Turing.\nCzy jest teraz CAŁY CZARNY, bez resztek obrazu?"), "Auxel", MessageBoxButtons.YesNo) == DialogResult.Yes;
                app.Link.Hold(2); Thread.Sleep(1500); app.Cfg.FillWhite = MessageBox.Show(this, L.T("A teraz: czy ekran jest CAŁY BIAŁY, bez resztek obrazu?"), "Auxel", MessageBoxButtons.YesNo) == DialogResult.Yes;
            }
            finally { app.Link.Hold(0); }
            app.Cfg.FillOn = true; Log.Add("Zamalowywanie: czarne " + app.Cfg.FillBlack + ", białe " + app.Cfg.FillWhite); Store.Save(app.Cfg); app.SetFill(); app.Edited(); Again();
        }

        void Search(string q, Btn b)
        {
            if (string.IsNullOrWhiteSpace(q)) return; b.Enabled = false; b.Text = L.T("Szukam…");
            ThreadPool.QueueUserWorkItem(_ =>
            {
                List<LiveData.Place> r = null; string err = null; try { r = LiveData.FindPlaces(q.Trim(), L.Code); } catch (Exception e) { Log.Add(e); err = L.T("Brak połączenia z serwisem pogodowym."); }
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        b.Enabled = true; b.Text = L.T("Szukaj miasta"); if (err != null) { MessageBox.Show(this, err, "Auxel"); return; }
                        if (r.Count == 0) { MessageBox.Show(this, L.T("Nie znalazłem takiego miasta. Sprawdź pisownię."), "Auxel"); return; }
                        var m = new DarkMenu(); foreach (var p in r) { var x = p; m.Item(p.Full, () => { app.Cfg.City = x.Name; app.Cfg.CityId = x.Id; app.Cfg.Lat = x.Lat; app.Cfg.Lon = x.Lon; Store.Save(app.Cfg); app.Data.SetPlace(x.Name, x.Lat, x.Lon); Again(); }); } m.Under(b);
                    }));
                }
                catch { }
            });
        }
    }

    /// Dodawanie i zmiana własnego odczytu, z próbą na żywo.
    class OwnForm : Form
    {
        public OwnSource Result; readonly List<Action> take = new List<Action>(); int y; static int U(int v) { return Ui.U(v); } const int W = 460;
        public OwnForm(OwnSource o)
        {
            var c = o == null ? new OwnSource { Name = L.T("Mój odczyt") } : o.Copy(); Text = L.T("Własny odczyt"); Icon = App.AppIcon(); BackColor = Ui.Side; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false; AutoScaleMode = AutoScaleMode.None; Ui.DarkTitle(this); y = U(16);
            Line(L.T("Nazwa"), c.Name, v => c.Name = v.Trim()); Line(L.T("Plik albo adres http"), c.Where, v => c.Where = v.Trim()); Line(L.T("Co wyjąć z treści (puste = pierwsza liczba)"), c.Pick, v => c.Pick = v.Trim());
            Hint(L.T("Dla JSON podaj ścieżkę, np. dane.lista[0].cena. Dla zwykłego tekstu wyrażenie między ukośnikami, np. /Kurs: ([0-9.]+)/"));
            Line(L.T("Jednostka"), c.Unit, v => c.Unit = v.Trim(), 0, 3); Line(L.T("Najwyższa wartość"), c.Max.ToString("0.##"), v => { double d = OwnSource.Number(v); c.Max = double.IsNaN(d) ? 0 : Math.Max(0, d); }, 1, 3); Line(L.T("Odczyt co (s)"), c.Every.ToString(), v => { int n; c.Every = int.TryParse(v, out n) ? Math.Max(1, Math.Min(86400, n)) : 10; }, 2, 3);
            var t = new Toggle(L.T("To jest tekst, nie liczba"), c.Text, v => c.Text = v); t.SetBounds(U(20), y, U(W), U(32)); Controls.Add(t); y += U(38); var dec = new Toggle(L.T("Pokazuj jedno miejsce po przecinku"), c.Decimals > 0, v => c.Decimals = v ? 1 : 0); dec.SetBounds(U(20), y, U(W), U(32)); Controls.Add(dec); y += U(42);
            var res = new Lbl("", 14) { Wrap = true, Tint = Ui.Ink }; res.SetBounds(U(150), y, U(W - 130), U(40)); Controls.Add(res); Btn test = null;
            test = new Btn(L.T("Sprawdź"), () => { foreach (var a in take) a(); test.Enabled = false; res.Text = L.T("Sprawdzam…"); var q = c.Copy(); ThreadPool.QueueUserWorkItem(_ => { string r; try { string v = q.Value(); r = v == null ? L.T("Nic nie pasuje do wzoru.") : q.Text ? v : double.IsNaN(OwnSource.Number(v)) ? L.T("Nie ma tu liczby: ") + v : L.T("Odczytano: ") + OwnSource.Number(v).ToString("0.###") + " " + q.Unit; } catch (Exception e) { r = e.Message; } try { BeginInvoke((Action)(() => { res.Text = r; test.Enabled = true; })); } catch { } }); }); test.SetBounds(U(20), y, U(120), U(34)); Controls.Add(test); y += U(54);
            var ok = new Btn(L.T("Zapisz"), () => { foreach (var a in take) a(); if (c.Name == "" || c.Where == "") { res.Text = L.T("Podaj nazwę i plik albo adres."); return; } Result = c; DialogResult = DialogResult.OK; }) { Primary = true }; ok.SetBounds(U(20 + W - 120), y, U(120), U(34)); Controls.Add(ok); var no = new Btn(L.T("Anuluj"), () => DialogResult = DialogResult.Cancel); no.SetBounds(U(20 + W - 248), y, U(120), U(34)); Controls.Add(no); ClientSize = new Size(U(W + 40), y + U(52));
        }
        void Hint(string s) { var l = new Lbl(s, 13) { Wrap = true }; int h = l.Fit(U(W)); l.SetBounds(U(20), y, U(W), h); Controls.Add(l); y += h + U(10); }
        void Line(string name, string v, Action<string> set, int col = 0, int of = 1)
        {
            int gap = U(10), w = (U(W) - gap * (of - 1)) / of, x = U(20) + col * (w + gap); var l = new Lbl(name, 14); l.SetBounds(x, y, w, U(20)); Controls.Add(l); var f = new Field(v, null); f.SetBounds(x, y + U(22), w, U(34)); Controls.Add(f); take.Add(() => set(f.Box.Text)); if (col == of - 1) y += U(66);
        }
    }
}
