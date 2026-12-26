using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace Auxel
{
    public class Alert { public int Count; public DateTime Last = DateTime.MinValue; public string From = ""; public Image Icon; }

    /// Nieprzeczytane wiadomości z powiadomień Windows. Treść wiadomości nie jest nigdzie zapisywana.
    public class Alerts
    {
        public class Toast { public long Id; public string App, AppId = ""; public DateTime At; public List<string> Texts = new List<string>(); }
        class State { public HashSet<long> Seen = new HashSet<long>(); public Dictionary<long, DateTime> Known = new Dictionary<long, DateTime>(); public int Kept; public int Title, Base; public bool Window, Ready; public DateTime Zero = DateTime.MaxValue; public Alert Out = new Alert(); public bool IconTried; public int Test; public DateTime Tested; }
        readonly Dictionary<string, State> all = new Dictionary<string, State>();
        public volatile string Problem; DateTime retry; readonly HashSet<string> logged = new HashSet<string>();
        static readonly string[] Browsers = { "chrome", "edge", "firefox", "opera", "brave", "vivaldi", "zen", "waterfox", "librewolf", "floorp" };

        public static string Label(string key) { return key == "messenger" ? "Messenger" : key == "slack" ? "Slack" : key == "discord" ? "Discord" : string.IsNullOrEmpty(key) ? L.T("Aplikacja") : key; }
        static bool Has(string s, string x) { return s != null && s.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0; }

        /// Adres strony, którym przeglądarka podpisuje powiadomienie ("www.messenger.com", "via facebook.com").
        public static string Site(Toast t)
        {
            bool web = string.IsNullOrEmpty(t.App) || Browsers.Any(b => Has(t.App, b) || Has(t.AppId, b));
            for (int i = t.Texts.Count - 1; i >= 0; i--)
            {
                var x = (t.Texts[i] ?? "").Trim(); if (x.Length > 80) continue;
                var m = Regex.Match(x, (web ? @"^(?:\S+ )?" : "^") + @"(?:https?://)?((?:[\w-]+\.)+[a-z]{2,})(?::\d+)?/?$", RegexOptions.IgnoreCase); if (m.Success) return m.Groups[1].Value.ToLowerInvariant();
            }
            return "";
        }
        /// Wskazane przez użytkownika: "messenger|nazwa aplikacji|strona". Pusta strona = wszystko z tej aplikacji.
        public static volatile List<string> Rules = new List<string>();
        public static string Rule(string key, Toast t) { return key + "|" + (string.IsNullOrEmpty(t.App) ? t.AppId : t.App) + "|" + Site(t); }

        public static bool Matches(string key, Toast t)
        {
            if (Rules.Contains(Rule(key, t))) return true;
            string site = Site(t); Func<string, bool> on = d => site == d || site.EndsWith("." + d);
            if (key == "messenger") return Has(t.App, "messenger") || Has(t.App, "facebook") || on("facebook.com") || on("messenger.com") || on("fb.com");
            if (key == "slack") return Has(t.App, "slack") || on("slack.com");
            if (key == "discord") return Has(t.App, "discord") || on("discord.com");
            return !string.IsNullOrEmpty(key) && (Has(t.App, key) || (key.Contains(".") && on(key.ToLowerInvariant())));
        }
        /// Liczba nieprzeczytanych, którą część programów wpisuje w tytuł okna.
        public static int FromTitle(string key, string title)
        {
            Match m = null;
            if (key == "slack" && Has(title, "slack")) m = Regex.Match(title, @"(\d+) (new item|nowe|nowych|nowa)", RegexOptions.IgnoreCase);
            else if ((key == "messenger" || key == "discord") && Has(title, key)) m = Regex.Match(title, @"^\((\d+)\)");
            int n; return m != null && m.Success && int.TryParse(m.Groups[1].Value, out n) ? Math.Min(n, 999) : 0;
        }
        static bool IsOpen(string key, string title)
        { return key == "messenger" ? Has(title, "messenger") || Regex.IsMatch(title, @"^(\(\d+\) )?Facebook\b") : !string.IsNullOrEmpty(key) && Has(title, key); }

        /// Jeden krok: osobno od Windows, żeby dało się go sprawdzić testem. Liczy tylko to, co przyszło po starcie
        /// programu i po ostatnim otwarciu aplikacji. toasts == null: Windows nie odpowiedział, nic nie zgadujemy.
        public void Step(IEnumerable<string> keys, List<Toast> toasts, List<string> titles, string front, DateTime now)
        {
            lock (all)
                foreach (var key in keys)
                {
                    State s; if (!all.TryGetValue(key, out s)) all[key] = s = new State();
                    bool open = IsOpen(key, front ?? ""), isNew = false; string from = null;
                    if (toasts != null)
                    {
                        var mine = toasts.Where(t => Matches(key, t)).ToList(); var fresh = mine.Where(t => !s.Known.ContainsKey(t.Id)).ToList();
                        foreach (var t in fresh) { s.Known[t.Id] = now; if (!s.Ready || open) s.Seen.Add(t.Id); } // zaległe przy pierwszym odczycie nie są nowe
                        foreach (var id in s.Known.Keys.Where(id => !mine.Any(t => t.Id == id)).ToList())
                        {   // strona zamknęła powiadomienie sama albo podmieniła je nowszym: wiadomość nadal czeka. Usunięte później = odrzucone przez użytkownika.
                            if (!s.Seen.Contains(id) && (fresh.Count > 0 || (now - s.Known[id]).TotalSeconds < 30)) s.Kept++;
                            s.Known.Remove(id); s.Seen.Remove(id);
                        }
                        if (s.Ready && !open && fresh.Count > 0) { isNew = true; from = fresh[fresh.Count - 1].Texts.FirstOrDefault() ?? ""; }
                        s.Ready = true;
                    }
                    // liczba w tytule okna: liczy się tylko przyrost
                    bool window = titles.Any(x => IsOpen(key, x)); int n = titles.Count == 0 ? 0 : titles.Max(x => FromTitle(key, x));
                    if (window && !s.Window) { s.Base = s.Title = n; s.Zero = DateTime.MaxValue; }
                    else if (window && n == 0 && s.Title > 0)
                    {   // strony migają tytułem ("(2) Messenger" / "Kasia napisała"), więc zero uznajemy dopiero po chwili
                        if (s.Zero == DateTime.MaxValue) s.Zero = now;
                        if ((now - s.Zero).TotalSeconds > 10) { s.Title = s.Base = 0; s.Zero = DateTime.MaxValue; }
                    }
                    else if (window) { s.Zero = DateTime.MaxValue; if (n > s.Title && n > s.Base && !open) isNew = true; s.Title = n; if (n < s.Base) s.Base = n; }
                    else s.Title = s.Base = 0;
                    s.Window = window;
                    if (open) { s.Seen.UnionWith(s.Known.Keys); s.Kept = 0; s.Base = s.Title; s.Test = 0; } // okno aplikacji jest na wierzchu = przeczytane
                    if (s.Test > 0 && (DateTime.UtcNow - s.Tested).TotalSeconds > 15) s.Test = 0; // próba sama znika z licznika
                    int count = Math.Max(s.Known.Keys.Count(id => !s.Seen.Contains(id)) + s.Kept, s.Title - s.Base) + s.Test;
                    s.Out = new Alert { Count = count, Last = isNew ? now : s.Out.Last, From = from ?? (count == 0 ? "" : s.Out.From), Icon = s.Out.Icon };
                }
        }
        // ---------- podgląd dla użytkownika ----------
        public class Entry { public DateTime At; public Toast T; }
        readonly List<Entry> recent = new List<Entry>(); public volatile int InCenter = -1; public volatile string Front = "";
        public List<Entry> Recent() { lock (recent) return recent.ToList(); }
        void Remember(List<Toast> ts)
        {
            InCenter = ts.Count;
            lock (recent) foreach (var t in ts.OrderBy(x => x.At)) if (!recent.Any(e => e.T.Id == t.Id)) { recent.Insert(0, new Entry { At = t.At, T = t }); if (recent.Count > 40) recent.RemoveAt(40); }
        }
        /// Raport bez treści wiadomości: aplikacja, strona, liczba tekstów.
        public string Report()
        {
            var b = new StringBuilder("Auxel " + Assembly.GetExecutingAssembly().GetName().Version + ", administrator: " + (Admin.IsAdmin ? "yes" : "no") + "\r\n" + (Problem ?? "Notification access: works") + "\r\nIn the notification center: " + InCenter + "\r\n");
            foreach (var e in Recent()) b.Append(e.At.ToString("HH:mm:ss") + "  app=[" + e.T.App + "] id=[" + e.T.AppId + "] site=[" + Site(e.T) + "] texts=" + e.T.Texts.Count + "\r\n");
            return b.ToString();
        }

        public Alert Get(string key) { lock (all) { State s; return all.TryGetValue(key ?? "", out s) ? s.Out : new Alert(); } }
        public void Test(string key)
        {
            lock (all) { State s; if (!all.TryGetValue(key, out s)) all[key] = s = new State(); s.Test++; s.Tested = DateTime.UtcNow; s.Out = new Alert { Count = s.Out.Count + 1, Last = DateTime.UtcNow, From = L.T("Próbna wiadomość"), Icon = s.Out.Icon }; }
        }

        // ---------- Windows ----------

        delegate bool EnumProc(IntPtr h, IntPtr p);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr p);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint PrivateExtractIcons(string f, int i, int w, int h, IntPtr[] icons, uint[] ids, uint n, uint flags);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
        static string TitleOf(IntPtr h) { var s = new StringBuilder(300); GetWindowText(h, s, 300); return s.ToString(); }

        public void Poll(List<string> keys)
        {
            List<Toast> toasts = null; var titles = new List<string>(); string front = "";
            if (DateTime.UtcNow > retry)
                try { toasts = Read(); if (toasts != null) Remember(toasts); }
                catch (Exception e) { Log.Add("Powiadomienia: " + (e.InnerException ?? e).Message); Problem = "Windows nie udostępnił powiadomień."; retry = DateTime.UtcNow.AddSeconds(30); }
            try
            {
                Front = front = TitleOf(GetForegroundWindow()); GCHandle hold; EnumProc f = (h, p) => { if (IsWindowVisible(h)) { var t = TitleOf(h); if (t != "") titles.Add(t); } return true; };
                hold = GCHandle.Alloc(f); try { EnumWindows(f, IntPtr.Zero); } finally { hold.Free(); }
            }
            catch (Exception e) { Log.Add("Okna: " + e.Message); }
            if (toasts == null && Environment.GetEnvironmentVariable("AUXEL_POWIADOMIENIA") != null) // test wyglądu bez Windows
            { Problem = null; toasts = new List<Toast> { new Toast { Id = 1, At = DateTime.Today.AddHours(14), App = "Zen", Texts = { "Kasia", "hej", "www.messenger.com" } }, new Toast { Id = 2, At = DateTime.Today.AddHours(13), App = "", AppId = "F0DC299D809B9700", Texts = { "Tomek", "co tam" } }, new Toast { Id = 3, At = DateTime.Today.AddHours(12), App = "Discord", Texts = { "Ola" } } }; Remember(toasts); }
            Step(keys, toasts, titles, front, DateTime.UtcNow);
            foreach (var k in keys) Icon(k);
        }

        object listener; Type tl, tn, tk, ta;
        const string N = "Windows.UI.Notifications", M = "Windows.UI.Notifications.Management";
        List<Toast> Read()
        {
            if (listener == null)
            {
                tl = Media.WinRt(M + ".UserNotificationListener", M); tn = Media.WinRt(N + ".UserNotification", N); tk = Media.WinRt(N + ".NotificationKinds", N); ta = Media.WinRt("Windows.ApplicationModel.AppInfo", "Windows.ApplicationModel");
                var l = tl.GetProperty("Current").GetValue(null, null);
                int st = Convert.ToInt32(tl.GetMethod("GetAccessStatus").Invoke(l, null));
                if (st != 1) st = Convert.ToInt32(Media.Await(tl.GetMethod("RequestAccessAsync").Invoke(l, null), Media.WinRt(M + ".UserNotificationListenerAccessStatus", M)));
                if (st != 1) { Problem = "Windows blokuje dostęp do powiadomień."; retry = DateTime.UtcNow.AddSeconds(20); return null; }
                listener = l;
            }
            var res = new List<Toast>(); var list = Media.Await(tl.GetMethod("GetNotificationsAsync").Invoke(listener, new[] { Enum.ToObject(tk, 1) }), typeof(IReadOnlyList<>).MakeGenericType(tn));
            Problem = null;
            foreach (var n in Items(list, tn))
                try
                {
                    var t = new Toast { At = DateTime.Now };
                    try { t.At = ((DateTimeOffset)Media.Get(n, tn, "CreationTime")).LocalDateTime; } catch { }
                    t.Id = Convert.ToInt64(Media.Get(n, tn, "Id")) * 100000L + (long)(t.At.TimeOfDay.TotalSeconds); // podmienione powiadomienie ma nowy czas
                    try { var ai = Media.Get(n, tn, "AppInfo"); t.App = (string)Media.Get(Media.Get(ai, ta, "DisplayInfo"), Media.WinRt("Windows.ApplicationModel.AppDisplayInfo", "Windows.ApplicationModel"), "DisplayName"); keep[t.App ?? ""] = ai; }
                    catch (Exception x) { t.App = ""; Log.Add("Powiadomienie bez nazwy aplikacji: " + (x.InnerException ?? x).Message); }
                    try { t.AppId = Media.Get(Media.Get(n, tn, "AppInfo"), ta, "AppUserModelId") as string ?? ""; } catch { }
                    var tt = Media.WinRt(N + ".Notification", N); var tv = Media.WinRt(N + ".NotificationVisual", N); var tb = Media.WinRt(N + ".NotificationBinding", N); var tx = Media.WinRt(N + ".AdaptiveNotificationText", N);
                    var b = tv.GetMethod("GetBinding").Invoke(Media.Get(Media.Get(n, tn, "Notification"), tt, "Visual"), new object[] { "ToastGeneric" });
                    if (b != null) foreach (var x in Items(tb.GetMethod("GetTextElements").Invoke(b, null), tx)) t.Texts.Add(Media.Get(x, tx, "Text") as string);
                    res.Add(t); if (logged.Add(t.App)) Log.Add("Powiadomienia z aplikacji: " + t.App); // tylko nazwa, bez treści
                }
                catch (Exception e) { Log.Add("Powiadomienie: " + (e.InnerException ?? e).Message); }
            return res;
        }
        public static IEnumerable<object> Items(object list, Type t)
        {
            int n = (int)typeof(IReadOnlyCollection<>).MakeGenericType(t).GetProperty("Count").GetValue(list, null); var p = typeof(IReadOnlyList<>).MakeGenericType(t).GetProperty("Item");
            for (int i = 0; i < n; i++) yield return p.GetValue(list, new object[] { i });
        }

        // ---------- prawdziwa ikona aplikacji, wzięta z tego komputera ----------

        readonly Dictionary<string, object> keep = new Dictionary<string, object>();
        static string IconFile(string key) { return Path.Combine(Store.Dir, "ikony", string.Concat(key.Split(Path.GetInvalidFileNameChars())) + ".png"); }
        int ticks;
        void Icon(string key)
        {
            if (key == "") return; State s; lock (all) s = all[key]; if (s.Out.Icon != null || (s.IconTried && ticks++ % 30 != 0)) return; s.IconTried = true;
            Bitmap b = null;
            try { if (File.Exists(IconFile(key))) using (var i = Image.FromStream(new MemoryStream(File.ReadAllBytes(IconFile(key))))) b = new Bitmap(i); } catch { }
            if (b == null) try { b = FromProcess(key); } catch (Exception e) { Log.Add("Ikona: " + e.Message); }
            if (b == null) try { b = FromApp(key); } catch (Exception e) { Log.Add("Ikona: " + (e.InnerException ?? e).Message); }
            if (b == null) return;
            try { Directory.CreateDirectory(Path.GetDirectoryName(IconFile(key))); lock (Renderer.Gdi) b.Save(IconFile(key), System.Drawing.Imaging.ImageFormat.Png); } catch { }
            lock (all) s.Out = new Alert { Count = s.Out.Count, Last = s.Out.Last, From = s.Out.From, Icon = b };
        }
        static Bitmap FromProcess(string key)
        {
            if (key == "messenger" || key.Contains(".")) return null;
            foreach (var p in Process.GetProcesses())
                using (p)
                {
                    if (!string.Equals(p.ProcessName, key, StringComparison.OrdinalIgnoreCase)) continue;
                    string f; try { f = p.MainModule.FileName; } catch { continue; }
                    var h = new IntPtr[1]; if (PrivateExtractIcons(f, 0, 128, 128, h, new uint[1], 1, 0) < 1 || h[0] == IntPtr.Zero) continue;
                    try { lock (Renderer.Gdi) using (var i = System.Drawing.Icon.FromHandle(h[0])) return i.ToBitmap(); } finally { DestroyIcon(h[0]); }
                }
            return null;
        }
        Bitmap FromApp(string key)
        {
            var name = keep.Keys.FirstOrDefault(k => !Browsers.Any(b => Has(k, b)) && Matches(key, new Toast { App = k })); if (name == null) return null;
            var td = Media.WinRt("Windows.ApplicationModel.AppDisplayInfo", "Windows.ApplicationModel"); var get = td.GetMethod("GetLogo");
            var size = Activator.CreateInstance(get.GetParameters()[0].ParameterType, new object[] { 96.0, 96.0 });
            return Media.Picture(get.Invoke(Media.Get(keep[name], ta, "DisplayInfo"), new[] { size }));
        }
    }
}
