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
                case "powitanie": g.DrawEllipse(p, 1, 1, 16, 16); g.DrawArc(p, 5, 5, 8, 8, 20, 140); g.DrawLine(p, 6.5f, 6.5f, 6.5f, 7); g.DrawLine(p, 11.5f, 6.5f, 11.5f, 7); break;
                case "odczyty": g.DrawArc(p, 1, 3, 16, 16, 180, 180); g.DrawLine(p, 9, 11, 13, 6.5f); g.DrawLine(p, 1, 13.5f, 17, 13.5f); break;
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
        const int Nav = 236, Wide = 800, Tall = 580, Inner = 500; const string Repo = "https://github.com/daudr94/auxel-smart-screen";
        readonly App app; readonly Panel nav, body; readonly List<Page> pages; readonly System.Windows.Forms.Timer clock = new System.Windows.Forms.Timer { Interval = 400 }; readonly List<Action> live = new List<Action>(); int y; string at; static int U(int v) { return Ui.U(v); }

        public SettingsForm(App a, string open = null)
        {
            app = a; Text = L.T("Ustawienia"); Icon = App.AppIcon(); BackColor = Ui.Side; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false; AutoScaleMode = AutoScaleMode.None; KeyPreview = true; Ui.DarkTitle(this);
            var wa = Screen.FromPoint(Cursor.Position).WorkingArea; ClientSize = new Size(Math.Min(U(Wide), wa.Width - U(20)), Math.Min(U(Tall), wa.Height - U(60)));
            nav = new Panel { BackColor = Ui.Bg, Bounds = new Rectangle(0, 0, U(Nav), ClientSize.Height) }; body = new Panel { BackColor = Ui.Side, AutoScroll = true, Bounds = new Rectangle(U(Nav), 0, ClientSize.Width - U(Nav), ClientSize.Height) }; Ui.DarkScroll(body); Controls.Add(body); Controls.Add(nav);
            pages = new List<Page>
            {
                new Page { Id = "ekran", Name = L.T("Ekran"), Fill = ScreenPage }, new Page { Id = "pogoda", Name = L.T("Pogoda"), Fill = WeatherPage }, new Page { Id = "powitanie", Name = L.T("Powitanie i pożegnanie"), Fill = HelloPage }, new Page { Id = "odczyty", Name = L.T("Temperatura i FPS"), Fill = SensorPage },
                new Page { Id = "uklad", Name = L.T("Program ekranu"), Deep = true, Fill = ChipPage }, new Page { Id = "diagnostyka", Name = L.T("Diagnostyka"), Deep = true, Fill = DiagPage }, new Page { Id = "auxel", Name = L.T("O aplikacji"), Fill = AboutPage }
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
            var num = new Lbl(app.Cfg.Brightness + "%", 15) { Tint = Ui.Ink, Al = StringAlignment.Far }; Put(new Lbl(L.T("Jasność"), 15) { Tint = Ui.Ink }, U(34), 0, U(120)); Put(num, U(34), U(Inner - 52), U(52));
            var bar = new Slider(5, 100, app.Cfg.Brightness, v => { app.Cfg.Brightness = v; num.Text = v + "%"; k.SetBrightness(v); }) { Done = v => Store.Save(app.Cfg) }; Put(bar, U(34), U(130), U(Inner - 190)); y += U(40);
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

        void WeatherPage()
        {
            var f = new Field(app.Cfg.City, null); Btn go = null; go = new Btn(L.T("Szukaj miasta"), () => Search(f.Box.Text, go)); Put(f, U(34), 0, U(Inner - 158)); Put(go, U(34), U(Inner - 150), U(150)); f.Box.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Search(f.Box.Text, go); } }; y += U(46);
            double t = app.Data.Num("weather.temp"); if (!double.IsNaN(t)) Note(L.T("Teraz: ") + Num(t, "0") + "°, " + app.Data.Str("weather.desc"), true);
            Note(L.T("Dane z serwisu Open-Meteo. Program wysyła tam tylko nazwę wyszukiwanego miasta i jego współrzędne."));
        }

        void HelloPage()
        {
            Switch(L.T("Powitanie przy starcie"), app.Cfg.HelloOn, v => { app.Cfg.HelloOn = v; Store.Save(app.Cfg); }); Switch(L.T("Pożegnanie przy zamykaniu"), app.Cfg.ByeOn, v => { app.Cfg.ByeOn = v; Store.Save(app.Cfg); });
            Note(L.T("Wygląd, napisy i czas zmienisz w głównym oknie, w folderze Start i koniec."));
        }

        void SensorPage()
        {
            y -= U(14); Head(L.T("Temperatura procesora")); bool adm = Admin.IsAdmin, drv = Admin.PawnIo;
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
}
