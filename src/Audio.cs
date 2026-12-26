using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace Auxel
{
    /// Poziomy dźwięku, który właśnie gra w Windows. Próbki żyją tylko w pamięci, przez ułamek sekundy, i nigdzie nie są zapisywane.
    public class Sound : IDisposable
    {
        const int N = 2048; readonly float[] ring = new float[N]; int at; long last; readonly object gate = new object(); int rate = 48000; volatile bool stop; volatile int want; Thread th; double loud = .02; public volatile string Problem;
        static long Ms { get { return Renderer.Millis(); } }

        /// Kto pyta, ten włącza nasłuch. Po 3 s bez pytań nasłuch sam się kończy.
        public float[] Levels(int bands)
        {
            if (System.IO.Path.DirectorySeparatorChar == '/') return null; // test na Linuksie
            want = Environment.TickCount; if (th == null || !th.IsAlive) { if (Ms - tried < 3000) return null; tried = Ms; th = new Thread(Run) { IsBackground = true, Name = "dźwięk" }; th.SetApartmentState(ApartmentState.MTA); th.Start(); }
            var re = new double[N]; var im = new double[N]; int r;
            lock (gate) { if (last == 0 || Ms - last > 250) return null; r = rate; for (int i = 0; i < N; i++) re[i] = ring[(at + i) % N] * (.5 - .5 * Math.Cos(2 * Math.PI * i / (N - 1))); }
            return Bands(re, im, r, bands, ref loud);
        }
        long tried = -100000;

        /// Pasma ułożone tak, jak słyszy ucho. Głośność dopasowuje się sama, więc cicha muzyka też porusza słupkami.
        public static float[] Bands(double[] re, double[] im, int rate, int bands, ref double loud)
        {
            Fft(re, im); int n = re.Length; var v = new float[bands]; double top = 0; double lo = 45, hi = Math.Min(15000, rate / 2.2);
            for (int b = 0; b < bands; b++)
            {
                double f0 = lo * Math.Pow(hi / lo, b / (double)bands), f1 = lo * Math.Pow(hi / lo, (b + 1.0) / bands); double k0 = f0 * n / rate, k1 = f1 * n / rate; int i0 = Math.Max(1, (int)k0), i1 = Math.Max(i0, (int)Math.Ceiling(k1) - 1); double m = 0;
                for (int i = i0; i <= i1 && i < n / 2; i++) m = Math.Max(m, Math.Sqrt(re[i] * re[i] + im[i] * im[i]) * 4 / n); m *= Math.Pow((f0 + 40) / 200, .42); // wysokie tony są z natury cichsze
                v[b] = (float)m; top = Math.Max(top, m);
            }
            loud = top > loud ? loud + (top - loud) * .35 : Math.Max(.004, loud * .995); for (int b = 0; b < bands; b++) { double db = 20 * Math.Log10(Math.Max(1e-6, v[b] / loud)); v[b] = (float)Math.Max(0, Math.Min(1, 1 + db / 38)); } return v;
        }
        static void Fft(double[] re, double[] im)
        {
            int n = re.Length; for (int i = 1, j = 0; i < n; i++) { int bit = n >> 1; for (; (j & bit) != 0; bit >>= 1) j ^= bit; j ^= bit; if (i < j) { double t = re[i]; re[i] = re[j]; re[j] = t; t = im[i]; im[i] = im[j]; im[j] = t; } }
            for (int len = 2; len <= n; len <<= 1)
            {
                double a = -2 * Math.PI / len, wr = Math.Cos(a), wi = Math.Sin(a);
                for (int i = 0; i < n; i += len) { double cr = 1, ci = 0; for (int j = 0; j < len / 2; j++) { int p = i + j, q = p + len / 2; double xr = re[q] * cr - im[q] * ci, xi = re[q] * ci + im[q] * cr; re[q] = re[p] - xr; im[q] = im[p] - xi; re[p] += xr; im[p] += xi; double t = cr * wr - ci * wi; ci = cr * wi + ci * wr; cr = t; } }
            }
        }

        // ---------- WASAPI: nasłuch tego, co idzie na głośniki ----------

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IEnum { [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out IntPtr all); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDev dev); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDev { [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr par, [MarshalAs(UnmanagedType.IUnknown)] out object o); [PreserveSig] int OpenPropertyStore(int access, out IntPtr s); [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id); }
        [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IClient
        {
            [PreserveSig] int Initialize(int share, int flags, long buffer, long period, IntPtr format, IntPtr session); [PreserveSig] int GetBufferSize(out uint n); [PreserveSig] int GetStreamLatency(out long t); [PreserveSig] int GetCurrentPadding(out uint n);
            [PreserveSig] int IsFormatSupported(int share, IntPtr format, IntPtr closest); [PreserveSig] int GetMixFormat(out IntPtr format); [PreserveSig] int GetDevicePeriod(out long a, out long b); [PreserveSig] int Start(); [PreserveSig] int Stop(); [PreserveSig] int Reset(); [PreserveSig] int SetEventHandle(IntPtr h);
            [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        }
        [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ICapture { [PreserveSig] int GetBuffer(out IntPtr data, out uint frames, out uint flags, out long pos, out long time); [PreserveSig] int ReleaseBuffer(uint frames); [PreserveSig] int GetNextPacketSize(out uint frames); }
        static void Ok(int hr, string what) { if (hr < 0) throw new InvalidOperationException(what + " 0x" + hr.ToString("X8")); }

        // ---------- czego słuchać ----------

        /// "" = programu, który odtwarza muzykę, "*" = całego komputera, inaczej nazwa programu.
        public readonly string From; readonly Func<string> player; public Sound(string from, Func<string> player) { From = from ?? ""; this.player = player; }
        /// Dla panelu ustawień: czego naprawdę teraz słucha. "" = niczego, "*" = całego komputera.
        public volatile string Heard = ""; public volatile bool Lost; // Lost: miał słuchać jednego programu, ale się nie udało
        string asked; int found; long foundAt = -100000, broken = -100000;
        /// Numer procesu, 0 = cały komputer, -1 = nie ma czego słuchać.
        int Goal()
        {
            if (From == "*") { Lost = false; return 0; } string app = From == "" ? player() : From; if (string.IsNullOrEmpty(app)) { Lost = false; asked = null; return -1; }
            if (Ms - broken < 60000) { Lost = true; return 0; }
            if (app != asked || Ms - foundAt > 5000 && (found <= 0 || !Players.Alive(found))) { asked = app; foundAt = Ms; found = From == "" ? Players.Find(app) : Players.ByName(app); if (found == 0 && From != "") found = -1; }
            Lost = found == 0; return found;
        }

        bool Wanted { get { return !stop && Environment.TickCount - want < 3000; } }
        void Run()
        {
            while (Wanted)
            {
                int pid = 0; try { pid = Goal(); if (pid < 0) { Heard = ""; Thread.Sleep(300); continue; } Heard = pid == 0 ? "*" : Players.NameOf(pid); if (pid != 0) Log.Add("Dźwięk z programu: " + Heard); Listen(pid); Problem = null; }
                catch (Exception e) { Problem = e.Message; Log.Add("Dźwięk: " + e.Message); if (pid > 0) { broken = Ms; continue; } for (int i = 0; i < 20 && Wanted; i++) Thread.Sleep(200); } // słuchanie jednego programu wymaga Windows 11; bez niego zostaje cały komputer
            }
            lock (gate) last = 0; Heard = "";
        }

        [ComImport, Guid("94EA2B94-E9CC-49E0-C0FF-EE64CA8F5B90"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IAgile { }
        [ComImport, Guid("72A22D78-CDE4-431D-B8CC-843A71199B6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IAsyncOp { [PreserveSig] int GetActivateResult(out int hr, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [ComImport, Guid("41D949AB-9862-444A-80F6-C261334DA5EB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDone { [PreserveSig] int ActivateCompleted(IAsyncOp op); }
        [ComVisible(true), ClassInterface(ClassInterfaceType.None)] class Done : IDone, IAgile
        {
            public readonly ManualResetEvent Ready = new ManualResetEvent(false); public int Hr = -1; public object Client;
            public int ActivateCompleted(IAsyncOp op) { try { int hr; object o; int r = op.GetActivateResult(out hr, out o); Hr = r < 0 ? r : hr; Client = o; } catch (Exception e) { Hr = Marshal.GetHRForException(e); } Ready.Set(); return 0; }
        }
        [DllImport("Mmdevapi.dll", ExactSpelling = true)] static extern int ActivateAudioInterfaceAsync([MarshalAs(UnmanagedType.LPWStr)] string path, ref Guid iid, IntPtr par, IDone done, out IAsyncOp op);
        /// Klient dźwięku, który słyszy tylko wskazany proces i jego potomne.
        static object OneApp(int pid)
        {
            IntPtr par = Marshal.AllocCoTaskMem(12), v = Marshal.AllocCoTaskMem(24); IAsyncOp op = null; bool late = false;
            try
            {
                Marshal.WriteInt32(par, 0, 1); Marshal.WriteInt32(par, 4, pid); Marshal.WriteInt32(par, 8, 0); for (int i = 0; i < 24; i += 8) Marshal.WriteInt64(v, i, 0); Marshal.WriteInt16(v, 0, 65); Marshal.WriteInt32(v, 8, 12); Marshal.WriteIntPtr(v, 16, par); // PROPVARIANT z blokiem danych
                var done = new Done(); var g = typeof(IClient).GUID; Ok(ActivateAudioInterfaceAsync("VAD\\Process_Loopback", ref g, v, done, out op), "jeden program"); if (!done.Ready.WaitOne(4000)) { late = true; throw new TimeoutException("Windows nie udostępnił dźwięku programu"); } Ok(done.Hr, "dźwięk programu"); GC.KeepAlive(done); return done.Client;
            }
            finally { if (!late) { Marshal.FreeCoTaskMem(v); Marshal.FreeCoTaskMem(par); } if (op != null) Marshal.ReleaseComObject(op); }
        }
        void Listen(int pid)
        {
            object eo = null, co = null, go = null; IDev dev = null; IntPtr fmt = IntPtr.Zero; IClient cl = null; var tick = new AutoResetEvent(false);
            try
            {
                IEnum en = null; string id = null; var g = typeof(IClient).GUID;
                if (pid == 0)
                {
                    eo = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"))); en = (IEnum)eo; Ok(en.GetDefaultAudioEndpoint(0, 1, out dev), "głośniki"); dev.GetId(out id);
                    Ok(dev.Activate(ref g, 23, IntPtr.Zero, out co), "klient"); cl = (IClient)co; Ok(cl.GetMixFormat(out fmt), "format");
                }
                else
                {   // ten rodzaj nasłuchu nie podaje własnego formatu, więc prosimy o zwykły: 48 kHz, stereo, liczby zmiennoprzecinkowe
                    co = OneApp(pid); cl = (IClient)co; fmt = Marshal.AllocCoTaskMem(18); Marshal.WriteInt16(fmt, 0, 3); Marshal.WriteInt16(fmt, 2, 2); Marshal.WriteInt32(fmt, 4, 48000); Marshal.WriteInt32(fmt, 8, 48000 * 8); Marshal.WriteInt16(fmt, 12, 8); Marshal.WriteInt16(fmt, 14, 32); Marshal.WriteInt16(fmt, 16, 0);
                }
                int tag = (ushort)Marshal.ReadInt16(fmt, 0), ch = Marshal.ReadInt16(fmt, 2), hz = Marshal.ReadInt32(fmt, 4), align = Marshal.ReadInt16(fmt, 12), bits = Marshal.ReadInt16(fmt, 14); if (tag == 0xFFFE) tag = Marshal.ReadInt16(fmt, 24);
                Ok(cl.Initialize(0, pid == 0 ? 0x20000 : unchecked((int)0x88060000), 2000000, 0, fmt, IntPtr.Zero), "nasłuch"); if (pid != 0) Ok(cl.SetEventHandle(tick.SafeWaitHandle.DangerousGetHandle()), "sygnał");
                g = typeof(ICapture).GUID; Ok(cl.GetService(ref g, out go), "odczyt"); var cap = (ICapture)go; Ok(cl.Start(), "start"); lock (gate) rate = hz;
                long check = Ms + 4000, ask = Ms + 1000; var buf = new byte[0]; int width = bits / 8;
                while (Wanted)
                {
                    uint n; Ok(cap.GetNextPacketSize(out n), "paczka");
                    while (n > 0)
                    {
                        IntPtr p; uint fr, fl; long a, b; Ok(cap.GetBuffer(out p, out fr, out fl, out a, out b), "bufor"); int len = (int)fr * align; if (buf.Length < len) buf = new byte[len]; bool mute = (fl & 2) != 0; if (!mute) Marshal.Copy(p, buf, 0, len); cap.ReleaseBuffer(fr);
                        lock (gate)
                        {
                            for (int i = 0; i < fr; i++)
                            {
                                float s = 0; if (!mute) for (int c = 0; c < Math.Min(2, ch); c++) { int o = i * align + c * width; s += tag == 3 && width == 4 ? BitConverter.ToSingle(buf, o) : width == 2 ? BitConverter.ToInt16(buf, o) / 32768f : width == 4 ? BitConverter.ToInt32(buf, o) / 2147483648f : width == 3 ? (buf[o] << 8 | buf[o + 1] << 16 | buf[o + 2] << 24) / 2147483648f : 0; }
                                ring[at] = float.IsNaN(s) ? 0 : s; at = (at + 1) % N;
                            }
                            last = Ms;
                        }
                        Ok(cap.GetNextPacketSize(out n), "paczka");
                    }
                    if (Ms > ask) { ask = Ms + 1000; if (Goal() != pid) return; } // inny odtwarzacz albo program zamknięty
                    if (pid == 0 && Ms > check) { check = Ms + 4000; IDev d2; string id2 = id; if (en.GetDefaultAudioEndpoint(0, 1, out d2) >= 0 && d2 != null) { d2.GetId(out id2); Marshal.ReleaseComObject(d2); } if (id2 != id) return; } // zmiana głośników na słuchawki
                    if (pid == 0) Thread.Sleep(12); else tick.WaitOne(40);
                }
            }
            finally
            {
                if (cl != null) try { cl.Stop(); } catch { } lock (gate) last = 0;
                if (fmt != IntPtr.Zero) Marshal.FreeCoTaskMem(fmt); foreach (var o in new[] { go, co, dev, eo }) if (o != null && Marshal.IsComObject(o)) Marshal.ReleaseComObject(o); tick.Dispose();
            }
        }
        public void Dispose() { stop = true; }
    }
}
