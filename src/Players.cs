using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace Auxel
{
    /// Który program odtwarza muzykę. Windows podaje przy utworze tylko identyfikator aplikacji, a do słuchania jednego programu potrzebny jest numer procesu.
    public static class Players
    {
        class Proc { public int Id, Parent; public string Name; }
        class Voice { public int Id; public bool Active; }
        static readonly string[] Gecko = { "zen", "firefox", "librewolf", "waterfox", "floorp", "mullvadbrowser", "palemoon" };

        static readonly string[] Web = { "msedge", "chrome", "brave", "vivaldi", "opera" };

        // ---------- dopasowanie nazw (bez pytania Windows, więc łatwe do sprawdzenia) ----------

        static string Letters(string s) { return new string(s.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray()); }
        /// Jak bardzo nazwa procesu pasuje do identyfikatora aplikacji: 0 wcale, 100 na pewno.
        public static int Score(string app, string process)
        {
            string a = app.Split(';')[0].ToLowerInvariant(), p = process.ToLowerInvariant(); int cut = a.LastIndexOfAny(new[] { '\\', '/' }); if (cut >= 0) a = a.Substring(cut + 1); if (a.EndsWith(".exe")) a = a.Substring(0, a.Length - 4); if (p.EndsWith(".exe")) p = p.Substring(0, p.Length - 4);
            if (p.Length == 0) return 0; if (a == p) return 100; if (a.Split('.', '_', '!', '-', ' ').Contains(p)) return 80; string q = Letters(p); return q.Length >= 4 && Letters(a).Contains(q) ? 60 : 0;
        }
        public static bool IsHash(string app) { string a = app.Split(';')[0]; return a.Length >= 12 && a.Length <= 16 && a.All(c => c >= '0' && c <= '9' || c >= 'A' && c <= 'F' || c >= 'a' && c <= 'f'); }

        // ---------- pytania do Windows ----------

        /// Proces, którego dźwięku (razem z procesami potomnymi) trzeba słuchać. 0 = nie udało się rozpoznać.
        public static int Find(string app)
        {
            var all = Running(); var me = System.Diagnostics.Process.GetCurrentProcess().Id; Proc x; var voices = Voices().Where(v => v.Id != me && all.ContainsKey(v.Id)).OrderByDescending(v => v.Active).ToList(); var loud = voices.Select(v => all[v.Id]).ToList();
            if (app.IndexOf('!') > 0) { x = loud.FirstOrDefault(p => Same(AppOf(p.Id), app)) ?? all.Values.FirstOrDefault(p => Same(AppOf(p.Id), app)); if (x != null) return Root(all, x.Id); } // aplikacja ze sklepu
            x = loud.Where(p => Score(app, p.Name) > 0).OrderByDescending(p => Score(app, p.Name)).FirstOrDefault() ?? all.Values.Where(p => Score(app, p.Name) >= 80).OrderByDescending(p => Score(app, p.Name)).FirstOrDefault(); if (x != null) return Root(all, x.Id);
            string dir = Mozilla(app); if (dir != null) { x = loud.FirstOrDefault(p => In(dir, PathOf(p.Id))) ?? all.Values.FirstOrDefault(p => Gecko.Contains(Bare(p.Name)) && In(dir, PathOf(p.Id))); if (x != null) return Root(all, x.Id); }
            if (IsHash(app)) { x = loud.FirstOrDefault(p => Gecko.Contains(Bare(p.Name))) ?? all.Values.FirstOrDefault(p => Gecko.Contains(Bare(p.Name))); if (x != null) return Root(all, x.Id); } // Firefox i pokrewne przedstawiają się skrótem z liczb
            if (app.IndexOf('!') > 0 || app.Contains("_crx_")) { x = loud.FirstOrDefault(p => Web.Contains(Bare(p.Name))); if (x != null) return Root(all, x.Id); } // strona zainstalowana jako aplikacja gra z przeglądarki
            var only = voices.Where(v => v.Active).Select(v => Root(all, v.Id)).Distinct().ToList(); return only.Count == 1 ? only[0] : 0;
        }
        public static int ByName(string name)
        {
            var all = Running(); var v = Voices().OrderByDescending(q => q.Active).FirstOrDefault(q => all.ContainsKey(q.Id) && Bare(all[q.Id].Name) == name.ToLowerInvariant()); if (v != null) return Root(all, v.Id);
            var x = all.Values.FirstOrDefault(p => Bare(p.Name) == name.ToLowerInvariant()); return x == null ? 0 : Root(all, x.Id);
        }
        /// Programy, które mają teraz otwarty dźwięk.
        public static List<string> Names()
        {
            try { var all = Running(); int me = System.Diagnostics.Process.GetCurrentProcess().Id; return Voices().Where(v => v.Id != me && all.ContainsKey(v.Id)).Select(v => Bare(all[v.Id].Name)).Distinct().OrderBy(n => n).ToList(); }
            catch (Exception e) { Log.Add("Lista programów z dźwiękiem: " + e.Message); return new List<string>(); }
        }
        public static string NameOf(int pid) { try { Proc p; return Running().TryGetValue(pid, out p) ? Bare(p.Name) : ""; } catch { return ""; } }
        public static bool Alive(int pid) { var h = OpenProcess(0x100000, false, (uint)pid); if (h == IntPtr.Zero) return NameOf(pid) != ""; try { return WaitForSingleObject(h, 0) == 258; } finally { CloseHandle(h); } }

        static bool Same(string a, string b) { return a != null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
        static bool In(string dir, string path) { return path != null && path.StartsWith(dir.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase); }
        static string Bare(string exe) { exe = exe.ToLowerInvariant(); return exe.EndsWith(".exe") ? exe.Substring(0, exe.Length - 4) : exe; }
        /// Przeglądarka gra z procesu potomnego. Słuchamy najwyższego procesu o tej samej nazwie, razem z całym drzewem.
        static int Root(Dictionary<int, Proc> all, int id) { Proc p, up; for (int i = 0; i < 12 && all.TryGetValue(id, out p) && p.Parent != id && all.TryGetValue(p.Parent, out up) && Same(up.Name, p.Name); i++) id = p.Parent; return id; }
        /// Firefox i pokrewne zapisują w rejestrze, który folder ma jaki identyfikator.
        static string Mozilla(string app)
        {
            string id = app.Split(';')[0];
            foreach (var top in new[] { Registry.CurrentUser, Registry.LocalMachine })
                try { using (var m = top.OpenSubKey(@"Software\Mozilla")) if (m != null) foreach (var n in m.GetSubKeyNames()) using (var k = m.OpenSubKey(n + @"\TaskBarIDs")) if (k != null) foreach (var dir in k.GetValueNames()) if (dir != "" && Same(k.GetValue(dir) as string, id)) return dir; }
                catch { }
            return null;
        }
        static Dictionary<int, Proc> Running()
        {
            var d = new Dictionary<int, Proc>(); var s = CreateToolhelp32Snapshot(2, 0); if (s == new IntPtr(-1)) return d;
            try { var e = new Entry { Size = (uint)Marshal.SizeOf(typeof(Entry)) }; if (Process32First(s, ref e)) do d[(int)e.Id] = new Proc { Id = (int)e.Id, Parent = (int)e.Parent, Name = e.Exe ?? "" }; while (Process32Next(s, ref e)); }
            finally { CloseHandle(s); } return d;
        }
        static string PathOf(int pid) { var h = OpenProcess(0x1000, false, (uint)pid); if (h == IntPtr.Zero) return null; try { var b = new StringBuilder(1024); int n = b.Capacity; return QueryFullProcessImageName(h, 0, b, ref n) ? b.ToString() : null; } finally { CloseHandle(h); } }
        static string AppOf(int pid) { var h = OpenProcess(0x1000, false, (uint)pid); if (h == IntPtr.Zero) return null; try { var b = new StringBuilder(512); uint n = 512; return GetApplicationUserModelId(h, ref n, b) == 0 ? b.ToString() : null; } finally { CloseHandle(h); } }

        /// Dźwięki z miksera głośności, ze wszystkich włączonych głośników i słuchawek.
        static List<Voice> Voices()
        {
            var l = new List<Voice>(); object eo = null; IDevs all = null;
            try
            {
                eo = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"))); uint n; if (((IEnum)eo).EnumAudioEndpoints(0, 1, out all) < 0 || all == null || all.GetCount(out n) < 0) return l;
                for (uint i = 0; i < n; i++)
                {
                    IDev dev = null; object mo = null; ISessions ss = null;
                    try
                    {
                        if (all.Item(i, out dev) < 0 || dev == null) continue; var g = typeof(IManager).GUID; if (dev.Activate(ref g, 23, IntPtr.Zero, out mo) < 0 || mo == null) continue; int m; if (((IManager)mo).GetSessionEnumerator(out ss) < 0 || ss == null || ss.GetCount(out m) < 0) continue;
                        for (int k = 0; k < m; k++)
                        {
                            object so = null;
                            try { if (ss.GetSession(k, out so) < 0) continue; var c = so as IControl; int state; uint pid; if (c == null || c.IsSystemSoundsSession() == 0 || c.GetState(out state) < 0 || state == 2 || c.GetProcessId(out pid) < 0 || pid == 0) continue; l.Add(new Voice { Id = (int)pid, Active = state == 1 }); }
                            finally { Free(so); }
                        }
                    }
                    finally { Free(ss); Free(mo); Free(dev); }
                }
            }
            finally { Free(all); Free(eo); }
            return l;
        }
        static void Free(object o) { if (o != null && Marshal.IsComObject(o)) Marshal.ReleaseComObject(o); }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IEnum { [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out IDevs all); }
        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDevs { [PreserveSig] int GetCount(out uint n); [PreserveSig] int Item(uint i, out IDev d); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDev { [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr par, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IManager { [PreserveSig] int GetAudioSessionControl(IntPtr id, int flags, out IntPtr c); [PreserveSig] int GetSimpleAudioVolume(IntPtr id, int flags, out IntPtr v); [PreserveSig] int GetSessionEnumerator(out ISessions s); }
        [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ISessions { [PreserveSig] int GetCount(out int n); [PreserveSig] int GetSession(int i, [MarshalAs(UnmanagedType.IUnknown)] out object s); }
        [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IControl
        {
            [PreserveSig] int GetState(out int s); [PreserveSig] int GetDisplayName(out IntPtr s); [PreserveSig] int SetDisplayName(IntPtr s, IntPtr c); [PreserveSig] int GetIconPath(out IntPtr s); [PreserveSig] int SetIconPath(IntPtr s, IntPtr c); [PreserveSig] int GetGroupingParam(out Guid g); [PreserveSig] int SetGroupingParam(IntPtr g, IntPtr c); [PreserveSig] int RegisterAudioSessionNotification(IntPtr n); [PreserveSig] int UnregisterAudioSessionNotification(IntPtr n);
            [PreserveSig] int GetSessionIdentifier(out IntPtr s); [PreserveSig] int GetSessionInstanceIdentifier(out IntPtr s); [PreserveSig] int GetProcessId(out uint pid); [PreserveSig] int IsSystemSoundsSession();
        }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Entry { public uint Size, Usage, Id; public IntPtr Heap; public uint Module, Threads, Parent; public int Priority; public uint Flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Exe; }
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr CreateToolhelp32Snapshot(uint what, uint pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32FirstW")] static extern bool Process32First(IntPtr s, ref Entry e);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32NextW")] static extern bool Process32Next(IntPtr s, ref Entry e);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint a, bool i, uint pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr p, uint f, StringBuilder s, ref int n);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetApplicationUserModelId(IntPtr p, ref uint n, StringBuilder s);
    }
}
