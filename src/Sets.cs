using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Xml.Serialization;

namespace Auxel
{
    public enum When { Music, Game, Load, App, Time, Message }

    /// Jeden warunek, np. "gra muzyka" albo "procesor od 80% przez 5 s".
    public class Rule
    {
        [XmlAttribute] public When Kind;
        [XmlAttribute] public string Source = "gpu.load"; // Load: odczyt; App: klucze programów rozdzielone "|"; Message: aplikacja, pusta = dowolna
        [XmlAttribute] public int Value = 60;
        [XmlAttribute] public int Seconds = 5;            // Load: jak długo powyżej progu; Music: po jakiej pauzie znika; Message: jak długo widać
        [XmlAttribute] public bool Front = true;          // App i Game: musi być na wierzchu; bez tego wystarczy, że działa
        [XmlAttribute] public string From = "22:00", To = "07:00";
        [XmlAttribute] public bool Off;                   // odznaczony: zostaje na liście, ale się nie liczy
        [XmlAttribute] public int Days = 127;             // bit 0 = poniedziałek
        /// Lista kluczy z Library. Starsze wersje zapisywały nazwy po przecinku, a przecinek bywa też w nazwie folderu.
        public static List<string> Keys(string s) { return (s ?? "").Split(s != null && s.IndexOfAny(new[] { '|', '\\', '/' }) >= 0 ? new[] { '|', '\n' } : new[] { ',', ';', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.IndexOfAny(new[] { '\\', '/' }) < 0 ? Facts.Exe(x) : x.Trim().ToLowerInvariant()).Where(x => x != "").Distinct().ToList(); }
        public static string Names(string s) { var k = Keys(s); return k.Count == 0 ? "" : string.Join(", ", k.Take(2).Select(x => Facts.Exe(Library.Short(x))).ToArray()) + (k.Count > 2 ? " +" + (k.Count - 2) : ""); }
        public Rule Copy() { return (Rule)MemberwiseClone(); }

        public static Rule New(When k) { return new Rule { Kind = k, Seconds = k == When.Music ? 30 : k == When.Message ? 15 : 5, Source = k == When.Load ? "gpu.load" : "" }; }
        public string Text()
        {
            switch (Kind)
            {
                case When.Music: return L.T("Gra muzyka");
                case When.Game: return Front ? L.T("Gram w grę") : L.T("Gra jest uruchomiona");
                case When.Load: { var s = Sources.Get(Source); return (s == null ? Source : s.Name) + L.T(" od ") + Value + (s == null ? "" : s.Unit); }
                case When.App: return (Keys(Source).Count == 0 ? L.T("Wybierz programy") : Names(Source)) + (Front ? L.T(" na wierzchu") : L.T(" działa"));
                case When.Time: return From + "–" + To + (Days == 127 ? "" : " · " + DayText());
                default: return Source == "" ? L.T("Nowa wiadomość") : L.T("Nowa wiadomość") + ": " + Alerts.Label(Source);
            }
        }
        public static readonly string[] DayNames = { "pn", "wt", "śr", "cz", "pt", "sb", "nd" };
        string DayText() { return Days == 31 ? L.T("dni robocze") : Days == 96 ? L.T("weekend") : string.Join(" ", Enumerable.Range(0, 7).Where(i => (Days >> i & 1) == 1).Select(i => L.T(DayNames[i])).ToArray()); }
        public static bool Clock(string s, out int minutes)
        {
            minutes = 0; var p = (s ?? "").Trim().Split(':'); int h, m = 0; if (p.Length > 2 || !int.TryParse(p[0], out h) || p.Length == 2 && !int.TryParse(p[1], out m) || h < 0 || h > 24 || m < 0 || m > 59 || h == 24 && m > 0) return false;
            minutes = h * 60 + m; return true;
        }

        /// Stan w tej chwili, bez opóźnień. was: czy warunek był dotąd spełniony (próg puszcza niżej, niż łapie).
        public bool Now(Facts f, bool was)
        {
            switch (Kind)
            {
                case When.Music: return f.Music;
                case When.Game: return Front ? f.Game : f.Game || f.GameRuns;
                case When.Load: { double v; return f.Nums.TryGetValue(Source ?? "", out v) && !double.IsNaN(v) && v >= (was ? Value - Math.Max(5, Value * .15) : Value); }
                case When.App: { var k = Keys(Source); return Front ? Library.Hit(k, f.FrontPath, f.Front) : k.Any(x => f.Has(x)); }
                case When.Time:
                    int a, b; if (!Clock(From, out a) || !Clock(To, out b) || a == b) return false; int t = f.Local.Hour * 60 + f.Local.Minute, day = ((int)f.Local.DayOfWeek + 6) % 7; b = b == 0 ? 1440 : b;
                    if (a < b) return t >= a && t < b && On(day); return t >= a && On(day) || t < b && On((day + 6) % 7); // po północy liczy się dzień, w którym okres się zaczął
                default: return f.Messages.Any(m => (string.IsNullOrEmpty(Source) || m.Key == Source) && m.Value < Seconds);
            }
        }
        bool On(int day) { return (Days >> day & 1) == 1; }
        /// Jak długo stan musi się utrzymać, zanim uznamy zmianę. Dzięki temu motyw nie miga.
        public double Delay(bool on)
        {
            switch (Kind)
            {
                case When.Music: return on ? 2 : Math.Max(2, Seconds);
                case When.Game: return on ? 3 : 20;
                case When.Load: return on ? Seconds : 20;
                case When.App: return on ? 1 : 8;
                default: return 0;
            }
        }
        public IEnumerable<string> Needs()
        {
            if (Kind == When.Music) yield return "music.title"; if (Kind == When.Game) yield return "gpu.load"; if (Kind == When.Load) yield return Source;
            if (Kind == When.Message) foreach (var a in string.IsNullOrEmpty(Source) ? new[] { "messenger", "slack", "discord" } : new[] { Source }) yield return "alert." + a;
        }
    }

    /// Pozycja zestawu: motyw (albo kilka na zmianę) i warunki, kiedy go pokazać. Bez warunków = "w pozostałych przypadkach".
    public class Case
    {
        public List<string> Themes = new List<string>(); public List<Rule> Rules = new List<Rule>();
        [XmlIgnore] public List<Rule> Live { get { return Rules.Where(r => !r.Off).ToList(); } }
        [XmlAttribute] public bool Any = true; [XmlAttribute] public int Every = 60;
    }

    public class ThemeSet
    {
        [XmlAttribute] public string Id = "", Name = ""; [XmlAttribute] public bool Closed;
        [XmlAttribute] public string Stamp = ""; // tylko wzór: odcisk listy z chwili utworzenia; zgodny = nikt go nie zmieniał i można go odświeżyć
        public const string TemplateId = "wzor"; public static bool IsStock(string id) { return id == TemplateId || id != null && id.StartsWith(TemplateId + "-"); } [XmlIgnore] public bool IsTemplate { get { return IsStock(Id); } }
        [XmlIgnore] public string Title { get { return IsTemplate ? L.T(Name) : Name; } }
        public string Print() { return string.Join("|", All.Select(c => string.Join(",", c.Themes.ToArray()) + ";" + c.Any + c.Every + ";" + string.Join(",", c.Rules.Select(r => r.Kind + r.Source + r.Value + "/" + r.Seconds + r.Front + r.From + r.To + r.Days + r.Off).ToArray())).ToArray()); }
        /// Wbudowany wzór: po jednym przykładzie każdego sposobu przełączania.
        public static List<ThemeSet> Templates() { return new List<ThemeSet> { Make("", "neon", "Neon: wzór"), Make("-szklo", "szklo", "Szkło: wzór"), Make("-terminal", "terminal", "Terminal: wzór"), Make("-fala", "fala", "Synthwave: wzór"), Make("-zegary", "zegary", "Zegary: wzór") }; }
        static ThemeSet Make(string end, string k, string name)
        {
            Func<string, string> T = id => TemplateId + "-" + k + id; var s = new ThemeSet { Id = TemplateId + end, Name = name, Closed = true };
            s.Cases.Add(new Case { Themes = { T("-gra") }, Rules = { Rule.New(When.Game), Rule.New(When.Load) } });
            s.Cases.Add(new Case { Themes = { T("-wiadomosc") }, Rules = { Rule.New(When.Message) } });
            s.Cases.Add(new Case { Themes = { T("-muzyka") }, Rules = { Rule.New(When.Music) } });
            var night = Rule.New(When.Time); night.From = "23:00"; night.To = "6:00"; s.Cases.Add(new Case { Themes = { T("-noc") }, Rules = { night } });
            s.Rest = new Case { Themes = { T(""), T("-pogoda") }, Every = 30 }; s.Stamp = s.Print(); return s;
        }
        public List<Case> Cases = new List<Case>(); public Case Rest = new Case();
        [XmlIgnore] public IEnumerable<Case> All { get { return Cases.Concat(new[] { Rest }); } }
        public bool Has(string theme) { return All.Any(c => c.Themes.Contains(theme)); }
    }
    public class SetFile { public List<ThemeSet> Sets = new List<ThemeSet>(); public string Active = ""; public string Games = "", NotGames = ""; public bool Joined; public bool StockClosed, MineClosed, GreetClosed = true; }

    /// Co się teraz dzieje na komputerze.
    public class Facts
    {
        public bool Music, Game, GameRuns, Full, Mine; public string Front = "", FrontPath = ""; public uint Pid, GamePid;
        public HashSet<string> Paths = new HashSet<string>(); // pełne ścieżki działających programów
        public bool Has(string key) { return Running.Contains(key) || Library.Hit(key, FrontPath, Front) || Paths.Any(p => Library.Hit(key, p, "")); }
        public Dictionary<string, double> Nums = new Dictionary<string, double>(); public HashSet<string> Running = new HashSet<string>();
        public Dictionary<string, double> Messages = new Dictionary<string, double>(); // aplikacja -> ile sekund temu przyszła ostatnia nieprzeczytana
        public DateTime Local = DateTime.Now;
        public static string Exe(string s) { s = (s ?? "").Trim().Trim('"').ToLowerInvariant(); int i = s.LastIndexOfAny(new[] { '\\', '/' }); if (i >= 0) s = s.Substring(i + 1); return s.EndsWith(".exe") ? s.Substring(0, s.Length - 4) : s; }
        public static HashSet<string> List(string s) { return new HashSet<string>((s ?? "").Split(new[] { ',', ';', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(Exe).Where(x => x != "")); }
    }

    /// Wybiera motyw z zestawu. Sama logika, bez okien i bez Windows, więc da się ją sprawdzić na sucho.
    public class Director
    {
        class State { public bool On; public double Since = double.NaN; }
        readonly Dictionary<Rule, State> states = new Dictionary<Rule, State>(); readonly Dictionary<Case, int> turn = new Dictionary<Case, int>();
        double changed = double.NegativeInfinity, spun; public Case Now; public string Theme, Why = ""; public List<Rule> Because = new List<Rule>();
        public const double Calm = 10, Urgent = 4; // najkrótszy czas motywu na ekranie: zwykle i gdy pojawia się coś ważniejszego

        public void Reset() { states.Clear(); Now = null; Theme = null; changed = double.NegativeInfinity; }
        bool Check(Rule r, Facts f, double t)
        {
            State s; if (!states.TryGetValue(r, out s)) { states[r] = s = new State { On = r.Now(f, false) }; return s.On; } // na starcie bez czekania
            bool raw = r.Now(f, s.On); if (raw == s.On) { s.Since = double.NaN; return s.On; }
            if (double.IsNaN(s.Since)) s.Since = t; if (t - s.Since >= r.Delay(raw)) { s.On = raw; s.Since = double.NaN; } return s.On;
        }
        /// Zwraca motyw do pokazania albo null, gdy nic nie pasuje i ma zostać to, co jest. exists: motyw mógł zostać usunięty.
        public string Decide(ThemeSet set, Facts f, double t, Func<string, bool> exists)
        {
            Case best = null; var why = new List<Rule>();
            foreach (var c in set.All)
            {
                bool rest = c == set.Rest; var live = c.Live; var on = live.Where(r => Check(r, f, t)).ToList(); // wszystkie warunki liczą czas, także te niżej na liście
                if (best != null || !c.Themes.Any(exists) || !rest && (live.Count == 0 || (c.Any ? on.Count == 0 : on.Count < live.Count))) continue;
                best = c; why = on;
            }
            if (best == null) return Theme;
            if (best != Now)
            {
                var order = set.All.ToList(); bool up = Now == null || !order.Contains(Now) || order.IndexOf(best) < order.IndexOf(Now);
                if (Now != null && order.Contains(Now) && Now.Themes.Any(exists) && t - changed < (up ? Urgent : Calm)) return Theme;
                Now = best; changed = spun = t;
            }
            Because = why; var ids = best.Themes.Where(exists).ToList(); int k; turn.TryGetValue(best, out k);
            if (ids.Count > 1 && t - spun >= Math.Max(15, best.Every)) { k++; spun = changed = t; } turn[best] = k %= ids.Count;
            return Theme = ids[k];
        }
        /// Po ręcznym podejrzeniu innego motywu odliczanie rusza od nowa.
        public void Touch(double t) { spun = t; }
    }

    /// Co sekundę sprawdza, co się dzieje: okno na wierzchu, pełny ekran, muzyka, odczyty.
    public class Watch : IDisposable
    {
        // na pełnym ekranie, ale to nie gry
        public const string Usual = "chrome, msedge, firefox, zen, opera, brave, vivaldi, waterfox, librewolf, vlc, mpc-hc, mpc-hc64, mpc-be64, mpv, potplayermini64, wmplayer, microsoft.media.player, netflix, plex, kodi, powerpnt, acrobat, acrord32, mstsc, explorer, lockapp, searchhost, startmenuexperiencehost, shellexperiencehost, applicationframehost, code, devenv, photoshop, obs64, discord, slack, spotify, photos, auxel, ekranik";
        readonly LiveData data; volatile bool stop; readonly AutoResetEvent wake = new AutoResetEvent(false); string latched; int slow; HashSet<string> running = new HashSet<string>(), paths = new HashSet<string>(); Dictionary<int, string> known = new Dictionary<int, string>(); uint gamePid; string gameDir; public readonly Fps Meter = new Fps();
        public volatile bool On, WantRunning, WantGames, WantFps; public volatile string Games = "", NotGames = ""; public volatile Facts Last; public Action<Facts> Seen;
        public Watch(LiveData d) { data = d; new Thread(Loop) { IsBackground = true, Name = "warunki", Priority = ThreadPriority.BelowNormal }.Start(); }
        public void Dispose() { stop = true; wake.Set(); Meter.Dispose(); }
        public void Wake() { wake.Set(); }
        void Loop() { while (!stop) { try { if (On) { var f = Read(); Last = f; var s = Seen; if (s != null) s(f); } else if (Meter.Active) Meter.Target(0, null); } catch (Exception e) { Log.Add(e); } wake.WaitOne(On ? 1000 : 5000); } }

        Facts Read()
        {
            var f = new Facts { Music = data.Playing };
            foreach (var id in new[] { "cpu.load", "cpu.temp", "gpu.load", "gpu.temp", "ram.load" }) f.Nums[id] = data.Num(id);
            foreach (var a in data.AlertApps()) { var x = data.Alerts.Get(a); if (x.Count > 0) f.Messages[a] = (DateTime.UtcNow - x.Last).TotalSeconds; }
            bool exclusive = false; string test = Environment.GetEnvironmentVariable("AUXEL_FAKTY");
            if (test != null) Fake(f, test);
            else
            {
                IntPtr h = GetForegroundWindow(); uint pid = 0; if (h != IntPtr.Zero) GetWindowThreadProcessId(h, out pid);
                f.Mine = pid == Process.GetCurrentProcess().Id; f.Pid = pid; f.FrontPath = PathOf(pid); f.Front = Facts.Exe(f.FrontPath); f.Full = !f.Mine && Covers(h);
                int q; try { exclusive = SHQueryUserNotificationState(out q) == 0 && q == 3; } catch { }
                if (WantRunning && slow++ % 3 == 0) ReadRunning(); if (WantRunning) { f.Running = running; f.Paths = paths; }
            }
            var lib = WantGames || WantFps ? Library.Refresh().Select(x => x.Key).ToList() : new List<string>(); var yes = Rule.Keys(Games); var no = Rule.Keys(NotGames);
            f.Game = IsGame(f, exclusive, ref latched, yes, no, lib);
            if (f.Game) { gamePid = f.Pid; gameDir = GameDir(f.FrontPath, lib); } else if (gamePid != 0 && !Alive(gamePid, test != null, f)) gamePid = 0; // po Alt+Tab gra dalej działa
            f.GamePid = gamePid; f.GameRuns = f.Game || gamePid != 0 || WantRunning && (yes.Any(f.Has) || f.Paths.Any(p => !Library.Hit(no, p, Facts.Exe(p)) && Library.Hit(lib, p, "")));
            Meter.Target(WantFps ? gamePid : 0, gameDir); if (WantFps) { var m = Meter.Read(); data.Put("fps.now", m.All); data.Put("fps.real", m.Real); data.Put("fps.low", m.Low); data.Put("fps.gen", m.Gen); }
            return f;
        }
        /// Nazwy i ścieżki wszystkich procesów. Ścieżka procesu się nie zmienia, więc pytamy o nią raz.
        void ReadRunning()
        {
            var r = new HashSet<string>(); var ps = new HashSet<string>(); var now = new Dictionary<int, string>();
            foreach (var p in Process.GetProcesses()) { string n = p.ProcessName.ToLowerInvariant(), x; r.Add(n); if (!known.TryGetValue(p.Id, out x) || Facts.Exe(x) != n) x = PathOf((uint)p.Id); now[p.Id] = x; if (x != "") ps.Add(x); p.Dispose(); }
            known = now; running = r; paths = ps;
        }
        static string GameDir(string path, List<string> lib)
        {
            string k = lib.FirstOrDefault(x => x.EndsWith("\\") && Library.Hit(x, path, "")); if (k != null) return k; int i = path.LastIndexOf('\\'); if (i < 3) return null; string d = path.Substring(0, i);
            foreach (var end in new[] { "\\binaries\\win64", "\\binaries\\wingdk" }) if (d.EndsWith(end)) { d = Path.GetDirectoryName(d.Substring(0, d.Length - end.Length)) ?? d; break; } // Unreal: biblioteki leżą dwa poziomy wyżej
            return d;
        }
        static bool Alive(uint pid, bool test, Facts f) { if (test) return f.GameRuns; try { using (var p = Process.GetProcessById((int)pid)) return !p.HasExited; } catch (System.ComponentModel.Win32Exception) { return true; } catch { return false; } }
        static readonly HashSet<string> usual = Facts.List(Usual);
        public static bool IsUsual(string name) { return usual.Contains(name); }
        /// Gra = wskazana ręcznie, z listy zainstalowanych gier albo pełny ekran i pracująca karta. Raz rozpoznana zostaje grą, póki jest na pełnym ekranie, więc menu i ładowanie jej nie wyłączają.
        public static bool IsGame(Facts f, bool exclusive, ref string latched, List<string> yes, List<string> no, List<string> library)
        {
            if (f.Front != "" && (Library.Hit(yes, f.FrontPath, f.Front) || !Library.Hit(no, f.FrontPath, f.Front) && Library.Hit(library, f.FrontPath, ""))) { latched = f.Front; return true; }
            if (!f.Full || f.Front == "" || Library.Hit(no, f.FrontPath, f.Front) || usual.Contains(f.Front)) { if (f.Front == latched) latched = null; return false; }
            double g; bool known = f.Nums.TryGetValue("gpu.load", out g) && !double.IsNaN(g);
            if (latched == f.Front || exclusive || !known || g >= 25) { latched = f.Front; return true; } return false;
        }
        static bool Covers(IntPtr h)
        {
            if (h == IntPtr.Zero || h == GetShellWindow() || h == GetDesktopWindow()) return false; var c = new StringBuilder(64); GetClassName(h, c, 64); if (c.ToString() == "WorkerW" || c.ToString() == "Progman") return false;
            if ((GetWindowLong(h, -16) & 0xC00000) == 0xC00000) return false; // zmaksymalizowane okno z paskiem tytułu to nie pełny ekran
            RECT r; var m = new MONITORINFO { size = 40 }; if (!GetWindowRect(h, out r) || !GetMonitorInfo(MonitorFromWindow(h, 2), ref m)) return false;
            return r.l <= m.mon.l + 4 && r.t <= m.mon.t + 4 && r.r >= m.mon.r - 4 && r.b >= m.mon.b - 4;
        }
        public static string PathOf(uint pid)
        {
            if (pid == 0) return ""; IntPtr p = OpenProcess(0x1000, false, pid); // tylko nazwa pliku; działa też dla programów administratora
            if (p == IntPtr.Zero) return ""; try { var b = new StringBuilder(1024); int n = b.Capacity; return QueryFullProcessImageName(p, 0, b, ref n) ? b.ToString().ToLowerInvariant() : ""; } finally { CloseHandle(p); }
        }
        /// Test bez Windows: plik z parami nazwa=wartość.
        static void Fake(Facts f, string file)
        {
            foreach (var l in File.ReadAllLines(file))
            {
                var p = l.Split('='); if (p.Length != 2) continue; string k = p[0].Trim(), v = p[1].Trim();
                if (k == "music") f.Music = v == "1"; else if (k == "full") f.Full = v == "1"; else if (k == "front") f.Front = v; else if (k == "path") f.FrontPath = v.ToLowerInvariant(); else if (k == "pid") f.Pid = uint.Parse(v); else if (k == "paths") f.Paths = new HashSet<string>(v.ToLowerInvariant().Split('|')); else if (k == "alive") f.GameRuns = v == "1"; else if (k == "mine") f.Mine = v == "1"; else if (k == "running") f.Running = Facts.List(v); else if (k == "time") f.Local = DateTime.Parse(v);
                else if (k.StartsWith("msg.")) f.Messages[k.Substring(4)] = double.Parse(v); else f.Nums[k] = double.Parse(v, System.Globalization.CultureInfo.InvariantCulture);
            }
        }

        [StructLayout(LayoutKind.Sequential)] struct RECT { public int l, t, r, b; }
        [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int size; public RECT mon, work; public uint flags; }
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] static extern IntPtr GetDesktopWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint f);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO i);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int s);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint a, bool i, uint pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr p, uint f, StringBuilder s, ref int n);
    }
}
