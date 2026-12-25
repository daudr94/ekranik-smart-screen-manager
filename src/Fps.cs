using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;

namespace Ekranik
{
    /// Wynik pomiaru. Real: klatki narysowane przez grę, bez wygenerowanych; NaN, gdy nie da się ich odróżnić.
    public struct FpsRead { public double All, Real, Low; public string Gen; }

    /// Liczy klatki z wierszy programu PresentMon. Sama arytmetyka, bez Windows.
    /// Generowanie klatek widać na trzy sposoby: XeSS, AFMF i część gier z FSR podpisuje klatki; przy AFMF jedna klatka gry ma dwa wiersze z tym samym
    /// MsBetweenPresents, więc całość widać dopiero po zmianach obrazu; DLSS nie podpisuje, ale gra z Reflex znaczy początek każdej prawdziwej klatki.
    public class FpsMeter
    {
        class Run // odstępy między zdarzeniami; tempo to ich liczba przez sumę
        {
            readonly Queue<double> ms = new Queue<double>(); public double At = double.NegativeInfinity;
            public void Add(double v, double now) { ms.Enqueue(v); At = now; while (ms.Count > 3000) ms.Dequeue(); }
            public double Rate(double now, double fresh) { if (now - At > fresh) return double.NaN; var a = ms.ToArray(); double sum = 0; int n = 0; for (int i = a.Length - 1; i >= 0 && sum < 1000; i--) { sum += a[i]; n++; } return n < 2 ? double.NaN : n * 1000 / sum; }
            public double Low() { var a = ms.ToArray(); return a.Length < 200 ? double.NaN : 1000 / a.OrderByDescending(x => x).Take(Math.Max(1, a.Length / 100)).Average(); }
        }
        class Chain { public readonly Run Sent = new Run(), Shown = new Run(), Sim = new Run(); public readonly Queue<bool> Made = new Queue<bool>(); public double At; }
        readonly Dictionary<string, Chain> chains = new Dictionary<string, Chain>(); int sent = -1, shown, sim, type, chain; readonly object gate = new object();
        /// Gra nie ma bibliotek do generowania klatek, więc bez innych znaków wszystkie klatki są prawdziwe.
        public volatile bool Plain;
        public void Clear() { lock (gate) { chains.Clear(); sent = -1; } }
        static bool Num(string[] p, int i, out double v) { v = 0; return i >= 0 && i < p.Length && double.TryParse(p[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v > 0 && v <= 5000; }
        public bool Feed(string line, double now)
        {
            if (string.IsNullOrEmpty(line)) return false; var p = line.Split(',');
            lock (gate)
            {
                Func<string, int> col = n => Array.FindIndex(p, x => x.Trim().Equals(n, StringComparison.OrdinalIgnoreCase));
                int c = col("MsBetweenPresents"); if (c >= 0) { sent = c; shown = col("MsBetweenDisplayChange"); sim = col("MsBetweenSimulationStart"); type = col("FrameType"); chain = col("SwapChainAddress"); return false; }
                double ms; if (sent < 0 || !Num(p, sent, out ms)) return false;
                string k = chain >= 0 && chain < p.Length ? p[chain] : ""; Chain q; if (!chains.TryGetValue(k, out q)) chains[k] = q = new Chain(); q.At = now; q.Sent.Add(ms, now);
                if (Num(p, shown, out ms)) q.Shown.Add(ms, now); if (Num(p, sim, out ms)) q.Sim.Add(ms, now);
                string t = type >= 0 && type < p.Length ? p[type] : ""; q.Made.Enqueue(t.EndsWith("FG") || t.EndsWith("AFMF")); while (q.Made.Count > 240) q.Made.Dequeue(); return true;
            }
        }
        /// All: wszystkie klatki z ostatniej sekundy, razem z wygenerowanymi; Low: średnia z najwolniejszego 1% z ostatnich 3000 klatek.
        public FpsRead Read(double now)
        {
            var r = new FpsRead { All = double.NaN, Real = double.NaN, Low = double.NaN, Gen = "" };
            lock (gate)
            {
                foreach (var dead in chains.Where(x => now - x.Value.At > 3).Select(x => x.Key).ToList()) chains.Remove(dead);
                foreach (var c in chains.Values) // nakładki w grze mają własne, rzadsze klatki; liczy się najszybszy obraz
                {
                    double all = c.Sent.Rate(now, 3), seen = c.Shown.Rate(now, 3); if (double.IsNaN(all)) continue; if (seen > all * 1.15) all = seen; if (all <= r.All) continue; r.All = all;
                    var last = c.Made.Skip(Math.Max(0, c.Made.Count - (int)Math.Ceiling(all))).ToArray(); double made = last.Count(x => x) / (double)last.Length, mark = c.Sim.Rate(now, 2);
                    // podpisy mają pierwszeństwo: przy nich znaczniki Reflex trafiają też na klatki wygenerowane i PresentMon ich nie podaje
                    r.Real = made > .2 ? all * (1 - made) : !double.IsNaN(mark) ? mark > all * .85 ? all : mark : Plain ? all : double.NaN;
                    double times = all / r.Real; bool gen = times >= 1.3; r.Gen = gen ? "×" + Math.Max(2, Math.Round(times)) : ""; double low = gen ? c.Shown.Low() : double.NaN; r.Low = double.IsNaN(low) ? c.Sent.Low() : low;
                }
            }
            return r;
        }
        /// Czy w folderze gry leżą biblioteki DLSS, FSR albo XeSS do generowania klatek. Sprawdza same nazwy plików.
        public static bool HasGen(string folder)
        {
            var todo = new Stack<string>(); todo.Push(folder); int n = 0;
            while (todo.Count > 0 && n++ < 20000)
            {
                string d = todo.Pop();
                try { foreach (var f in Directory.GetFiles(d, "*.dll")) { string x = Path.GetFileName(f).ToLowerInvariant(); if (x.Contains("dlssg") || x.Contains("dlss_g") || x.Contains("xess_fg") || x.Contains("framegen") || x.Contains("frameinterpolation") || x.StartsWith("amd_fidelityfx_dx12") || x.StartsWith("amd_fidelityfx_vk")) return true; } foreach (var s in Directory.GetDirectories(d)) todo.Push(s); }
                catch { }
            }
            return todo.Count > 0; // nie sprawdzono wszystkiego, więc bez pewności
        }
    }

    /// Uruchamia dołączony, niezmieniony PresentMon (Intel, licencja MIT) dla jednej gry. Czyta on zdarzenia Windows, nie dotyka gry.
    public class Fps : IDisposable
    {
        const string Session = "EkranikFps"; readonly FpsMeter meter = new FpsMeter(); readonly Stopwatch clock = Stopwatch.StartNew(); Process run; uint pid; int fails; double retry, still = 4, seen; string exe; readonly object gate = new object();
        int rows; bool Watching(Process p) { return p == run; }
        public volatile bool Denied; public bool Active { get { return run != null; } }
        public FpsRead Read() { return meter.Read(clock.Elapsed.TotalSeconds); }

        /// want = 0 kończy pomiar. folder: folder gry, do sprawdzenia bibliotek.
        public void Target(uint want, string folder)
        {
            lock (gate)
            {
                double t = clock.Elapsed.TotalSeconds; if (run != null && run.HasExited) { int code = run.ExitCode; run.Dispose(); run = null; if (want == pid && want != 0) { fails++; retry = t + 5 * fails; Log.Add("FPS: pomiar zakończył się, kod " + code); } }
                // po wyłączeniu generowania w grze PresentMon potrafi zamilknąć; w pauzie próby są coraz rzadsze
                if (run != null && want == pid && seen > 0 && t - seen > still) { Log.Add("FPS: cisza, uruchamiam pomiar ponownie"); still = Math.Min(60, still * 2); Stop(); seen = t; }
                if (want == pid && (run != null || want == 0 || t < retry || fails > 3 || Denied)) return;
                if (want != pid) { fails = 0; retry = 0; still = 4; Look(want, folder); } Stop(); pid = want; if (want == 0 || Denied) return; Start();
            }
        }
        void Look(uint want, string folder)
        {
            meter.Plain = false; if (want == 0 || string.IsNullOrEmpty(folder)) return;
            ThreadPool.QueueUserWorkItem(_ => { bool g = true; try { g = !Directory.Exists(folder) || FpsMeter.HasGen(folder); } catch { } if (pid == want) meter.Plain = !g; Log.Add("FPS: biblioteki do generowania klatek: " + (g ? "są albo nie wiadomo" : "brak")); });
        }
        string Tool()
        {
            string test = Environment.GetEnvironmentVariable("EKRANIK_FPS"); if (test != null) return test; if (exe != null && File.Exists(exe)) return exe;
            // jako administrator tylko z folderu, do którego zwykły program nie ma zapisu
            string d = Path.Combine(Environment.GetFolderPath(Admin.IsAdmin ? Environment.SpecialFolder.ProgramFiles : Environment.SpecialFolder.LocalApplicationData), "Ekranik"), f = Path.Combine(d, "PresentMon.exe"); Directory.CreateDirectory(d);
            using (var r = Assembly.GetExecutingAssembly().GetManifestResourceStream("PresentMon.exe")) { bool same = false; if (File.Exists(f) && new FileInfo(f).Length == r.Length) { var a = new byte[r.Length]; int o = 0, k; while (o < a.Length && (k = r.Read(a, o, a.Length - o)) > 0) o += k; same = a.SequenceEqual(File.ReadAllBytes(f)); r.Position = 0; } if (!same) using (var o = File.Create(f)) r.CopyTo(o); }
            return exe = f;
        }
        void Start()
        {
            try
            {
                meter.Clear(); seen = rows = 0; var i = new ProcessStartInfo(Tool(), "--process_id " + pid + " --output_stdout --no_console_stats --no_track_gpu --no_track_input --track_frame_type --track_pc_latency --session_name " + Session + " --stop_existing_session --terminate_on_proc_exit") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
                var p = new Process { StartInfo = i }; bool any = false; p.OutputDataReceived += (s, e) => { if (e.Data != null && meter.Feed(e.Data, clock.Elapsed.TotalSeconds)) { any = true; if (Watching(p)) { double w = clock.Elapsed.TotalSeconds; if (rows++ > 600) still = 4; seen = w; } } };
                p.ErrorDataReceived += (s, e) => { if (string.IsNullOrWhiteSpace(e.Data)) return; Log.Add("FPS: " + e.Data.Trim()); if (!any && e.Data.IndexOf("access denied", StringComparison.OrdinalIgnoreCase) >= 0) Denied = true; };
                p.Start(); try { p.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { } run = p; p.BeginOutputReadLine(); p.BeginErrorReadLine();
            }
            catch (Exception e) { Log.Add("FPS: " + e.Message); fails = 9; }
        }
        void Stop()
        {
            var p = run; run = null; meter.Clear(); if (p == null) return;
            try
            {
                // najpierw grzecznie: zamknięcie sesji pomiaru kończy też sam program i nie zostawia jej w systemie
                if (!p.HasExited) { using (var q = Process.Start(new ProcessStartInfo(p.StartInfo.FileName, "--session_name " + Session + " --terminate_existing_session") { UseShellExecute = false, CreateNoWindow = true })) q.WaitForExit(2000); if (!p.WaitForExit(1500)) p.Kill(); }
            }
            catch (Exception e) { Log.Add("FPS: " + e.Message); }
            p.Dispose();
        }
        public void Dispose() { lock (gate) { pid = 0; Stop(); } }
    }
}
