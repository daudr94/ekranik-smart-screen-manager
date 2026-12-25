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
    /// Liczy klatki z wierszy programu PresentMon. Sama arytmetyka, bez Windows.
    public class FpsMeter
    {
        class Chain { public readonly Queue<double> Ms = new Queue<double>(); public double At; }
        readonly Dictionary<string, Chain> chains = new Dictionary<string, Chain>(); int col = -1, chain = -1; readonly object gate = new object();
        public void Clear() { lock (gate) { chains.Clear(); col = chain = -1; } }
        public bool Feed(string line, double now)
        {
            if (string.IsNullOrEmpty(line)) return false; var p = line.Split(',');
            lock (gate)
            {
                int c = Array.FindIndex(p, x => x.Trim().Equals("MsBetweenPresents", StringComparison.OrdinalIgnoreCase)); if (c >= 0) { col = c; chain = Array.FindIndex(p, x => x.Trim().Equals("SwapChainAddress", StringComparison.OrdinalIgnoreCase)); return false; }
                double ms; if (col < 0 || p.Length <= col || !double.TryParse(p[col], NumberStyles.Float, CultureInfo.InvariantCulture, out ms) || ms <= 0 || ms > 5000) return false;
                string k = chain >= 0 && chain < p.Length ? p[chain] : ""; Chain q; if (!chains.TryGetValue(k, out q)) chains[k] = q = new Chain(); q.Ms.Enqueue(ms); q.At = now; while (q.Ms.Count > 3000) q.Ms.Dequeue(); return true;
            }
        }
        /// fps: średnia z ostatniej sekundy; low: średnia z najwolniejszego 1% klatek z ostatnich sekund.
        public void Read(double now, out double fps, out double low)
        {
            fps = low = double.NaN;
            lock (gate)
            {
                foreach (var dead in chains.Where(x => now - x.Value.At > 3).Select(x => x.Key).ToList()) chains.Remove(dead);
                foreach (var c in chains.Values) // nakładki w grze mają własne, rzadsze klatki; liczy się najszybszy obraz
                {
                    var a = c.Ms.ToArray(); double sum = 0; int n = 0; for (int i = a.Length - 1; i >= 0 && sum < 1000; i--) { sum += a[i]; n++; } if (n < 2) continue; double f = n * 1000 / sum; if (!double.IsNaN(fps) && f <= fps) continue; fps = f;
                    low = double.NaN; if (a.Length >= 200) { int w = Math.Max(1, a.Length / 100); low = 1000 / a.OrderByDescending(x => x).Take(w).Average(); }
                }
            }
        }
    }

    /// Uruchamia dołączony, niezmieniony PresentMon (Intel, licencja MIT) dla jednej gry. Czyta on zdarzenia Windows, nie dotyka gry.
    public class Fps : IDisposable
    {
        const string Session = "EkranikFps"; readonly FpsMeter meter = new FpsMeter(); readonly Stopwatch clock = Stopwatch.StartNew(); Process run; uint pid; int fails; double retry; string exe; readonly object gate = new object();
        public volatile bool Denied; public bool Active { get { return run != null; } }
        public void Read(out double fps, out double low) { meter.Read(clock.Elapsed.TotalSeconds, out fps, out low); }

        /// want = 0 kończy pomiar.
        public void Target(uint want)
        {
            lock (gate)
            {
                double t = clock.Elapsed.TotalSeconds; if (run != null && run.HasExited) { int code = run.ExitCode; run.Dispose(); run = null; if (want == pid && want != 0) { fails++; retry = t + 5 * fails; Log.Add("FPS: pomiar zakończył się, kod " + code); } }
                if (want == pid && (run != null || want == 0 || t < retry || fails > 3 || Denied)) return;
                if (want != pid) { fails = 0; retry = 0; } Stop(); pid = want; if (want == 0 || Denied) return; Start();
            }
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
                meter.Clear(); var i = new ProcessStartInfo(Tool(), "--process_id " + pid + " --output_stdout --no_console_stats --no_track_gpu --no_track_input --session_name " + Session + " --stop_existing_session --terminate_on_proc_exit") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
                var p = new Process { StartInfo = i }; bool any = false; p.OutputDataReceived += (s, e) => { if (e.Data != null && meter.Feed(e.Data, clock.Elapsed.TotalSeconds)) any = true; };
                p.ErrorDataReceived += (s, e) => { if (string.IsNullOrWhiteSpace(e.Data)) return; Log.Add("FPS: " + e.Data.Trim()); if (!any && e.Data.IndexOf("access denied", StringComparison.OrdinalIgnoreCase) >= 0) Denied = true; };
                p.Start(); try { p.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { } p.BeginOutputReadLine(); p.BeginErrorReadLine(); run = p;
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
