using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Ports;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Auxel")]
[assembly: AssemblyProduct("Auxel")]
[assembly: AssemblyCompany("Auxel")]
[assembly: AssemblyDescription("App for the Turing Smart Screen 3.5\"")]
[assembly: AssemblyVersion("2.2.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.7.2", FrameworkDisplayName = ".NET Framework 4.7.2")]

namespace Auxel
{
    static class Program
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
            // Biblioteki są wewnątrz pliku exe.
            var loaded = new Dictionary<string, Assembly>();
            AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
            {
                string n = new AssemblyName(e.Name).Name;
                lock (loaded)
                {
                    Assembly a; if (loaded.TryGetValue(n, out a)) return a;
                    using (var r = Assembly.GetExecutingAssembly().GetManifestResourceStream(n + ".dll"))
                    {
                        if (r == null) return null;
                        var b = new byte[r.Length]; int o = 0, k; while (o < b.Length && (k = r.Read(b, o, b.Length - o)) > 0) o += k;
                        return loaded[n] = Assembly.Load(b);
                    }
                }
            };
            if (args.Length > 1 && args[0] == "--render") { if (args.Length > 2) L.Set(args[2]); Dev.RenderAll(args[1]); return; }
            if (args.Length == 2 && args[0] == "--fps") { Environment.ExitCode = Admin.AllowTrace(args[1]); return; }
            Store.ChooseLanguage(); Store.Backup();
            bool first; var mutex = OneMutex(out first); var show = Signal("pokaz");
            if (!first)
            {
                bool got = false;
                if (args.Contains("--restart") || args.Contains("--czekaj")) try { got = mutex.WaitOne(10000); } catch (AbandonedMutexException) { got = true; }
                if (!got)
                {
                    var ok = Signal("jestem"); int who = WaitHandle.WaitTimeout;
                    if (show != null) show.Set();
                    // albo działający program pokaże okno, albo właśnie się żegna i zaraz zwolni miejsce
                    try { who = ok == null ? (mutex.WaitOne(5000) ? 1 : who) : WaitHandle.WaitAny(new WaitHandle[] { ok, mutex }, 6000); } catch (AbandonedMutexException) { who = 1; }
                    if (who == 0) return; got = who == 1;
                }
                if (!got)
                {
                    if (MessageBox.Show(L.T("Poprzednie uruchomienie Auxela nie odpowiada. Zakończyć je i uruchomić program od nowa?"), "Auxel", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                    int me = Process.GetCurrentProcess().Id;
                    foreach (var p in Process.GetProcessesByName(Process.GetCurrentProcess().ProcessName)) if (p.Id != me) try { p.Kill(); p.WaitForExit(3000); } catch (Exception x) { Log.Add(x); }
                    try { mutex.WaitOne(3000); } catch (AbandonedMutexException) { }
                    if (show != null) show.Reset();
                }
            }
            Store.MoveIn(); // stary program już się zamknął, więc nic nie dopisze do poprzedniego folderu
            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += (s, e) => Fail(e.Exception, false);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Fail(e.ExceptionObject, true);
            Log.Add("--- Start " + Assembly.GetExecutingAssembly().GetName().Version + ", " + Environment.OSVersion + ", .NET " + Environment.Version);
            try { System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12; } catch { }
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) Ui.S = Math.Max(1, g.DpiX / 96f);
            string sc = Environment.GetEnvironmentVariable("AUXEL_SKALA"); if (sc != null) Ui.S = float.Parse(sc, System.Globalization.CultureInfo.InvariantCulture);
            if (App.RunNewer(args)) return; // zainstalowana kopia jest nowsza niż ten plik
            bool admin = Admin.IsAdmin, restarted = args.Contains("--restart");
            if (args.Contains("--temp") && admin) CpuDriver.Enable();
            else if (admin && Store.LoadSettings().CpuTemp) App.UpdateAdmin();
            else if (!admin && !restarted && Admin.PawnIo && Store.LoadSettings().CpuTemp)
            {
                // temperatura procesora wymaga administratora; po odmowie program działa bez niej
                bool quiet = args.Contains("--tray"); mutex.ReleaseMutex();
                if (App.RunTask())
                {
                    if (quiet) return;
                    var seen = Signal("jestem"); for (int i = 0; i < 12; i++) { if (show != null) show.Set(); if (seen == null || seen.WaitOne(1000)) return; }
                    return;
                }
                if (!quiet && App.Elevate("--restart")) return;
                try { mutex.WaitOne(3000); } catch (AbandonedMutexException) { }
            }
            App.MoveStart();
            App app;
            try { app = new App(args.Contains("--tray"), show); }
            catch (Exception e) { Fail(e, true); Environment.Exit(1); return; }
            Application.Run(app);
            GC.KeepAlive(mutex);
        }

        // Auxel może działać jako administrator, a drugie kliknięcie ikony już nie.
        // Bez jawnych praw dla użytkownika Windows odmówiłby dostępu do wspólnej blokady.
        static Mutex OneMutex(out bool first)
        {
            const string n = @"Local\Ekranik.jeden"; // dawna nazwa zostaje: stara i nowa wersja nie mogą działać naraz
            try
            {
                var q = new System.Security.AccessControl.MutexSecurity();
                q.AddAccessRule(new System.Security.AccessControl.MutexAccessRule(System.Security.Principal.WindowsIdentity.GetCurrent().User, System.Security.AccessControl.MutexRights.FullControl, System.Security.AccessControl.AccessControlType.Allow));
                return new Mutex(true, n, out first, q);
            }
            catch (Exception e) { Log.Add("Blokada: " + e.Message); return new Mutex(true, n, out first); }
        }
        public static EventWaitHandle Signal(string name)
        {
            string n = @"Local\Ekranik." + name; bool fresh;
            try
            {
                var q = new System.Security.AccessControl.EventWaitHandleSecurity();
                q.AddAccessRule(new System.Security.AccessControl.EventWaitHandleAccessRule(System.Security.Principal.WindowsIdentity.GetCurrent().User, System.Security.AccessControl.EventWaitHandleRights.FullControl, System.Security.AccessControl.AccessControlType.Allow));
                return new EventWaitHandle(false, EventResetMode.AutoReset, n, out fresh, q);
            }
            catch { try { return new EventWaitHandle(false, EventResetMode.AutoReset, n); } catch { return null; } }
        }

        static bool told;
        /// Błąd nigdy nie może minąć po cichu: użytkownik widzi okno i może skopiować treść (Ctrl+C).
        static void Fail(object e, bool fatal)
        {
            Log.Add(e); if (told) return; told = true;
            string t = e.ToString(); if (t.Length > 1500) t = t.Substring(0, 1500);
            try { MessageBox.Show((fatal ? L.T("Auxel musi się zamknąć przez błąd.") : L.T("Wystąpił błąd, ale Auxel działa dalej.")) + L.T("\nNaciśnij Ctrl+C, aby skopiować tę wiadomość.\n\n") + t, L.T("Auxel – błąd")); } catch { }
        }
    }

    /// Program działający przy zegarze: okno można zamknąć, ekran działa dalej.
    public class App : ApplicationContext
    {
        public Settings Cfg; public List<Theme> Themes; public Theme Current; public LiveData Data; public DataView View; public ScreenLink Link;
        readonly NotifyIcon tray; MainForm win; readonly Control ui = new Control(); volatile bool quitting; string themeSaved;

        public App(bool hidden, EventWaitHandle show)
        {
            var h = ui.Handle; away.Tick += (s, e) => Away();
            Cfg = Store.LoadSettings(); Themes = Store.LoadThemes(); Current = Themes.FirstOrDefault(t => t.Id == Cfg.ThemeId) ?? Themes[0];
            Alerts.Rules = Cfg.AlertRules.ToList(); Sets = Store.LoadSets(); Adopt(); Data = new LiveData(Cfg); Eyes = new Watch(Data); Needs(); View = Environment.GetEnvironmentVariable("AUXEL_DEMO") != null ? (DataView)Auxel.MainForm.Demo : Data; Link = new ScreenLink(View, Current, Cfg); SetFill(); Link.Tune(Cfg.LinkChunk, Cfg.LinkBaud, Cfg.LinkRts, Cfg.CmdMs);
            Link.IdSaved = () => { Cfg.ChipOwn = Link.OwnId; Cfg.ChipFactory = Link.FactoryId; Store.Save(Cfg); };
            Link.TestSaved = (c, b, r, ms) => { Cfg.CmdMs = ms; Cfg.LinkChunk = c; Cfg.LinkBaud = b; Cfg.LinkRts = r; Store.Save(Cfg); };
            tray = new NotifyIcon { Icon = AppIcon(), Text = "Auxel", Visible = true };
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) Open(); };
            var m = new DarkMenu(); m.Opening += (s, e) => { Menu(m); e.Cancel = false; }; tray.ContextMenuStrip = m; Menu(m);
            if (show != null) new Thread(() => { while (!quitting) if (show.WaitOne(1000)) { if (quitting) { Link.Cut(); break; } try { ui.BeginInvoke((Action)(() => { if (quitting) return; Open(); Answer(); })); } catch { } } }) { IsBackground = true }.Start();
            try
            {
                SystemEvents.PowerModeChanged += (s, e) => { if (e.Mode == PowerModes.Suspend) Link.Sleep(true); if (e.Mode == PowerModes.Resume) { Link.Sleep(false); Data.SetPlace(Cfg.City, Cfg.Lat, Cfg.Lon); } };
                SystemEvents.SessionEnded += (s, e) => Quit(true, true); // dopiero gdy Windows naprawdę się zamyka; inny program mógł to jeszcze zatrzymać
            }
            catch (Exception e) { Log.Add(e); }
            if (!hidden) Open(); // najpierw okno, dopiero potem ekran i czujniki
            Log.Add("Okno gotowe"); Data.Start(); Link.Unsure = !Store.TookClean(); if (Cfg.HelloOn) Link.Play(Greeting(false), Cfg.HelloSec * 1000); Link.Start(); again = show; ThreadPool.QueueUserWorkItem(_ => Refresh());
            var u = new System.Windows.Forms.Timer { Interval = 20000 }; int n = 0; u.Tick += (s, e) => { u.Interval = 60000; if (n == 1) Updater.CleanUp(); if (n++ % 720 == 0 && Cfg.AutoUpdate) CheckUpdate(false, null); }; u.Start(); // co 12 godzin
            Eyes.Seen = f => { try { ui.BeginInvoke((Action)(() => Decide(f))); } catch { } }; Application.AddMessageFilter(new Hands { Used = () => touched = clock.Elapsed.TotalSeconds });
            tray.BalloonTipClicked += (s, e) => { if (waiting != null) { var v = waiting; waiting = null; ShowUpdate(v); } };
        }
        // ---------- powitanie i pożegnanie ----------

        EventWaitHandle again; public const string GreetFolder = "@powitanie";
        /// Motyw, który ekran pokazuje na co dzień, także gdy w oknie otwarte jest powitanie.
        Theme Home { get { return Current.Greeting ? Themes.FirstOrDefault(t => t.Id == Cfg.ThemeId && !t.Greeting) ?? Themes[0] : Current; } }
        /// Nieruszony wzór układa się tak jak motyw na ekranie: poziomo albo pionowo.
        Theme Greeting(bool bye) { var t = Themes.First(x => x.Id == GreetId(bye)); return t.BuiltIn && !t.Modified && Home.Portrait != t.Portrait ? Builtin.Greet(t.Id == Builtin.Bye, Home.Portrait) : t; }
        /// Wybrany motyw; gdy został usunięty albo przeniesiony, wraca domyślny.
        public string GreetId(bool bye) { string id = bye ? Cfg.ByeId : Cfg.HelloId; return Themes.Any(t => t.Id == id && t.Greeting) ? id : bye ? Builtin.Bye : Builtin.Hello; }
        public bool Greets(Theme t, bool bye) { return (bye ? Cfg.ByeOn : Cfg.HelloOn) && GreetId(bye) == t.Id; }
        /// Włącza ten motyw w miejsce poprzedniego albo wyłącza powitanie (pożegnanie) w ogóle.
        public void SetGreeting(Theme t, bool bye, bool on) { if (bye) { Cfg.ByeOn = on; if (on) Cfg.ByeId = t.Id; } else { Cfg.HelloOn = on; if (on) Cfg.HelloId = t.Id; } Store.Save(Cfg); GreetingsChanged(); }
        public void GreetingsChanged() { if (win != null) win.GreetingsChanged(); }
        public void PlayGreeting(Theme t) { Link.Play(t, (Greets(t, true) && !Greets(t, false) ? Cfg.ByeSec : Cfg.HelloSec) * 1000); }
        public bool Tall { get { return Home.Portrait; } }
        void Remember() { if (!Current.Greeting) Cfg.ThemeId = Current.Id; }
        readonly System.Windows.Forms.Timer away = new System.Windows.Forms.Timer { Interval = 2000 }; bool isAway;
        /// Powitanie otwarte do edycji nie zostaje na ekranie, gdy użytkownik przejdzie do innego programu.
        public void Focused(bool on)
        {
            away.Stop(); if (!on) { if (Current.Greeting && !quitting) away.Start(); return; }
            if (isAway) { isAway = false; Link.SetTheme(Current); }
        }
        void Away() { away.Stop(); if (quitting || !Current.Greeting || Form.ActiveForm != null) return; isAway = true; Link.SetTheme(Home); }

        // ---------- zestawy motywów ----------

        public SetFile Sets; public Watch Eyes; readonly Director boss = new Director(); readonly Stopwatch clock = Stopwatch.StartNew(); double touched = double.NegativeInfinity; ThemeSet inspected;
        public ThemeSet Auto { get { return Sets.Sets.FirstOrDefault(s => s.Id == Sets.Active); } }
        public string AutoState = ""; public Facts Facts { get { return Eyes.Last; } } public Facts FactsOther;
        /// Ruch użytkownika w oknie Auxela. Dopóki coś zmienia, podgląd mu nie ucieka.
        class Hands : IMessageFilter { public Action Used; public bool PreFilterMessage(ref Message m) { if (m.Msg == 0x201 || m.Msg == 0x204 || m.Msg == 0x100 || m.Msg == 0x20A) Used(); return false; } }

        // Foldery: domyślne (null), "Moje motywy" (pusty) i zestawy. Zestaw ma własne kopie, więc nic nie zabiera z pozostałych folderów.
        public static string FolderOf(Theme t) { return t.Greeting ? GreetFolder : t.BuiltIn ? null : t.Folder ?? ""; }
        public List<Theme> InFolder(string id)
        {
            var l = Themes.Where(t => FolderOf(t) == id).ToList(); var s = string.IsNullOrEmpty(id) ? null : Sets.Sets.FirstOrDefault(x => x.Id == id); if (s == null) return l;
            var order = s.All.SelectMany(c => c.Themes).ToList(); return l.OrderBy(t => { int i = order.IndexOf(t.Id); return i < 0 ? 999 : i; }).ToList();
        }
        public Theme CopyInto(ThemeSet s, Theme t)
        {
            if (FolderOf(t) == s.Id) return t; var c = t.Copy(); c.Id = Store.NewId(); c.Stock = t.BuiltIn ? t.Id : t.Stock; c.BuiltIn = false; c.Folder = s.Id; c.Touched = false; Themes.Add(c); Store.Save(c); return c;
        }
        /// Raz: osobne warunki "program A", "program B" w jednej pozycji, gdzie wystarczy dowolny, stają się jednym z listą. Działa tak samo.
        void Join()
        {
            if (Sets.Joined) return; Sets.Joined = true;
            foreach (var c in Sets.Sets.SelectMany(s => s.All).Where(c => c.Any))
                foreach (var g in c.Rules.Where(r => r.Kind == When.App && !r.Off && Rule.Keys(r.Source).Count > 0).GroupBy(r => r.Front).Where(g => g.Count() > 1).ToList())
                { var l = g.ToList(); l[0].Source = string.Join("|", l.SelectMany(r => Rule.Keys(r.Source)).Distinct().ToArray()); foreach (var r in l.Skip(1)) c.Rules.Remove(r); }
            Store.Save(Sets);
        }
        /// Zestawy sprzed wersji 1.23 wskazywały oryginały. Dostają kopie, razem ze zmianami, a oryginały wracają do swoich folderów.
        void Adopt()
        {
            Join();
            Template(false);
            foreach (var t in Themes) if (!t.BuiltIn && !string.IsNullOrEmpty(t.Folder) && !t.Greeting && !Sets.Sets.Any(s => s.Id == t.Folder)) { t.Folder = ""; Store.Save(t); }
            bool any = false;
            foreach (var s in Sets.Sets)
            {
                var made = new Dictionary<string, string>();
                foreach (var c in s.All) for (int i = 0; i < c.Themes.Count; i++)
                    {
                        var t = Themes.FirstOrDefault(q => q.Id == c.Themes[i]); if (t == null || FolderOf(t) == s.Id) continue; string id; any = true;
                        if (!made.TryGetValue(t.Id, out id)) { var k = CopyInto(s, t); k.Touched = !t.BuiltIn || t.Modified; Store.Save(k); made[t.Id] = id = k.Id; if (Current == t && Sets.Active == s.Id) Current = k; } c.Themes[i] = id;
                    }
            }
            if (any) Store.Save(Sets);
        }
        /// Wzór jest zawsze. Jego motywy powstają z domyślnych i trafiają na dysk dopiero, gdy ktoś je zmieni.
        void Template(bool renew)
        {
            var s = Sets.Sets.FirstOrDefault(x => x.IsTemplate); var fresh = ThemeSet.Template();
            if (s == null) Sets.Sets.Add(s = fresh); else if (renew || s.Stamp == s.Print()) { s.Name = fresh.Name; s.Cases = fresh.Cases; s.Rest = fresh.Rest; s.Stamp = fresh.Stamp; }
            foreach (var id in s.All.SelectMany(c => c.Themes).Distinct().ToList())
            {
                string p = ThemeSet.TemplateId + "-"; if (!id.StartsWith(p) || Themes.Any(t => t.Id == id)) continue; var b = Builtin.All().FirstOrDefault(t => t.Id == id.Substring(p.Length)); if (b == null) continue;
                b.Stock = b.Id; b.Id = id; b.Folder = s.Id; Themes.Add(b);
            }
        }
        public void ResetTemplate()
        {
            var s = Sets.Sets.First(x => x.IsTemplate); foreach (var t in InFolder(s.Id)) { Themes.Remove(t); Store.Delete(t); } Template(true); boss.Reset();
            var same = Themes.FirstOrDefault(t => t.Id == Current.Id); if (!Themes.Contains(Current)) { if (win != null) win.Forget(); if (Auto == null) Use(same ?? Themes[0]); else Show(same ?? Themes[0]); } SetsChanged();
        }
        public ThemeSet Twin(ThemeSet s)
        {
            var n = new ThemeSet { Id = Store.NewId(), Name = (s.IsTemplate ? L.T("Neonowe miasto") : s.Name) + L.T(" (kopia)") }; var made = new Dictionary<string, string>();
            Func<Case, Case> copy = c => { var k = new Case { Any = c.Any, Every = c.Every, Rules = c.Rules.Select(r => r.Copy()).ToList() }; foreach (var id in c.Themes) { var t = Themes.FirstOrDefault(q => q.Id == id); if (t == null) continue; string to; if (!made.TryGetValue(id, out to)) { var x = CopyInto(n, t); if (t.Touched) { x.Touched = true; Store.Save(x); } made[id] = to = x.Id; } k.Themes.Add(to); } return k; };
            n.Cases = s.Cases.Select(copy).ToList(); n.Rest = copy(s.Rest); int at = Sets.Sets.FindIndex(x => x.IsTemplate); Sets.Sets.Insert(at < 0 ? Sets.Sets.Count : at, n); SetsChanged(); return n;
        }
        Theme before; static readonly TourData sample = new TourData();
        /// Pokaz zestawu: motyw na ekranie i podglądzie z przykładowymi odczytami. null kończy i wraca do poprzedniego motywu.
        public void Tour(Theme t)
        {
            if (t == null) { if (before == null) return; var b = before; before = null; Link.Sample = null; if (win != null) win.Data(View); Show(Themes.Contains(b) ? b : Themes[0]); return; }
            if (before == null) before = Current; Link.Sample = sample; if (win != null) win.Data(sample); Show(t);
        }

        /// Kopie, których zestaw już nie używa: zmienione trafiają do "Moich motywów", niezmienione znikają.
        public void Tidy(ThemeSet s) { foreach (var t in InFolder(s.Id)) if (!s.Has(t.Id)) Release(t); Settle(); }
        void Release(Theme t) { if (t.Touched) { t.Folder = ""; Store.Save(t); } else { Themes.Remove(t); Store.Delete(t); } }
        void Settle() { if (Themes.Contains(Current)) return; var t = Themes.FirstOrDefault(q => q.Id == Current.Stock) ?? Themes[0]; if (win != null) win.Forget(); if (Auto == null) Use(t); else Show(t); }
        public bool AskDrop(IWin32Window w, ThemeSet s)
        {
            bool own = InFolder(s.Id).Any(t => t.Touched);
            return MessageBox.Show(w, L.T("Usunąć zestaw i jego kopie motywów?") + "\n" + (own ? L.T("Motywy, które w nim zmieniałeś, trafią do folderu Moje motywy.") : L.T("Motywy domyślne i Twoje własne zostaną.")), "Auxel", MessageBoxButtons.OKCancel) == DialogResult.OK;
        }

        void Needs()
        {
            var a = Auto; var sets = new[] { a, inspected }.Where(s => s != null).Distinct().ToList(); var rules = sets.SelectMany(s => s.Cases).SelectMany(c => c.Rules).Where(r => !r.Off || inspected != null).ToList();
            Eyes.WantRunning = rules.Any(r => (r.Kind == When.App || r.Kind == When.Game) && !r.Front); Eyes.WantGames = rules.Any(r => r.Kind == When.Game); Eyes.Games = Sets.Games; Eyes.NotGames = Sets.NotGames; Data.SetExtra(rules.SelectMany(r => r.Needs()));
            // dane wszystkich motywów zestawu są gotowe, zanim motyw się pokaże
            Data.SetNeeds(new[] { Current }.Concat(a == null ? new Theme[0] : Themes.Where(t => a.Has(t.Id))).Distinct().ToArray()); bool fps = Data.Wants("fps."), wake = fps && !Eyes.On; Eyes.WantFps = fps; Eyes.On = sets.Count > 0 || fps; if (wake) Eyes.Wake();
        }
        public void SetsChanged(bool list = true) { Store.Save(Sets); Needs(); if (list && win != null) win.SetsChanged(); }
        public void SetAuto(ThemeSet s) { Sets.Active = s == null ? "" : s.Id; boss.Reset(); AutoState = s == null ? "" : L.T("Automatycznie"); touched = double.NegativeInfinity; if (s == null) { Remember(); Store.Save(Cfg); } SetsChanged(); Eyes.Wake(); }
        public void Inspect(ThemeSet s, bool on) { inspected = on ? s : null; if (!on) touched = double.NegativeInfinity; Needs(); Eyes.Wake(); }
        /// Kliknięty motyw. Z włączonego zestawu: tylko podejrzenie, automatyka wróci sama. Spoza niego: wybór na stałe.
        public void Pick(Theme t) { var a = Auto; if (t.Greeting || a != null && a.Has(t.Id)) { touched = clock.Elapsed.TotalSeconds; Show(t); return; } if (a != null) SetAuto(null); Use(t); }
        void Show(Theme t) { Current = t; isAway = false; Remember(); Needs(); Link.SetTheme(t); if (win != null) win.ThemeChanged(); }
        void Decide(Facts f)
        {
            if (quitting || before != null) return; if (!f.Mine && f.Front != "") FactsOther = f; var a = Auto; if (a == null) return; double t = clock.Elapsed.TotalSeconds;
            string id = boss.Decide(a, f, t, x => Themes.Any(q => q.Id == x)); bool busy = f.Mine && win != null && (inspected != null || t - touched < (win.Busy ? 600 : 60));
            var to = id == null ? null : Themes.FirstOrDefault(q => q.Id == id); if (!busy && to != null && to != Current) Show(to);
            string s = busy && to != null && to != Current ? L.T("Czeka, aż skończysz zmiany") : boss.Now == null ? L.T("Nic nie pasuje") : boss.Because.Count == 0 ? boss.Now.Themes.Count > 1 ? L.T("Na zmianę") : L.T("Automatycznie") : string.Join(", ", boss.Because.Select(r => r.Text()).ToArray());
            if (s != AutoState) { AutoState = s; if (win != null) win.SetsState(); }
        }
        public ThemeSet NewSet(int ready)
        {
            var s = new ThemeSet { Id = Store.NewId(), Name = ready == 1 ? L.T("Praca, muzyka, granie") : L.T("Mój zestaw") };
            Func<string, string> Of = id => CopyInto(s, Themes.First(t => t.Id == id)).Id;
            if (ready == 1)
            {
                s.Cases.Add(new Case { Themes = { Of("neon") }, Rules = { Rule.New(When.Game), Rule.New(When.Load) } }); s.Cases.Add(new Case { Themes = { Of("plyta") }, Rules = { Rule.New(When.Music) } }); s.Rest.Themes.AddRange(new[] { Of("noc"), Of("pogoda") });
            }
            else s.Rest.Themes.Add(CopyInto(s, Current).Id);
            int at = Sets.Sets.FindIndex(x => x.IsTemplate); Sets.Sets.Insert(at < 0 ? Sets.Sets.Count : at, s); SetsChanged(); return s;
        }
        public void DropSet(ThemeSet s) { if (Auto == s) SetAuto(null); Sets.Sets.Remove(s); foreach (var t in InFolder(s.Id).Concat(Themes.Where(q => !q.BuiltIn && q.Folder == s.Id)).Distinct().ToList()) Release(t); Settle(); SetsChanged(); }

        NewVersion waiting; bool asking;
        /// manual: użytkownik kliknął „Sprawdź teraz”, więc dostaje odpowiedź także wtedy, gdy nic nowego nie ma.
        public void CheckUpdate(bool manual, Action<string> tell)
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                NewVersion v = null; string msg = null;
                try { v = Updater.Check(); if (v == null) msg = L.T("Masz najnowszą wersję ") + Updater.Short(Updater.Mine) + "."; }
                catch (System.Net.WebException e) { var r = e.Response as System.Net.HttpWebResponse; Log.Add("Aktualizacje: " + e.Message); msg = r != null && r.StatusCode == System.Net.HttpStatusCode.NotFound ? L.T("Repozytorium z aktualizacjami jeszcze nie istnieje.") : L.T("Nie mogę sprawdzić. Brak połączenia z GitHubem."); }
                catch (Exception e) { Log.Add("Aktualizacje: " + e.Message); msg = L.T("Opis nowej wersji jest nieprawidłowy."); }
                try
                {
                    ui.BeginInvoke((Action)(() =>
                    {
                        if (tell != null) tell(msg ?? ""); if (v == null || quitting || (!manual && Cfg.SkipVersion == v.Number.ToString())) return;
                        if (manual || (win != null && win.Visible && Form.ActiveForm == win)) { ShowUpdate(v); return; }
                        waiting = v; tray.ShowBalloonTip(10000, L.T("Nowa wersja Auxela ") + Updater.Short(v.Number), L.T("Kliknij, aby zobaczyć zmiany i zaktualizować."), ToolTipIcon.None);
                    }));
                }
                catch { }
            });
        }
        void ShowUpdate(NewVersion v) { if (asking) return; asking = true; waiting = null; try { using (var f = new UpdateForm(this, v)) { if (win != null && win.Visible) f.ShowDialog(Form.ActiveForm ?? win); else f.ShowDialog(); } } finally { asking = false; } }
        public void Relaunch()
        {
            try { Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--restart") { UseShellExecute = false }); } catch (Exception e) { Log.Add(e); MessageBox.Show(L.T("Nowa wersja jest gotowa. Uruchom Auxel ponownie."), "Auxel"); }
            Quit(false); Environment.Exit(0); // otwarte okna nie mogą zatrzymać starej wersji, bo trzyma port ekranu
        }
        static void Answer() { try { using (var a = Program.Signal("jestem")) { a.Set(); Thread.Sleep(50); } } catch { } }

        void Menu(DarkMenu m)
        {
            m.Items.Clear(); m.Item(L.T("Otwórz Auxel"), Open);
            var top = m.Item(L.T("Motyw"), null);
            Action<string, string> add = (id, name) => { var l = InFolder(id); if (l.Count == 0) return; var t = m.Item(name, null, false, top); foreach (var x in l) { var y = x; m.Item(x.Title, () => { if (Auto != null) SetAuto(null); Use(y); }, x == Current, t); } };
            add("", L.T("Moje motywy")); add(null, L.T("Domyślne")); foreach (var q in Sets.Sets) add(q.Id, q.Title);
            foreach (var s in Sets.Sets) { var q = s; m.Item(L.T("Automatycznie: ") + s.Title, () => SetAuto(Auto == q ? null : q), Auto == s); }
            if (waiting != null) { var v = waiting; m.Item(L.T("Zaktualizuj do ") + Updater.Short(v.Number) + "…", () => ShowUpdate(v)); }
            m.Items.Add(new ToolStripSeparator()); m.Item(L.T("Zakończ"), () => Quit());
        }
        public void Open() { Open(null); }
        void Open(MainForm old)
        {
            if (win == null) { win = new MainForm(this); if (old != null) win.Take(old); win.FormClosed += (s, e) => { if (s != win) return; win = null; if (e.CloseReason == CloseReason.WindowsShutDown) return; if (Current.Greeting && !quitting) Show(Home); Hint(); GC.Collect(); }; win.Show(); }
            if (win.WindowState == FormWindowState.Minimized) win.WindowState = FormWindowState.Normal;
            win.Activate();
        }
        /// Zmiana języka od razu: nowe okno staje w miejscu starego, z tym samym zaznaczeniem i historią cofania.
        public void SetLang(string code)
        {
            if (code == L.Code) return; string from = L.Code;
            ui.BeginInvoke((Action)(() =>
            {
                L.Set(code); Cfg.Lang = code; Store.Save(Cfg); Link.TestText = null; if (Cfg.City == "Warszawa" || Cfg.City == "Warsaw" || Cfg.City == "华沙") { Cfg.City = L.T("Warszawa"); Cfg.CityId = 756135; Store.Save(Cfg); Data.SetPlace(Cfg.City, Cfg.Lat, Cfg.Lon); } else MoveCity(from, code);
                var old = win; if (old != null) { win = null; Open(old); old.Close(); old.Dispose(); } Edited();
            }));
        }
        /// Nazwa miasta w nowym języku. Bez internetu zostaje poprzednia.
        void MoveCity(string from, string to)
        {
            int id = Cfg.CityId; string city = Cfg.City; double la = Cfg.Lat, lo = Cfg.Lon;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    if (id == 0) { var p = LiveData.FindPlaces(city, from).FirstOrDefault(x => Math.Abs(x.Lat - la) < .05 && Math.Abs(x.Lon - lo) < .05); if (p == null) return; id = p.Id; }
                    string n = LiveData.PlaceName(id, to); if (string.IsNullOrEmpty(n)) return;
                    ui.BeginInvoke((Action)(() => { if (L.Code != to || Cfg.Lat != la || Cfg.Lon != lo) return; Cfg.City = n; Cfg.CityId = id; Store.Save(Cfg); Data.SetPlace(n, la, lo); }));
                }
                catch (Exception e) { Log.Add("Nazwa miasta: " + e.Message); }
            });
        }
        void Hint()
        {
            if (quitting || Cfg.TrayHintShown) return; Cfg.TrayHintShown = true; Store.Save(Cfg);
            tray.ShowBalloonTip(6000, L.T("Auxel działa dalej"), L.T("Znajdziesz go przy zegarze. Aby go wyłączyć, kliknij ikonę prawym przyciskiem i wybierz „Zakończ”."), ToolTipIcon.None);
        }
        public void SetFill() { Link.FillBlack = Cfg.FillOn && Cfg.FillBlack; Link.FillWhite = Cfg.FillOn && Cfg.FillWhite; Renderer.PureBlack = Link.FillBlack && Cfg.PureBlack; }
        public void Use(Theme t) { Current = t; isAway = false; Remember(); Store.Save(Cfg); Needs(); Link.SetTheme(t); if (win != null) win.ThemeChanged(); }
        public void Edited() { Needs(); Link.SetTheme(Current); }
        /// bye: z pożegnaniem na ekranie. session: Windows się zamyka i daje na wszystko około 5 s.
        public void Quit(bool bye = true, bool session = false)
        {
            if (quitting) return; quitting = true; bye &= Cfg.ByeOn; var sw = Stopwatch.StartNew();
            if (bye) Link.Leave(Greeting(true), Cfg.ByeSec * 1000, session ? 3800 : Cfg.ByeSec * 1000 + 4000);
            if (win != null) win.Close();
            tray.Visible = false; var end = new Thread(() => { try { Eyes.Dispose(); Data.Dispose(); } catch (Exception e) { Log.Add(e); } }) { IsBackground = true };
            if (session) end.Start(); else Eyes.Dispose();
            // ponowne uruchomienie programu przerywa pożegnanie
            if (bye) while (!Link.Left(50) && sw.ElapsedMilliseconds < 15000) { if (session ? sw.ElapsedMilliseconds > 4300 : again != null && again.WaitOne(0)) { Link.Cut(); break; } }
            if (session) { if (!bye) Link.Dispose(); Log.Add("Koniec sesji Windows, " + sw.ElapsedMilliseconds + " ms"); tray.Dispose(); ExitThread(); return; }
            Link.Dispose(); if (Link.Left(0)) Store.LeaveClean(); Data.Dispose(); tray.Dispose(); ExitThread();
        }

        public static Icon AppIcon()
        {
            try { using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("auxel.ico")) return new Icon(s, SystemInformation.SmallIconSize); }
            catch (Exception e) { Log.Add(e); return SystemIcons.Application; }
        }

        // ---------- start z Windows ----------

        // Autostart to zawsze zwykły wpis użytkownika, więc Windows pokazuje go w Ustawieniach > Aplikacje > Autostart
        // i w Menedżerze zadań. Jeśli potrzebne są uprawnienia administratora, wpis uruchamia program,
        // a ten przekazuje start zadaniu w Harmonogramie, które działa bez pytania o zgodę.
        const string RUN = @"Software\Microsoft\Windows\CurrentVersion\Run", OFF = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run", NAME = "Auxel", TASK = "AuxelAdministrator", OLDTASK = "Ekranik";
        const string OLDNAME = "Ekranik", OLDADMIN = "EkranikAdministrator"; // nazwy sprzed wersji 2.0
        static string LocalDir { get { return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); } }
        static string AdminDir { get { return Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles); } }
        static bool HasTask(string n) { return Sch("/Query /TN " + n) == 0; }
        /// Wpis, który istnieje i nie jest wyłączony w Ustawieniach Windows.
        public static bool AutoStart
        {
            get
            {
                try
                {
                    using (var k = Registry.CurrentUser.OpenSubKey(RUN)) if (k == null || k.GetValue(NAME) == null) return HasTask(OLDTASK);
                    using (var k = Registry.CurrentUser.OpenSubKey(OFF)) { var v = k == null ? null : k.GetValue(NAME) as byte[]; return v == null || v.Length == 0 || (v[0] & 1) == 0; }
                }
                catch (Exception e) { Log.Add(e); return false; }
            }
        }
        /// Start z Windows ustawiony pod dawną nazwą przechodzi na nową. Zadanie administratora może przenieść tylko administrator.
        public static void MoveStart()
        {
            try
            {
                bool had, on = true, task = false; using (var k = Registry.CurrentUser.OpenSubKey(RUN)) had = k != null && k.GetValue(OLDNAME) != null;
                if (!had && !Admin.IsAdmin) return; task = HasTask(OLDADMIN); if (task && !Admin.IsAdmin) return;
                if (had)
                {
                    using (var k = Registry.CurrentUser.OpenSubKey(OFF)) { var v = k == null ? null : k.GetValue(OLDNAME) as byte[]; on = v == null || v.Length == 0 || (v[0] & 1) == 0; }
                    if (on && !SetAutoStart(true)) return;
                    using (var k = Registry.CurrentUser.CreateSubKey(RUN)) k.DeleteValue(OLDNAME, false); using (var k = Registry.CurrentUser.CreateSubKey(OFF)) k.DeleteValue(OLDNAME, false);
                    Log.Add("Start z Windows przeniesiony na nową nazwę: " + (on ? "włączony" : "wyłączony"));
                }
                if (task) Log.Add("Usunięto dawne zadanie: " + Sch("/Delete /F /TN " + OLDADMIN));
            }
            catch (Exception e) { Log.Add(e); }
        }
        public static bool SetAutoStart(bool on)
        {
            try
            {
                if (HasTask(OLDTASK)) { if (!Admin.IsAdmin) return false; Sch("/Delete /F /TN " + OLDTASK); }
                using (var k = Registry.CurrentUser.CreateSubKey(OFF)) k.DeleteValue(NAME, false);
                using (var k = Registry.CurrentUser.CreateSubKey(RUN))
                {
                    if (!on) { k.DeleteValue(NAME, false); return true; }
                    string f = HasTask(TASK) ? Path.Combine(AdminDir, "Auxel", "Auxel.exe") : CopyTo(LocalDir, Application.ExecutablePath);
                    k.SetValue(NAME, "\"" + f + "\" --tray"); return true;
                }
            }
            catch (Exception e) { Log.Add(e); return false; }
        }
        /// Tryb administratora: kopia w Program Files (nikt bez uprawnień jej nie podmieni) i zadanie, które ją uruchamia.
        public static bool SetAdminMode(bool on)
        {
            if (!Admin.IsAdmin) return false;
            try
            {
                bool auto = AutoStart;
                if (on) { if (!MakeTask(CopyTo(AdminDir, Application.ExecutablePath))) return false; } else Sch("/Delete /F /TN " + TASK);
                if (auto) SetAutoStart(true); return true;
            }
            catch (Exception e) { Log.Add(e); return false; }
        }
        /// Po nowej wersji odświeża kopię i zadanie, a stary sposób autostartu zamienia na widoczny w Ustawieniach.
        public static void UpdateAdmin()
        {
            try
            {
                string f = Path.Combine(AdminDir, "Auxel", "Auxel.exe"); var mine = Assembly.GetExecutingAssembly().GetName().Version;
                if (HasTask(OLDTASK) || !HasTask(TASK) || !File.Exists(f) || AssemblyName.GetAssemblyName(f).Version < mine) Log.Add("Tryb administratora odświeżony: " + SetAdminMode(true));
            }
            catch (Exception e) { Log.Add(e); }
        }
        /// Start jako administrator bez pytania o zgodę, jeśli zadanie uruchamia tę samą wersję programu.
        public static bool RunTask()
        {
            try
            {
                string f = Path.Combine(AdminDir, "Auxel", "Auxel.exe");
                return File.Exists(f) && AssemblyName.GetAssemblyName(f).Version == Assembly.GetExecutingAssembly().GetName().Version && Sch("/Run /TN " + TASK) == 0;
            }
            catch (Exception e) { Log.Add(e); return false; }
        }
        /// Zadanie z pliku XML, bo domyślne ustawienia zatrzymują program po 3 dniach i na zasilaniu z baterii.
        static bool MakeTask(string exe)
        {
            Func<string, string> X = System.Security.SecurityElement.Escape;
            string user = X(System.Security.Principal.WindowsIdentity.GetCurrent().Name), f = Path.Combine(Path.GetDirectoryName(exe), "zadanie.xml");
            File.WriteAllText(f, "<?xml version=\"1.0\" encoding=\"UTF-16\"?><Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">" +
                "<Triggers />" +
                "<Principals><Principal id=\"Author\"><UserId>" + user + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>" +
                "<Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><ExecutionTimeLimit>PT0S</ExecutionTimeLimit></Settings>" +
                "<Actions Context=\"Author\"><Exec><Command>" + X(exe) + "</Command><Arguments>--tray --restart</Arguments></Exec></Actions></Task>", System.Text.Encoding.Unicode);
            try { return Sch("/Create /F /TN " + TASK + " /XML \"" + f + "\"") == 0; } finally { File.Delete(f); }
        }
        public static bool RunNewer(string[] args)
        {
            foreach (var root in new[] { AdminDir, LocalDir })
                try
                {
                    string f = Path.Combine(root, "Auxel", "Auxel.exe"); if (!File.Exists(f) || AssemblyName.GetAssemblyName(f).Version <= Assembly.GetExecutingAssembly().GetName().Version) continue;
                    Process.Start(new ProcessStartInfo(f, string.Join(" ", args.Where(x => x == "--tray" || x == "--temp" || x == "--restart").Concat(new[] { "--czekaj" }).ToArray())) { UseShellExecute = false }); return true;
                }
                catch (Exception e) { Log.Add(e); }
            return false;
        }
        /// Po uruchomieniu nowszej wersji podmienia starszą kopię, która startuje razem z Windows.
        static void Refresh()
        {
            foreach (var root in new[] { Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolder.ProgramFiles })
                foreach (var name in new[] { "Auxel", OLDNAME }) // skróty mogą nadal prowadzić do kopii pod dawną nazwą
                try
                {
                    string f = Path.Combine(Environment.GetFolderPath(root), name, name + ".exe"), me = Application.ExecutablePath;
                    if (string.Equals(f, me, StringComparison.OrdinalIgnoreCase) || !File.Exists(f)) continue;
                    if (AssemblyName.GetAssemblyName(f).Version < Assembly.GetExecutingAssembly().GetName().Version) { CopyFile(me, f); Log.Add("Zaktualizowano kopię: " + f); }
                }
                catch (Exception e) { Log.Add("Aktualizacja kopii: " + e.Message); }
        }
        static string CopyTo(string root, string me)
        {
            string d = Path.Combine(root, "Auxel"), f = Path.Combine(d, "Auxel.exe"); Directory.CreateDirectory(d);
            if (!string.Equals(f, me, StringComparison.OrdinalIgnoreCase)) CopyFile(me, f);
            return f;
        }
        /// Kopiuje samą treść, jak instalator. File.Copy przeniósłby też znacznik "pobrano z internetu".
        static void CopyFile(string from, string to) { using (var i = File.OpenRead(from)) using (var o = File.Create(to)) i.CopyTo(o); }
        static int Sch(string a)
        {
            try { using (var p = Process.Start(new ProcessStartInfo("schtasks.exe", a) { CreateNoWindow = true, UseShellExecute = false })) { p.WaitForExit(8000); return p.HasExited ? p.ExitCode : -1; } }
            catch { return -1; }
        }
        public static bool Elevate(string args)
        {
            try { Process.Start(new ProcessStartInfo(Application.ExecutablePath, args) { Verb = "runas", UseShellExecute = true }); return true; }
            catch { return false; } // użytkownik kliknął „Nie”
        }
        /// Uruchamia tę kopię programu jako administrator i czeka na wynik. -1: użytkownik odmówił.
        public static int ElevateWait(string args)
        {
            try { using (var p = Process.Start(new ProcessStartInfo(Application.ExecutablePath, args) { Verb = "runas", UseShellExecute = true })) { p.WaitForExit(); return p.ExitCode; } }
            catch { return -1; }
        }
        /// Jedno kliknięcie: zgoda Windows, sterownik, ponowny start z temperaturą procesora.
        public bool EnableCpuTemp() { return Elevate("--restart --temp"); }
        public void DisableCpuTemp() { Cfg.CpuTemp = false; Store.Save(Cfg); }
    }

    static class CpuDriver
    {
        /// Uruchamia dołączony, niezmieniony instalator PawnIO (podpisany przez autora sterownika).
        public static void Enable()
        {
            try
            {
                if (!Admin.PawnIo)
                {
                    // Program Files: zwykły program nie podmieni tam pliku przed uruchomieniem
                    string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Auxel"), f = Path.Combine(d, "PawnIO_setup.exe"); Directory.CreateDirectory(d);
                    using (var r = Assembly.GetExecutingAssembly().GetManifestResourceStream("PawnIO_setup.exe")) using (var o = File.Create(f)) r.CopyTo(o);
                    try
                    {
                        using (var p = Process.Start(new ProcessStartInfo(f, "-install -silent") { UseShellExecute = false }))
                        {
                            bool done = p.WaitForExit(120000); Log.Add("Instalator PawnIO: " + (done ? "kod " + p.ExitCode : "nie zakończył się w 2 minuty"));
                            if (done && p.ExitCode == 3010) MessageBox.Show(L.T("Sterownik jest zainstalowany. Uruchom ponownie komputer, żeby zobaczyć temperaturę procesora."), "Auxel");
                        }
                    }
                    finally { try { File.Delete(f); } catch { } }
                }
                if (!Admin.PawnIo) { MessageBox.Show(L.T("Nie udało się zainstalować sterownika PawnIO. Reszta programu działa normalnie.\nSzczegóły są w Ustawieniach, w dzienniku błędów."), "Auxel"); return; }
                var s = Store.LoadSettings(); s.CpuTemp = true; Store.Save(s);
                Log.Add("Tryb administratora: " + App.SetAdminMode(true));
            }
            catch (Exception e) { Log.Add(e); MessageBox.Show(L.T("Nie udało się włączyć temperatury procesora.\n") + e.Message, "Auxel"); }
        }
    }

    public class MainForm : Form
    {
        public static readonly DemoData Demo = new DemoData();
        readonly App app; readonly Canvas canvas; readonly Panel left, right, list, mid, head; readonly FlowLayoutPanel tools;
        readonly Lbl status, brText; readonly Slider bright; readonly Btn undo, redo, restore, gear, lang, newBtn, more;
        readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer(), save = new System.Windows.Forms.Timer();
        readonly Stack<Theme> back = new Stack<Theme>(), fwd = new Stack<Theme>(); NumField nx, ny, nw, nh; bool dirty; string lastEdit; DateTime lastEditAt; Color statusCol = Ui.Dim;
        Theme T { get { return app.Current; } }
        static int U(int v) { return Ui.U(v); }

        public MainForm(App a)
        {
            app = a; Text = "Auxel"; Icon = App.AppIcon(); BackColor = Ui.Bg; ForeColor = Ui.Ink; Font = new Font("Segoe UI", 9); AutoScaleMode = AutoScaleMode.None; KeyPreview = true; Ui.DarkTitle(this);
            var wa = Screen.FromPoint(Cursor.Position).WorkingArea; Size = new Size(Math.Min(wa.Width - 20, U(1240)), Math.Min(wa.Height - 20, U(800))); MinimumSize = new Size(Math.Min(U(960), wa.Width - 20), Math.Min(U(580), wa.Height - 20)); StartPosition = FormStartPosition.CenterScreen;

            head = new Panel { BackColor = Ui.Side }; left = new Panel { BackColor = Ui.Side }; right = new Panel { BackColor = Ui.Side, AutoScroll = true }; list = new Panel { BackColor = Ui.Side, AutoScroll = true }; mid = new Panel { BackColor = Ui.Bg };
            Ui.DarkScroll(right); Ui.DarkScroll(list);
            status = new Lbl("", 15) { Tint = Ui.Ink }; gear = new Btn(L.T("Ustawienia"), () => { using (var s = new SettingsForm(app)) s.ShowDialog(this); GreetingsChanged(); }) { Quiet = true };
            lang = new Btn(L.Name(L.Code), () => { var m = new DarkMenu(); foreach (var c in L.Codes) { var k = c; m.Item(L.Name(c), () => app.SetLang(k), c == L.Code); } m.Under(lang); }) { Quiet = true, Left = true, Arrow = true }; lang.Width += U(14);
            head.Controls.AddRange(new Control[] { status, lang, gear });
            head.Paint += (s, e) => { lock (Renderer.Gdi) { Ui.Quality(e.Graphics); using (var b = new SolidBrush(statusCol)) e.Graphics.FillEllipse(b, U(20), head.Height / 2f - U(4), U(9), U(9)); } };
            newBtn = new Btn(L.T("Nowy motyw"), NewTheme); more = new Btn(L.T("Więcej"), ThemeMenu) { Arrow = false };
            left.Controls.AddRange(new Control[] { list, newBtn, more });

            canvas = new Canvas { Data = app.View, Theme = T, Picked = BuildProps, Before = () => Snapshot(null), Moved = () => { ShowPos(); app.Edited(); Mark(); }, Commit = () => { }, Context = ElementMenu };
            tools = new FlowLayoutPanel { BackColor = Ui.Bg, WrapContents = true };
            tools.Controls.Add(new Lbl(L.T("Dodaj:"), 15) { Tint = Ui.Dim, BackColor = Ui.Bg, Width = Math.Max(U(48), Ui.TextW(L.T("Dodaj:"), Ui.F(15)) + U(6)), Height = U(32), Margin = new Padding(0, 0, U(4), U(6)) });
            Add(L.T("Wartość"), () => new Element { Kind = Kind.Value, Source = "cpu.load", W = 120, H = 44, Size = 40 });
            Add(L.T("Pasek"), () => new Element { Kind = Kind.Bar, Source = "cpu.load", W = 180, H = 12, Radius = 6 });
            Add(L.T("Pierścień"), () => new Element { Kind = Kind.Ring, Source = "gpu.load", W = 120, H = 120, Thickness = 12 });
            Add(L.T("Wykres"), () => new Element { Kind = Kind.Chart, Source = "cpu.load", W = 200, H = 90 });
            Add(L.T("Zegar"), () => new Element { Kind = Kind.Value, Source = "time", W = 200, H = 70, Size = 76 });
            Add(L.T("Tarcza"), () => new Element { Kind = Kind.Clock, W = 160, H = 160, Color2 = "#66FFFFFF" });
            Add(L.T("Pogoda"), () => new Element { Kind = Kind.WeatherIcon, Source = "0", W = 90, H = 90, Color2 = "#FFD166" });
            Add(L.T("Kalendarz"), () => new Element { Kind = Kind.Calendar, W = 210, H = 200, Size = 19, Color2 = "#99FFFFFF" });
            Add(L.T("Okładka"), () => new Element { Kind = Kind.Cover, W = 140, H = 140, Radius = 10 });
            Add(L.T("Obraz lub GIF"), () => new Element { Kind = Kind.Picture, W = 200, H = 134 });
            Add(L.T("Napis"), () => new Element { Kind = Kind.Text, Text = "Napis", W = 140, H = 34, Size = 26 });
            Add(L.T("Wiadomości"), () => new Element { Kind = Kind.Notify, Source = "messenger", W = 72, H = 72, Seconds = 6, Radius = 14, Color2 = "#F0262A30", WarnColor = "#E8372F" });
            Add(L.T("Prostokąt"), () => new Element { Kind = Kind.Panel, W = 160, H = 90, Color = "#33FFFFFF", Radius = 10 });
            undo = new Btn(L.T("Cofnij"), Undo) { BackColor = Ui.Bg, Quiet = true }; redo = new Btn(L.T("Ponów"), Redo) { BackColor = Ui.Bg, Quiet = true }; restore = new Btn(L.T("Przywróć oryginał"), Restore) { BackColor = Ui.Bg, Quiet = true };
            brText = new Lbl("", 15) { BackColor = Ui.Bg, Al = StringAlignment.Far };
            bright = new Slider(5, 100, app.Cfg.Brightness, v => { app.Cfg.Brightness = v; brText.Text = L.T("Jasność ") + v + "%"; app.Link.SetBrightness(v); }) { BackColor = Ui.Bg, Done = v => Store.Save(app.Cfg) };
            brText.Text = L.T("Jasność ") + app.Cfg.Brightness + "%";
            mid.Controls.AddRange(new Control[] { canvas, tools, undo, redo, restore, brText, bright });
            Controls.AddRange(new Control[] { head, left, right, mid });

            tick.Interval = 1000; tick.Tick += (s, e) => { if (WindowState != FormWindowState.Minimized) { canvas.Invalidate(); ShowStatus(); } }; tick.Start();
            save.Interval = 700; save.Tick += (s, e) => Flush();
            Resize += (s, e) => Arrange(); BuildList(); BuildProps(); ShowStatus(); Arrange(); Sync();
        }
        protected override void OnShown(EventArgs e) { base.OnShown(e); canvas.Focus(); }
        /// Przejmuje miejsce i stan poprzedniego okna.
        public void Take(MainForm o)
        {
            o.Flush(); StartPosition = FormStartPosition.Manual; Bounds = o.WindowState == FormWindowState.Normal ? o.Bounds : o.RestoreBounds; if (o.WindowState == FormWindowState.Maximized) WindowState = FormWindowState.Maximized;
            foreach (var t in o.back.Reverse()) back.Push(t); foreach (var t in o.fwd.Reverse()) fwd.Push(t); canvas.Sels.AddRange(o.canvas.Sels); BuildProps(); Sync();
        }
        protected override void OnActivated(EventArgs e) { base.OnActivated(e); app.Focused(true); }
        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); app.Focused(false); }
        protected override void OnFormClosing(FormClosingEventArgs e) { Flush(); tick.Stop(); save.Stop(); base.OnFormClosing(e); }
        protected override void Dispose(bool d) { if (d) { tick.Dispose(); save.Dispose(); } base.Dispose(d); }

        void Add(string name, Func<Element> make)
        {
            tools.Controls.Add(new Btn(name, () =>
            {
                Snapshot(null); var e = make(); e.X = (T.Width - e.W) / 2; e.Y = (T.Height - e.H) / 2;
                bool light = Col.Parse(T.Back).GetBrightness() > .6 && string.IsNullOrEmpty(T.BackImage);
                if (light) { if (e.Color == "#FFFFFF") e.Color = "#1C2024"; e.Color2 = e.Color2.Replace("33FFFFFF", "33000000").Replace("66FFFFFF", "66000000").Replace("99FFFFFF", "99000000"); if (e.Kind == Kind.Panel) e.Color = "#22000000"; }
                T.Items.Add(e); canvas.Sel = e; Changed(); BuildProps(); canvas.Focus();
                if (e.Kind == Kind.Picture) PickImage(p => { e.Path = p; Changed(); BuildProps(); }, false);
            }) { BackColor = Ui.Bg, Margin = new Padding(0, 0, U(6), U(6)) });
        }

        void Arrange()
        {
            int W = ClientSize.Width, H = ClientSize.Height, hh = U(50), lw = U(212), rw = U(300);
            head.SetBounds(0, 0, W, hh); gear.SetBounds(W - gear.Width - U(12), U(9), gear.Width, U(32)); lang.SetBounds(gear.Location.X - lang.Width - U(4), U(9), lang.Width, U(32)); status.SetBounds(U(38), 0, lang.Location.X - U(48), hh);
            left.SetBounds(0, hh + 1, lw, H - hh - 1); newBtn.SetBounds(U(14), left.Height - U(44), U(112), U(32)); more.SetBounds(U(132), left.Height - U(44), U(66), U(32)); list.SetBounds(0, 0, lw, left.Height - U(54));
            right.SetBounds(W - rw, hh + 1, rw, H - hh - 1); mid.SetBounds(lw, hh + 1, W - lw - rw, H - hh - 1);
            int mw = mid.Width, mh = mid.Height, p = U(18); tools.Width = mw - 2 * p; int th = tools.GetPreferredSize(new Size(tools.Width, 0)).Height;
            int bar = mh - U(46); undo.SetBounds(p, bar, undo.Width, U(32)); redo.SetBounds(undo.Right + U(4), bar, redo.Width, U(32)); restore.SetBounds(redo.Right + U(4), bar, restore.Width, U(32));
            int sw = U(150); bright.SetBounds(mw - p - sw, bar + U(3), sw, U(26)); brText.SetBounds(bright.Left - U(112), bar, U(104), U(32));
            tools.SetBounds(p, bar - th - U(4), tools.Width, th); canvas.SetBounds(0, 0, mw, tools.Top - U(2)); canvas.Invalidate();
        }

        void ShowStatus()
        {
            string s; Color c;
            switch (app.Link.State)
            {
                case LinkState.Connected: s = L.T("Ekran połączony (") + app.Link.Detail + ")"; c = Ui.Good; break;
                case LinkState.Busy: case LinkState.Error: s = app.Link.Detail; c = Ui.Bad; break;
                default: s = app.Link.Detail == "" ? L.T("Szukam ekranu…") : app.Link.Detail; c = Ui.Bad; break;
            }
            if (app.Data.WeatherError != null && T.Items.Any(i => i.Kind == Kind.WeatherIcon || (i.Source ?? "").StartsWith("weather."))) s += "   ·   " + L.T(app.Data.WeatherError);
            if (s != status.Text) status.Text = s; if (c != statusCol) { statusCol = c; head.Invalidate(); }
            int iv = Renderer.NeedsAnimation(T) ? 100 : Math.Max(100, Math.Min(1000, canvas.NextMs)); if (tick.Interval != iv) tick.Interval = iv;
        }

        // ---------- motywy ----------

        void BuildList()
        {
            list.SuspendLayout(); list.AutoScrollPosition = Point.Empty; var old = list.Controls.Cast<Control>().ToArray(); list.Controls.Clear(); foreach (var o in old) o.Dispose();
            int w = U(176), y = U(14);
            Action<ThemeSet, string, string, bool, Action<bool>> folder = (set, id, name, closed, keep) =>
            {
                var ts = app.InFolder(id); if (set == null && ts.Count == 0) return; Action fold = () => { keep(!closed); app.SetsChanged(); };
                var h = new SetHead(app, set, name, ts.Count, closed, w, set == null ? null : (Action)(() => EditSet(set)), fold) { Location = new Point(U(14), y) }; if (set != null) h.MouseUp += (s, e) => { if (e.Button == MouseButtons.Right) SetMenu(set); };
                list.Controls.Add(h); y += h.Height + U(8);
                if (!closed) foreach (var t in ts)
                    {
                        var c = new ThemeCard(t, w) { Active = t == T, Mark = MarkOf(t), Location = new Point(U(14), y) }; var tt = t;
                        c.MouseClick += (s, e) => { if (tt != T) { Flush(); app.Pick(tt); } if (e.Button == MouseButtons.Right) ThemeMenu(); };
                        list.Controls.Add(c); y += c.Height + U(8);
                    }
                y += U(4);
            };
            foreach (var s in app.Sets.Sets) { var q = s; folder(q, q.Id, q.Title, q.Closed, v => q.Closed = v); }
            folder(null, App.GreetFolder, L.T("Start i koniec"), app.Sets.GreetClosed, v => app.Sets.GreetClosed = v);
            folder(null, "", L.T("Moje motywy"), app.Sets.MineClosed, v => app.Sets.MineClosed = v); folder(null, null, L.T("Domyślne"), app.Sets.StockClosed, v => app.Sets.StockClosed = v);
            list.ResumeLayout();
        }
        string MarkOf(Theme t) { if (!t.Greeting) return ""; bool a = app.Greets(t, false), b = app.Greets(t, true); return a && b ? L.T("start i koniec") : a ? L.T("start") : b ? L.T("koniec") : ""; }
        public void GreetingsChanged() { foreach (var c in list.Controls.OfType<ThemeCard>()) { c.Mark = MarkOf(c.Theme); c.Invalidate(); } if (T.Greeting && canvas.Sel == null) BuildProps(); }
        public void ThemeChanged()
        {
            Flush(); back.Clear(); fwd.Clear(); canvas.Theme = T; canvas.Sel = null;
            foreach (var c in list.Controls.OfType<ThemeCard>()) { c.Active = c.Theme == T; c.Invalidate(); if (c.Active) list.ScrollControlIntoView(c); }
            BuildProps(); canvas.Invalidate(); ShowStatus(); Sync();
        }
        // ---------- zestawy ----------

        /// Motyw na podglądzie został usunięty, więc nie ma czego zapisywać.
        public void Forget() { dirty = false; save.Stop(); }
        public void Data(DataView d) { canvas.Data = d; canvas.Invalidate(); }
        public bool Busy { get { return canvas.Sels.Count > 0; } }
        public void SetsChanged() { if (!IsHandleCreated) return; BeginInvoke((Action)(() => { if (IsDisposed) return; int at = -list.AutoScrollPosition.Y; BuildList(); list.AutoScrollPosition = new Point(0, at); })); }
        public void SetsState() { foreach (var h in list.Controls.OfType<SetHead>()) h.Invalidate(); }
        void EditSet(ThemeSet s) { Flush(); bool twin; using (var f = new SetForm(app, s)) { f.ShowDialog(this); if (f.Removed) app.DropSet(s); if (f.Reset) app.ResetTemplate(); twin = f.Twin; } if (twin) EditSet(app.Twin(s)); }
        void SetMenu(ThemeSet s)
        {
            var m = new DarkMenu(); m.Item(L.T("Otwórz zestaw"), () => EditSet(s)); m.Item(L.T("Przełączaj automatycznie"), () => app.SetAuto(app.Auto == s ? null : s), app.Auto == s);
            m.Item(L.T("Powiel"), () => EditSet(app.Twin(s))); if (s.IsTemplate) { m.Show(Cursor.Position); return; }
            m.Items.Add(new ToolStripSeparator()); m.Item(L.T("Usuń zestaw"), () => { if (app.AskDrop(this, s)) app.DropSet(s); }); m.Show(Cursor.Position);
        }

        void AddTheme(Theme t) { Flush(); app.Themes.Add(t); Store.Save(t); app.Pick(t); BuildList(); foreach (var c in list.Controls.OfType<ThemeCard>()) if (c.Active) list.ScrollControlIntoView(c); }
        void NewTheme()
        {
            var m = new DarkMenu();
            m.Item(L.T("Pusty, poziomy"), () => AddTheme(new Theme { Id = Store.NewId(), Name = L.T("Mój motyw") })); m.Item(L.T("Pusty, pionowy"), () => AddTheme(new Theme { Id = Store.NewId(), Name = L.T("Mój motyw"), Portrait = true }));
            m.Item(L.T("Kopia bieżącego motywu"), Duplicate);
            var g = m.Item(L.T("Powitanie lub pożegnanie"), null); Action<string, Func<Theme>> add = (name, make) => m.Item(name, () => { var t = make(); t.Id = Store.NewId(); t.Name = L.T("Mój ekran"); t.BuiltIn = false; ToGreetings(t); }, false, g);
            add(L.T("Pusty, poziomy"), () => new Theme { Back = "#000000" }); add(L.T("Pusty, pionowy"), () => new Theme { Back = "#000000", Portrait = true }); add(L.T("Na wzór powitania"), () => Builtin.Greet(false, app.Tall)); add(L.T("Na wzór pożegnania"), () => Builtin.Greet(true, app.Tall));
            m.Items.Add(new ToolStripSeparator());
            m.Item(L.T("Gotowy zestaw: praca, muzyka, granie"), () => EditSet(app.NewSet(1))); m.Item(L.T("Gotowy zestaw: Neonowe miasto"), () => EditSet(app.Twin(app.Sets.Sets.First(x => x.IsTemplate)))); m.Item(L.T("Nowy zestaw"), () => EditSet(app.NewSet(0))); m.Show(newBtn, new Point(0, -m.PreferredSize.Height - 4));
        }
        Theme Twin() { var t = T.Copy(); t.Id = Store.NewId(); t.Name = T.Title + L.T(" (kopia)"); t.Stock = ""; t.Folder = ""; t.BuiltIn = false; t.Touched = true; return t; }
        void Duplicate() { var t = Twin(); if (T.Greeting) ToGreetings(t); else AddTheme(t); }
        void ToGreetings(Theme t) { t.Folder = App.GreetFolder; t.Touched = true; if (app.Sets.GreetClosed) { app.Sets.GreetClosed = false; Store.Save(app.Sets); } AddTheme(t); }
        void ThemeMenu()
        {
            var m = new DarkMenu(); m.Item(T.Greeting || string.IsNullOrEmpty(App.FolderOf(T)) ? L.T("Powiel motyw") : L.T("Skopiuj do Moich motywów"), Duplicate);
            if (T.Greeting)
            {
                var t = T; m.Item(L.T("Pokazuj przy starcie"), () => app.SetGreeting(t, false, !app.Greets(t, false)), app.Greets(t, false)); m.Item(L.T("Pokazuj przy zamykaniu"), () => app.SetGreeting(t, true, !app.Greets(t, true)), app.Greets(t, true));
                m.Item(L.T("Skopiuj do Moich motywów"), () => AddTheme(Twin()));
            }
            else m.Item(L.T("Skopiuj do Start i koniec"), () => ToGreetings(Twin()));
            if (app.Sets.Sets.Count > 0)
            {
                var sub = m.Item(L.T("Skopiuj do zestawu"), null); var now = T;
                foreach (var s in app.Sets.Sets.Where(x => x.Id != App.FolderOf(now))) { var q = s; m.Item(s.Title, () => { Flush(); string id = app.CopyInto(q, now).Id; if (q.Rest.Themes.Count == 0) q.Rest.Themes.Add(id); else q.Cases.Add(new Case { Themes = { id } }); app.SetsChanged(); EditSet(q); }, false, sub); }
                if (sub.DropDownItems.Count == 0) m.Items.Remove(sub);
            }
            m.Item(L.T("Zapisz motyw do pliku…"), () => { using (var d = new SaveFileDialog { Filter = L.T("Motyw Auxela|*.auxel;*.ekranik").Replace(";*.ekranik", ""), DefaultExt = "auxel", FileName = string.Concat(T.Title.Split(Path.GetInvalidFileNameChars())) + ".auxel" }) if (d.ShowDialog(this) == DialogResult.OK) try { Store.Export(T, d.FileName); } catch (Exception e) { Say(L.T("Nie udało się zapisać pliku.\n") + e.Message); } });
            m.Item(L.T("Wczytaj motyw z pliku…"), () => { using (var d = new OpenFileDialog { Filter = L.T("Motyw Auxela|*.auxel;*.ekranik") }) if (d.ShowDialog(this) == DialogResult.OK) { var t = Store.Import(d.FileName); if (t == null) Say(L.T("Ten plik nie jest motywem Auxela.")); else if (T.Greeting) ToGreetings(t); else AddTheme(t); } });
            m.Items.Add(new ToolStripSeparator());
            var del = m.Item(L.T("Usuń motyw"), () =>
            {
                if (MessageBox.Show(this, L.T("Usunąć motyw „") + T.Title + L.T("”? Tego nie da się cofnąć."), "Auxel", MessageBoxButtons.OKCancel, MessageBoxIcon.None, MessageBoxDefaultButton.Button2) != DialogResult.OK) return;
                dirty = false; var t = T; var near = app.InFolder(App.FolderOf(t)).Where(q => q != t).Concat(app.Themes.Where(q => q != t)).First(); app.Themes.Remove(t); Store.Delete(t); foreach (var s in app.Sets.Sets) { foreach (var c in s.All) c.Themes.Remove(t.Id); s.Cases.RemoveAll(c => c.Themes.Count == 0); } app.SetsChanged(false); app.Pick(near); BuildList();
            }); del.Enabled = !T.BuiltIn;
            m.Show(Cursor.Position);
        }
        void Say(string s) { MessageBox.Show(this, s, "Auxel"); }
        void Restore()
        {
            var o = Builtin.All().FirstOrDefault(b => b.Id == (T.BuiltIn ? T.Id : T.Stock)); if (o == null) return;
            Snapshot(null); Apply(o); T.Touched = false; Flush(); if (T.BuiltIn) { Store.Delete(T); T.Modified = false; } Sync();
        }

        // ---------- zmiany, cofanie, zapis ----------

        /// key: seria drobnych zmian tego samego pola (np. przesuwanie suwaka) to jeden krok cofania.
        void Snapshot(string key)
        {
            bool same = key != null && key == lastEdit && (DateTime.UtcNow - lastEditAt).TotalSeconds < 1.2; lastEdit = key; lastEditAt = DateTime.UtcNow; if (same) return;
            T.Touched = true; back.Push(T.Copy()); fwd.Clear(); Sync();
        }
        void Apply(Theme o)
        {
            var at = canvas.Sels.Select(x => T.Items.IndexOf(x)).ToList(); var c = o.Copy();
            T.Name = c.Name; T.Portrait = c.Portrait; T.Back = c.Back; T.Back2 = c.Back2; T.BackImage = c.BackImage; T.Dim = c.Dim; T.Palette = c.Palette; T.Items = c.Items;
            canvas.Sels.Clear(); canvas.Sels.AddRange(at.Where(i => i >= 0 && i < T.Items.Count).Select(i => T.Items[i])); lastEdit = null; Changed(); BuildProps(); Arrange();
        }
        void Undo() { if (back.Count == 0) return; fwd.Push(T.Copy()); Apply(back.Pop()); Sync(); }
        void Redo() { if (fwd.Count == 0) return; back.Push(T.Copy()); Apply(fwd.Pop()); Sync(); }
        void Mark() { dirty = true; save.Stop(); save.Start(); }
        void Changed() { app.Edited(); Mark(); canvas.Invalidate(); Sync(); }
        void Flush()
        {
            save.Stop(); if (!dirty) return; dirty = false; var t = canvas.Theme; Store.Save(t);
            foreach (Control c in list.Controls) { var k = c as ThemeCard; if (k != null && k.Theme == t) k.Redraw(); }
            Sync();
        }
        void Sync() { undo.Enabled = back.Count > 0; redo.Enabled = fwd.Count > 0; restore.Visible = T.BuiltIn ? T.Modified || dirty : T.Stock != "" && T.Touched; }

        List<Element> Picks { get { return T.Items.Where(canvas.Sels.Contains).ToList(); } } // w kolejności warstw
        int NewGroup() { return T.Items.Count == 0 ? 1 : T.Items.Max(x => x.Group) + 1; }
        /// Grupa z jednym elementem przestaje być grupą.
        void Tidy() { foreach (var g in T.Items.Where(x => x.Group != 0).GroupBy(x => x.Group).ToList()) if (g.Count() < 2) foreach (var x in g) x.Group = 0; }
        bool CanGroup { get { var s = canvas.Sels; return s.Count > 1 && !(s[0].Group != 0 && s.All(x => x.Group == s[0].Group)); } }
        bool CanUngroup { get { return canvas.Sels.Any(x => x.Group != 0); } }
        void Join() { if (!CanGroup) return; Snapshot(null); int g = NewGroup(); foreach (var x in canvas.Sels) x.Group = g; Tidy(); Changed(); BuildProps(); }
        void Split() { if (!CanUngroup) return; Snapshot(null); foreach (var x in canvas.Sels) x.Group = 0; Tidy(); Changed(); BuildProps(); }
        void Delete() { var p = Picks; if (p.Count == 0) return; Snapshot(null); T.Items.RemoveAll(p.Contains); Tidy(); canvas.Sel = null; Changed(); BuildProps(); }
        void Clone()
        {
            var p = Picks; if (p.Count == 0) return; Snapshot(null); var c = p.Select(x => x.Copy()).ToList(); int n = NewGroup();
            // kopia grupy jest osobną grupą
            foreach (var g in c.Where(x => x.Group != 0).GroupBy(x => x.Group).ToList()) { int id = g.Count() > 1 ? n++ : 0; foreach (var x in g.ToList()) x.Group = id; }
            foreach (var x in c) { x.X += 12; x.Y += 12; } T.Items.AddRange(c); canvas.Sels.Clear(); canvas.Sels.AddRange(c); Changed(); BuildProps();
        }
        void Order(bool front) { var p = Picks; if (p.Count == 0) return; Snapshot(null); T.Items.RemoveAll(p.Contains); T.Items.InsertRange(front ? T.Items.Count : 0, p); Changed(); }
        void SelectAll() { canvas.Sels.Clear(); canvas.Sels.AddRange(T.Items); BuildProps(); canvas.Invalidate(); }
        void Solo(Element x) { canvas.Sels.Clear(); canvas.Sels.Add(x); BuildProps(); canvas.Invalidate(); canvas.Focus(); }
        void ElementMenu(Point p)
        {
            if (canvas.Sels.Count == 0) return; var m = new DarkMenu(); if (CanGroup) m.Item(L.T("Zgrupuj"), Join); if (CanUngroup) m.Item(L.T("Rozgrupuj"), Split); if (m.Items.Count > 0) m.Items.Add(new ToolStripSeparator());
            m.Item(L.T("Powiel"), Clone); m.Item(L.T("Na wierzch"), () => Order(true)); m.Item(L.T("Pod spód"), () => Order(false)); m.Items.Add(new ToolStripSeparator()); m.Item(L.T("Usuń"), Delete); m.Show(canvas, p);
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys k)
        {
            bool typing = ActiveControl is Field || FocusedBox(this) != null;
            if (!typing)
            {
                if (k == (Keys.Control | Keys.Z)) { Undo(); return true; } if (k == (Keys.Control | Keys.Y)) { Redo(); return true; }
                if (k == (Keys.Control | Keys.D)) { Clone(); return true; } if (k == Keys.Delete) { Delete(); return true; }
                if (k == (Keys.Control | Keys.G)) { Join(); return true; } if (k == (Keys.Control | Keys.Shift | Keys.G)) { Split(); return true; } if (k == (Keys.Control | Keys.A)) { SelectAll(); return true; }
                if (k == Keys.Escape && canvas.Sels.Count > 0) { canvas.Sel = null; BuildProps(); canvas.Invalidate(); return true; }
            }
            return base.ProcessCmdKey(ref msg, k);
        }
        static TextBox FocusedBox(Control c) { foreach (Control x in c.Controls) { var t = x as TextBox; if (t != null && t.Focused) return t; var r = FocusedBox(x); if (r != null) return r; } return null; }

        // ---------- panel po prawej ----------

        int py; static int PW { get { return U(264); } }
        void Row(int h, params Control[] cs) { int n = cs.Length, gap = U(8), w = (PW - gap * (n - 1)) / n; for (int i = 0; i < n; i++) { cs[i].SetBounds(U(16) + i * (w + gap), py, w, h); right.Controls.Add(cs[i]); } py += h + U(8); }
        void Title(string s) { Row(U(28), new Lbl(s, 19, true) { Tint = Ui.Ink }); }
        void Label(string s) { py += U(4); Row(U(18), new Lbl(s, 14)); py -= U(3); }
        void Note(string s) { var l = new Lbl(s, 14) { Wrap = true }; Row(l.Fit(PW), l); }
        void Set(string key, Action a) { Snapshot(key); a(); Changed(); }

        Btn Drop(string text, Action<DarkMenu> fill) { Btn b = null; b = new Btn(text, () => { var m = new DarkMenu(); fill(m); m.Under(b); }) { Left = true, Arrow = true }; return b; }
        Btn Colour(string text, Func<string> get, Action<string> set, bool alpha = true)
        {
            Btn b = null; b = new Btn(text, () =>
            {
                Flush(); string old = get(); var c = Col.Parse(old); var used = new List<Color> { Color.FromArgb(255, Col.Parse(T.Back)) }; if (T.Back2 != "") used.Add(Col.Parse(T.Back2));
                foreach (var i in T.Items) { if (i.Kind == Kind.Picture || i.Kind == Kind.Notify) continue; used.Add(Col.Parse(i.Color)); if (i.Kind != Kind.Text && i.Kind != Kind.Value && i.Kind != Kind.Panel) used.Add(Col.Parse(i.Color2)); if (i.Warn > 0 || i.Kind == Kind.Clock || i.Kind == Kind.Calendar) used.Add(Col.Parse(i.WarnColor)); }
                // zmiana widoczna od razu na podglądzie i na ekranie; do historii cofania trafia dopiero wynik
                Action<Color> show = n => { set(Col.Hex(n)); b.Chip = n; b.Invalidate(); app.Edited(); canvas.Invalidate(); };
                using (var d = new ColorPicker(text, c, alpha, used, app.Cfg.Recent.Select(x => Col.Parse(x)), show))
                {
                    var wa = Screen.FromControl(this).WorkingArea; var p = PointToScreen(new Point(right.Left, right.Top)); // nad panelem ustawień, żeby nie zasłaniać podglądu
                    d.Location = new Point(Math.Max(wa.Left, Math.Min(wa.Right - d.Width, p.X + right.Width - d.Width)), Math.Max(wa.Top, Math.Min(wa.Bottom - d.Height, p.Y)));
                    bool ok = d.ShowDialog(this) == DialogResult.OK; string res = Col.Hex(d.Result); set(old);
                    if (ok && res != Col.Hex(c)) { app.Cfg.Recent.Remove(res); app.Cfg.Recent.Insert(0, res); if (app.Cfg.Recent.Count > 10) app.Cfg.Recent.RemoveRange(10, app.Cfg.Recent.Count - 10); Store.Save(app.Cfg); Set(null, () => set(res)); BuildProps(); }
                    else { b.Chip = c; b.Invalidate(); app.Edited(); canvas.Invalidate(); }
                }
            }) { Chip = Col.Parse(get()) }; return b;
        }
        void SlideRow(string name, int min, int max, int v, string suffix, Action<int> set)
        {
            py += U(4); var l = new Lbl(name + ": " + v + suffix, 14); Row(U(18), l); py -= U(6);
            Row(U(26), new Slider(min, max, Math.Max(min, Math.Min(max, v)), x => { l.Text = name + ": " + x + suffix; Set(name, () => set(x)); }));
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
                foreach (var s in g) { var x = s; m.Item(s.Name, () => { Set(null, () => e.Source = x.Id); BuildProps(); }, e.Source == s.Id, p); }
            }
        }
        static string KindName(Element e)
        {
            var s = Sources.Get(e.Source); string n = s == null ? "" : s.Name;
            switch (e.Kind)
            {
                case Kind.Text: return L.T("Napis: ") + e.Shown; case Kind.Value: return n; case Kind.Bar: return L.T("Pasek: ") + n; case Kind.Ring: return L.T("Pierścień: ") + n; case Kind.Chart: return L.T("Wykres: ") + n;
                case Kind.Notify: return L.T("Wiadomości: ") + Alerts.Label(e.Source); case Kind.Clock: return L.T("Tarcza zegara"); case Kind.WeatherIcon: return L.T("Ikona pogody"); case Kind.Calendar: return L.T("Kalendarz"); case Kind.Cover: return L.T("Okładka albumu"); case Kind.Picture: return L.T("Obraz"); default: return L.T("Prostokąt");
            }
        }

        void BuildProps()
        {
            right.SuspendLayout(); right.AutoScrollPosition = Point.Empty; var old = right.Controls.Cast<Control>().ToArray(); right.Controls.Clear(); foreach (var o in old) { var q = o; BeginInvokeSafe(q.Dispose); }
            py = U(14); nx = ny = nw = nh = null; var e = canvas.Sel;
            if (canvas.Sels.Count > 1) ManyProps(); else if (e == null) ThemeProps(); else ElementProps(e);
            right.Controls.Add(new Ctl { Bounds = new Rectangle(0, py, 1, U(12)) }); right.ResumeLayout();
        }
        void BeginInvokeSafe(Action a) { if (IsHandleCreated) BeginInvoke(a); else a(); }

        void ThemeProps()
        {
            if (T.Greeting) GreetProps();
            Title(L.T("Motyw")); Label(L.T("Nazwa")); Row(U(32), new Field(T.Title, s => { Set("name", () => T.Name = s); foreach (var c in list.Controls.OfType<ThemeCard>()) c.Invalidate(); }));
            Label(L.T("Ułożenie ekranu")); Row(U(32), new Btn(L.T("Poziomo"), () => Turn(false)) { Primary = !T.Portrait }, new Btn(L.T("Pionowo"), () => Turn(true)) { Primary = T.Portrait });
            Row(U(30), new Toggle(L.T("Obróć o 180°"), app.Cfg.Flip, v => { app.Cfg.Flip = v; Store.Save(app.Cfg); app.Link.SetFlip(v); }));
            if (T.Palette > 0)
            {
                Label(L.T("Wariant kolorów")); for (int i = 0; i < Builtin.Palettes.Length; i += 2) Row(U(32), Enumerable.Range(i, 2).Select(k => (Control)new Btn(L.T(Builtin.PaletteNames[k]), () => { Set(null, () => Builtin.Recolor(T, k + 1)); BuildProps(); }) { Chip = Col.Parse(Builtin.Palettes[k][0]), Primary = false, Quiet = T.Palette != k + 1 }).ToArray());
            }
            Label(L.T("Tło")); Row(U(32), Colour(L.T("Kolor"), () => T.Back, s => T.Back = s, false), Colour(L.T("Przejście"), () => T.Back2 == "" ? T.Back : T.Back2, s => T.Back2 = s, false));
            if (T.Back2 != "") Row(U(32), new Btn(L.T("Bez przejścia koloru"), () => { Set(null, () => T.Back2 = ""); BuildProps(); }));
            Row(U(32), new Btn(T.BackImage == "" ? L.T("Wybierz obraz lub GIF") : Path.GetFileName(T.BackImage), () => PickImage(p => { Set(null, () => T.BackImage = p); BuildProps(); }, false)));
            if (T.BackImage != "") { SlideRow(L.T("Przyciemnienie"), 0, 90, T.Dim, "%", v => T.Dim = v); Row(U(32), new Btn(L.T("Usuń obraz tła"), () => { Set(null, () => T.BackImage = ""); BuildProps(); })); }
            if (Renderer.IsAnimated(T.BackImage)) Note(L.T("Pełnoekranowa animacja odświeża się wolno, bo ekran ma powolne łącze. Mniejszy GIF jako element będzie płynniejszy."));
            Label(L.T("Elementy (kliknij, aby zaznaczyć)"));
            for (int i = T.Items.Count - 1; i >= 0; i--) { var x = T.Items[i]; Row(U(28), new Btn(KindName(x), () => { canvas.Sel = x; BuildProps(); canvas.Invalidate(); canvas.Focus(); }) { Left = true, Quiet = true }); py -= U(6); }
        }
        void GreetProps()
        {
            var tt = T; var c = app.Cfg; Title(L.T("Start i koniec"));
            foreach (bool bye in new[] { false, true })
            {
                bool k = bye, on = app.Greets(tt, k); Row(U(30), new Toggle(k ? L.T("Pokazuj przy zamykaniu") : L.T("Pokazuj przy starcie"), on, v => BeginInvokeSafe(() => app.SetGreeting(tt, k, v)))); if (!on) continue;
                Func<int, string> say = v => L.T("Czas na ekranie") + ": " + v + L.T(" s"); int now = Math.Max(2, Math.Min(10, k ? c.ByeSec : c.HelloSec)); py -= U(2); var l = new Lbl(say(now), 14); Row(U(18), l); py -= U(6);
                Row(U(26), new Slider(2, 10, now, v => { l.Text = say(v); if (k) c.ByeSec = v; else c.HelloSec = v; }) { Done = v => Store.Save(c) });
            }
            Row(U(32), new Btn(L.T("Odtwórz na ekranie"), () => { Flush(); app.PlayGreeting(tt); }) { Primary = true });
            Note(L.T("Na start i na koniec działa po jednym motywie. Włączenie tego zastępuje poprzedni."));
            if (app.Greets(tt, true)) Note(L.T("Przy wyłączaniu komputera Windows daje programom tylko kilka sekund, więc pożegnanie może trwać krócej.") + (T.BackImage != "" ? " " + L.T("Obraz w tle przesyła się do 3 s, dlatego lepiej sprawdza się jednolite tło.") : ""));
        }
        void Turn(bool p)
        {
            if (T.Portrait == p) return; int ow = T.Width, oh = T.Height;
            Set(null, () => { T.Portrait = p; foreach (var i in T.Items) { i.X = Math.Max(0, Math.Min(T.Width - 20, i.X * T.Width / ow)); i.Y = Math.Max(0, Math.Min(T.Height - 10, i.Y * T.Height / oh)); i.W = Math.Min(i.W, T.Width - i.X); i.H = Math.Min(i.H, T.Height - i.Y); } });
            BuildProps(); canvas.Invalidate();
        }

        void ManyProps()
        {
            var p = Picks; bool one = !CanGroup; Title(one ? L.T("Grupa") : L.T("Zaznaczono ") + p.Count);
            if (one) Row(U(32), new Btn(L.T("Rozgrupuj"), Split)); else if (CanUngroup) Row(U(32), new Btn(L.T("Zgrupuj"), Join) { Primary = true }, new Btn(L.T("Rozgrupuj"), Split)); else Row(U(32), new Btn(L.T("Zgrupuj"), Join) { Primary = true });
            Note(one ? L.T("Przesuwaj i skaluj całość myszą. Dwuklik na podglądzie wybiera jeden element z grupy.") : L.T("Możesz je razem przesuwać i skalować. Grupa zapamięta, że należą do siebie."));
            Note(L.T("Alt przy przeciąganiu kropki zachowuje proporcje."));
            Row(U(32), new Btn(L.T("Na wierzch"), () => Order(true)), new Btn(L.T("Pod spód"), () => Order(false))); Row(U(32), new Btn(L.T("Powiel"), Clone), new Btn(L.T("Usuń"), Delete));
            Label(L.T("Elementy (kliknij, aby zmienić jeden)"));
            for (int i = p.Count - 1; i >= 0; i--) { var x = p[i]; Row(U(28), new Btn(KindName(x), () => Solo(x)) { Left = true, Quiet = true }); py -= U(6); }
        }

        void ElementProps(Element e)
        {
            var k = e.Kind; var src = Sources.Get(e.Source); Title(k == Kind.Value ? L.T("Wartość") : KindName(e).Split(':', '：')[0]);
            bool text = k == Kind.Text || k == Kind.Value, num = k == Kind.Bar || k == Kind.Ring || k == Kind.Chart;
            if (k == Kind.Text) { Label(L.T("Treść")); Row(U(32), new Field(e.Shown, s => Set("text", () => { e.Text = s; e.Own = true; }))); }
            if (k == Kind.Value || num) { Label(L.T("Co pokazuje")); Row(U(32), Drop(src == null ? L.T("Wybierz") : src.Name, m => SourceMenu(m, e, num))); if (e.Source == "cpu.temp" || e.Source == "cpu.power") if (!(Admin.IsAdmin && Admin.PawnIo)) Note(L.T("Włącz ten odczyt w Ustawieniach, jednym przyciskiem.")); }
            if (k == Kind.Value && e.Source == "time")
            {
                Label(L.T("Format godziny")); Row(U(32), new Btn("24 h", () => { Set(null, () => e.H12 = false); BuildProps(); }) { Primary = !e.H12 }, new Btn("12 h", () => { Set(null, () => e.H12 = true); BuildProps(); }) { Primary = e.H12 });
                if (e.H12) Row(U(30), new Toggle(L.T("Pokaż AM/PM"), e.Unit, v => Set(null, () => e.Unit = v)));
            }
            if (k == Kind.WeatherIcon) { var d = new[] { L.T("Teraz"), L.T("Jutro"), L.T("Za 2 dni"), L.T("Za 3 dni") }; int n; int.TryParse(e.Source, out n); Label(L.T("Dzień")); Row(U(32), Drop(d[Math.Min(3, n)], m => { for (int i = 0; i < 4; i++) { string v = i.ToString(); m.Item(d[i], () => { Set(null, () => e.Source = v); BuildProps(); }, e.Source == v); } })); }
            if (k == Kind.Notify) NotifyProps(e);
            if (k == Kind.Picture)
            {
                Label(L.T("Plik lub folder")); if (e.Path != "") Note(Path.GetFileName(e.Path.TrimEnd('\\', '/'))); Row(U(32), new Btn(L.T("Obraz lub GIF"), () => PickImage(p => { Set(null, () => e.Path = p); BuildProps(); }, false)), new Btn(L.T("Folder zdjęć"), () => PickImage(p => { Set(null, () => e.Path = p); BuildProps(); }, true)));
                if (e.Path != "" && !Path.HasExtension(e.Path)) SlideRow(L.T("Zmiana zdjęcia co"), 5, 300, e.Seconds, L.T(" s"), v => e.Seconds = v);
            }
            if (text || k == Kind.Calendar)
            {
                Label(L.T("Czcionka")); Row(U(32), Drop(e.Font, m => { foreach (var f in Fonts.Names) { var x = f; m.Item(f, () => { Set(null, () => e.Font = x); BuildProps(); }, e.Font == f); } }));
                SlideRow(L.T("Wielkość"), 12, 180, e.Size, "", v => { e.Size = v; if (text && e.H < v * 1.05) e.H = (int)(v * 1.05); ShowPos(); });
            }
            if (text)
            {
                var fx = new[] { L.T("Brak"), L.T("Neonowa poświata"), L.T("Rozszczepienie barw"), L.T("Zakłócenia") };
                Label(L.T("Efekt")); Row(U(32), Drop(fx[Math.Max(0, Math.Min(3, e.Fx))], m => { for (int i = 0; i < 4; i++) { int v = i; m.Item(fx[i], () => { Set(null, () => { var o = T.Glitchy.Find(x => x != e && !x.Solo); e.Fx = v; if (v == 3) { if (!e.Solo && o != null) e.Seconds = o.Seconds; else if (e.Seconds == 20) e.Seconds = 8; } }); BuildProps(); }, e.Fx == v); } }));
                if (e.Fx == 3)
                {
                    // elementy, które zakłócają się razem, mają wspólną częstotliwość
                    SlideRow(L.T("Zakłócenia co"), 3, 60, e.Seconds, L.T(" s"), v => { e.Seconds = v; if (!e.Solo) foreach (var x in T.Glitchy) if (!x.Solo) x.Seconds = v; });
                    if (T.Glitchy.Count > 1) Row(U(30), new Toggle(L.T("Razem z innymi elementami"), !e.Solo, v => { Set(null, () => { e.Solo = !v; var o = T.Glitchy.Find(x => x != e && !x.Solo); if (v && o != null) e.Seconds = o.Seconds; }); BuildProps(); }));
                }
            }
            if (k == Kind.Panel)
            {
                var st = new[] { L.T("Pełne"), L.T("Ramka"), L.T("Pasy ostrzegawcze"), L.T("Linie") };
                Label(L.T("Wypełnienie")); Row(U(32), Drop(st[Math.Max(0, Math.Min(3, e.Style))], m => { for (int i = 0; i < 4; i++) { int v = i; m.Item(st[i], () => { Set(null, () => { e.Style = v; if (v == 1 && e.Thickness == 10) e.Thickness = 2; }); BuildProps(); }, e.Style == v); } }));
                if (e.Style == 1) SlideRow(L.T("Grubość"), 1, 20, e.Thickness, "", v => e.Thickness = v);
            }
            if (k == Kind.Bar) SlideRow(L.T("Liczba klocków (0 = ciągły)"), 0, 40, e.Segments, "", v => e.Segments = v);
            if (text && (src == null || !src.IsNumber))
            {
                var how = new[] { L.T("Pokazuj po kawałku"), L.T("Przewijaj płynnie"), L.T("Utnij") };
                Label(L.T("Gdy tekst się nie mieści")); Row(U(32), Drop(how[Math.Max(0, Math.Min(2, e.Overflow))], m => { for (int i = 0; i < 3; i++) { int v = i; m.Item(how[i], () => { Set(null, () => e.Overflow = v); BuildProps(); }, e.Overflow == v); } }));
            }
            if (text) { Label(L.T("Wyrównanie")); Row(U(32), Enumerable.Range(0, 3).Select(i => (Control)new Btn(new[] { L.T("Lewo"), L.T("Środek"), L.T("Prawo") }[i], () => { Set(null, () => e.Align = i); BuildProps(); }) { Primary = e.Align == i }).ToArray()); }
            if (k != Kind.Picture && k != Kind.Notify)
            {
                Label(L.T("Kolory"));
                if (k == Kind.Panel && e.Style > 1) Row(U(32), Colour(L.T("Kolor"), () => e.Color, s => e.Color = s), Colour(L.T("Pasy"), () => e.Color2, s => e.Color2 = s));
                else if (text || k == Kind.Panel) Row(U(32), Colour(L.T("Kolor"), () => e.Color, s => e.Color = s));
                else Row(U(32), Colour(k == Kind.WeatherIcon ? L.T("Chmura") : L.T("Główny"), () => e.Color, s => e.Color = s), Colour(k == Kind.WeatherIcon ? L.T("Słońce") : k == Kind.Chart ? L.T("Siatka") : k == Kind.Calendar || k == Kind.Clock ? L.T("Dodatkowy") : L.T("Tło"), () => e.Color2, s => e.Color2 = s));
                if (k == Kind.Clock || k == Kind.Calendar) Row(U(32), Colour(k == Kind.Clock ? L.T("Sekundnik") : L.T("Dziś i niedziele"), () => e.WarnColor, s => e.WarnColor = s));
            }
            if (k == Kind.Value && src != null && src.Unit != "") Row(U(30), new Toggle(L.T("Pokaż jednostkę"), e.Unit, v => Set(null, () => e.Unit = v)));
            if (k == Kind.Ring) SlideRow(L.T("Grubość"), 3, 40, e.Thickness, "", v => e.Thickness = v);
            if (k == Kind.Panel || k == Kind.Picture || k == Kind.Cover || k == Kind.Bar || (k == Kind.Notify && e.Sender))
            {
                Row(U(30), new Toggle(L.T("Ścięte rogi"), e.Cut, v => { Set(null, () => { e.Cut = v; if (v && e.Radius == 0) e.Radius = 12; }); BuildProps(); }));
                SlideRow(e.Cut ? L.T("Wielkość ścięcia") : L.T("Zaokrąglenie"), 0, 60, e.Radius, "", v => e.Radius = v);
            }
            if ((k == Kind.Value && src != null && src.IsNumber && src.Max > 0) || (num && src != null && src.Max > 0))
            {
                Row(U(30), new Toggle(L.T("Ostrzegaj kolorem"), e.Warn > 0, v => { Set(null, () => e.Warn = v ? (int)(src.Max * .85) : 0); BuildProps(); }));
                if (e.Warn > 0) Row(U(32), new NumField(L.T("Od"), e.Warn, 1, 10000, v => Set("warn", () => e.Warn = v)), Colour(L.T("Kolor"), () => e.WarnColor, s => e.WarnColor = s));
            }
            SlideRow(L.T("Krycie elementu"), 5, 100, e.Opacity, "%", v => e.Opacity = v);
            Label(L.T("Położenie i rozmiar"));
            nx = new NumField("X", e.X, -480, 480, v => Set("x", () => e.X = v)); ny = new NumField("Y", e.Y, -480, 480, v => Set("y", () => e.Y = v));
            nw = new NumField(L.T("Szer."), e.W, 1, 480, v => Set("w", () => e.W = v)); nh = new NumField(L.T("Wys."), e.H, 1, 480, v => Set("h", () => e.H = v));
            Row(U(32), nx, ny); Row(U(32), nw, nh);
            Note(L.T("Alt przy przeciąganiu kropki zachowuje proporcje. Ctrl i kliknięcie zaznacza kilka elementów."));
            Row(U(32), new Btn(L.T("Na wierzch"), () => Order(true)), new Btn(L.T("Pod spód"), () => Order(false))); Row(U(32), new Btn(L.T("Powiel"), Clone), new Btn(L.T("Usuń"), Delete));
            if (e.Group != 0) Row(U(32), new Btn(L.T("Cała grupa"), () => { canvas.Sel = e; BuildProps(); canvas.Invalidate(); canvas.Focus(); }), new Btn(L.T("Wyjmij z grupy"), Split));
        }
        void NotifyProps(Element e)
        {
            bool other = e.Source != "messenger" && e.Source != "slack" && e.Source != "discord"; Label(L.T("Aplikacja"));
            Row(U(32), Drop(other ? L.T("Inna aplikacja") : Alerts.Label(e.Source), m => { foreach (var v in new[] { "messenger", "slack", "discord", "" }) { var x = v; m.Item(x == "" ? L.T("Inna aplikacja") : Alerts.Label(x), () => { Set(null, () => e.Source = x); BuildProps(); }, x == "" ? other : e.Source == x); } }));
            if (other) { Label(L.T("Nazwa z powiadomień, np. WhatsApp")); Row(U(32), new Field(e.Source, s => Set("app", () => e.Source = s.Trim()))); }
            var how = new[] { L.T("Zawsze"), L.T("Gdy są nieprzeczytane"), L.T("Tylko przez chwilę") }; Label(L.T("Kiedy pokazywać"));
            Row(U(32), Drop(how[Math.Max(0, Math.Min(2, e.Show))], m => { for (int i = 0; i < 3; i++) { int v = i; m.Item(how[i], () => { Set(null, () => e.Show = v); BuildProps(); }, e.Show == v); } }));
            if (e.Show == 2) SlideRow(L.T("Znika po"), 2, 30, e.Seconds, L.T(" s"), v => e.Seconds = v);
            Row(U(30), new Toggle(L.T("Pokaż nadawcę"), e.Sender, v => { Set(null, () => { e.Sender = v; if (v && e.W < e.H * 2) { e.W = Math.Min(T.Width, e.H * 7 / 2); e.X = Math.Max(0, Math.Min(e.X, T.Width - e.W)); } else if (!v) e.W = e.H; }); BuildProps(); }));
            Row(U(32), Colour(L.T("Kółko"), () => e.WarnColor, s => e.WarnColor = s)); if (e.Sender) Row(U(32), Colour(L.T("Napisy"), () => e.Color, s => e.Color = s), Colour(L.T("Tło"), () => e.Color2, s => e.Color2 = s));
            Label(L.T("Ikona")); Row(U(32), new Btn(e.Path == "" ? L.T("Własny obrazek") : Path.GetFileName(e.Path), () => PickImage(p => { Set(null, () => e.Path = p); BuildProps(); }, false)), new Btn(L.T("Domyślna"), () => { Set(null, () => e.Path = ""); BuildProps(); }) { Enabled = e.Path != "" });
            Note(L.T("Liczy wiadomości, które przyszły, odkąd ostatnio otwierałeś aplikację."));
            Row(U(32), new Btn(L.T("Pokaż próbną wiadomość"), () => { app.Data.Alerts.Test(e.Source); app.Edited(); canvas.Invalidate(); }));
            Row(U(32), new Btn(L.T("Nie działa? Sprawdź, co widzę"), () => { using (var f = new AlertsForm(app, e.Source)) f.ShowDialog(this); }));
            if (app.Data.Alerts.Problem != null) { Note(L.T(app.Data.Alerts.Problem) + L.T(" Włącz dostęp aplikacji do powiadomień.")); Row(U(32), new Btn(L.T("Otwórz ustawienia Windows"), () => { try { Process.Start("ms-settings:privacy-notifications"); } catch (Exception x) { Log.Add(x); } })); }
            if (e.Source == "messenger") Note(L.T("Messenger działa dziś przez przeglądarkę, więc włącz powiadomienia dla messenger.com albo facebook.com, nie dla obu naraz."));
        }
        void ShowPos() { var s = canvas.Sel; if (s == null || nx == null) return; nx.Show(s.X); ny.Show(s.Y); nw.Show(s.W); nh.Show(s.H); }
    }

    /// Podgląd na żywo: jakie powiadomienia widzi program i do czego je zalicza.
    public class AlertsForm : Form
    {
        readonly App app; readonly string key; readonly Lbl state, front; readonly Panel list; readonly System.Windows.Forms.Timer tm = new System.Windows.Forms.Timer { Interval = 700 }; string last;
        static int U(int v) { return Ui.U(v); }
        public AlertsForm(App a, string k)
        {
            app = a; key = k; Text = L.T("Co widzi Auxel"); Icon = App.AppIcon(); BackColor = Ui.Side; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false; AutoScaleMode = AutoScaleMode.None; Ui.DarkTitle(this);
            int w = U(560), x = U(20); ClientSize = new Size(w + 2 * x, U(520));
            state = new Lbl("", 15) { Tint = Ui.Ink, Bounds = new Rectangle(x, U(16), w, U(24)) }; front = new Lbl("", 14) { Bounds = new Rectangle(x, U(42), w, U(22)) };
            var tip = new Lbl(L.T("Poproś kogoś o wiadomość i patrz na listę. Jeśli się pojawi, ale nie jest liczona jako ") + Alerts.Label(key) + L.T(", kliknij przycisk obok niej."), 14) { Wrap = true, Bounds = new Rectangle(x, U(70), w, U(40)) };
            list = new Panel { BackColor = Ui.Side, AutoScroll = true, Bounds = new Rectangle(x, U(118), w, U(340)) }; Ui.DarkScroll(list);
            Controls.AddRange(new Control[] { state, front, tip, list });
            Controls.Add(new Btn(L.T("Kopiuj raport"), () => { try { Clipboard.SetText(app.Data.Alerts.Report()); } catch (Exception e) { Log.Add(e); } }) { Bounds = new Rectangle(x, U(472), U(150), U(32)) });
            Controls.Add(new Btn(L.T("Gotowe"), Close) { Primary = true, Bounds = new Rectangle(x + w - U(150), U(472), U(150), U(32)) });
            tm.Tick += (s, e) => Fill(); tm.Start(); FormClosed += (s, e) => tm.Dispose(); Fill();
        }
        void Fill()
        {
            var al = app.Data.Alerts; state.Text = L.T(al.Problem) ?? (al.InCenter < 0 ? L.T("Czekam na odpowiedź Windows…") : L.T("Dostęp do powiadomień działa. W centrum powiadomień: ") + al.InCenter);
            front.Text = L.T("Nowych: ") + al.Get(key).Count; var rs = al.Recent().Take(20).ToList();
            string now = string.Join(";", rs.Select(r => r.T.Id + ":" + Alerts.Matches(key, r.T)).ToArray()); if (now == last) return; last = now;
            var old = list.Controls.Cast<Control>().ToArray(); list.Controls.Clear(); foreach (var o in old) o.Dispose(); int y = 0, w = list.Width - U(22);
            if (rs.Count == 0) list.Controls.Add(new Lbl(L.T("Na razie nic. Jeśli wiadomość przyszła, a powiadomienie Windows nie wyskoczyło w rogu ekranu, trzeba je włączyć w przeglądarce i w Windows."), 15) { Wrap = true, Bounds = new Rectangle(0, U(10), w, U(60)) });
            foreach (var r in rs)
            {
                var t = r.T; string site = Alerts.Site(t), name = string.IsNullOrEmpty(t.App) ? (t.AppId == "" ? L.T("Nieznana aplikacja") : t.AppId) : t.App; bool hit = Alerts.Matches(key, t); string rule = Alerts.Rule(key, t);
                list.Controls.Add(new Lbl(r.At.ToString("HH:mm:ss") + "   " + name + (site == "" ? "" : "  ·  " + site), 15) { Tint = hit ? Ui.Good : Ui.Ink, Bounds = new Rectangle(0, y, w - U(200), U(32)) });
                if (!hit) list.Controls.Add(new Btn(L.T("Licz jako ") + Alerts.Label(key), () => Save(rule, true)) { Bounds = new Rectangle(w - U(190), y, U(190), U(32)) });
                else if (Alerts.Rules.Contains(rule)) list.Controls.Add(new Btn(L.T("Przestań liczyć"), () => Save(rule, false)) { Bounds = new Rectangle(w - U(190), y, U(190), U(32)) });
                else list.Controls.Add(new Lbl(L.T("liczone"), 14) { Tint = Ui.Good, Al = StringAlignment.Far, Bounds = new Rectangle(w - U(190), y, U(180), U(32)) });
                y += U(38);
            }
        }
        void Save(string rule, bool on) { app.Cfg.AlertRules.Remove(rule); if (on) app.Cfg.AlertRules.Add(rule); Alerts.Rules = app.Cfg.AlertRules.ToList(); Store.Save(app.Cfg); BeginInvoke((Action)(() => { last = null; Fill(); })); }
    }

    public class SettingsForm : Form
    {
        readonly App app; int y; static int U(int v) { return Ui.U(v); }
        public SettingsForm(App a)
        {
            app = a; Text = L.T("Ustawienia"); Icon = App.AppIcon(); BackColor = Ui.Side; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false; AutoScaleMode = AutoScaleMode.None; Ui.DarkTitle(this); Build();
        }
        void Put(Control c, int h, int x = 0, int w = 0) { c.SetBounds(U(22) + x, y, w > 0 ? w : U(416), h); Controls.Add(c); }
        void Head(string s) { y += U(12); Put(new Lbl(s, 17, true) { Tint = Ui.Ink }, U(24)); y += U(28); }
        Lbl Note(string s) { var l = new Lbl(s, 14) { Wrap = true }; int h = l.Fit(U(416)); Put(l, h); y += h + U(6); return l; }
        void Rebuild() { var old = Controls.Cast<Control>().ToArray(); Controls.Clear(); Build(); BeginInvoke((Action)(() => { foreach (var o in old) o.Dispose(); })); }

        void Build()
        {
            AutoScrollPosition = Point.Empty; y = U(6); Head(L.T("Pogoda"));
            var f = new Field(app.Cfg.City, null); Btn go = null; go = new Btn(L.T("Szukaj miasta"), () => Search(f.Box.Text, go)); Put(f, U(32), 0, U(284)); Put(go, U(32), U(292), U(124)); f.Box.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Search(f.Box.Text, go); } }; y += U(38);
            Note(L.T("Dane z serwisu Open-Meteo. Program wysyła tam tylko nazwę wyszukiwanego miasta i jego współrzędne."));

            Head(L.T("Uruchamianie")); Toggle t = null; t = new Toggle(L.T("Uruchamiaj razem z Windows"), App.AutoStart, v => { if (!App.SetAutoStart(v)) { MessageBox.Show(this, L.T("Nie udało się zmienić tego ustawienia. Uruchom program jako administrator i spróbuj ponownie."), "Auxel"); t.On = App.AutoStart; t.Invalidate(); } }); Put(t, U(30)); y += U(34);
            Note(L.T("Po włączeniu Auxel widać też w Ustawieniach Windows: Aplikacje > Autostart."));

            Head(L.T("Powitanie i pożegnanie")); Put(new Toggle(L.T("Powitanie przy starcie"), app.Cfg.HelloOn, v => { app.Cfg.HelloOn = v; Store.Save(app.Cfg); }), U(30)); y += U(32); Put(new Toggle(L.T("Pożegnanie przy zamykaniu"), app.Cfg.ByeOn, v => { app.Cfg.ByeOn = v; Store.Save(app.Cfg); }), U(30)); y += U(34);
            Note(L.T("Wygląd, napisy i czas zmienisz w głównym oknie, w folderze Start i koniec."));

            Head(L.T("Aktualizacje")); Put(new Toggle(L.T("Sprawdzaj nowe wersje automatycznie"), app.Cfg.AutoUpdate, v => { app.Cfg.AutoUpdate = v; Store.Save(app.Cfg); }), U(30)); y += U(34);
            var ver = new Lbl(L.T("Masz wersję ") + Updater.Short(Updater.Mine) + ".", 14) { Wrap = true }; Put(ver, U(38), U(162), U(254)); Put(new Btn(L.T("Sprawdź teraz"), () => { ver.Text = L.T("Sprawdzam…"); app.CheckUpdate(true, m => { if (!ver.IsDisposed) ver.Text = m == "" ? L.T("Jest nowa wersja.") : m; }); }), U(32), 0, U(150)); y += U(40);

            Head(L.T("Temperatura procesora")); bool adm = Admin.IsAdmin, drv = Admin.PawnIo;
            if (adm && drv)
            {
                Note(L.T("Włączona. Auxel działa jako administrator, bo Windows tego wymaga."));
                if (app.Cfg.CpuTemp) { Put(new Btn(L.T("Wyłącz od następnego uruchomienia"), () => { app.DisableCpuTemp(); App.SetAdminMode(false); Rebuild(); }), U(32)); y += U(38); }
                else Note(L.T("Wyłączona od następnego uruchomienia. Sterownik PawnIO usuniesz w Ustawieniach Windows, w sekcji Aplikacje."));
            }
            else
            {
                Note(L.T("Do jej odczytu potrzebny jest sterownik PawnIO. Jeden przycisk zainstaluje go i uruchomi Auxel ponownie jako administrator. Windows zapyta o zgodę."));
                Put(new Btn(L.T("Włącz temperaturę procesora"), () => { if (app.EnableCpuTemp()) { DialogResult = DialogResult.OK; Close(); app.Quit(false); } }) { Primary = true }, U(32)); y += U(38);
            }

            Head(L.T("Licznik FPS"));
            if (Admin.CanTrace) Note(L.T("Gotowy. Dodaj do motywu odczyt z grupy Gry. Pomiar rusza sam, gdy grasz."));
            else
            {
                Note(L.T("Windows pozwala mierzyć klatki tylko wybranym kontom. Jeden przycisk doda Twoje, a Windows zapyta o zgodę. Zadziała po ponownym zalogowaniu do Windows."));
                Btn fb = null; fb = new Btn(L.T("Włącz licznik FPS"), () =>
                {
                    fb.Enabled = false; string sid = System.Security.Principal.WindowsIdentity.GetCurrent().User.Value;
                    ThreadPool.QueueUserWorkItem(_ => { int r = App.ElevateWait("--fps " + sid); try { BeginInvoke((Action)(() => { if (fb.IsDisposed) return; fb.Text = r == 0 ? L.T("Gotowe. Zaloguj się ponownie do Windows") : L.T("Nie udało się. Spróbuj ponownie"); fb.Enabled = r != 0; })); } catch { } });
                }) { Primary = true }; Put(fb, U(32)); y += U(38);
            }
            Note(L.T("Klatki liczy dołączony program PresentMon firmy Intel. Czyta zdarzenia Windows i nie zmienia nic w grze. Niektóre gry z ochroną przed oszustwami mogą go zablokować, wtedy zobaczysz kreskę."));
            Note(L.T("Przy generowaniu klatek (DLSS, FSR, XeSS, AFMF) osobny odczyt pokazuje FPS samej gry. Gdy gra nie zdradza, które klatki są prawdziwe, widać w nim kreskę."));

            if (LiveData.SensorsOff) { Note(L.T("Odczyty karty graficznej są wyłączone, bo przy poprzednim uruchomieniu nie dokończyły się poprawnie.")); Put(new Btn(L.T("Spróbuj ponownie po restarcie programu"), () => { LiveData.SensorsRetry(); LiveData.SensorsOff = false; Rebuild(); }), U(32)); y += U(38); }

            Head(L.T("Ekran")); Btn port = null; port = new Btn(app.Cfg.Port == "auto" ? L.T("Port: wykrywaj sam") : L.T("Port: ") + app.Cfg.Port, () =>
            {
                var m = new DarkMenu(); foreach (var n in new[] { "auto" }.Concat(SerialPort.GetPortNames().Distinct().OrderBy(x => x))) { var p = n; m.Item(n == "auto" ? L.T("Wykrywaj sam") : n, () => { app.Cfg.Port = p; Store.Save(app.Cfg); app.Link.SetPort(p); port.Text = p == "auto" ? L.T("Port: wykrywaj sam") : L.T("Port: ") + p; }, app.Cfg.Port == n); } m.Under(port);
            }) { Left = true, Arrow = true }; Put(port, U(32), 0, U(204)); Put(new Btn(L.T("Zrestartuj ekran"), () => app.Link.Reset()), U(32), U(212), U(204)); y += U(38);
            Note(L.T("Restart pomaga, gdy obraz jest przesunięty albo pocięty."));
            var res = new Lbl(app.Link.TestText ?? L.T("Ekran przyjmuje teraz około ") + (int)(app.Link.Rate / 1024) + L.T(" KB/s."), 14) { Wrap = true };
            Put(new Btn(L.T("Zmierz i przyspiesz łącze"), () => { app.Link.Test(); }), U(32)); y += U(36); Put(res, U(38)); y += U(42);
            var tm = new System.Windows.Forms.Timer { Interval = 300 }; tm.Tick += (s, e) => { if (res.IsDisposed) { tm.Dispose(); return; } var x = app.Link.TestText; if (x != null && x != res.Text) res.Text = x; }; tm.Start(); FormClosed += (s, e) => tm.Dispose();
            Note(app.Link.ChipText == "" ? L.T("Program ekranu: jeszcze nieznany, bo ekran nie jest połączony.") : app.Link.ChipText + (app.Link.Own && app.Link.ChipVer < ChipForm.Newest ? L.T(" Jest nowszy: ") + ChipForm.Newest + "." : ""));
            Put(new Btn(L.T("Własny program ekranu…"), () => { using (var f2 = new ChipForm(app)) f2.ShowDialog(this); Rebuild(); }) { Primary = app.Link.Own && app.Link.ChipVer < ChipForm.Newest }, U(32), 0, U(204));
            Put(app.Link.Own ? new Btn(L.T("Rozpoznaj wyświetlacz"), () => app.Link.Relearn()) : new Btn(L.T("Sprawdź program"), () => app.Link.Check()), U(32), U(212), U(204)); y += U(38);
            if (app.Link.Own)
            {
                if (app.Link.Fast)
                {
                    if (app.Link.Tone > 0)
                    {
                        Btn tone = null; Func<int, string> name = n => L.T("Barwy: zestaw ") + n + " / " + ScreenLink.Tones;
                        tone = new Btn(name(app.Link.Tone), () => { tone.Text = name(app.Link.NextTone()); tone.Invalidate(); }) { Quiet = true }; Put(tone, U(32)); y += U(36);
                    }
                    Note(L.T("Jeśli obraz ma złe barwy albo jest odbity, przełącz:"));
                    Put(new Toggle(L.T("Odwrócone kolory"), app.Link.Look(0), v => app.Link.SetLook(0)), U(30)); y += U(32);
                    Put(new Toggle(L.T("Zamiana czerwonego z niebieskim"), app.Link.Look(1), v => app.Link.SetLook(1)), U(30)); y += U(32);
                    Put(new Toggle(L.T("Odbicie lustrzane"), app.Link.Look(2), v => app.Link.SetLook(2)), U(30)); y += U(32);
                }
            }
            else if (app.Cfg.FillBlack || app.Cfg.FillWhite)
            {
                Put(new Toggle(L.T("Szybka zmiana motywu"), app.Cfg.FillOn, v => { app.Cfg.FillOn = v; Store.Save(app.Cfg); app.SetFill(); app.Edited(); Rebuild(); }), U(30)); y += U(32);
                if (app.Cfg.FillOn && app.Cfg.FillBlack) { Put(new Toggle(L.T("Bardzo ciemne tła jako czerń (najszybciej)"), app.Cfg.PureBlack, v => { app.Cfg.PureBlack = v; Store.Save(app.Cfg); app.SetFill(); app.Edited(); }), U(30)); y += U(32); }
                Put(new Btn(L.T("Sprawdź ponownie, czy ekran to obsługuje"), FillTest), U(32)); y += U(38);
            }
            else { Put(new Btn(L.T("Włącz szybką zmianę motywu"), FillTest) { Primary = true }, U(32)); y += U(36); }
            if (app.Link.Own || app.Cfg.FillBlack || app.Cfg.FillWhite) { }
            else Note(L.T("Ekran zamaluje się na chwilę na czarno i na biało, a program zapyta, czy to widać."));
            Put(new Btn(L.T("Pokaż dziennik błędów"), () => { try { if (!File.Exists(Log.File)) MessageBox.Show(this, L.T("Dziennik jest pusty. Program nie zapisał żadnych błędów."), "Auxel"); else Process.Start("notepad.exe", "\"" + Log.File + "\""); } catch { } }) { Quiet = true }, U(32), 0, U(204)); Put(new Btn(L.T("Gotowe"), Close) { Primary = true }, U(32), U(212), U(204)); y += U(46);
            int max = Screen.FromPoint(Cursor.Position).WorkingArea.Height - U(60); AutoScroll = y > max; ClientSize = new Size(U(460) + (y > max ? SystemInformation.VerticalScrollBarWidth : 0), Math.Min(y, max));
        }

        void FillTest()
        {
            if (app.Link.State != LinkState.Connected) { MessageBox.Show(this, L.T("Najpierw podłącz ekran."), "Auxel"); return; }
            try
            {
                app.Link.Hold(1); Thread.Sleep(1500); app.Cfg.FillBlack = MessageBox.Show(this, L.T("Spójrz na ekran Turing.\nCzy jest teraz CAŁY CZARNY, bez resztek obrazu?"), "Auxel", MessageBoxButtons.YesNo) == DialogResult.Yes;
                app.Link.Hold(2); Thread.Sleep(1500); app.Cfg.FillWhite = MessageBox.Show(this, L.T("A teraz: czy ekran jest CAŁY BIAŁY, bez resztek obrazu?"), "Auxel", MessageBoxButtons.YesNo) == DialogResult.Yes;
            }
            finally { app.Link.Hold(0); }
            app.Cfg.FillOn = true; Log.Add("Zamalowywanie: czarne " + app.Cfg.FillBlack + ", białe " + app.Cfg.FillWhite); Store.Save(app.Cfg); app.SetFill(); app.Edited(); Rebuild();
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
                        var m = new DarkMenu(); foreach (var p in r) { var x = p; m.Item(p.Full, () => { app.Cfg.City = x.Name; app.Cfg.CityId = x.Id; app.Cfg.Lat = x.Lat; app.Cfg.Lon = x.Lon; Store.Save(app.Cfg); app.Data.SetPlace(x.Name, x.Lat, x.Lon); Rebuild(); }); } m.Under(b);
                    }));
                }
                catch { }
            });
        }
    }
}
