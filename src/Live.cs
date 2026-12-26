using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using LibreHardwareMonitor.Hardware;
using Microsoft.Win32;

namespace Auxel
{
    /// Prawdziwe dane. Czyta tylko to, czego używa bieżący motyw.
    public class LiveData : DataView, IDisposable
    {
        const int HIST = 90;
        readonly object gate = new object();
        readonly Dictionary<string, double> nums = new Dictionary<string, double>();
        readonly Dictionary<string, string> strs = new Dictionary<string, string>();
        readonly Dictionary<string, List<double>> hist = new Dictionary<string, List<double>>();
        HashSet<string> need = new HashSet<string>();
        volatile bool stop; readonly Thread fast, slow;
        readonly AutoResetEvent wakeFast = new AutoResetEvent(false), wakeSlow = new AutoResetEvent(false);
        Image cover; int coverVer; DateTime musicAt; double musicPos, musicLen; bool playing;
        double lat, lon; string city; volatile bool weatherDirty = true;
        int[] codes = { -1, -1, -1, -1 }; bool isNight;
        public volatile string WeatherError;

        public LiveData(Settings s)
        {
            lat = s.Lat; lon = s.Lon; city = s.City;
            fast = new Thread(Fast) { IsBackground = true, Name = "czujniki", Priority = ThreadPriority.BelowNormal };
            slow = new Thread(Slow) { IsBackground = true, Name = "muzyka i pogoda", Priority = ThreadPriority.BelowNormal };
        }
        public void Start() { fast.Start(); slow.Start(); }
        public void Dispose() { stop = true; lock (ears) foreach (var s in ears.Values) s.Dispose(); wakeFast.Set(); wakeSlow.Set(); if (fast.IsAlive) fast.Join(2500); }

        volatile string[] extra; /// Odczyty potrzebne warunkom zestawu, niezależnie od motywu na ekranie.
        public void SetExtra(IEnumerable<string> ids) { extra = ids == null ? null : ids.ToArray(); }
        public override bool Playing { get { lock (gate) return playing; } }
        public volatile bool Game; public override bool Gaming { get { return Game; } }
        long histAt; public override double HistoryAge { get { return (Renderer.Millis() - Interlocked.Read(ref histAt)) / 1000.0; } }
        readonly Dictionary<string, Sound> ears = new Dictionary<string, Sound>(); volatile string musicApp;
        Sound Ear(string from) { lock (ears) { Sound s; if (!ears.TryGetValue(from ?? "", out s)) ears[from ?? ""] = s = new Sound(from, () => musicApp); return s; } }
        public override float[] Spectrum(int n, string from) { return Ear(from).Levels(n); }
        /// Czego teraz słucha widmo: "" niczego, "*" całego komputera, inaczej nazwa programu.
        public string Heard(string from, out bool lost) { var s = Ear(from); lost = s.Lost; return s.Heard; }
        public List<string> AlertApps() { lock (gate) return need.Where(x => x.StartsWith("alert.")).Select(x => x.Substring(6)).ToList(); }
        public void SetNeeds(params Theme[] ts)
        {
            var n = new HashSet<string>();
            foreach (var t in ts) { if (t.CoverBack) n.Add("music.cover"); foreach (var e in t.Items)
              {
                if (e.CoverTint > 0) n.Add("music.cover"); if (e.Cond == 1 || e.Cond == 2) n.Add(e.CondSource ?? ""); if (e.Cond == 3 || e.Cond == 4) n.Add("music.title");
                switch (e.Kind)
                {
                    case Kind.Value: case Kind.Bar: case Kind.Ring: case Kind.Gauge: n.Add(e.Source ?? ""); break;
                    case Kind.Chart: n.Add(e.Source ?? ""); if (!string.IsNullOrEmpty(e.Source2)) n.Add(e.Source2); if (!string.IsNullOrEmpty(e.Source3)) n.Add(e.Source3); break;
                    case Kind.WeatherIcon: n.Add("weather.temp"); break;
                    case Kind.Spectrum: if (string.IsNullOrEmpty(e.Hear)) n.Add("music.title"); break; // trzeba wiedzieć, który program gra
                    case Kind.Cover: n.Add("music.cover"); break;
                    case Kind.Notify: n.Add("alert." + e.Source); break;
                } } }
            var x = extra; if (x != null) n.UnionWith(x); if (n.Any(q => q.StartsWith("fps."))) n.Add("gpu.load"); lock (gate) need = n;
            wakeFast.Set(); wakeSlow.Set();
        }
        public void SetPlace(string c, double la, double lo) { lock (gate) { city = c; lat = la; lon = lo; } weatherDirty = true; wakeSlow.Set(); }
        bool Needs(string prefix) { lock (gate) return need.Any(x => x.StartsWith(prefix)); }

        // ---------- odczyt przez rysowanie ----------

        public override double Num(string id)
        {
            if (id == "greet") return GreetClock.Part; if (id == "greet.left") return 100 - GreetClock.Part;
            lock (gate)
            {
                if (id == "music.progress") return musicLen > 0 ? 100 * Pos() / musicLen : double.NaN;
                double v; return nums.TryGetValue(id ?? "", out v) ? v : double.NaN;
            }
        }
        double Pos() { return Math.Max(0, Math.Min(musicLen, musicPos + (playing ? (DateTime.UtcNow - musicAt).TotalSeconds : 0))); }
        static string Ms(double s) { return (int)s / 60 + ":" + ((int)s % 60).ToString("00"); }

        public override string Str(string id)
        {
            string t = TimeText(id);
            if (t != null) return t; if (id == "countdown") return "–";
            if (id == "uptime")
            {
                long m = Stopwatch.GetTimestamp() / Stopwatch.Frequency / 60;
                try { m = (long)(GetTickCount64() / 60000); } catch { }
                return m >= 1440 ? string.Format(L.T("{0} d {1} godz."), m / 1440, m % 1440 / 60) : string.Format(L.T("{0} godz. {1} min"), m / 60, m % 60);
            }
            lock (gate)
            {
                if (id == "weather.city") return city;
                if (id == "music.time") return musicLen > 0 ? Ms(Pos()) + " / " + Ms(musicLen) : "";
                string s; if (strs.TryGetValue(id, out s) && s != null) return id.StartsWith("weather.") ? L.T(s) : s;
            }
            if (id == "fps.gen") return ""; return id == "music.title" ? L.T("Nic nie gra") : id == "music.artist" ? "" : "–";
        }
        public override double[] History(string id)
        {
            var r = Enumerable.Repeat(double.NaN, HIST).ToArray();
            lock (gate) { List<double> l; if (hist.TryGetValue(id ?? "", out l)) l.CopyTo(0, r, HIST - l.Count, l.Count); }
            return r;
        }
        public override int WeatherCode(int day, out bool night) { night = day == 0 && isNight; return codes[day]; }
        public override Image Cover { get { return cover; } }
        public override int CoverVersion { get { return coverVer; } }

        public readonly Alerts Alerts = new Alerts();
        public override Alert AlertFor(string app) { return Alerts.Get(app); }
        public void Put(string id, double v) { Set(id, v); }
        public void Put(string id, string v) { lock (gate) strs[id] = v; }
        public bool Wants(string prefix) { return Needs(prefix); }
        void Set(string id, double v) { lock (gate) nums[id] = v; }

        // ---------- czujniki, co sekundę ----------

        [DllImport("kernel32")] static extern ulong GetTickCount64();
        [DllImport("kernel32")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
        [StructLayout(LayoutKind.Sequential)] struct MEM { public uint len, load; public ulong total, avail, tp, ap, tv, av, ext; }
        [DllImport("kernel32")] static extern bool GlobalMemoryStatusEx(ref MEM m);

        void Fast()
        {
            long i0 = 0, k0 = 0, u0 = 0, rx0 = -1, tx0 = 0; var sw = Stopwatch.StartNew(); double tNet = 0; int tick = 0;
            object hw = null; bool hwFail = false; PerformanceCounter perf = null; bool perfFail = false; double baseMhz = 0;
            while (!stop)
            {
                double t0 = sw.Elapsed.TotalSeconds;
                Try("procesor", () =>
                {
                    long i, k, u;
                    if (!GetSystemTimes(out i, out k, out u)) return;
                    long all = k - k0 + u - u0;
                    if (k0 != 0 && all > 0) Set("cpu.load", Math.Max(0, Math.Min(100, 100.0 * (all - (i - i0)) / all)));
                    i0 = i; k0 = k; u0 = u;
                });
                Try("pamięć", () =>
                {
                    var m = new MEM(); m.len = (uint)Marshal.SizeOf(typeof(MEM));
                    if (!GlobalMemoryStatusEx(ref m)) return;
                    const double G = 1073741824.0;
                    Set("ram.load", 100.0 * (m.total - m.avail) / m.total); Set("ram.used", (m.total - m.avail) / G); Set("ram.free", m.avail / G);
                });
                if (Needs("net.")) Try("sieć", () =>
                {
                    long rx = 0, tx = 0;
                    foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
                    {
                        if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback || n.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                        if (n.GetIPProperties().GatewayAddresses.Count == 0) continue; // pomija karty wirtualne, żeby nie liczyć ruchu dwa razy
                        var s = n.GetIPStatistics(); rx += s.BytesReceived; tx += s.BytesSent;
                    }
                    double dt = t0 - tNet;
                    if (rx0 >= 0 && dt > .2) { Set("net.down", Math.Max(0, rx - rx0) / dt / 1048576); Set("net.up", Math.Max(0, tx - tx0) / dt / 1048576); }
                    rx0 = rx; tx0 = tx; tNet = t0;
                });
                if (tick % 30 == 0 && Needs("disk.")) Try("dysk", () =>
                {
                    var d = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));
                    Set("disk.load", 100.0 * (d.TotalSize - d.TotalFreeSpace) / d.TotalSize); Set("disk.free", d.TotalFreeSpace / 1073741824.0);
                });
                bool wantFan = Needs("cpu.fan") || Needs("case.fan"), wantGpu = Needs("gpu."), wantCpu = Needs("cpu.temp") || Needs("cpu.power");
                if ((wantGpu || wantCpu || wantFan && Admin.IsAdmin && Admin.PawnIo) && !hwFail)
                {
                    try { if (hw == null) { if (tick < 3) goto skip; hw = Guarded(); if (hw == null) { hwFail = true; goto skip; } } ReadHardware(hw, wantGpu, wantCpu); if (wantFan) Fans(hw); }
                    catch (Exception e) { Log.Add(e); if (hw == null) hwFail = true; }
                }
                skip:
                if (Needs("cpu.clock") && !perfFail)
                    try
                    {
                        if (perf == null)
                        {
                            baseMhz = Convert.ToDouble(Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "~MHz", 0));
                            perf = new PerformanceCounter("Processor Information", "% Processor Performance", "_Total", true);
                            perf.NextValue();
                        }
                        else Set("cpu.clock", baseMhz * perf.NextValue() / 100000);
                    }
                    catch (Exception e) { Log.Add(e); perfFail = true; }

                lock (gate)
                    foreach (var id in need)
                    {
                        double v; if (!nums.TryGetValue(id, out v)) continue;
                        List<double> l; if (!hist.TryGetValue(id, out l)) hist[id] = l = new List<double>();
                        l.Add(v); if (l.Count > HIST) l.RemoveAt(0);
                    }
                Interlocked.Exchange(ref histAt, Renderer.Millis()); tick++;
                wakeFast.WaitOne(1000);
            }
            if (hw != null) try { CloseHardware(hw); } catch { }
        }
        static void Try(string what, Action a) { try { a(); } catch (Exception e) { Log.Add(what + ": " + e.Message); } }

        public static volatile bool SensorsOff;
        static string Mark { get { return Path.Combine(Store.Dir, "czujniki-start.txt"); } }
        /// Biblioteka czujników rozmawia ze sterownikami karty. Gdyby zamknęła cały program,
        /// zostanie znacznik i następne uruchomienie pójdzie bez niej.
        static object Guarded()
        {
            if (File.Exists(Mark)) { SensorsOff = true; Log.Add("Czujniki karty wyłączone: poprzednio przerwały program"); return null; }
            Directory.CreateDirectory(Store.Dir); File.WriteAllText(Mark, "x");
            try { var h = OpenHardware(); ReadHardware(h); return h; } finally { try { File.Delete(Mark); } catch { } }
        }
        [MethodImpl(MethodImplOptions.NoInlining)] static void ReadHardware(object o) { var h = (Hardware)o; if (h.Gpu != null) h.Gpu.Update(); if (h.Cpu != null) h.Cpu.Update(); }
        public static void SensorsRetry() { try { File.Delete(Mark); } catch { } }

        // Osobne metody: jeśli biblioteka czujników się nie wczyta, reszta programu działa dalej.
        class Hardware
        {
            public Computer C; public IHardware Gpu, Cpu; public bool Board;
            public void Close() { C.Close(); }
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        static object OpenHardware()
        {
            var c = new Computer { IsCpuEnabled = Admin.IsAdmin && Admin.PawnIo, IsGpuEnabled = true };
            c.Open();
            var h = new Hardware { C = c };
            foreach (var x in c.Hardware)
            {
                if (x.HardwareType == HardwareType.Cpu && h.Cpu == null) h.Cpu = x;
                if (x.HardwareType == HardwareType.GpuNvidia || x.HardwareType == HardwareType.GpuAmd || x.HardwareType == HardwareType.GpuIntel)
                {
                    x.Update();
                    if (h.Gpu == null || Rank(x) > Rank(h.Gpu)) h.Gpu = x;
                }
            }
            Log.Add("Karta graficzna: " + (h.Gpu == null ? "brak" : h.Gpu.Name) + "; procesor: " + (h.Cpu == null ? "bez temperatury" : h.Cpu.Name));
            return h;
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void CloseHardware(object o) { ((Hardware)o).Close(); }
        [MethodImpl(MethodImplOptions.NoInlining)]
        static double Rank(IHardware h)
        {   // karta z większą własną pamięcią wygrywa z układem w procesorze
            double mem = Val(h, SensorType.SmallData, "GPU Memory Total");
            return (double.IsNaN(mem) ? 0 : mem) + (h.HardwareType == HardwareType.GpuNvidia ? 1 : 0);
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        static double Val(IHardware h, SensorType t, params string[] names)
        {
            foreach (var n in names) foreach (var s in h.Sensors) if (s.SensorType == t && s.Name == n && s.Value.HasValue) return s.Value.Value;
            return double.NaN;
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        void ReadHardware(object o, bool gpu, bool cpu)
        {
            var h = (Hardware)o;
            if (gpu && h.Gpu != null)
            {
                var g = h.Gpu; g.Update();
                double load = Val(g, SensorType.Load, "GPU Core", "D3D 3D");
                Set("gpu.load", load);
                Set("gpu.temp", Val(g, SensorType.Temperature, "GPU Core", "GPU Hot Spot"));
                Set("gpu.clock", Val(g, SensorType.Clock, "GPU Core") / 1000);
                Set("gpu.fan", Val(g, SensorType.Fan, "GPU Fan", "GPU Fan 1", "GPU")); Set("gpu.power", Val(g, SensorType.Power, "GPU Package", "GPU Total", "GPU Core", "GPU Power"));
                double used = Val(g, SensorType.SmallData, "GPU Memory Used", "D3D Dedicated Memory Used"), tot = Val(g, SensorType.SmallData, "GPU Memory Total", "D3D Dedicated Memory Total");
                Set("gpu.vramgb", used / 1024); Set("gpu.vram", tot > 0 ? 100 * used / tot : double.NaN);
            }
            if (cpu && h.Cpu != null)
            {
                h.Cpu.Update();
                double t = Val(h.Cpu, SensorType.Temperature, "CPU Package", "Core (Tctl/Tdie)", "Core (Tdie)", "Core (Tctl)", "Core Max");
                Set("cpu.temp", t > 0 ? t : double.NaN);
                Set("cpu.power", Val(h.Cpu, SensorType.Power, "CPU Package", "Package"));
            }
        }

        /// Wentylatory z płyty głównej. Płyta otwierana dopiero, gdy ktoś ich potrzebuje; tak samo jak karta, z zabezpieczeniem na wypadek awarii.
        [MethodImpl(MethodImplOptions.NoInlining)]
        void Fans(object o)
        {
            var h = (Hardware)o; if (!(Admin.IsAdmin && Admin.PawnIo)) return; if (!h.Board) { h.Board = true; File.WriteAllText(Mark, "x"); try { h.C.IsMotherboardEnabled = true; } finally { try { File.Delete(Mark); } catch { } } }
            var all = new List<ISensor>(); foreach (var b in h.C.Hardware.Where(x => x.HardwareType == HardwareType.Motherboard)) { b.Update(); foreach (var s in b.SubHardware) { s.Update(); all.AddRange(s.Sensors.Where(x => x.SensorType == SensorType.Fan && x.Value.HasValue && x.Value.Value > 0)); } }
            var cpu = all.FirstOrDefault(x => x.Name.IndexOf("CPU", StringComparison.OrdinalIgnoreCase) >= 0) ?? all.FirstOrDefault(); var rest = all.Where(x => x != cpu).OrderByDescending(x => x.Value.Value).FirstOrDefault();
            Set("cpu.fan", cpu == null ? double.NaN : cpu.Value.Value); Set("case.fan", rest == null ? double.NaN : rest.Value.Value);
        }

        // ---------- muzyka co 2 s, pogoda co 20 min ----------

        void Slow()
        {
            DateTime next = DateTime.MinValue; var music = new Media(); bool tock = false;
            while (!stop)
            {
                bool wantMusic = Needs("music.") || Asked;
                if (wantMusic && (tock = !tock || !Needs("alert."))) try { ReadMusic(music); } catch (Exception e) { Log.Add(e); }
                if (Needs("weather.") && (weatherDirty || DateTime.UtcNow > next))
                {
                    weatherDirty = false;
                    try { ReadWeather(); WeatherError = null; next = DateTime.UtcNow.AddMinutes(20); }
                    catch (Exception e) { Log.Add("Pogoda: " + e.Message); WeatherError = "Nie udało się pobrać pogody"; next = DateTime.UtcNow.AddMinutes(1); }
                }
                List<string> apps; lock (gate) apps = need.Where(x => x.StartsWith("alert.")).Select(x => x.Substring(6)).ToList();
                if (apps.Count > 0) try { Alerts.Poll(apps); } catch (Exception e) { Log.Add(e); }
                wakeSlow.WaitOne(apps.Count > 0 ? 1000 : wantMusic ? 2000 : 30000);
            }
        }

        string lastTrack;
        void ReadMusic(Media m)
        {
            var t = m.Read(); musicApp = t == null ? null : t.App;
            lock (gate)
            {
                strs["music.title"] = t == null ? null : t.Title; strs["music.artist"] = t == null ? null : t.Artist;
                playing = t != null && t.Playing; musicPos = t == null ? 0 : t.Pos; musicLen = t == null ? 0 : t.Len; musicAt = DateTime.UtcNow;
            }
            string key = t == null ? null : t.App + "|" + t.Title + "|" + t.Artist;
            if (key == lastTrack) { if (t != null && coverTries++ < 4) LoadCover(m); return; } // przeglądarka podaje nową okładkę chwilę po tytule
            lastTrack = key; coverTries = 0;
            if (t == null) { SetCover(null); coverPrint = 0; } else LoadCover(m);
        }
        int coverTries;
int coverPrint;
        void LoadCover(Media m) { Bitmap i = null; try { i = m.Cover() as Bitmap; } catch (Exception e) { Log.Add("Okładka: " + e.Message); } int p = MusicText.Print(i); if (p == coverPrint && (cover == null) == (i == null)) { if (i != null) i.Dispose(); return; } SetCover(i); coverPrint = p; }
        /// Strona Muzyka w Ustawieniach pyta także wtedy, gdy żaden motyw nie pokazuje muzyki.
        int askMusic; bool Asked { get { return askMusic != 0 && Environment.TickCount - askMusic < 6000; } }
        public void AskMusic() { bool idle = !Asked; askMusic = Environment.TickCount | 1; if (idle) wakeSlow.Set(); }
        public string MusicFrom { get { string a = musicApp; if (a == null) return ""; lock (Media.Seen) { string n; return Media.Seen.TryGetValue(a, out n) ? n : MusicText.App(a, x => ""); } } }
        void SetCover(Image i) { lock (Renderer.Gdi) { var old = cover; cover = i; coverVer++; if (old != null) old.Dispose(); } }

        static string Http(string url)
        {
            var r = (HttpWebRequest)WebRequest.Create(url);
            r.UserAgent = "Auxel/1.0"; r.Timeout = 15000; r.ReadWriteTimeout = 15000;
            using (var a = r.GetResponse()) using (var s = new StreamReader(a.GetResponseStream(), Encoding.UTF8)) return s.ReadToEnd();
        }

        public class Place { public int Id; public string Name, Full; public double Lat, Lon; }
        public static List<Place> FindPlaces(string q, string lang)
        {
            string j = Http("https://geocoding-api.open-meteo.com/v1/search?count=6&format=json&language=" + lang + "&name=" + Uri.EscapeDataString(q));
            var root = Json.Parse(j) as Dictionary<string, object>; var list = new List<Place>();
            object res; if (root == null || !root.TryGetValue("results", out res)) return list;
            foreach (Dictionary<string, object> o in (List<object>)res)
            {
                Func<string, string> S = k => { object v; return o.TryGetValue(k, out v) ? v as string : null; };
                list.Add(new Place { Id = (int)(double)o["id"], Name = S("name"), Full = string.Join(", ", new[] { S("name"), S("admin1"), S("country") }.Where(x => !string.IsNullOrEmpty(x)).ToArray()), Lat = (double)o["latitude"], Lon = (double)o["longitude"] });
            }
            return list;
        }

        public static string PlaceName(int id, string lang)
        {
            var o = Json.Parse(Http("https://geocoding-api.open-meteo.com/v1/get?id=" + id + "&language=" + lang)) as Dictionary<string, object>; object n;
            return o != null && o.TryGetValue("name", out n) ? n as string : null;
        }

        void ReadWeather()
        {
            var c = CultureInfo.InvariantCulture; double la, lo; lock (gate) { la = lat; lo = lon; }
            ParseWeather(Http("https://api.open-meteo.com/v1/forecast?latitude=" + la.ToString(c) + "&longitude=" + lo.ToString(c) +
                "&current=temperature_2m,relative_humidity_2m,apparent_temperature,is_day,weather_code,wind_speed_10m&daily=weather_code,temperature_2m_max,temperature_2m_min&forecast_days=4&timezone=auto"));
        }
        public void ParseWeather(string json)
        {
            var r = (Dictionary<string, object>)Json.Parse(json);
            var n = (Dictionary<string, object>)r["current"]; var d = (Dictionary<string, object>)r["daily"];
            Func<string, int, double> D = (k, i) => { var v = ((List<object>)d[k])[i]; return v is double ? (double)v : double.NaN; };
            lock (gate)
            {
                nums["weather.temp"] = (double)n["temperature_2m"]; nums["weather.feels"] = (double)n["apparent_temperature"];
                nums["weather.humidity"] = (double)n["relative_humidity_2m"]; nums["weather.wind"] = (double)n["wind_speed_10m"];
                int code = (int)(double)n["weather_code"]; isNight = (double)n["is_day"] == 0; strs["weather.desc"] = Describe(code, isNight);
                var cs = new int[4]; cs[0] = code;
                for (int i = 0; i < 4; i++)
                {
                    if (i > 0) cs[i] = (int)D("weather_code", i);
                    nums["weather.max" + i] = D("temperature_2m_max", i); nums["weather.min" + i] = D("temperature_2m_min", i);
                    var day = DateTime.ParseExact((string)((List<object>)d["time"])[i], "yyyy-MM-dd", CultureInfo.InvariantCulture);
                    strs["weather.day" + i] = new[] { "niedz.", "pon.", "wt.", "śr.", "czw.", "pt.", "sob." }[(int)day.DayOfWeek];
                }
                codes = cs;
            }
        }
        static string Describe(int c, bool night)
        {
            if (c == 0) return night ? "Bezchmurnie" : "Słonecznie";
            if (c == 1) return "Prawie bezchmurnie"; if (c == 2) return "Lekkie zachmurzenie"; if (c == 3) return "Pochmurno";
            if (c == 45 || c == 48) return "Mgła"; if (c <= 55) return "Mżawka"; if (c <= 57) return "Marznąca mżawka";
            if (c == 61) return "Lekki deszcz"; if (c == 63) return "Deszcz"; if (c == 65) return "Mocny deszcz"; if (c <= 67) return "Marznący deszcz";
            if (c == 71) return "Lekki śnieg"; if (c == 73) return "Śnieg"; if (c == 75) return "Mocny śnieg"; if (c == 77) return "Ziarnisty śnieg";
            if (c <= 81) return "Przelotny deszcz"; if (c == 82) return "Ulewa"; if (c <= 86) return "Przelotny śnieg"; return "Burza";
        }
    }

    public static class Admin
    {
        public static bool IsAdmin
        {
            get
            {
                try { using (var i = System.Security.Principal.WindowsIdentity.GetCurrent()) return new System.Security.Principal.WindowsPrincipal(i).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator); }
                catch { return false; }
            }
        }
        /// Windows pozwala mierzyć klatki administratorom i członkom grupy „Użytkownicy dzienników wydajności”.
        const string LogUsers = "S-1-5-32-559";
        public static bool CanTrace { get { if (IsAdmin) return true; try { using (var i = System.Security.Principal.WindowsIdentity.GetCurrent()) return new System.Security.Principal.WindowsPrincipal(i).IsInRole(new System.Security.Principal.SecurityIdentifier(LogUsers)); } catch { return false; } } }
        [StructLayout(LayoutKind.Sequential)] struct MEMBER { public IntPtr sid; }
        [DllImport("netapi32.dll", CharSet = CharSet.Unicode)] static extern int NetLocalGroupAddMembers(string server, string group, int level, ref MEMBER m, int n);
        /// Dopisuje konto do tej grupy. Wymaga administratora; działa od następnego zalogowania.
        public static int AllowTrace(string user)
        {
            try
            {
                var u = new System.Security.Principal.SecurityIdentifier(user); string g = new System.Security.Principal.SecurityIdentifier(LogUsers).Translate(typeof(System.Security.Principal.NTAccount)).Value; g = g.Substring(g.IndexOf('\\') + 1);
                var b = new byte[u.BinaryLength]; u.GetBinaryForm(b, 0); var m = new MEMBER { sid = Marshal.AllocHGlobal(b.Length) }; try { Marshal.Copy(b, 0, m.sid, b.Length); int r = NetLocalGroupAddMembers(null, g, 0, ref m, 1); Log.Add("Licznik FPS, dopisanie do grupy: " + r); return r == 1378 ? 0 : r; } finally { Marshal.FreeHGlobal(m.sid); }
            }
            catch (Exception e) { Log.Add(e); return -1; }
        }
        public static bool PawnIo
        {
            get
            {
                foreach (var v in new[] { RegistryView.Registry64, RegistryView.Registry32 })
                    try
                    {
                        using (var b = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, v)) using (var k = b.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO"))
                            if (k != null && k.GetValue("DisplayVersion") != null) return true;
                    }
                    catch { }
                return false;
            }
        }
    }

    public class Track { public string Title, Artist, App; public bool Playing; public double Pos, Len; }

    /// „Teraz gra” z Windows (Spotify, przeglądarki, odtwarzacze). System udostępnia to przez WinRT,
    /// a my sięgamy po to refleksją, żeby program został jednym małym plikiem.
    public class Media
    {
        object manager, props; bool failed; DateTime retry; static Assembly wrt;

        static readonly Dictionary<string, Type> types = new Dictionary<string, Type>();
        public static Type WinRt(string name, string asm) { lock (types) { Type t; return types.TryGetValue(name, out t) ? t : types[name] = Find(name, asm); } }
        static Type Find(string name, string asm) { return Type.GetType(name + ", " + asm + ", ContentType=WindowsRuntime", true); }
        public static object Await(object op, Type result)
        {
            if (wrt == null) wrt = Assembly.Load("System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089");
            var ext = wrt.GetType("System.WindowsRuntimeSystemExtensions", true);
            var m = ext.GetMethods().First(x => x.Name == "AsTask" && x.GetParameters().Length == 1 && x.GetParameters()[0].ParameterType.Name == "IAsyncOperation`1");
            var task = (System.Threading.Tasks.Task)m.MakeGenericMethod(result).Invoke(null, new[] { op });
            if (!task.Wait(4000)) throw new TimeoutException("Windows nie odpowiada na pytanie");
            return task.GetType().GetProperty("Result").GetValue(task, null);
        }
        public static object Get(object o, Type t, string p) { return t.GetProperty(p).GetValue(o, null); }

        public Track Read()
        {
            if (!failed || DateTime.UtcNow > retry)
                try { failed = false; return FromWindows(); }
                catch (Exception e) { Log.Add("Muzyka: " + (e.InnerException ?? e).Message); failed = true; manager = null; props = null; retry = DateTime.UtcNow.AddMinutes(1); }
            return FromSpotifyTitle();
        }

        Track FromWindows()
        {
            const string ns = "Windows.Media.Control.", asm = "Windows.Media.Control";
            var tm = WinRt(ns + "GlobalSystemMediaTransportControlsSessionManager", asm); var ts = WinRt(ns + "GlobalSystemMediaTransportControlsSession", asm);
            var tp = WinRt(ns + "GlobalSystemMediaTransportControlsSessionMediaProperties", asm);
            if (manager == null) manager = Await(tm.GetMethod("RequestAsync").Invoke(null, null), tm);
            var ti = WinRt(ns + "GlobalSystemMediaTransportControlsSessionPlaybackInfo", asm); var tl = WinRt(ns + "GlobalSystemMediaTransportControlsSessionTimelineProperties", asm);
            var cur = tm.GetMethod("GetCurrentSession").Invoke(manager, null); var all = new List<object>(); var apps = new List<string>(); var plays = new List<bool>();
            Action<object> add = q => { string a = Get(q, ts, "SourceAppUserModelId") as string ?? ""; int st = Convert.ToInt32(Get(ts.GetMethod("GetPlaybackInfo").Invoke(q, null), ti, "PlaybackStatus")); if (st == 0) return; all.Add(q); apps.Add(a); plays.Add(st == 4); };
            try { foreach (var q in Alerts.Items(tm.GetMethod("GetSessions").Invoke(manager, null), ts)) try { add(q); } catch { } } // program mógł się właśnie zamknąć
            catch (Exception e) { if (!listLog) Log.Add("Lista odtwarzaczy: " + (e.InnerException ?? e).Message); listLog = true; all.Clear(); apps.Clear(); plays.Clear(); if (cur != null) add(cur); }
            string now = null; try { if (cur != null) now = Get(cur, ts, "SourceAppUserModelId") as string; } catch { }
            lock (Seen) { foreach (var a in apps) if (a != "" && !Seen.ContainsKey(a)) Seen[a] = MusicText.App(a, h => { int p = Players.Find(h); return p > 0 ? Players.NameOf(p) : ""; }); }
            foreach (int i in choice.Order(apps, plays, now, First, Skip, Renderer.Millis()))
                try
                {
                    var s = all[i]; var pr = Await(ts.GetMethod("TryGetMediaPropertiesAsync").Invoke(s, null), tp); var t = new Track { Title = Get(pr, tp, "Title") as string, Artist = MusicText.Artist(Get(pr, tp, "Artist") as string), App = apps[i], Playing = plays[i] }; if (string.IsNullOrEmpty(t.Title)) continue;
                    var line = ts.GetMethod("GetTimelineProperties").Invoke(s, null); t.Len = ((TimeSpan)Get(line, tl, "EndTime")).TotalSeconds;
                    t.Pos = where.Where(t.App + "|" + t.Title + "|" + t.Artist, ((TimeSpan)Get(line, tl, "Position")).TotalSeconds, ((DateTimeOffset)Get(line, tl, "LastUpdatedTime")).UtcDateTime, t.Playing, DateTime.UtcNow); props = pr; choice.Shown = t.App; return t;
                }
                catch (Exception e) { if (i == 0 && all.Count == 1) throw; Log.Add("Odtwarzacz " + apps[i] + ": " + (e.InnerException ?? e).Message); }
            props = null; return Skip.Contains(SpotifyApp) || all.Count > 0 ? null : FromSpotifyTitle(); // Spotify z wyłączonymi klawiszami multimedialnymi nie zgłasza się w Windows
        }
        const string SpotifyApp = "Spotify.exe"; readonly MusicChoice choice = new MusicChoice(); readonly MusicClock where = new MusicClock(); bool listLog;
        /// Wybór użytkownika: program z pierwszeństwem i programy pomijane. Seen: identyfikator i nazwa programów, które się zgłosiły.
        public static volatile string First = ""; public static volatile HashSet<string> Skip = new HashSet<string>(); public static readonly Dictionary<string, string> Seen = new Dictionary<string, string>();

        public Image Cover()
        {
            if (props == null) return null;
            var tp = WinRt("Windows.Media.Control.GlobalSystemMediaTransportControlsSessionMediaProperties", "Windows.Media.Control");
            var thumb = Get(props, tp, "Thumbnail");
            return Picture(thumb);
        }
        public static Bitmap Picture(object thumb)
        {
            if (thumb == null) return null;
            var tr = WinRt("Windows.Storage.Streams.IRandomAccessStreamReference", "Windows.Storage.Streams"); var ts = WinRt("Windows.Storage.Streams.IRandomAccessStreamWithContentType", "Windows.Storage.Streams");
            var stream = Await(tr.GetMethod("OpenReadAsync").Invoke(thumb, null), ts);
            var ext = wrt.GetType("System.IO.WindowsRuntimeStreamExtensions", true).GetMethods().First(x => x.Name == "AsStreamForRead" && x.GetParameters().Length == 1);
            using (var s = (Stream)ext.Invoke(null, new[] { stream }))
            {
                var ms = new MemoryStream(); s.CopyTo(ms); ms.Position = 0;
                using (var i = Image.FromStream(ms)) { var b = new Bitmap(300, 300); using (var g = Graphics.FromImage(b)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; float k = Math.Min(i.Width, i.Height); g.DrawImage(i, new Rectangle(0, 0, 300, 300), (i.Width - k) / 2, (i.Height - k) / 2, k, k, GraphicsUnit.Pixel); } return b; }
            }
        }

        static Track FromSpotifyTitle()
        {
            foreach (var p in Process.GetProcessesByName("Spotify"))
                using (p)
                {
                    string t = p.MainWindowTitle; int i = t.IndexOf(" - ");
                    if (i > 0) return new Track { Artist = t.Substring(0, i), Title = t.Substring(i + 3), Playing = true, App = "Spotify.exe" };
                }
            return null;
        }
    }

    /// Mały parser JSON (liczby jako double).
    public static class Json
    {
        public static object Parse(string s) { int i = 0; return Val(s, ref i); }
        static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }
        static object Val(string s, ref int i)
        {
            Ws(s, ref i);
            switch (s[i])
            {
                case '{':
                    var o = new Dictionary<string, object>(); i++; Ws(s, ref i);
                    while (s[i] != '}') { Ws(s, ref i); string k = Str(s, ref i); Ws(s, ref i); i++; o[k] = Val(s, ref i); Ws(s, ref i); if (s[i] == ',') i++; Ws(s, ref i); }
                    i++; return o;
                case '[':
                    var a = new List<object>(); i++; Ws(s, ref i);
                    while (s[i] != ']') { a.Add(Val(s, ref i)); Ws(s, ref i); if (s[i] == ',') i++; Ws(s, ref i); }
                    i++; return a;
                case '"': return Str(s, ref i);
                case 't': i += 4; return true;
                case 'f': i += 5; return false;
                case 'n': i += 4; return null;
            }
            int b = i; while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            if (i == b) throw new FormatException("JSON"); // bez tego błędna odpowiedź zapętliłaby parser
            return double.Parse(s.Substring(b, i - b), CultureInfo.InvariantCulture);
        }
        static string Str(string s, ref int i)
        {
            var b = new StringBuilder(); i++;
            while (s[i] != '"')
            {
                if (s[i] != '\\') { b.Append(s[i++]); continue; }
                char c = s[++i]; i++;
                if (c == 'u') { b.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber)); i += 4; }
                else b.Append(c == 'n' ? '\n' : c == 't' ? '\t' : c == 'r' ? '\r' : c == 'b' ? '\b' : c == 'f' ? '\f' : c);
            }
            i++; return b.ToString();
        }
    }
}
