using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml.Serialization;

namespace Auxel
{
    /// Jednostki na ekranie. Progi ostrzeżeń i zapis historii zostają w stopniach Celsjusza.
    public static class Units
    {
        public static volatile bool F, Mph;
        public static void Turn(ref double v, ref string unit)
        {
            if (F && (unit == "°C" || unit == "°")) { v = v * 1.8 + 32; if (unit == "°C") unit = "°F"; }
            if (Mph && unit == "km/h") { v *= .621371; unit = "mph"; }
        }
    }

    /// Odczyt podany przez użytkownika: liczba albo tekst z pliku lub adresu w sieci.
    public class OwnSource
    {
        [XmlAttribute] public string Id = "", Name = "", Where = "", Pick = "", Unit = ""; [XmlAttribute] public int Every = 10, Decimals; [XmlAttribute] public double Max = 100; [XmlAttribute] public bool Text;
        public OwnSource Copy() { return (OwnSource)MemberwiseClone(); }

        /// Wyciąga wartość: pusty wzór = cała treść, ścieżka JSON (a.b[0].c) albo wyrażenie regularne między ukośnikami.
        public string Extract(string body)
        {
            string p = (Pick ?? "").Trim(); if (p == "") return Trim(body);
            if (p.Length > 2 && p[0] == '/' && p.EndsWith("/")) { var m = Regex.Match(body, p.Substring(1, p.Length - 2), RegexOptions.None, TimeSpan.FromMilliseconds(300)); return !m.Success ? null : Trim(m.Groups[m.Groups.Count > 1 ? 1 : 0].Value); }
            object o = Json.Parse(body);
            foreach (Match m in Regex.Matches(p, @"[^.\[\]]+"))
            {
                var d = o as Dictionary<string, object>; var l = o as List<object>; int i;
                if (d != null) { if (!d.TryGetValue(m.Value, out o)) return null; } else if (l != null && int.TryParse(m.Value, out i) && i >= 0 && i < l.Count) o = l[i]; else return null;
            }
            return o == null ? null : o is double ? ((double)o).ToString("R", CultureInfo.InvariantCulture) : Trim(o.ToString());
        }
        static string Trim(string s) { s = Regex.Replace(s ?? "", @"\s+", " ").Trim(); return s.Length > 300 ? s.Substring(0, 300) : s; }
        /// Pierwsza liczba w tekście, z kropką albo przecinkiem.
        public static double Number(string s) { var m = Regex.Match(s ?? "", @"-?\d+(?:[.,]\d+)?(?:[eE][+-]?\d+)?"); double v; return m.Success && double.TryParse(m.Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : double.NaN; }
        public string Fetch()
        {
            const int Max = 512 * 1024; string w = Where.Trim().Trim('"'); Func<Stream, string> all = s => { var b = new byte[Max]; int n = 0, k; while (n < Max && (k = s.Read(b, n, Max - n)) > 0) n += k; using (var r = new StreamReader(new MemoryStream(b, 0, n), Encoding.UTF8, true)) return r.ReadToEnd(); };
            if (!Regex.IsMatch(w, "^https?://", RegexOptions.IgnoreCase)) using (var s = new FileStream(Environment.ExpandEnvironmentVariables(w), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) return all(s);
            var q = (HttpWebRequest)WebRequest.Create(w); q.UserAgent = "Auxel"; q.Timeout = q.ReadWriteTimeout = 8000; using (var a = q.GetResponse()) using (var s = a.GetResponseStream()) return all(s);
        }
        public string Value() { return Extract(Fetch()); }
    }

    /// Odczyty dodatkowe: ping, baterie, własne źródła i zapis historii. Każdy pracuje osobno, więc wolny adres nie wstrzymuje reszty.
    public class Feeds : IDisposable
    {
        readonly LiveData data; volatile bool stop; readonly HashSet<string> busy = new HashSet<string>(); readonly Dictionary<string, long> next = new Dictionary<string, long>();
        public volatile List<OwnSource> Own = new List<OwnSource>(); public volatile string Host = "1.1.1.1"; public readonly Dictionary<string, string> Errors = new Dictionary<string, string>();
        public volatile bool HistOn; public volatile int HistEvery = 5, HistDays = 30; public volatile string[] HistIds = new string[0];
        public Feeds(LiveData d) { data = d; new Thread(Loop) { IsBackground = true, Name = "dodatkowe odczyty", Priority = ThreadPriority.BelowNormal }.Start(); }
        public void Dispose() { stop = true; }
        void Loop()
        {
            while (!stop)
            {
                try
                {
                    if (data.Wants("ping.")) Do("ping", 2, Ping); if (data.Wants("bat.")) Do("bat", 60, Batteries); if (HistOn) Do("hist", Math.Max(1, HistEvery), Save);
                    foreach (var o in Own) { var q = o; if (data.Wants(q.Id)) Do(q.Id, Math.Max(1, q.Every), () => Read(q)); }
                }
                catch (Exception e) { Log.Add(e); }
                Thread.Sleep(250);
            }
        }
        void Do(string key, int seconds, Action a)
        {
            lock (busy) { long t, now = Renderer.Millis(); if (busy.Contains(key) || next.TryGetValue(key, out t) && now < t) return; busy.Add(key); next[key] = now + seconds * 1000L; }
            ThreadPool.QueueUserWorkItem(_ => { try { a(); } catch (Exception e) { Log.Add(key + ": " + e.Message); } finally { lock (busy) busy.Remove(key); } });
        }
        public void Hurry() { lock (busy) next.Clear(); }

        void Ping()
        {
            using (var p = new System.Net.NetworkInformation.Ping())
            { double ms = double.NaN; try { var r = p.Send(Host, 1500); if (r.Status == System.Net.NetworkInformation.IPStatus.Success) ms = r.RoundtripTime; } catch (System.Net.NetworkInformation.PingException) { } data.Put("ping.ms", ms); }
        }
        void Read(OwnSource o)
        {
            try { string s = o.Value(); if (o.Text) data.Put(o.Id, s ?? "–"); else data.Put(o.Id, OwnSource.Number(s)); lock (Errors) Errors.Remove(o.Id); }
            catch (Exception e) { lock (Errors) Errors[o.Id] = e.Message; if (o.Text) data.Put(o.Id, "–"); else data.Put(o.Id, double.NaN); Log.Add("Własny odczyt " + o.Name + ": " + e.Message); }
        }

        // ---------- historia ----------

        public static string HistDir { get { return Path.Combine(Store.Dir, "historia"); } }
        string cleaned;
        void Save()
        {
            var ids = HistIds; if (ids.Length == 0) return; var c = CultureInfo.CurrentCulture; string sep = c.TextInfo.ListSeparator, day = DateTime.Now.ToString("yyyy-MM-dd"), f = Path.Combine(HistDir, day + ".csv"); Directory.CreateDirectory(HistDir); // liczby jak w Windows, więc Excel otwiera plik bez importu
            string head = "czas" + sep + string.Join(sep, ids); if (File.Exists(f)) { string first; using (var r = new StreamReader(new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))) first = r.ReadLine(); if (first != head) f = Path.Combine(HistDir, day + " " + (ids.Length + "-" + (uint)string.Join(",", ids).GetHashCode() % 10000) + ".csv"); }
            var b = new StringBuilder(); if (!File.Exists(f)) b.AppendLine(head); b.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")); foreach (var id in ids) { double v = data.Num(id); b.Append(sep).Append(double.IsNaN(v) ? "" : Math.Round(v, 2).ToString(c)); } b.AppendLine();
            File.AppendAllText(f, b.ToString(), new UTF8Encoding(true)); if (cleaned == day) return; cleaned = day;
            foreach (var old in Directory.GetFiles(HistDir, "????-??-??*.csv")) if ((DateTime.Now - File.GetLastWriteTime(old)).TotalDays > HistDays) try { File.Delete(old); } catch { }
        }

        // ---------- baterie ----------

        [StructLayout(LayoutKind.Sequential)] struct PKEY { public Guid g; public int pid; }
        [StructLayout(LayoutKind.Sequential)] struct POWER { public byte Ac, Flag, Percent, Saver; public int Life, Full; }
        [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out POWER p);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_List_SizeW(out int len, string filter, int flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_ListW(string filter, [Out] char[] buf, int len, int flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Locate_DevNodeW(out uint node, string id, int flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_DevNode_PropertyW(uint node, ref PKEY key, out int type, [Out] byte[] buf, ref int size, int flags);
        static byte[] Prop(uint node, string g, int pid) { var k = new PKEY { g = new Guid(g), pid = pid }; int t, n = 512; var b = new byte[n]; return CM_Get_DevNode_PropertyW(node, ref k, out t, b, ref n, 0) == 0 ? b.Take(n).ToArray() : null; }
        void Batteries()
        {
            POWER p; data.Put("bat.pc", GetSystemPowerStatus(out p) && p.Percent <= 100 && (p.Flag & 128) == 0 ? p.Percent : double.NaN);
            // tylko urządzenia Bluetooth, które same podają stan Windows
            int low = 101; string name = null, any = null;
            foreach (var bus in new[] { "BTHENUM", "BTHLE", "BTHLEDEVICE", "BTHHFENUM" })
            {
                int len; if (CM_Get_Device_ID_List_SizeW(out len, bus, 0x101) != 0 || len < 2) continue; var c = new char[len]; if (CM_Get_Device_ID_ListW(bus, c, len, 0x101) != 0) continue;
                foreach (var id in new string(c).Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    uint n; if (CM_Locate_DevNodeW(out n, id, 0) != 0) continue; var v = Prop(n, "104EA319-6EE2-4701-BD47-8DDBF425BBE5", 2); if (v == null || v.Length < 1 || v[0] > 100) continue; any = id;
                    var nm = Prop(n, "B725F130-47EF-101A-A5F1-02608C9EEBAC", 10); if (v[0] < low) { low = v[0]; name = nm == null ? "" : Encoding.Unicode.GetString(nm).TrimEnd('\0'); }
                }
            }
            data.Put("bat.low", any == null ? double.NaN : low); data.Put("bat.name", string.IsNullOrEmpty(name) ? "–" : Regex.Replace(name, @"\s*(Hands-Free|Avrcp).*$", ""));
        }
    }
}
