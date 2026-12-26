using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Windows.Forms;
using System.Xml.Serialization;
using Microsoft.Win32;

namespace Auxel
{
    public partial class App
    {
        // ---------- jasność nocą i wygaszanie ----------

        [StructLayout(LayoutKind.Sequential)] struct LAST { public uint size, time; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LAST l);
        static double Idle() { try { var l = new LAST { size = 8 }; return GetLastInputInfo(ref l) ? unchecked((uint)Environment.TickCount - l.time) / 1000.0 : 0; } catch { return 0; } }
        bool locked, hidden; int shownBright = -1; public Feeds Feeds; readonly Timer power = new Timer { Interval = 1000 };

        public bool Night { get { int a, b, t = DateTime.Now.Hour * 60 + DateTime.Now.Minute; if (!Cfg.NightOn || !Rule.Clock(Cfg.NightFrom, out a) || !Rule.Clock(Cfg.NightTo, out b) || a == b) return false; return a < b ? t >= a && t < b : t >= a || t < b; } }
        /// Suwak jasności zmienia tę, która teraz obowiązuje: dzienną albo nocną.
        public int Bright { get { return Night ? Cfg.NightBright : Cfg.Brightness; } set { if (Night) Cfg.NightBright = value; else Cfg.Brightness = value; Shine(); } }
        public void Shine()
        {
            bool full = Eyes.Last != null && Eyes.On && (Eyes.Last.Full || Eyes.Last.Game), away = Cfg.IdleLock && locked || Cfg.IdleMin > 0 && Idle() >= Cfg.IdleMin * 60 && !(Cfg.IdleBusy && (Data.Playing || full));
            Link.Dark = hidden || away && Cfg.IdleDim == 0; int b = away && Cfg.IdleDim > 0 ? Math.Min(Bright, Cfg.IdleDim) : Bright; if (b != shownBright) { shownBright = b; Link.SetBrightness(b); }
        }
        void StartExtras()
        {
            power.Tick += (s, e) => { if (!quitting) Shine(); }; power.Start(); Shine();
            try { SystemEvents.SessionSwitch += (s, e) => { bool on = e.Reason == SessionSwitchReason.SessionLock; if (on || e.Reason == SessionSwitchReason.SessionUnlock) ui.BeginInvoke((Action)(() => { locked = on; Shine(); })); }; } catch (Exception e) { Log.Add(e); }
            try { keys = new HotKeys(Press); SetKeys(); } catch (Exception e) { Log.Add(e); }
        }
        /// Przenosi ustawienia do działających części programu.
        public void Apply()
        {
            Motion.Level = Cfg.Motion; Motion.Fps = Math.Max(2, Math.Min(30, Cfg.MotionFps)); if (!Cfg.MotionGame) Motion.Saving = false; Units.F = Cfg.Fahrenheit; Units.Mph = Cfg.Mph;
            Sources.SetOwn(Cfg.Own); if (Feeds != null) { Feeds.Own = Cfg.Own.Select(o => o.Copy()).ToList(); Feeds.Host = Cfg.PingHost; Feeds.HistOn = Cfg.HistOn; Feeds.HistEvery = Cfg.HistEvery; Feeds.HistDays = Cfg.HistDays; Feeds.HistIds = Cfg.HistIds.ToArray(); Feeds.Hurry(); }
        }
        public void ApplyAll() { Apply(); Store.Save(Cfg); Edited(); Shine(); if (win != null) win.SetsChanged(); }

        // ---------- skróty klawiszowe ----------

        HotKeys keys; public static readonly string[] KeyNames = { "Następny motyw", "Poprzedni motyw", "Zgaś lub zapal ekran", "Włącz lub wyłącz przełączanie zestawu" }; public bool[] KeyBad = new bool[4];
        public void SetKeys() { while (Cfg.HotKeys.Count < 4) Cfg.HotKeys.Add(0); if (keys != null) for (int i = 0; i < 4; i++) KeyBad[i] = !keys.Set(i, Cfg.HotKeys[i]); }
        public void PauseKeys() { if (keys != null) for (int i = 0; i < 4; i++) keys.Set(i, 0); }
        void Press(int i)
        {
            if (quitting) return; if (i == 2) { hidden = !hidden; Shine(); return; }
            if (i == 3) { var s = Auto; if (s != null) { lastAuto = s.Id; SetAuto(null); } else { s = Sets.Sets.FirstOrDefault(x => x.Id == lastAuto) ?? Sets.Sets.FirstOrDefault(); if (s != null) SetAuto(s); } return; }
            // krążymy po folderze motywu, który jest na ekranie
            var l = InFolder(FolderOf(Home)); if (l.Count < 2) return; int at = l.IndexOf(Home); Pick(l[(at + (i == 0 ? 1 : l.Count - 1)) % l.Count]);
        }
        string lastAuto;

        // ---------- kopia i pliki ----------

        /// Ustawienia, motywy i zestawy w jednym pliku zip.
        public static void SaveBackup(string file)
        {
            string tmp = file + ".tmp"; if (File.Exists(tmp)) File.Delete(tmp);
            using (var z = ZipFile.Open(tmp, ZipArchiveMode.Create)) foreach (var f in Kept()) using (var i = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) using (var o = z.CreateEntry(f.Substring(Store.Dir.Length + 1).Replace('\\', '/')).Open()) i.CopyTo(o);
            if (File.Exists(file)) File.Delete(file); File.Move(tmp, file);
        }
        static IEnumerable<string> Kept()
        {
            foreach (var n in new[] { "ustawienia.xml", "zestawy.xml" }) { string f = Path.Combine(Store.Dir, n); if (File.Exists(f)) yield return f; }
            foreach (var d in new[] { "motywy", "obrazy", "klocki" }) { string p = Path.Combine(Store.Dir, d); if (Directory.Exists(p)) foreach (var f in Directory.GetFiles(p)) if (!f.EndsWith(".tmp")) yield return f; }
        }
        /// Sprawdza całą kopię, zanim cokolwiek ruszy, a dotychczasowe pliki odkłada obok. Potem program musi wystartować od nowa.
        public static bool LoadBackup(string file)
        {
            var got = new Dictionary<string, byte[]>(); long all = 0;
            using (var z = ZipFile.OpenRead(file)) foreach (var e in z.Entries)
                {
                    if (e.Name == "") continue; var m = System.Text.RegularExpressions.Regex.Match(e.FullName, @"^(?:(ustawienia|zestawy)\.xml|(motywy|klocki)/[^/\\:]+\.xml|(obrazy)/[0-9a-f]{16}\.(?:png|jpg|jpeg|bmp|gif))$"); if (!m.Success || e.FullName.Contains("..")) continue; // tylko nasze pliki
                    if ((all += e.Length) > 300L << 20) return false; using (var s = e.Open()) using (var b = new MemoryStream()) { s.CopyTo(b); got[e.FullName] = b.ToArray(); }
                }
            byte[] cfg; if (!got.TryGetValue("ustawienia.xml", out cfg)) return false; Settings n; try { n = (Settings)new XmlSerializer(typeof(Settings)).Deserialize(new MemoryStream(cfg)); } catch { return false; } if (n == null) return false;
            string old = Path.Combine(Store.Dir, "przed-kopia-" + DateTime.Now.ToString("yyyyMMdd-HHmmss")); Directory.CreateDirectory(old);
            foreach (var f in Kept().ToList()) { string to = Path.Combine(old, f.Substring(Store.Dir.Length + 1)); Directory.CreateDirectory(Path.GetDirectoryName(to)); if (f.Contains(Path.DirectorySeparatorChar + "obrazy" + Path.DirectorySeparatorChar)) File.Copy(f, to, true); else File.Move(f, to); }
            foreach (var g in got) { string to = Path.Combine(Store.Dir, g.Key.Replace('/', Path.DirectorySeparatorChar)); Directory.CreateDirectory(Path.GetDirectoryName(to)); File.WriteAllBytes(to, g.Value); }
            Log.Add("Wczytano kopię, poprzednie pliki: " + old); return true;
        }

        /// Wszystkie motywy zestawu dostają orientację tego motywu.
        public void TurnSet(Theme from) { foreach (var t in InFolder(FolderOf(from))) if (t.Portrait != from.Portrait) { Arrange.Turn(t, from.Portrait); t.Touched = true; Store.Save(t); } SetsChanged(); }
        /// Przenosi ruch siatki z tego motywu na pozostałe motywy zestawu.
        public void FloorInSet(Theme from)
        {
            Func<Element, bool> grid = x => x.Kind == Kind.Panel && x.Style == 4; int move = from.Items.Any(x => grid(x) && x.Move == 1) ? 1 : 0;
            foreach (var t in InFolder(FolderOf(from))) { var l = t.Items.Where(x => grid(x) && x.Move != move && (x.Move == 1 || move == 1)).ToList(); if (t == from || l.Count == 0) continue; foreach (var x in l) x.Move = move; t.Touched = true; Store.Save(t); }
        }

        /// Wczytuje kopię i uruchamia program od nowa. Otwarte okna nie mogą już zapisać starych ustawień.
        public bool Restore(string file) { if (!LoadBackup(file)) return false; Store.Frozen = true; if (win != null) win.Forget(); Relaunch(); return true; }

        public void ExportSet(ThemeSet s, string file)
        {
            var p = new Pack { Set = s, Themes = InFolder(s.Id).Select(t => t.Copy()).ToList() }; foreach (var t in p.Themes) Store.PackPics(t); using (var o = File.Create(file)) new XmlSerializer(typeof(Pack)).Serialize(o, p);
        }
        public ThemeSet ImportSet(string file)
        {
            Pack p; try { using (var i = File.OpenRead(file)) p = (Pack)new XmlSerializer(typeof(Pack)).Deserialize(i); } catch (Exception e) { Log.Add(e); return null; } if (p == null || p.Set == null || p.Themes.Count == 0) return null;
            var s = p.Set; bool stock = ThemeSet.IsStock(s.Id); string name = stock ? s.Title.Split(':', '：')[0] : s.Name; s.Id = Store.NewId(); s.Name = string.IsNullOrEmpty(name) ? L.T("Mój zestaw") : name; s.Stamp = ""; s.Closed = false; var map = new Dictionary<string, string>();
            foreach (var t in p.Themes) { string id = Store.NewId(); map[t.Id] = id; t.Id = id; t.Folder = s.Id; t.BuiltIn = false; t.Touched = true; Store.UnpackPics(t); Themes.Add(t); Store.Save(t); }
            foreach (var c in s.All) c.Themes = c.Themes.Where(map.ContainsKey).Select(x => map[x]).ToList(); s.Cases.RemoveAll(c => c.Themes.Count == 0); int at = Sets.Sets.FindIndex(x => x.IsTemplate); Sets.Sets.Insert(at < 0 ? Sets.Sets.Count : at, s); SetsChanged(); return s;
        }
    }
    public class Pack { public ThemeSet Set; public List<Theme> Themes = new List<Theme>(); }
    /// Obrazek zapisany razem z motywem.
    public class Blob { [XmlAttribute] public string Name; public byte[] Data; }

    public class HotKeys : NativeWindow
    {
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
        readonly Action<int> act; readonly bool[] on = new bool[8];
        public HotKeys(Action<int> a) { act = a; CreateHandle(new CreateParams { Caption = "Auxel" }); }
        /// k: Keys z modyfikatorami; 0 zdejmuje skrót. false: skrót zajęty przez inny program.
        public bool Set(int i, int k)
        {
            try
            {
                if (on[i]) { UnregisterHotKey(Handle, i + 1); on[i] = false; } if (k == 0) return true; var q = (Keys)k; uint m = 0x4000; if ((q & Keys.Alt) != 0) m |= 1; if ((q & Keys.Control) != 0) m |= 2; if ((q & Keys.Shift) != 0) m |= 4;
                return on[i] = RegisterHotKey(Handle, i + 1, m, (uint)(q & Keys.KeyCode));
            }
            catch { return false; }
        }
        protected override void WndProc(ref Message m) { if (m.Msg == 0x312) act((int)m.WParam - 1); base.WndProc(ref m); }
        public static string Name(int k)
        {
            if (k == 0) return ""; var q = (Keys)k; var c = q & Keys.KeyCode; string n = c >= Keys.D0 && c <= Keys.D9 ? ((char)c).ToString() : c == Keys.PageUp ? "Page Up" : c == Keys.PageDown ? "Page Down" : c.ToString();
            return ((q & Keys.Control) != 0 ? "Ctrl + " : "") + ((q & Keys.Alt) != 0 ? "Alt + " : "") + ((q & Keys.Shift) != 0 ? "Shift + " : "") + n;
        }
    }
}
