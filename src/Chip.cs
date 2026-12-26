using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
namespace Auxel
{
    /// Obsługa własnego programu w ekranie (folder fw). Fabryczny program przedstawia się inaczej i nigdy nie dostaje tych poleceń.
    public partial class ScreenLink
    {
        const byte PACKED = 200, AUX = 211, HELLO = 69; const int CFG = 128;
        /// Fast: w ekranie jest program Auxel i wyświetlacz działa.
        public volatile bool Fast, Own; public volatile string ChipText = "";
        byte[] cfg; readonly byte[] swap = new byte[256]; string rev = ""; volatile Action chipJob; bool searched;

        void Aux(int sub, int a = 0, int b = 0, int c = 0) { Write(new[] { (byte)sub, (byte)a, (byte)b, (byte)c, (byte)0, AUX }, 0, 6); }
        int ReadSome(byte[] b, int off, int n) 
        {
            if (sim == null) return port.Read(b, off, n);
// tylko symulator: port udaje plik, więc czyta go osobny wątek
            var lim = System.Diagnostics.Stopwatch.StartNew(); while (lim.ElapsedMilliseconds < askMs) { lock (simBox) if (simBox.Count > 0) { int k = 0; while (k < n && simBox.Count > 0) b[off + k++] = simBox.Dequeue(); return k; } Thread.Sleep(2); }
            throw new TimeoutException();
        }
        /// Odpowiedź ma nagłówek 'A','X',numer,długość.
        readonly Queue<byte> simBox = new Queue<byte>(); int askMs = 2500; bool probed, mine; int misses; public string OwnId = "", FactoryId = ""; public Action IdSaved; public volatile int ChipVer; public volatile bool Learning; public volatile string Cause = ""; int meets;
        byte[] Ask(int sub, int a = 0, int b = 0, int c = 0)
        {
            if (port != null && sim == null) { port.DiscardInBuffer(); port.ReadTimeout = askMs; }
            if (sim != null)
            {
                if (simIn == null) { var st = simIn = new System.IO.FileStream(Detail, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.ReadWrite, 1); new Thread(() => { var one = new byte[1]; try { while (st.Read(one, 0, 1) > 0) lock (simBox) simBox.Enqueue(one[0]); } catch { } }) { IsBackground = true }.Start(); }
                lock (simBox) simBox.Clear();
            }
            if (sub == HELLO) Write(new[] { HELLO, HELLO, HELLO, HELLO, HELLO, HELLO }, 0, 6); else Aux(sub, a, b, c); var r = new byte[20]; int have = 0, need = 4;
            while (have < need) { int k = ReadSome(r, have, need - have); if (k <= 0) throw new TimeoutException(L.T("Ekran nie odpowiada.")); have += k; if (have == 4) { if (r[0] != 'A' || r[1] != 'X' || r[2] != sub || r[3] > 16) throw new System.IO.IOException(L.T("Ekran nie odpowiada.")); need = 4 + r[3]; } }
            return r.Skip(4).Take(need - 4).ToArray();
        }

        /// Po otwarciu portu: czy w ekranie jest nasz program i czy zna już swój wyświetlacz.
        void Meet()
        {
            Fast = Own = false; bool asked = force; force = false; bool ours = rev == "A001" || rev == "9001", known = seenId != "" && seenId == OwnId;
            // Opis w Windows bywa nieaktualny, więc nowy ekran pytamy raz. Najpierw o powitanie: na nie fabryczny program milczy i nic mu się nie dzieje.
            // Nasze polecenie idzie tylko na wyraźne życzenie albo do ekranu, który już kiedyś odpowiedział lub przedstawia się nietypowo (programy 1 i 2).
            if (!ours && (asked || mine || known || !probed && (seenId == "" || seenId != FactoryId)) && (sim == null || rev == "OLD" || rev == "FAB"))
            {
                probed = true; bool sure = mine || known; mine = false; askMs = 700; bool odd = rev.Length != 4 && rev != "FAB";
                for (int i = 0; i < 4 && !mine && !stop; i++)
                {
                    bool hi = i % 2 == (sure ? 1 : 0); if (!hi && !asked && !sure && !odd) continue; Thread.Sleep(320); // cisza kończy urwane polecenie
                    try { if (hi) Ask(HELLO); else Ask(1); mine = true; } catch (TimeoutException) { } catch (System.IO.IOException) { if (port == null || sim == null && !port.IsOpen) throw; }
                }
                askMs = 2500; ours = mine; Log.Add("Ekran " + seenId + ": " + (mine ? "odpowiada jak Auxel" : "nie odpowiada jak Auxel, więc jest traktowany jak fabryczny"));
                if (!mine && known && !asked && misses++ < 3) throw new System.IO.IOException(L.T("Ekran nie odpowiada.")); // ten ekran miał już nasz program, więc próbujemy jeszcze raz
            }
            if (seenId != "") { string o = ours ? seenId : OwnId == seenId ? "" : OwnId, f = ours ? (FactoryId == seenId ? "" : FactoryId) : probed ? seenId : FactoryId; if (o != OwnId || f != FactoryId) { OwnId = o; FactoryId = f; if (IdSaved != null) IdSaved(); } }
            if (!ours) { ChipText = L.T("Program ekranu: fabryczny."); return; }
            Own = true; var v = Ask(1); if (v.Length < 2) throw new System.IO.IOException(L.T("Ekran nie odpowiada.")); ChipVer = v[0]; misses = 0;
            Cause = v.Length < 6 ? "" : new[] { "polecenie", "zasilanie", "strażnik", "nóżka RST" }[v[5] >> 4 & 3]; Log.Add("Program ekranu: Auxel " + v[0] + (v[1] != 0 ? "" : ", wyświetlacz jeszcze nieznany") + (v.Length < 6 ? "" : ", powód startu: " + Cause) + ", połączenie nr " + ++meets);
            if (v.Length > 5 && (v[5] >> 4 & 3) == 1 && v[1] == 0) searched = false; // świeżo po włączeniu prądu: ktoś mógł właśnie wpiąć wyświetlacz
            cfg = new byte[CFG]; for (int i = 0; i < CFG; i += 16) Array.Copy(Ask(9, i), 0, cfg, i, 16);
            if (v[1] == 0 && !searched) { searched = true; Learning = true; try { Learn(); } finally { Learning = false; } v = Ask(1); }
            Fast = v[1] != 0; ChipText = L.T("Program ekranu: Auxel ") + v[0] + (Fast ? "." : L.T(", nie rozpoznał wyświetlacza."));
            if (!Fast && chipJob != null) { var j = chipJob; chipJob = null; j(); if (port == null) return; } // polecenia działają także bez wyświetlacza, np. przejście w tryb wgrywania
            if (!Fast) throw new System.IO.IOException(L.T("Ekran ma program Auxel, ale nie rozpoznał wyświetlacza. Otwórz Ustawienia i wybierz „Rozpoznaj wyświetlacz”."));
            Swap(); if (cfg[126] == 0 && Kind(Ask(8, 0xD3, 4)) == "ILI9488") Tint(2); Rate = Math.Max(Rate, 900000); RectMs = .4;
        }
        void Swap() { for (int v = 0; v < 256; v++) { int r = 0; for (int b = 0; b < 8; b++) if ((v >> b & 1) != 0) r |= 1 << cfg[7 + b]; swap[v] = (byte)r; } }

        // ---------- rozpoznawanie płytki ----------

        static void Seal(byte[] c) { c[0] = (byte)'A'; c[1] = (byte)'X'; int s = 0x5A; for (int i = 0; i < CFG - 1; i++) s += c[i]; c[CFG - 1] = (byte)s; }
        void Upload(byte[] was, byte[] now) { for (int i = 0; i < CFG; i++) if (was == null || was[i] != now[i]) Aux(4, i, now[i]); }
        static IEnumerable<int[]> Orders(int[] a, int k = 0)
        { if (k == a.Length) { yield return (int[])a.Clone(); yield break; } for (int i = k; i < a.Length; i++) { int t = a[k]; a[k] = a[i]; a[i] = t; foreach (var x in Orders(a, k + 1)) yield return x; t = a[k]; a[k] = a[i]; a[i] = t; } }
        /// Najpierw kolejność wynikająca ze ścieżek na płytce, potem coraz mniej prawdopodobne.
        static IEnumerable<int[]> Buses()
        {
            var seen = new HashSet<string>(); var n = Enumerable.Range(0, 8).ToArray(); var all = new List<int[]>();
            Func<int[], int, int, int[]> sw = (a, i, j) => { var b = (int[])a.Clone(); int t = b[i]; b[i] = b[j]; b[j] = t; return b; };
            foreach (var root in new[] { n, n.Reverse().ToArray() }) { all.Add(root); all.Add(sw(root, 0, 1)); all.Add(sw(root, 2, 3)); all.Add(sw(sw(root, 0, 1), 2, 3)); }
            for (int i = 0; i < 8; i++) for (int j = i + 1; j < 8; j++) all.Add(sw(n, i, j));
            foreach (var x in all) if (seen.Add(string.Join("", x))) yield return x;
        }
        static string Kind(byte[] id) { if (id.Length < 4) return null; int v = id[2] << 8 | id[3]; return v == 0x9488 ? "ILI9488" : v == 0x9486 ? "ILI9486" : v == 0x9481 ? "ILI9481" : v == 0x7796 ? "ST7796" : null; }
        /// Pyta wyświetlacz o numer na wszystkie możliwe sposoby. Linie są tylko zwierane do masy, więc zła próba niczego nie uszkadza.
        void Learn()
        {
            State = LinkState.Searching; byte[] last = null, spare = null; int tries = 0; var odd = new List<string>();
            var ctl = Orders(new[] { 0, 1, 2, 3, 5 }).OrderBy(o => o[3] == 1 ? 0 : 1).ToList(); // RD to najpewniej P3.1
            foreach (var bus in Buses()) foreach (var o in ctl)
            {
                if (stop || chipJob != null) return; tries++; if (tries % 10 == 1) Detail = ChipText = L.T("Rozpoznaję wyświetlacz, próba ") + tries + "…";
                var c = new byte[CFG]; for (int i = 0; i < 5; i++) c[2 + i] = (byte)o[i]; for (int i = 0; i < 8; i++) c[7 + i] = (byte)bus[i];
                c[15] = 0x48; c[16] = 0x88; c[17] = 0x28; c[18] = 0xE8; c[19] = 1; Seal(c); Upload(last, c); last = c;
                Aux(2, 0xFF, ~(1 << o[4])); Thread.Sleep(2); Aux(2, 0xFF, 0xFF); Thread.Sleep(8);
                var id = Ask(8, 0xD3, 4); var kind = Kind(id);
                if (id.Any(x => x != 0 && x != 0xFF) && odd.Count < 12) odd.Add(string.Join("", o) + "/" + string.Join("", bus) + "=" + BitConverter.ToString(id));
                if (kind == null || Kind(Ask(8, 0xD3, 4)) != kind) continue;
                Log.Add("Wyświetlacz " + kind + " po " + tries + " próbach: WR RS CS RD RST = " + string.Join(" ", o) + ", dane = " + string.Join(" ", bus));
                bool sure; c = Settle(c, out sure); last = c; if (!sure) { Log.Add("Układ " + string.Join("", o) + "/" + string.Join("", bus) + " odpowiada, ale nie zapisuje rejestrów"); if (spare == null) spare = c; continue; }
                cfg = c; if (Ask(6)[0] == 0) { Log.Add("Wyświetlacz nie ruszył"); continue; }
                if (Ask(5)[0] == 0) Log.Add("Ekran nie zapamiętał ustawień"); return;
            }
            if (spare != null) { Upload(last, spare); cfg = spare; Log.Add("Używam układu bez pełnego potwierdzenia"); if (Ask(6)[0] != 0) { Ask(5); return; } }
            Log.Add("Nie rozpoznano wyświetlacza po " + tries + " próbach. Nietypowe odpowiedzi: " + (odd.Count == 0 ? "brak" : string.Join(", ", odd)));
        }

        /// Sam numer nie odróżnia wszystkich linii (np. bity 0, 1 i 6 w poleceniu D3 są takie same), więc zamieniamy je po kolei
        /// i zapisujemy rejestry: przy złej kolejności polecenie trafia gdzie indziej i odczyt się nie zgadza.
        byte[] Settle(byte[] c, out bool sure)
        {
            byte[] best = c, last = c; int top = -1, ties = 0; var res = new List<string>();
            foreach (var g in Orders(new[] { 0, 1, 4, 6 }))
            {
                if (stop) break; var t = (byte[])c.Clone(); int[] at = { 0, 1, 4, 6 }; for (int i = 0; i < 4; i++) t[7 + at[i]] = c[7 + g[i]];
                Seal(t); Upload(last, t); last = t; if (Kind(Ask(8, 0xD3, 4)) == null) continue; int s = 0;
                foreach (var p in new[] { new[] { 0x51, 0x52, 0xA5 }, new[] { 0x51, 0x52, 0x3C }, new[] { 0x36, 0x0B, 0x48 }, new[] { 0x36, 0x0B, 0x88 }, new[] { 0x3A, 0x0C, 0x55 }, new[] { 0x3A, 0x0C, 0x66 } })
                { Ask(12, p[0], p[2]); var r = Ask(8, p[1], 2); if (r.Length > 1 && r[1] == p[2]) s++; }
                res.Add(string.Join("", t.Skip(7).Take(8)) + ":" + s); if (s > top) { top = s; best = t; ties = 1; } else if (s == top) ties++;
            }
            Upload(last, best); Log.Add("Linie danych (zgodne próby): " + string.Join(" ", res)); sure = top >= 2 && ties == 1; return best;
        }

        // ---------- barwy ----------

        /// Po włączeniu sterownik nie zna krzywych barw tego panelu i pośrednie odcienie wpadają w skrajne. Wartości z otwartych bibliotek
        /// (LovyanGFX: panel IPS, TFT_eSPI: zwykły). Najlepszy zestaw zależy od szkła, więc użytkownik wybiera okiem.
        public const int Tones = 5; public int Tone { get { var c = cfg; return c == null ? 0 : c[126]; } }
        static byte[] Script(int tone)
        {
            var a = new List<byte> { 0x38, 0 }; if (tone == 5) return a.ToArray(); bool ips = tone < 3;
            a.AddRange(ips ? new byte[] { 0xE0, 15, 0x00, 0x08, 0x0C, 0x02, 0x0E, 0x04, 0x30, 0x45, 0x47, 0x04, 0x0C, 0x0A, 0x2E, 0x34, 0x0F, 0xE1, 15, 0x00, 0x11, 0x0D, 0x01, 0x0F, 0x05, 0x39, 0x36, 0x51, 0x06, 0x0F, 0x0D, 0x33, 0x37, 0x0F }
                : new byte[] { 0xE0, 15, 0x00, 0x03, 0x09, 0x08, 0x16, 0x0A, 0x3F, 0x78, 0x4C, 0x09, 0x0A, 0x08, 0x16, 0x1A, 0x0F, 0xE1, 15, 0x00, 0x16, 0x19, 0x03, 0x0F, 0x05, 0x32, 0x45, 0x46, 0x04, 0x0E, 0x0D, 0x35, 0x37, 0x0F });
            a.AddRange(new byte[] { 0xB7, 1, 0xC6, 0xF7, 4, 0xA9, 0x51, 0x2C, 0x82 });
            if (tone == 2) a.AddRange(new byte[] { 0xC0, 2, 0x0F, 0x0F, 0xC1, 1, 0x41, 0xC2, 1, 0x22, 0xC5, 3, 0x00, 0x53, 0x80 }); // razem z napięciami
            if (tone == 4) a.AddRange(new byte[] { 0xC0, 2, 0x17, 0x15, 0xC1, 1, 0x41, 0xC5, 3, 0x00, 0x12, 0x80 });
            return a.ToArray();
        }
        string Regs() { return string.Join(" ", new[] { 0x0A, 0x0B, 0x0C, 0x0D, 0x0E }.Select(x => x.ToString("X2") + "=" + BitConverter.ToString(Ask(8, x, 2)))); }
        void Tint(int tone)
        {
            Log.Add("Rejestry wyświetlacza przed: " + Regs()); var c = (byte[])cfg.Clone(); var q = Script(tone); for (int i = 20; i < CFG - 1; i++) c[i] = 0;
            c[20] = (byte)q.Length; Array.Copy(q, 0, c, 21, q.Length); c[126] = (byte)tone; Seal(c); Upload(cfg, c); cfg = c;
            bool on = Ask(6)[0] != 0, kept = Ask(5)[0] != 0; Log.Add("Barwy: zestaw " + tone + (on ? "" : ", wyświetlacz nie ruszył") + (kept ? "" : ", nie zapamiętane") + ", rejestry " + Regs());
        }
        public void SetTone(int n) { Job(() => { if (!Fast) return; Tint(n); shown = null; Again(); }); }

        // ---------- ustawienia obrazu i tryb wgrywania ----------

        /// Praca zlecona z okna wykonuje się w wątku ekranu, bo tylko on używa portu.
        void Job(Action a) { chipJob = a; wake.Set(); }
        public bool Look(int what) { var c = cfg; return c != null && (what == 0 ? c[19] != 0 : what == 1 ? (c[15] & 8) == 0 : ((c[15] & 0x40) == 0)); }
        /// 0 odwrócone kolory, 1 zamiana czerwonego z niebieskim, 2 odbicie lustrzane
        public void SetLook(int what)
        {
            Job(() =>
            {
                if (!Fast) return; var c = (byte[])cfg.Clone();
                if (what == 0) c[19] ^= 1; else for (int i = 15; i < 19; i++) c[i] ^= (byte)(what == 1 ? 8 : 0x40);
                Seal(c); Upload(cfg, c); cfg = c; Ask(6); Ask(5); shown = null; Log.Add("Obraz: odwrócone kolory " + Look(0) + ", zamiana barw " + Look(1) + ", lustro " + Look(2)); Again();
            });
        }
        bool again; void Again() { again = true; }
        public void Relearn() { searched = false; Job(() => { drop = true; }); }
        /// Ekran znika z systemu i zgłasza się układ gotowy na nowy program. Po odłączeniu kabla wraca zwykły.
        public void Service() { Job(() => { if (!Own) return; Log.Add("Ekran przechodzi w tryb wgrywania"); try { Aux(7, 'B', 'O', 'O'); } catch { } hush = Environment.TickCount + 60000; Close(); State = LinkState.Searching; Detail = ChipText = L.T("Ekran czeka na nowy program. Aby wrócić, odłącz go i podłącz."); }); }
        /// To samo dla wgrywania z Auxela: czeka, aż polecenie wyjdzie i port będzie zamknięty. Zwraca powód niepowodzenia albo null.
        public string Hand()
        {
            var done = new ManualResetEvent(false); string why = null; if (!Own) return L.T("Ekran nie jest połączony.");
            Job(() => { try { if (!Own) why = L.T("Ekran nie jest połączony."); else { Aux(7, 'B', 'O', 'O'); Thread.Sleep(30); } } catch (Exception e) { why = e.Message; } hush = Environment.TickCount + 180000; Close(); State = LinkState.Searching; Detail = ChipText = L.T("Wgrywam nowy program ekranu…"); done.Set(); });
            return done.WaitOne(12000) ? why : L.T("Ekran jest zajęty i nie przyjął polecenia.");
        }
        /// Ile razy ekran z naszym programem się przedstawił. Po wgraniu ma przybyć nowe połączenie.
        public int Meets { get { return meets; } }
        public void Resume() { hush = 0; probed = false; searched = false; wake.Set(); }
        int hush; volatile bool force;
        /// Gdyby Windows pokazywał stary opis urządzenia. Fabryczny program nie zna tego pytania i je pomija.
        /// Fabryczny z pamięci mógł właśnie dostać nasz program, więc przy następnym połączeniu pytamy od nowa.
        public void Forget() { FactoryId = ""; probed = false; if (IdSaved != null) IdSaved(); }
        public void Check() { force = true; searched = false; Job(() => { drop = true; }); }

        // ---------- kompresja ----------

        /// Paczki po 64 B, każda sama w sobie kompletna: 1..127 pikseli wprost, 128+n powtórzeń jednego, 0 kończy. Paczka od zera kończy obraz.
        public static int Pack(ushort[] f, int w, Rectangle r, byte[] map, ref byte[] b)
        {
            int total = r.Width * r.Height, p = 0, used = 0, at = 0; int max = (total / 31 + 3) * 64 + 64; if (b.Length < max) b = new byte[max];
            Func<int, ushort> px = i => f[(r.Y + i / r.Width) * w + r.X + i % r.Width];
            while (p < total)
            {
                int room = 63 - used; if (room < 3) { Array.Clear(b, at + used, 64 - used); at += 64; used = 0; continue; }
                ushort v = px(p); int n = 1; while (n < 127 && p + n < total && px(p + n) == v) n++;
                if (n >= 2) { b[at + used++] = (byte)(128 | n); b[at + used++] = map[v >> 8]; b[at + used++] = map[v & 255]; p += n; continue; }
                int lim = Math.Min((room - 1) / 2, 127), k = 1; // wprost, dopóki nie zacznie się seria co najmniej trzech
                while (k < lim && p + k < total && !(p + k + 2 < total && px(p + k) == px(p + k + 1) && px(p + k) == px(p + k + 2))) k++;
                b[at + used++] = (byte)k; for (int i = 0; i < k; i++) { v = px(p + i); b[at + used++] = map[v >> 8]; b[at + used++] = map[v & 255]; } p += k;
            }
            if (used > 0) { Array.Clear(b, at + used, 64 - used); at += 64; }
            Array.Clear(b, at, 64); return at + 64;
        }
        void SendPacked(ushort[] f, int w, Rectangle r)
        {
            int n = Pack(f, w, r, swap, ref buf); Write(Head(PACKED, r.X, r.Y, r.Right - 1, r.Bottom - 1), 0, 6);
            for (int o = 0; o < n; o += 3840) Write(buf, o, Math.Min(3840, n - o));
        }
    }
}
