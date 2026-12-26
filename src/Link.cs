using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO.Ports;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;

namespace Auxel
{
    /// Porównuje klatkę z tym, co ekran już pokazuje, i zwraca możliwie małe prostokąty do wysłania.
    public static class Diff
    {
        const int T = 8;
        /// cost: ile pikseli "kosztuje" osobne polecenie; bliskie kawałki opłaca się wtedy połączyć.
        /// loose: pomija różnice niewidoczne dla oka (o jeden stopień koloru), ważne przy animacjach.
        public static List<Rectangle> Find(ushort[] a, ushort[] b, int w, int h, int cost = 45, bool loose = false, int top = 0, int bottom = int.MaxValue)
        {
            var res = new List<Rectangle>();
            if (b == null || b.Length != a.Length) { res.Add(new Rectangle(0, 0, w, h)); return res; }
            if (bottom > h) bottom = h;
            for (int y0 = top; y0 < bottom; y0 += T)
            {
                int y1 = Math.Min(bottom, y0 + T), from = -1, last = 0; int gap = Math.Max(4, cost / T);
                for (int x = 0; x <= w; x++)
                {
                    bool ch = false; if (x < w) for (int y = y0; y < y1 && !ch; y++) ch = Differs(a[y * w + x], b[y * w + x], loose);
                    if (ch) { if (from < 0) from = x; last = x; }
                    else if (from >= 0 && (x == w || x - last > gap)) { res.Add(Tight(a, b, w, from, y0, last + 1, y1, loose)); from = -1; }
                }
            }
            // łączenie sąsiadów, dopóki się opłaca
            for (int i = 0; i < res.Count; i++)
                for (int j = i + 1; j < res.Count && res[j].Y <= res[i].Bottom + 2 * T; j++)
                {
                    var u = Rectangle.Union(res[i], res[j]);
                    if (u.Width * u.Height <= res[i].Width * res[i].Height + res[j].Width * res[j].Height + cost) { res[i] = u; res.RemoveAt(j); j = i; }
                }
            return res;
        }
        static bool Differs(ushort p, ushort q, bool loose)
        {
            if (p == q) return false; if (!loose) return true;
            return Math.Abs((p >> 11) - (q >> 11)) > 1 || Math.Abs((p >> 5 & 63) - (q >> 5 & 63)) > 2 || Math.Abs((p & 31) - (q & 31)) > 1;
        }
        static Rectangle Tight(ushort[] a, ushort[] b, int w, int x0, int y0, int x1, int y1, bool loose)
        {
            Func<int, bool> row = y => { for (int x = x0; x < x1; x++) if (Differs(a[y * w + x], b[y * w + x], loose)) return true; return false; };
            while (y0 < y1 - 1 && !row(y0)) y0++; while (y1 > y0 + 1 && !row(y1 - 1)) y1--;
            return Rectangle.FromLTRB(x0, y0, x1, y1);
        }
    }

    public enum LinkState { Searching, Connected, Busy, Error }

    /// Wątek obsługujący ekran: rysuje, porównuje i wysyła. Okno programu nigdy na niego nie czeka.
    public partial class ScreenLink : IDisposable
    {
        /// Zamalowanie nie jest darmowe: przez ten czas ekran nie przyjmuje danych (zmierzone 715 ms).
        const double FillSec = .72;
        const byte RESET = 101, WHITE = 102, BLACK = 103, OFF = 108, ON = 109, BRIGHT = 110, ORIENT = 121, BITMAP = 197;
        readonly DataView data; readonly Thread thread; readonly AutoResetEvent wake = new AutoResetEvent(false);
        readonly object gate = new object();
        Theme theme; bool themeNew, stop, asleep, reset, flip; int bright; string portCfg;
        SerialPort port; System.IO.Stream sim, simIn; ushort[] shown;
        public volatile LinkState State = LinkState.Searching;
        public volatile string Detail = ""; public volatile DataView Sample; // przykładowe odczyty na czas pokazu
        public long Sent; // wysłane bajty od startu

        public ScreenLink(DataView d, Theme t, Settings s)
        {
            OwnId = s.ChipOwn ?? ""; FactoryId = s.ChipFactory ?? ""; data = d; theme = t.Copy(); bright = s.Brightness; flip = s.Flip; portCfg = s.Port; themeNew = true;
            thread = new Thread(Loop) { IsBackground = true, Name = "ekran", Priority = ThreadPriority.BelowNormal };
        }
        public void Start() { thread.Start(); }
        public void SetTheme(Theme t) { lock (gate) { theme = t.Copy(); themeNew = true; } wake.Set(); }
        public void SetBrightness(int b) { lock (gate) bright = b; wake.Set(); }
        public void SetFlip(bool f) { lock (gate) flip = f; wake.Set(); }
        public void SetPort(string p) { lock (gate) { portCfg = p; reset = false; } drop = true; wake.Set(); }
        public void Reset() { lock (gate) reset = true; wake.Set(); }
        public void Sleep(bool on) { asleep = on; wake.Set(); if (on) Thread.Sleep(700); }
        volatile bool drop; /// Ekran wygaszony przez program: nocą, po blokadzie albo skrótem.
        public bool Dark { get { return dark; } set { if (dark != value) { dark = value; wake.Set(); } } } volatile bool dark;

        public void Dispose()
        {
            stop = true; wake.Set();
            if (thread.IsAlive) thread.Join(4000);
        }

        // ---------- powitanie i pożegnanie ----------

        Theme play; int playMs; bool playNew; volatile bool leaving, over; int leaveAt, leaveLimit; const int Patience = 60000;
        /// Motyw na chwilę, potem wraca zwykły. Czas liczy się od chwili, gdy cały obraz dotarł na ekran.
        public void Play(Theme t, int ms) { lock (gate) { play = t.Copy(); playMs = ms; playNew = true; } wake.Set(); }
        /// Ostatni motyw przed końcem pracy. Po ms albo najpóźniej po limit ekran gaśnie i wątek się kończy.
        public void Leave(Theme t, int ms, int limit) { leaveAt = Environment.TickCount; leaveLimit = limit; lock (gate) { play = t.Copy(); playMs = ms; playNew = true; leaving = true; } wake.Set(); }
        public void Cut() { stop = true; wake.Set(); }
        /// Czeka na koniec pożegnania; true, gdy ekran jest już wolny.
        public bool Left(int ms) { return !thread.IsAlive || thread.Join(ms); }
        bool Late { get { return leaving && Environment.TickCount - leaveAt > leaveLimit; } }
        /// Czy przerwać wysyłanie obrazu, bo czeka ważniejszy. W czasie powitania zmiana zwykłego motywu poczeka.
        Theme act; bool Newer { get { return playNew || themeNew && act == null || Late; } }

        // ---------- wyszukiwanie portu ----------

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Locate_DevNodeW(out uint node, string id, int flags);
        /// System pamięta porty odłączonych ekranów, a taki numer mógł już dostać inny sprzęt. Pytamy więc, czy to urządzenie jest teraz podłączone.
        public static bool Present(string id) { try { uint n; return CM_Locate_DevNodeW(out n, id, 0) == 0; } catch { return true; } }
        static string found = "", foundId = ""; public static string Serial = ""; string seenId = ""; static string place = ""; public static string Place { get { return place; } } public string PortName { get { var p = port; return p == null ? "" : p.PortName; } }
        public DateTime Since = DateTime.UtcNow; public int Opens; /// Ile sekund trwało przerysowanie całego ekranu przy ostatniej zmianie motywu.
        public double LastWipe; // gniazdo i hub, do dziennika
        public static string FindPort(out bool other)
        {
            other = false;
            var live = SerialPort.GetPortNames();
            try
            {
                using (var root = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\USB"))
                {
                    if (root == null) return null;
                    foreach (var dev in root.GetSubKeyNames())
                    {
                        bool vid = dev.IndexOf("VID_1A86&PID_5722", StringComparison.OrdinalIgnoreCase) >= 0;
                        using (var dk = root.OpenSubKey(dev))
                            foreach (var inst in dk.GetSubKeyNames())
                            {
                                bool name = inst.IndexOf("USB35INCH", StringComparison.OrdinalIgnoreCase) >= 0;
                                if (!vid && !name) continue;
                                using (var p = dk.OpenSubKey(inst + @"\Device Parameters"))
                                {
                                    string n = p == null ? null : p.GetValue("PortName") as string;
                                    if (n == null || !live.Contains(n, StringComparer.OrdinalIgnoreCase)) continue;
                                    if (!Present("USB\\" + dev + "\\" + inst)) continue;
                                    if (inst == "2017-2-25") { other = true; continue; } // XuanFang: inny protokół
                                    using (var ik = dk.OpenSubKey(inst)) place = (ik == null ? null : ik.GetValue("LocationInformation") as string) ?? "";
                                    using (var ik = dk.OpenSubKey(inst)) { var hw = ik == null ? null : ik.GetValue("HardwareID") as string[]; var m = System.Text.RegularExpressions.Regex.Match(string.Join(" ", hw ?? new string[0]), "REV_([0-9A-Fa-f]{4})"); found = m.Success ? m.Groups[1].Value.ToUpperInvariant() : ""; Serial = inst; foundId = inst + " " + (hw == null || hw.Length == 0 ? "" : hw[0]); }
                                    return n;
                                }
                            }
                    }
                }
            }
            catch (Exception e) { Log.Add(e); }
            return null;
        }

        // ---------- pętla ----------

        void Loop()
        {
            Renderer rend = null; Bitmap bmp = null; Graphics g = null;
            int sentBright = -1, sentOri = -1; bool sentAsleep = false; ushort[] frame = null; Theme t = null; bool animated = false;
            var sw = Stopwatch.StartNew(); long nextTry = 0, beat = 0; string lastId = null; bool jump = true, wipe = false; long wipeFrom = -1, actFrom = 0, actEnd = 0; int actMs = 0;
            while (!stop)
            {
                bool fresh, doReset, deep, fl; int br; string cfg; long clock = sw.ElapsedMilliseconds;
                lock (gate)
                {
                    // ekran podłączony długo po starcie nie dostaje już spóźnionego powitania
                    if (act != null && (actEnd > 0 ? clock >= actEnd : port == null && clock - actFrom > Patience)) { act = null; GreetClock.Stop(); over = leaving && !playNew; themeNew = true; }
                    fresh = playNew || themeNew && act == null; if (playNew) { act = t = play; actMs = playMs; actFrom = clock; actEnd = 0; GreetClock.Run(1 << 30); playNew = false; } else if (fresh) { t = theme; themeNew = false; }
                }
                if (leaving && (over || Late || port == null || asleep || dark)) break;
                lock (gate) { doReset = deep = reset; reset = false; fl = flip; br = bright; cfg = portCfg; }
                try
                {
                    if (fresh)
                    {
                        if (rend == null) rend = new Renderer { Paced = true };
                        if (bmp == null || bmp.Width != t.Width || bmp.Height != t.Height)
                        {
                            lock (Renderer.Gdi) { if (g != null) { g.Dispose(); bmp.Dispose(); } bmp = new Bitmap(t.Width, t.Height, PixelFormat.Format32bppPArgb); g = Graphics.FromImage(bmp); }
                            frame = new ushort[t.Width * t.Height]; shown = null; sentOri = -1; jump = true;
                        }
                        animated = Renderer.NeedsAnimation(t); if (t.Id != lastId) { lastId = t.Id; jump = true; due.Clear(); lock (Renderer.Gdi) rend.Hold(t); }
                    }
                    if (drop) { drop = false; Close(); State = LinkState.Searching; nextTry = 0; }
                    if (port == null)
                    {
                        if (sw.ElapsedMilliseconds < nextTry || hush != 0 && hush - Environment.TickCount > 0 && SerialGone()) { wake.WaitOne(400); continue; }
                        nextTry = sw.ElapsedMilliseconds + 3000;
                        if (!Open(cfg)) { wake.WaitOne(1000); continue; }
                        shown = null; sentBright = sentOri = -1; sentAsleep = false;
                        Meet(); if (port == null) continue; Motion.Slow = !Fast; if (Own) Unsure = false; // nasz program sam wychodzi z urwanego obrazu
                        if (Unsure) { Unsure = false; doReset = true; deep = false; } else Cmd(ON, 0);
                    }
                    var job = chipJob; if (job != null && port != null) { chipJob = null; job(); if (port == null || drop) continue; if (again) { again = false; sentOri = -1; sentBright = -1; } }
                    if (doReset) { State = LinkState.Searching; string n = Detail; Detail = L.T("Ekran się restartuje…"); Restart(sim != null ? n : port.PortName, deep); nextTry = sw.ElapsedMilliseconds + 3000; continue; }
                    if (asleep || dark)
                    {
                        if (!sentAsleep) { Cmd(OFF, 0); sentAsleep = true; }
                        wake.WaitOne(1000); continue;
                    }
                    if (sentAsleep) { Cmd(ON, 0); sentAsleep = false; shown = null; sentBright = -1; }
                    int ori = t.Portrait ? (fl ? 1 : 0) : (fl ? 3 : 2);
                    if (ori != sentOri) { Orientation(ori, t.Width, t.Height); sentOri = ori; shown = null; }
                    // powtarzane co 5 s: gdy obraz się nie zmienia, w ten sposób wykrywamy odłączony kabel
                    if (br != sentBright || sw.ElapsedMilliseconds > beat) { Cmd(BRIGHT, 255 - br * 255 / 100); sentBright = br; beat = sw.ElapsedMilliseconds + 5000; }

                    long t0 = sw.ElapsedMilliseconds;
                    lock (Renderer.Gdi) { rend.Draw(g, t, Sample ?? data); g.Flush(); To565(bmp, frame); }
                    bool moving = animated || rend.NextMs <= 170; int cost = Cost;
                    var rects = Diff.Find(frame, shown, t.Width, t.Height, cost, animated);
                    if (animated && rects.Count == 0) rects = Diff.Find(frame, shown, t.Width, t.Height, cost);
                    if (shown == null) { shown = new ushort[frame.Length]; for (int i = 0; i < shown.Length; i++) shown[i] = (ushort)~frame[i]; wipe = true; } // nie wiadomo, co jest na ekranie, więc idzie wszystko
                    long total = rects.Sum(q => 2L * q.Width * q.Height); bool left = false;
                    if (jump && total > Rate * .3)
                    {
                        // Szybka zmiana motywu: ekran umie sam zamalować się jednym poleceniem. Potem wysyłamy tylko to, co nie jest tłem.
                        if (!Fast) foreach (int fill in new[] { FillBlack ? 1 : 0, FillWhite ? 2 : 0 })
                        {
                            if (fill == 0) continue; var flat = new ushort[frame.Length]; if (fill == 2) for (int i = 0; i < flat.Length; i++) flat[i] = 0xFFFF;
                            var alt = Diff.Find(frame, flat, t.Width, t.Height, cost); long n = alt.Sum(q => 2L * q.Width * q.Height);
                            if (n + Rate * FillSec < total * .9) { total = n; rects = alt; Fill(fill == 2, ori, t.Width, t.Height); shown = flat; }
                        }
                    }
                    // Nowy motyw albo inna duża zmiana zastępuje stary obraz równo od góry do dołu, z jednej, nieruchomej klatki.
                    // Przerwane zaczyna od nowa, ale to, co już jest na miejscu, nie idzie drugi raz.
                    if (jump || total > Rate * .6 && !moving) wipe = true; if (jump) wipeFrom = t0; jump = false;
                    if (wipe)
                    {
                        wipe = !Wipe(frame, t.Width, t.Height, sw); if (wipe) continue; lock (Renderer.Gdi) rend.Go(t); if (wipeFrom >= 0) { LastWipe = (sw.ElapsedMilliseconds - wipeFrom) / 1000.0; wipeFrom = -1; }
                        if (State != LinkState.Connected) Log.Add("Pierwszy obraz wysłany"); State = LinkState.Connected;
                        if (act != null && actEnd == 0) { actEnd = sw.ElapsedMilliseconds + actMs; GreetClock.Run(actMs); }
                        if (hold == 0 && !testWanted) continue; // od razu świeża klatka: zegar mógł pójść dalej
                    }
                    else if (total > Rate * .6) // pełnoekranowa animacja: nie czeka na cały obraz, tylko łata go najnowszą klatką
                    {
                        rects = ContentFirst(frame, t.Width, rects);
                        long until = sw.ElapsedMilliseconds + 300;
                        foreach (var q in rects)
                        {
                            if (sw.ElapsedMilliseconds > until || Newer || stop) { left = true; break; }
                            Put(frame, t.Width, q, sw);
                        }
                    }
                    else foreach (var q in rects) Put(frame, t.Width, q, sw);
                    if (State != LinkState.Connected) Log.Add("Pierwszy obraz wysłany");
                    State = LinkState.Connected;

                    if (hold != 0)
                    {   // pytanie do użytkownika: czy ekran naprawdę się zamalował
                        int now = hold; Fill(now == 2, ori, t.Width, t.Height); while (hold == now && !stop) Thread.Sleep(50);
                        shown = null; continue;
                    }
                    if (testWanted) { testWanted = false; RunTest(frame, t.Width, t.Height, sw); shown = null; continue; }
                    if (left) continue; if (act != null && actEnd == 0) { actEnd = sw.ElapsedMilliseconds + actMs; GreetClock.Run(actMs); }
                    if (total < Rate * .3) Glitch(rend, bmp, g, t, frame, sw);
                    int used = (int)(sw.ElapsedMilliseconds - t0);
                    // animacja tak szybko, jak pozwala łącze (do 20 klatek/s), reszta raz na sekundę tuż po zmianie sekundy
                    int wait = animated ? Math.Max(5, 50 - used) : Math.Min(1010 - DateTime.Now.Millisecond, Math.Max(5, rend.NextMs - (rend.NextMs <= 100 ? used : 0)));
                    if (act != null) wait = Math.Min(wait, Math.Max(5, (int)Math.Min(120, actEnd - sw.ElapsedMilliseconds)));
                    wake.WaitOne(wait);
                }
                catch (Exception e)
                {
                    bool wasFast = Fast; Log.Add("Połączenie" + (Own ? " nr " + meets : "") + ": " + e.Message.Trim());
                    Close(); State = LinkState.Searching; Detail = Own && !(e is System.IO.IOException && e.HResult != new System.IO.IOException().HResult) && ChipText.Length > 0 && !wasFast ? e.Message : L.T("Połączenie zerwane, łączę ponownie…"); nextTry = sw.ElapsedMilliseconds + 1500;
                }
            }
            try { if (port != null) Cmd(OFF, 0); } catch { }
            Close();
            if (rend != null) rend.Dispose();
        }

        // ---------- zakłócenia napisów ----------

        readonly Dictionary<int, long> due = new Dictionary<int, long>(); int bursts;
        /// Ekran rysuje to, co dostaje, w chwili, gdy dostaje, więc klatki nie mogą iść według zegara. Seria jest liczona z góry
        /// i mieści się w możliwościach łącza; następna klatka rusza, gdy poprzednia dotarła i chwilę postała. Reszta ekranu wtedy czeka.
        void Glitch(Renderer rend, Bitmap bmp, Graphics g, Theme t, ushort[] frame, Stopwatch sw)
        {
            const int stay = 85;
            long now = sw.ElapsedMilliseconds; int pick = -2; // -1 = wszystkie, które mają iść razem, 0.. = pojedynczy, niezależny element
            var all = t.Glitchy; var together = all.Where(x => !x.Solo).ToList();
            for (int i = -1; i < all.Count; i++)
            {
                if (i < 0 ? together.Count == 0 : !all[i].Solo) continue; long at;
                if (!due.TryGetValue(i, out at) || at > now + 61000) { due[i] = act != null ? now + 200 : now + 2000 + (i + 1) * 1700; continue; }
                if (now >= at && (pick < -1 || at < due[pick])) pick = i;
            }
            // tylko tuż po zmianie sekundy: seria kończy się, zanim zmienią się kolejne wartości
            if (pick < -1 || act == null && DateTime.Now.Millisecond > 400) return;
            var es = pick < 0 ? together : new List<Element> { all[pick] }; due[pick] = act != null ? now + 1700 : now + Math.Max(3, es.Min(x => x.Seconds)) * 1000L - 300; // powitanie trwa krótko, więc drga częściej
            // wspólna seria dzieli łącze między elementy, więc klatka może iść trochę dłużej, za to wszystkie skaczą w jednym kroku
            int send = es.Count == 1 ? 70 : 110, w = t.Width, h = t.Height, wide = es.Sum(x => Math.Max(20, Math.Min(w, x.W + Renderer.Burst.Reach(x)))), rows = (int)(Rate * send / 1000 / 2 / wide);
            var set = es.Select(x => new Renderer.Burst(x, ++bursts, rows)).ToList(); var steps = new List<ushort[]>();
            try
            {
                rend.Play = set;
                for (int k = 0; k < Renderer.Burst.Frames; k++) { foreach (var b in set) b.Frame = k; var f = new ushort[frame.Length]; lock (Renderer.Gdi) { rend.Draw(g, t, Sample ?? data); g.Flush(); To565(bmp, f); } steps.Add(f); }
            }
            finally { rend.Play = null; }
            steps.Add(frame); // na koniec czysty napis
            foreach (var f in steps)
            {
                if (stop || drop || asleep || Newer) break; long sent = sw.ElapsedMilliseconds;
                foreach (var b in set) foreach (var band in b.Bands) { var q = Changed(f, w, h, band); if (q.Width > 0) Put(f, w, q, sw); }
                if (f != frame) { int rest = (int)Math.Max(stay, send + stay - (sw.ElapsedMilliseconds - sent)); Thread.Sleep(rest); }
            }
        }
        /// Wysyła obraz pasami od góry. false: przerwane, bo czeka coś ważniejszego.
        bool Wipe(ushort[] f, int w, int h, Stopwatch sw)
        {
            int strip = Fast ? 32 : 8;
            for (int y = 0; y < h; y += strip) { if (stop || drop || asleep || reset || Newer) return false; foreach (var q in Diff.Find(f, shown, w, h, Cost, false, y, y + strip).OrderBy(q => q.X)) Put(f, w, q, sw); } // puste miejsca w pasie są pomijane
            return true;
        }
        /// Najmniejszy prostokąt w tym pasie, który różni się od tego, co ekran już pokazuje.
        Rectangle Changed(ushort[] f, int w, int h, Rectangle band)
        {
            band.Intersect(new Rectangle(0, 0, w, h)); int x0 = w, x1 = -1, y0 = h, y1 = -1;
            for (int y = band.Y; y < band.Bottom; y++) for (int x = band.X; x < band.Right; x++) if (f[y * w + x] != shown[y * w + x]) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; y1 = y; }
            return x1 < 0 ? Rectangle.Empty : Rectangle.FromLTRB(x0, y0, x1 + 1, y1 + 1);
        }

        /// Nie wiadomo, w jakim stanie jest ekran: komputer właśnie wstał albo program poprzednio nie skończył pracy sam.
        /// Windows przy zamykaniu ucina wysyłanie w połowie obrazu, a ekran dalej ma prąd z USB i czeka na resztę pikseli.
        public volatile bool Unsure;
        void Restart(string name, bool deep)
        {
            try
            {
                Cmd(RESET, 0); bool gone = Gone(name, 2500);
                if (!gone && !Own && !stop && !leaving)
                {
                    // Zgubiony rytm mógł dać ekranowi bezsensowny, ogromny prostokąt (współrzędne mają po 10 bitów), stąd limit 2 MB przy restarcie na życzenie.
                    // Polecenie mogło zostać wzięte za piksele. Same bajty 101 dokańczają urwany obraz, a pierwsza pełna szóstka po nim to restart, od którego bajtu by się nie zaczęła.
                    var b = new byte[1920]; for (int i = 0; i < b.Length; i++) b[i] = RESET;
                    for (int sent = 0; sent < (deep ? 1024 * 1024 * 2 + 4096 : 320 * 480 * 2) && !gone && !stop && !leaving; sent += b.Length) { Write(b, 0, b.Length); if (sent % 19200 == 0) gone = Gone(name, 0); }
                    if (!gone) gone = Gone(name, 1500);
                }
                Log.Add("Restart ekranu: " + (gone ? "ekran się rozłączył i wraca" : "port nie zniknął" + (deep ? " mimo pełnej próby" : "")));
            }
            catch (Exception e) { Log.Add("Restart ekranu: port zamknięty (" + e.Message + ")"); } // tak wygląda ekran, który właśnie się restartuje
            Close();
        }
        /// Po restarcie port na chwilę znika z systemu. To jedyny znak, że ekran przyjął polecenie, bo sam nie odpowiada.
        bool Gone(string name, int ms)
        {
            var w = Stopwatch.StartNew();
            do { if (sim == null && !SerialPort.GetPortNames().Contains(name, StringComparer.OrdinalIgnoreCase)) return true; if (ms > 0) Thread.Sleep(60); } while (w.ElapsedMilliseconds < ms && !stop && !leaving);
            return false;
        }

        bool SerialGone() { try { return !SerialPort.GetPortNames().Contains(FindPort(out _) ?? "", StringComparer.OrdinalIgnoreCase); } catch { return false; } }
        static string SameAs(string name) { bool o; try { return string.Equals(FindPort(out o), name, StringComparison.OrdinalIgnoreCase) ? found : ""; } catch { return ""; } }
        bool Open(string cfg)
        {
            bool other = false;
            string name = cfg == "auto" ? FindPort(out other) : cfg;
            if (name == null)
            {
                State = other ? LinkState.Error : LinkState.Searching;
                Detail = other ? L.T("To ekran XuanFang (rev. B). Ten program obsługuje ekrany Turing 3.5\".") : Isp.Waiting() ? L.T("Ekran czeka na program. Otwórz Ustawienia, żeby dokończyć wgrywanie.") : L.T("Nie widzę ekranu. Podłącz go kablem USB.");
                return false;
            }
            var p = new SerialPort(name, baud) { WriteTimeout = 3000, ReadTimeout = 1000, WriteBufferSize = 16384 };
            try
            {
                if (name.StartsWith("/")) sim = new System.IO.FileStream(name, System.IO.FileMode.Open, System.IO.FileAccess.Write, System.IO.FileShare.ReadWrite, 1); // symulator w testach
                else { p.Handshake = rts ? Handshake.RequestToSend : Handshake.None; if (!rts) p.RtsEnable = true; p.DtrEnable = true; p.Open(); GC.SuppressFinalize(p.BaseStream); } // znany błąd .NET: odłączenie kabla zamykało cały program
            }
            catch (UnauthorizedAccessException)
            {
                p.Dispose(); State = LinkState.Busy;
                Detail = L.T("Port ") + name + L.T(" zajmuje inny program. Zamknij program Turing Smart Screen (także przy zegarze)."); return false;
            }
            catch (Exception e) { p.Dispose(); baud = 115200; rts = true; chunk = 3840; State = LinkState.Error; Detail = L.T("Nie mogę otworzyć ") + name + ": " + e.Message; return false; }
            port = p; Since = DateTime.UtcNow; Opens++; Detail = name; hush = 0; rev = sim != null ? Environment.GetEnvironmentVariable("AUXEL_FW") ?? "" : cfg == "auto" ? found : SameAs(name); seenId = sim != null ? rev : rev == "" && cfg != "auto" && FindPort(out _) != name ? "" : foundId; Log.Add("Otwarto port " + name + (cfg == "auto" && place != "" ? ", gniazdo " + place : ""));
            return true;
        }

        void Close()
        {
            var p = port; port = null; shown = null; Fast = false;
            if (sim != null) { try { sim.Dispose(); if (simIn != null) simIn.Dispose(); } catch { } sim = simIn = null; }
            if (p == null) return;
            // Odłączony kabel potrafi zawiesić zamykanie portu, więc robi to osobny wątek.
            var th = new Thread(() => { try { p.Dispose(); } catch { } }) { IsBackground = true };
            th.Start(); th.Join(1500);
        }

        // ---------- szybkość łącza ----------

        public volatile bool FillBlack, FillWhite; volatile int hold;
        /// 1 czarny, 2 biały, 0 powrót do motywu
        public void Hold(int what) { hold = what; wake.Set(); }
        void Fill(bool white, int ori, int w, int h)
        {
            if (ori != 0) Orientation(0, 320, 480); // ekran poprawnie czyści się tylko w układzie pionowym
            Cmd(white ? WHITE : BLACK, 0); if (ori != 0) Orientation(ori, w, h);
        }
        /// Najpierw napisy, wykresy i obrazki, na końcu puste tło: treść jest czytelna, zanim przejdzie całość.
        static List<Rectangle> ContentFirst(ushort[] f, int w, List<Rectangle> rs)
        {
            const int T = 16; var rich = new List<Rectangle>(); var flat = new List<Rectangle>();
            foreach (var r in rs)
                for (int y = r.Y; y < r.Bottom; y += T)
                {
                    int h = Math.Min(T, r.Bottom - y), from = r.X; bool prev = false;
                    for (int x = r.X; x <= r.Right; x += T)
                    {
                        bool end = x >= r.Right, fl = !end && Flat(f, w, x, y, Math.Min(T, r.Right - x), h);
                        if (x > from && (end || fl != prev)) { (prev ? flat : rich).Add(new Rectangle(from, y, Math.Min(x, r.Right) - from, h)); from = x; }
                        prev = fl; if (end) break;
                        if (x + T > r.Right) x = r.Right - T; // ostatni, węższy kawałek
                    }
                }
            rich.AddRange(flat); return rich;
        }
        static bool Flat(ushort[] f, int w, int x0, int y0, int tw, int th)
        {
            ushort c = f[y0 * w + x0];
            for (int y = y0; y < y0 + th; y++) for (int x = x0; x < x0 + tw; x++) if (Math.Abs((f[y * w + x] >> 5 & 63) - (c >> 5 & 63)) > 2 || Math.Abs((f[y * w + x] >> 11) - (c >> 11)) > 1 || Math.Abs((f[y * w + x] & 31) - (c & 31)) > 1) return false;
            return true;
        }

        /// Zmierzona przepustowość (bajty/s) i koszt jednego polecenia. Startują od wartości typowych dla tego ekranu.
        public double Rate = 120000, RectMs = .4; int Cost { get { return Math.Max(16, (int)(Rate * RectMs / 1000 / 2)); } }
        int chunk = 3840, baud = 115200; bool rts = true;
        void Put(ushort[] f, int w, Rectangle r, Stopwatch sw)
        {
            // Drobiazgi idą co najmniej jedną pełną paczką USB: serie bardzo krótkich potrafią zawiesić ekran.
            if (r.Width * r.Height < 32) { r.Width = Math.Min(w, (31 + r.Height) / r.Height); r.X = Math.Min(r.X, w - r.Width); }
            int n = r.Width * r.Height * 2; double t0 = sw.Elapsed.TotalSeconds; Send(f, w, r); double dt = sw.Elapsed.TotalSeconds - t0;
            for (int y = r.Y; y < r.Bottom; y++) Array.Copy(f, y * w + r.X, shown, y * w + r.X, r.Width);
            if (n > 20000 && dt > .01) Rate = Math.Max(30000, Math.Min(3000000, Rate * .7 + n / dt * .3)); // krótkie wysyłki kłamią, bo znikają w buforze
        }

        volatile bool testWanted; public volatile string TestText; public Action<int, int, bool, double> TestSaved;
        public void Tune(int c, int b, bool r, double ms) { if (ms > 0) RectMs = ms; if (c > 0) chunk = c; if (b > 0) baud = b; rts = r; }
        public void Test() { if (State != LinkState.Connected) { TestText = L.T("Najpierw podłącz ekran."); return; } TestText = L.T("Mierzę, to potrwa do minuty…"); testWanted = true; wake.Set(); }

        double Speed(ushort[] f, int w, int h, Stopwatch sw)
        {
            var all = new Rectangle(0, 0, w, h); Send(f, w, all); // pierwszy obraz zapełnia bufory, mierzony jest drugi
            double t = sw.Elapsed.TotalSeconds; Send(f, w, all); return w * h * 2 / Math.Max(.001, sw.Elapsed.TotalSeconds - t);
        }
        void Reopen() { var n = sim != null ? Detail : port.PortName; Close(); Thread.Sleep(300); if (!Open(n)) throw new System.IO.IOException(L.T("Nie mogę ponownie otworzyć ") + n); }
        /// Sprawdza po kolei ustawienia, które mogłyby przyspieszyć łącze, i zostawia najszybsze.
        void RunTest(ushort[] f, int w, int h, Stopwatch sw)
        {
            int c0 = chunk, b0 = baud; bool r0 = rts; var log = new List<string>();
            try
            {
                chunk = 3840; if (baud != 115200 || !rts) { baud = 115200; rts = true; Reopen(); }
                double basic = Speed(f, w, h, sw), best = basic; int bc = chunk, bb = baud; bool br = rts; log.Add("zwykłe " + (basic / 1024).ToString("0.0"));
                if (Fast) { Rate = basic; TestText = L.T("Ekran przyjmuje ") + (int)(basic / 1024) + L.T(" KB/s, cały obraz w ") + (w * h * 2 / basic).ToString("0.00") + " s."; return; }
                Action<string> tryIt = n => { double v = Speed(f, w, h, sw); log.Add(n + " " + (v / 1024).ToString("0.0")); if (v > best * 1.05) { best = v; bc = chunk; bb = baud; br = rts; } };
                TestText = L.T("Mierzę: większe paczki…"); chunk = 30720; tryIt("większe paczki"); chunk = bc;
                TestText = L.T("Mierzę: bez RTS/CTS…"); rts = false; Reopen(); tryIt("bez RTS/CTS"); rts = br;
                TestText = L.T("Mierzę: wyższa prędkość portu…"); baud = 2000000; Reopen(); tryIt("2 Mbaud"); chunk = bc; baud = bb; rts = br; Reopen();
                Speed(f, w, h, sw); // po ponownym otwarciu portu bufory są puste i zaniżałyby wynik
                double t = sw.Elapsed.TotalSeconds; for (int i = 0; i < 400; i++) Send(f, w, new Rectangle(i % 40 * 8, i / 40 * 8, 8, 8));
                RectMs = Math.Max(.05, Math.Min(10, ((sw.Elapsed.TotalSeconds - t) - 400 * 128 / best) / 400 * 1000)); Rate = best;
                log.Add("polecenie " + RectMs.ToString("0.00") + " ms");
                TestText = L.T("Ekran przyjmuje ") + (int)(best / 1024) + L.T(" KB/s, cały obraz w ") + (w * h * 2 / best).ToString("0.0") + L.T(" s. ") + (best > basic * 1.05 ? L.T("Znalazłem szybsze ustawienie (+") + (int)(best / basic * 100 - 100) + L.T("%) i je włączyłem.") : L.T("Obecne ustawienie jest najszybsze."));
                if (TestSaved != null) TestSaved(chunk, baud, rts, RectMs);
            }
            catch (Exception e) { chunk = c0; baud = b0; rts = r0; TestText = L.T("Test się nie udał, wracam do poprzednich ustawień."); Log.Add("Test łącza: " + e.Message); throw; }
            finally { Log.Add("Test łącza (KB/s)" + (place != "" ? ", gniazdo " + place : "") + ", " + DateTime.Now.ToString("HH:mm:ss") + ": " + string.Join(", ", log.ToArray())); }
        }

        // ---------- protokół ----------

        static byte[] Head(byte cmd, int x, int y, int ex, int ey)
        {
            return new[] { (byte)(x >> 2), (byte)(((x & 3) << 6) + (y >> 4)), (byte)(((y & 15) << 4) + (ex >> 6)),
                           (byte)(((ex & 63) << 2) + (ey >> 8)), (byte)(ey & 255), cmd };
        }
        void Write(byte[] b, int off, int n) { if (sim != null) { sim.Write(b, off, n); sim.Flush(); } else port.Write(b, off, n); Interlocked.Add(ref Sent, n); }
        void Cmd(byte c, int x) { Write(Head(c, x, 0, 0, 0), 0, 6); }
        void Orientation(int o, int w, int h)
        {
            var b = new byte[16];
            b[5] = ORIENT; b[6] = (byte)(100 + o); b[7] = (byte)(w >> 8); b[8] = (byte)(w & 255); b[9] = (byte)(h >> 8); b[10] = (byte)(h & 255);
            Write(b, 0, 16);
        }
        byte[] buf = new byte[0];
        void Send(ushort[] f, int w, Rectangle r)
        {
            if (Fast) { SendPacked(f, w, r); return; }
            int n = r.Width * r.Height * 2;
            if (buf.Length < n) buf = new byte[n];
            int k = 0;
            for (int y = r.Y; y < r.Bottom; y++) for (int x = r.X; x < r.Right; x++) { ushort v = f[y * w + x]; buf[k++] = (byte)v; buf[k++] = (byte)(v >> 8); }
            Write(Head(BITMAP, r.X, r.Y, r.Right - 1, r.Bottom - 1), 0, 6);
            for (int o = 0; o < n; o += chunk) Write(buf, o, Math.Min(chunk, n - o));
        }

        static int[] line = new int[0];
        public static void To565(Bitmap b, ushort[] f)
        {
            int w = b.Width, h = b.Height;
            var d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            if (line.Length < w) line = new int[w];
            for (int y = 0; y < h; y++)
            {
                Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), line, 0, w);
                for (int x = 0, o = y * w; x < w; x++) { int c = line[x]; f[o + x] = (ushort)(((c >> 8) & 0xF800) | ((c >> 5) & 0x7E0) | ((c >> 3) & 0x1F)); }
            }
            b.UnlockBits(d);
        }
    }
}
