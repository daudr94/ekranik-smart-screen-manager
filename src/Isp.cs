using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;
namespace Auxel
{
    /// Raport z wgrywania: osobny plik na każdą próbę, zapisywany od razu wiersz po wierszu, żeby przetrwał nawet zawieszenie programu.
    public class IspLog
    {
        public readonly string File; readonly StringBuilder all = new StringBuilder(); readonly Stopwatch sw = Stopwatch.StartNew(); readonly object gate = new object();
        public IspLog() { File = Path.Combine(Store.Dir, "wgrywanie-" + DateTime.Now.ToString("yyyy-MM-dd-HHmmss") + ".txt"); }
        public void Add(string s) { lock (gate) { string l = (sw.ElapsedMilliseconds / 1000.0).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture).PadLeft(8) + "  " + s; all.AppendLine(l); try { Directory.CreateDirectory(Store.Dir); System.IO.File.AppendAllText(File, l + "\r\n", Encoding.UTF8); } catch { } } }
        public string Text { get { lock (gate) return all.ToString(); } }
    }

    /// Połączenie z układem w trybie wgrywania. Osobny interfejs, żeby testy mogły podstawić symulator.
    public interface IIspPort { string Open(); void Close(); bool Write(byte[] b, out string err); byte[] Read(out string err); }

    /// Sterownik producenta układu (CH375), ten sam, którego używa WCHISPStudio.
    class Ch375 : IIspPort
    {
        const string D = "CH375DLL64.dll"; const uint Id = 0x55E04348; uint at; bool open;
        [DllImport(D, SetLastError = true)] static extern IntPtr CH375OpenDevice(uint i);
        [DllImport(D)] static extern void CH375CloseDevice(uint i);
        [DllImport(D)] static extern uint CH375GetUsbID(uint i);
        [DllImport(D, SetLastError = true)] static extern int CH375SetTimeout(uint i, uint write, uint read);
        [DllImport(D, SetLastError = true)] static extern int CH375WriteData(uint i, byte[] b, ref uint n);
        [DllImport(D, SetLastError = true)] static extern int CH375ReadData(uint i, byte[] b, ref uint n);
        /// null = połączono, inaczej powód
        public string Open()
        {
            try
            {
                string why = "sterownik nie widzi układu";
                for (uint i = 0; i < 4; i++)
                {
                    var h = CH375OpenDevice(i); if (h == new IntPtr(-1) || h == IntPtr.Zero) { int e = Marshal.GetLastWin32Error(); if (e != 0 && e != 2) why = "otwarcie nr " + i + ": błąd Windows " + e; continue; }
                    uint id = CH375GetUsbID(i); if (id != Id) { CH375CloseDevice(i); why = "urządzenie nr " + i + " to inny układ: " + id.ToString("X8"); continue; }
                    at = i; open = true; CH375SetTimeout(i, 3000, 5000); return null;
                }
                return why;
            }
            catch (DllNotFoundException) { return "brak biblioteki " + D; }
            catch (EntryPointNotFoundException e) { return "stara biblioteka " + D + ": " + e.Message; }
            catch (BadImageFormatException) { return "zła wersja biblioteki " + D; }
        }
        public void Close() { if (open) { open = false; try { CH375CloseDevice(at); } catch { } } }
        public bool Write(byte[] b, out string err) { uint n = (uint)b.Length; int r = CH375WriteData(at, b, ref n); int e = Marshal.GetLastWin32Error(); err = r != 0 && n == b.Length ? null : "wysłano " + n + " z " + b.Length + " B, błąd Windows " + e; return err == null; }
        public byte[] Read(out string err) { var b = new byte[64]; uint n = 64; int r = CH375ReadData(at, b, ref n); int e = Marshal.GetLastWin32Error(); err = r != 0 && n > 0 ? null : "brak odpowiedzi, błąd Windows " + e; return err == null ? b.Take((int)n).ToArray() : null; }
    }

    public class IspError : Exception { public IspError(string s) : base(s) { } }

    /// Wgrywanie programu do CH552 przez jego fabryczny tryb wgrywania. Protokół według otwartych programów isp55e0 i ch55xtool.
    /// Nie zmieniamy ustawień układu (nóżki trybu wgrywania) ani pamięci z ustawieniami wyświetlacza.
    public class Isp
    {
        public enum Step { File, Boot, Connect, Check, Erase, Write, Verify, Start, Answer, Done }
        /// Co zostało w ekranie: od tego zależy rada dla użytkownika.
        public bool Touched, Verified; public Step At; public readonly IspLog Log; readonly IIspPort port; readonly Action<Step, int> say; public int WaitMs = 15000; public volatile bool Cancel;
        public Isp(Action<Step, int> say, IIspPort port = null, IspLog log = null) { Log = log ?? new IspLog(); this.say = say; this.port = port ?? new Ch375(); }
        void Go(Step s, int pct = 0) { if (s != At || pct == 0) Log.Add("== " + s); At = s; say(s, pct); }
        static string Hex(byte[] b, int max = 64) { return b == null ? "-" : BitConverter.ToString(b, 0, Math.Min(max, b.Length)).Replace('-', ' ') + (b.Length > max ? " …" : ""); }

        /// Zwykły plik HEX na bajty. Sprawdza sumy kontrolne, ciągłość i początek programu.
        public static byte[] Parse(string text)
        {
            var m = new SortedDictionary<int, byte>(); bool end = false; int line = 0;
            foreach (var raw in text.Split('\n'))
            {
                string l = raw.Trim(); line++; if (l == "") continue; if (l[0] != ':' || l.Length < 11 || l.Length % 2 == 0) throw new IspError("Plik programu jest uszkodzony, wiersz " + line);
                var b = Enumerable.Range(0, (l.Length - 1) / 2).Select(i => Convert.ToByte(l.Substring(1 + 2 * i, 2), 16)).ToArray();
                if (b.Length != b[0] + 5 || (b.Sum(x => x) & 255) != 0) throw new IspError("Plik programu ma złą sumę kontrolną, wiersz " + line);
                if (b[3] == 1) { end = true; break; } if (b[3] != 0) throw new IspError("Nieznany wiersz w pliku programu: " + line); for (int i = 0; i < b[0]; i++) m[(b[1] << 8 | b[2]) + i] = b[4 + i];
            }
            if (!end || m.Count == 0) throw new IspError("Plik programu jest niepełny"); int len = m.Keys.Last() + 1; if (len > 0x3800) throw new IspError("Program jest za duży: " + len + " B");
            var r = Enumerable.Repeat((byte)0xFF, len).ToArray(); foreach (var p in m) r[p.Key] = p.Value; if (r[0] != 0x02) throw new IspError("To nie wygląda na program dla CH552"); return r;
        }
        public static byte[] Bundled(bool safe = false) { using (var s = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(safe ? "auxel-ekran-awaryjny.hex" : "auxel-ekran.hex"))) return Parse(s.ReadToEnd()); }

        byte[] Cmd(string name, byte[] q, bool quiet = false)
        {
            string err; var t = Stopwatch.StartNew(); if (!quiet) Log.Add(name + " > " + Hex(q));
            if (!port.Write(q, out err)) { Log.Add(name + ": " + err); throw new IspError(Talk + name + ", " + err); }
            var a = port.Read(out err); if (a == null) { Log.Add(name + ": " + err + " po " + t.ElapsedMilliseconds + " ms"); throw new IspError(Talk + name + ", " + err); }
            if (!quiet) Log.Add(name + " < " + Hex(a) + "  (" + t.ElapsedMilliseconds + " ms)");
            // Drugi bajt bywa dowolny (u nas 9A), a oba otwarte programy go pomijają. Wynik polecenia jest dopiero od piątego bajtu.
            if (a.Length < 6 || a[0] != q[0] || a[2] != a.Length - 4) { Log.Add(name + ": dziwna odpowiedź " + Hex(a)); throw new IspError(Talk + name + ", dziwna odpowiedź " + Hex(a, 8)); }
            return a;
        }
        static byte[] Pack(byte cmd, params byte[][] parts) { var p = parts.SelectMany(x => x).ToArray(); return new[] { cmd, (byte)p.Length, (byte)(p.Length >> 8) }.Concat(p).ToArray(); }
        static readonly byte[] Hello = Pack(0xA1, new byte[] { 0x52, 0x11 }, Encoding.ASCII.GetBytes("MCU ISP & WCH.CN"));
        byte[] key; static string Talk { get { return L.T("Rozmowa z układem się nie udała: "); } }
        void Identify()
        {
            var a = Cmd("rozpoznanie", Hello); if (a[4] != 0x52 || a[5] != 0x11) throw new IspError(L.T("To nie jest CH552, tylko układ ") + a[4].ToString("X2") + "/" + a[5].ToString("X2") + ".");
        }
        /// Klucz z samych zer daje przewidywalny wynik, a układ odsyła jego sumę, więc od razu wiadomo, czy się rozumiemy.
        void SendKey()
        {
            var a = Cmd("klucz", Pack(0xA3, new byte[30])); int want = key.Sum(x => x) & 255; if (a[4] != want) throw new IspError(Talk + "klucz " + a[4].ToString("X2") + " zamiast " + want.ToString("X2"));
        }
        void Stream(string name, byte cmd, byte[] bin, Step s)
        {
            for (int o = 0; o < bin.Length; o += 56)
            {
                int n = Math.Min(56, bin.Length - o), full = n + 7 & ~7; var d = new byte[full]; for (int i = 0; i < full; i++) d[i] = (byte)((i < n ? bin[o + i] : 0xFF) ^ key[i & 7]);
                var a = Cmd(name + " @" + o.ToString("X4"), Pack(cmd, new byte[] { (byte)o, (byte)(o >> 8), 0, 0, 0 }, d), true);
                if (a[4] != 0) { Log.Add(name + " @" + o.ToString("X4") + ": układ zgłasza " + a[4].ToString("X2")); throw new IspError(Talk + name + ", błąd " + a[4].ToString("X2") + " pod adresem " + o.ToString("X4")); }
                Go2(s, (o + n) * 100 / bin.Length);
            }
            Log.Add(name + ": " + bin.Length + " B, bez błędów");
        }
        void Go2(Step s, int pct) { At = s; say(s, pct); }

        /// hand: przełącza działający ekran w tryb wgrywania. null, gdy ekran już w nim jest.
        public void Run(byte[] bin, Action hand)
        {
            Go(Step.File); using (var h = System.Security.Cryptography.SHA256.Create()) Log.Add("Program: " + bin.Length + " B, sha256 " + BitConverter.ToString(h.ComputeHash(bin)).Replace("-", "").ToLowerInvariant());
            Log.Add("Auxel " + Assembly.GetExecutingAssembly().GetName().Version + ", " + Environment.OSVersion + ", administrator " + Admin.IsAdmin);
            try
            {
                if (hand != null) { Go(Step.Boot); hand(); }
                Go(Step.Connect); string why = null, last = null; var t = Stopwatch.StartNew();
                while ((why = port.Open()) != null) { if (Cancel) throw new IspError(L.T("Przerwano.")); if (why != last) { Log.Add(why); last = why; } if (t.ElapsedMilliseconds > WaitMs) { string w = Where(); Log.Add(w); throw new IspError(w); } Thread.Sleep(40); }
                Log.Add("Połączono po " + t.ElapsedMilliseconds + " ms");
                Go(Step.Check); Identify(); var c = Cmd("ustawienia układu", Pack(0xA7, new byte[] { 0x1F, 0 }));
                if (c.Length < 26 || c[4] != 0x1F) throw new IspError(Talk + "ustawienia układu");
                int ver = c[19] * 100 + c[20] * 10 + c[21]; Log.Add("Tryb wgrywania " + c[19] + "." + c[20] + c[21] + ", numer " + Hex(c.Skip(22).Take(4).ToArray()) + ", ustawienia " + Hex(c.Skip(6).Take(12).ToArray()));
                if (ver < 230 || ver > 290) throw new IspError(L.T("Nieznana wersja trybu wgrywania: ") + c[19] + "." + c[20] + c[21] + ".");
                byte sum = (byte)c.Skip(22).Take(4).Sum(x => x); key = Enumerable.Repeat(sum, 8).ToArray(); key[7] += 0x52; Identify(); SendKey();
                for (int go = 1; ; go++)
                    try
                    {
                        Go(Step.Erase); Touched = true; Verified = false; var e = Cmd("kasowanie", Pack(0xA4, new byte[] { (byte)Math.Max(8, (bin.Length + 1023) / 1024), 0, 0, 0 })); if (e[4] != 0) throw new IspError(Talk + "kasowanie, błąd " + e[4].ToString("X2"));
                        Go(Step.Write); SendKey(); Stream("zapis", 0xA5, bin, Step.Write);
                        Go(Step.Verify); SendKey(); Stream("sprawdzanie", 0xA6, bin, Step.Verify); Verified = true; break;
                    }
                    catch (IspError e) { Log.Add("Próba " + go + " nieudana: " + e.Message); if (go == 3) throw; Thread.Sleep(300); port.Close(); for (int i = 0; i < 50 && port.Open() != null; i++) Thread.Sleep(40); Identify(); }
                Go(Step.Start); try { Cmd("uruchomienie", Pack(0xA2, new byte[] { 1 })); } catch (IspError) { Log.Add("Ten tryb wgrywania nie zawsze odpowiada na uruchomienie, to nie błąd"); }
            }
            finally { port.Close(); }
        }

        /// Dlaczego nie ma połączenia: co o układzie wie sam Windows.
        public static string Where()
        {
            try
            {
                using (var root = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\USB\VID_4348&PID_55E0"))
                {
                    if (root != null) foreach (var inst in root.GetSubKeyNames())
                        {
                            if (!ScreenLink.Present(@"USB\VID_4348&PID_55E0\" + inst)) continue; string srv; using (var k = root.OpenSubKey(inst)) srv = k.GetValue("Service") as string;
                            if (string.IsNullOrEmpty(srv)) return L.T("Ekran jest w trybie wgrywania, ale Windows nie ma do niego sterownika. Zainstaluj WCHISPStudio, sterownik jest w zestawie.");
                            if (!srv.StartsWith("CH375", StringComparison.OrdinalIgnoreCase)) return L.T("Ekran jest w trybie wgrywania, ale używa innego sterownika: ") + srv + ".";
                            return File.Exists(Path.Combine(Environment.SystemDirectory, "CH375DLL64.dll")) ? L.T("Ekran jest w trybie wgrywania, ale nie da się z nim połączyć. Zamknij WCHISPStudio i spróbuj ponownie.") : L.T("Brakuje biblioteki sterownika CH375DLL64.dll. Zainstaluj ponownie WCHISPStudio.");
                        }
                }
            }
            catch (Exception e) { Auxel.Log.Add(e); }
            return L.T("Ekran nie zgłosił się w trybie wgrywania.");
        }
        /// Czy jakiś ekran czeka teraz w trybie wgrywania.
        public static bool Waiting()
        {
            try { using (var root = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\USB\VID_4348&PID_55E0")) return root != null && root.GetSubKeyNames().Any(i => ScreenLink.Present(@"USB\VID_4348&PID_55E0\" + i)); } catch { return false; }
        }
    }
}
