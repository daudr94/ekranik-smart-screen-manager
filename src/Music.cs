using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Auxel
{
    /// Który odtwarzacz pokazać, gdy zgłasza się kilka: program z pierwszeństwem, a bez niego ten, który ruszył ostatnio.
    public class MusicChoice
    {
        readonly Dictionary<string, long> started = new Dictionary<string, long>(), played = new Dictionary<string, long>(); public string Shown = "";
        /// Kolejność prób. Pominięte programy w ogóle nie wchodzą na listę.
        public List<int> Order(IList<string> apps, IList<bool> playing, string current, string first, ICollection<string> skip, long now)
        {
            var on = new bool[apps.Count];
            for (int i = 0; i < apps.Count; i++)
            {
                string a = apps[i]; long was; bool had = played.TryGetValue(a, out was);
                if (playing[i]) { if (!had || now - was > 5000) started[a] = now; played[a] = now; on[i] = true; } else on[i] = a == Shown && had && now - was < 3000; // krótka cisza między utworami to nie koniec grania
            }
            Func<string, long> since = a => { long v; return started.TryGetValue(a, out v) ? v : 0; };
            return Enumerable.Range(0, apps.Count).Where(i => !skip.Contains(apps[i])).OrderByDescending(i => on[i]).ThenByDescending(i => apps[i] == first).ThenByDescending(i => on[i] ? since(apps[i]) : 0).ThenByDescending(i => apps[i] == Shown).ThenByDescending(i => apps[i] == current).ToList();
        }
    }

    /// Miejsce w utworze. Część odtwarzaczy podaje je tylko na początku, więc dalej liczymy sami, z pominięciem pauz.
    public class MusicClock
    {
        string key; double raw = -1, pos; DateTime at, last; bool ran;
        public double Where(string song, double rawPos, DateTime rawAt, bool playing, DateTime now)
        {
            bool fresh = rawPos != raw || rawAt != at, other = song != key; double age = (now - rawAt).TotalSeconds;
            if (fresh || key == null) { pos = rawPos; if (playing && age > 0 && age < 36000) pos += age; } // świeży odczyt od odtwarzacza
            else if (other) pos = 0; // nowy utwór, a odtwarzacz nie poprawił czasu
            else pos += ran && playing ? (now - last).TotalSeconds : ran || playing ? Math.Min(2, (now - last).TotalSeconds) / 2 : 0; // pauza wypadła gdzieś między odczytami, więc liczymy połowę
            key = song; raw = rawPos; at = rawAt; last = now; ran = playing; return Math.Max(0, pos);
        }
    }

    public static class MusicText
    {
        /// YouTube dopisuje „- Topic” do nazw kanałów z muzyką.
        public static string Artist(string s) { return s != null && s.EndsWith(" - Topic") ? s.Substring(0, s.Length - 8) : s; }
        /// Nazwa programu do pokazania ludziom.
        public static string App(string id, Func<string, string> hash)
        {
            string a = (id ?? "").Split(';')[0]; if (a == "") return ""; if (Players.IsHash(a)) { a = hash(a); if (string.IsNullOrEmpty(a)) a = "Firefox"; }
            int k = a.IndexOf('!'); if (k > 0) { string tail = a.Substring(k + 1), head = a.Substring(0, k); if (tail.Length > 3 && tail.IndexOf('.') < 0) a = tail; else { k = head.LastIndexOf('_'); if (k > 0) head = head.Substring(0, k); if (head.StartsWith("www.") || head.StartsWith("music.") || head.Contains(".com")) { head = head.Split('-')[0].Replace("www.", "").Replace(".com", ""); a = head; } else a = head.Substring(head.LastIndexOf('.') + 1); } }
            else { k = a.LastIndexOfAny(new[] { '\\', '/' }); if (k >= 0) a = a.Substring(k + 1); if (a.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) a = a.Substring(0, a.Length - 4); else { if (a.Contains("._crx_")) a = a.Substring(0, a.IndexOf("._crx_")); if (a.StartsWith("com.") || a.StartsWith("org.") || a.StartsWith("io.")) a = a.Substring(a.LastIndexOf('.') + 1); else if (a.IndexOf('.') > 0) a = a.Substring(0, a.IndexOf('.')); } }
            a = a.Replace('-', ' ').Replace('_', ' ').Trim(); if (a.Equals("msedge", StringComparison.OrdinalIgnoreCase)) return "Edge"; return a == "" ? id : char.ToUpper(a[0]) + a.Substring(1);
        }
        /// Skrót obrazu, żeby nie podmieniać okładki na taką samą.
        public static int Print(Bitmap b) { if (b == null) return 0; int h = 17; for (int y = 7; y < b.Height; y += 23) for (int x = 7; x < b.Width; x += 23) h = h * 31 + b.GetPixel(x, y).ToArgb(); return h == 0 ? 1 : h; }
    }

    /// Program, który choć raz zgłosił muzykę.
    public class MusicApp { [System.Xml.Serialization.XmlAttribute] public string Id = "", Name = ""; [System.Xml.Serialization.XmlAttribute] public bool Off; }
}
