using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace Auxel
{
    /// Gry i programy na tym komputerze: zainstalowane w sklepach, rozpoznane przez Windows i uruchomione.
    public static class Library
    {
        /// Klucz to nazwa programu ("witcher3"), pełna ścieżka pliku albo folder gry zakończony ukośnikiem.
        public class Entry { public string Name, Key, Group, Path; }

        public static bool Hit(string key, string path, string name)
        {
            if (string.IsNullOrEmpty(key)) return false; if (key.IndexOf('\\') < 0 && key.IndexOf('/') < 0) return key == name;
            return !string.IsNullOrEmpty(path) && (key.EndsWith("\\") || key.EndsWith("/") ? path.StartsWith(key, StringComparison.Ordinal) : path == key);
        }
        public static bool Hit(IEnumerable<string> keys, string path, string name) { return keys.Any(k => Hit(k, path, name)); }
        public static string Dir(string d) { return d.Trim().Replace('/', '\\').TrimEnd('\\').ToLowerInvariant() + "\\"; }
        /// Krótka nazwa klucza do pokazania na liście.
        public static string Short(string key) { var s = key.TrimEnd('\\', '/'); int i = s.LastIndexOfAny(new[] { '\\', '/' }); return i < 0 ? s : s.Substring(i + 1); }

        // to też leży w bibliotece Steam, ale nie jest grą
        static readonly HashSet<string> notGames = new HashSet<string> { "228980", "250820", "431960", "365670", "629520", "1070560", "1391110", "1628350", "993090", "388080", "1905180" };
        static volatile List<Entry> found = new List<Entry>(); static DateTime read; static readonly object gate = new object();
        public static List<Entry> Games { get { return found; } }
        /// Odświeża listę zainstalowanych gier najwyżej co 10 minut. Wolne, więc tylko poza wątkiem okien.
        public static List<Entry> Refresh(bool force = false)
        {
            lock (gate)
            {
                if (!force && (DateTime.UtcNow - read).TotalMinutes < 10) return found; var l = new List<Entry>();
                string test = Environment.GetEnvironmentVariable("AUXEL_GRY"); if (test != null) { foreach (var x in File.ReadAllLines(test)) { var p = x.Split(';'); l.Add(new Entry { Name = p[0], Key = p[1], Group = p[2] }); } }
                else foreach (var a in new Action<List<Entry>>[] { Steam, Epic, Gog, Ubisoft, Xbox, Windows }) try { a(l); } catch (Exception e) { Log.Add("Lista gier: " + e.Message); }
                read = DateTime.UtcNow; return found = l.GroupBy(x => x.Key).Select(g => g.First()).ToList();
            }
        }
        static void Add(List<Entry> l, string name, string dir, string group) { if (string.IsNullOrEmpty(dir) || dir.Length < 5 || !Directory.Exists(dir)) return; l.Add(new Entry { Name = string.IsNullOrEmpty(name) ? Short(dir) : name, Key = Dir(dir), Group = group }); }

        static void Steam(List<Entry> l)
        {
            string root; using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")) root = k == null ? null : k.GetValue("SteamPath") as string; if (root == null) return;
            var libs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { root.Replace('/', '\\') }; string vdf = Path.Combine(root, "steamapps", "libraryfolders.vdf"); if (File.Exists(vdf)) foreach (var p in SteamLibs(File.ReadAllText(vdf))) libs.Add(p);
            foreach (var lib in libs)
            {
                string apps = Path.Combine(lib, "steamapps"); if (!Directory.Exists(apps)) continue;
                foreach (var f in Directory.GetFiles(apps, "appmanifest_*.acf")) { string id, name, dir; if (SteamApp(File.ReadAllText(f), out id, out name, out dir) && !notGames.Contains(id)) Add(l, name, Path.Combine(apps, "common", dir), "Steam"); }
            }
        }
        public static List<string> SteamLibs(string vdf) { return Regex.Matches(vdf, "\"path\"\\s+\"([^\"]+)\"").Cast<Match>().Select(m => m.Groups[1].Value.Replace("\\\\", "\\")).ToList(); }
        public static bool SteamApp(string acf, out string id, out string name, out string dir)
        {
            Func<string, string> V = k => { var m = Regex.Match(acf, "\"" + k + "\"\\s+\"([^\"]*)\"", RegexOptions.IgnoreCase); return m.Success ? m.Groups[1].Value : ""; }; id = V("appid"); name = V("name"); dir = V("installdir"); return dir != "" && !name.StartsWith("Proton") && !name.StartsWith("Steam Linux");
        }
        static void Epic(List<Entry> l)
        {
            string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data\Manifests"); if (!Directory.Exists(d)) return;
            foreach (var f in Directory.GetFiles(d, "*.item")) { var j = Json.Parse(File.ReadAllText(f)) as Dictionary<string, object>; object n, p; if (j != null && j.TryGetValue("InstallLocation", out p)) { j.TryGetValue("DisplayName", out n); if (n as string == "Unreal Engine") continue; Add(l, n as string, p as string, "Epic Games"); } }
        }
        static void Gog(List<Entry> l) { Each(@"SOFTWARE\WOW6432Node\GOG.com\Games", k => Add(l, k.GetValue("gameName") as string, k.GetValue("path") as string, "GOG")); }
        static void Ubisoft(List<Entry> l) { Each(@"SOFTWARE\WOW6432Node\Ubisoft\Launcher\Installs", k => Add(l, null, (k.GetValue("InstallDir") as string ?? "").Replace('/', '\\'), "Ubisoft")); }
        static void Each(string path, Action<RegistryKey> a) { using (var r = Registry.LocalMachine.OpenSubKey(path)) if (r != null) foreach (var n in r.GetSubKeyNames()) using (var k = r.OpenSubKey(n)) if (k != null) a(k); }
        static void Xbox(List<Entry> l) { foreach (var d in DriveInfo.GetDrives().Where(x => x.DriveType == DriveType.Fixed && x.IsReady)) { string g = Path.Combine(d.Name, "XboxGames"); if (Directory.Exists(g)) foreach (var x in Directory.GetDirectories(g)) if (Path.GetFileName(x) != "GameSave") Add(l, Path.GetFileName(x), x, "Xbox"); } }
        /// Gry, które Windows sam rozpoznał przy uruchomieniu (z tej listy korzysta Pasek gier Xbox).
        static void Windows(List<Entry> l)
        {
            using (var r = Registry.CurrentUser.OpenSubKey(@"System\GameConfigStore\Children"))
                if (r != null) foreach (var n in r.GetSubKeyNames()) using (var k = r.OpenSubKey(n))
                        {
                            string p = k == null ? null : k.GetValue("MatchedExeFullPath") as string; if (string.IsNullOrEmpty(p) || !File.Exists(p)) continue; string low = p.ToLowerInvariant();
                            if (Watch.IsUsual(Facts.Exe(p)) || l.Any(e => Hit(e.Key, low, ""))) continue; l.Add(new Entry { Name = Title(p), Key = low, Group = "Windows" });
                        }
        }
        static string Title(string exe) { try { var v = FileVersionInfo.GetVersionInfo(exe); if (!string.IsNullOrWhiteSpace(v.FileDescription) && v.FileDescription.Length < 60) return v.FileDescription.Trim(); } catch { } return Path.GetFileNameWithoutExtension(exe); }

        /// Programy z oknem; pozostałe procesy trafiają do hidden i widać je dopiero przy szukaniu.
        public static List<Entry> Running(out List<Entry> hidden)
        {
            var l = new List<Entry>(); var h = new List<Entry>();
            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    string n = p.ProcessName, k = n.ToLowerInvariant(); if (k == "auxel" || k == "ekranik" || k == "idle" || k == "system" || k == "svchost") continue; bool open = p.MainWindowHandle != IntPtr.Zero && p.MainWindowTitle != "";
                    (open ? l : h).Add(new Entry { Name = open ? p.MainWindowTitle : n, Key = k, Group = "", Path = Watch.PathOf((uint)p.Id) });
                }
                catch { } finally { p.Dispose(); }
            }
            Func<List<Entry>, List<Entry>> one = x => x.GroupBy(e => e.Key).Select(g => g.First()).ToList(); l = one(l); hidden = one(h).Where(e => !l.Any(o => o.Key == e.Key)).ToList(); return l;
        }
        /// Programy z menu Start: skróty prowadzące do plików exe.
        public static List<Entry> Programs()
        {
            var l = new List<Entry>(); var t = Type.GetTypeFromProgID("WScript.Shell"); if (t == null) return l; var sh = Activator.CreateInstance(t);
            foreach (var root in new[] { Environment.SpecialFolder.CommonPrograms, Environment.SpecialFolder.Programs })
            {
                string d = Environment.GetFolderPath(root); if (!Directory.Exists(d)) continue; string[] fs; try { fs = Directory.GetFiles(d, "*.lnk", SearchOption.AllDirectories); } catch { continue; }
                foreach (var f in fs)
                    try
                    {
                        var s = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { f }); string to = s.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, s, null) as string;
                        if (string.IsNullOrEmpty(to) || !to.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue; string name = Path.GetFileNameWithoutExtension(f), key = Facts.Exe(to); if (Regex.IsMatch(name + key, "unins|deinstal", RegexOptions.IgnoreCase) || key == "msiexec" || key == "cmd") continue;
                        l.Add(new Entry { Name = name, Key = key, Group = "" });
                    }
                    catch { }
            }
            return l.GroupBy(x => x.Key).Select(g => g.First()).ToList();
        }
        /// Praca w tle dla obiektów, które wymagają własnego wątku (skróty Windows).
        public static void Later(Action a) { var t = new Thread(() => { try { a(); } catch (Exception e) { Log.Add(e); } }) { IsBackground = true }; try { t.SetApartmentState(ApartmentState.STA); } catch { } t.Start(); }
    }
}
