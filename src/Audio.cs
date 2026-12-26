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

        bool Wanted { get { return !stop && Environment.TickCount - want < 3000; } }
        void Run()
        {
            while (Wanted) { try { Listen(); Problem = null; } catch (Exception e) { Problem = e.Message; Log.Add("Dźwięk: " + e.Message); for (int i = 0; i < 20 && Wanted; i++) Thread.Sleep(200); } }
            lock (gate) last = 0;
        }
        void Listen()
        {
            object eo = null, co = null, go = null; IDev dev = null; IntPtr fmt = IntPtr.Zero; IClient cl = null;
            try
            {
                eo = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"))); var en = (IEnum)eo; Ok(en.GetDefaultAudioEndpoint(0, 1, out dev), "głośniki"); string id; dev.GetId(out id);
                var g = typeof(IClient).GUID; Ok(dev.Activate(ref g, 23, IntPtr.Zero, out co), "klient"); cl = (IClient)co; Ok(cl.GetMixFormat(out fmt), "format");
                int tag = (ushort)Marshal.ReadInt16(fmt, 0), ch = Marshal.ReadInt16(fmt, 2), hz = Marshal.ReadInt32(fmt, 4), align = Marshal.ReadInt16(fmt, 12), bits = Marshal.ReadInt16(fmt, 14); if (tag == 0xFFFE) tag = Marshal.ReadInt16(fmt, 24);
                Ok(cl.Initialize(0, 0x20000, 2000000, 0, fmt, IntPtr.Zero), "nasłuch"); g = typeof(ICapture).GUID; Ok(cl.GetService(ref g, out go), "odczyt"); var cap = (ICapture)go; Ok(cl.Start(), "start"); lock (gate) rate = hz;
                long check = Ms + 4000; var buf = new byte[0]; int width = bits / 8;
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
                    if (Ms > check) { check = Ms + 4000; IDev d2; string id2 = id; if (en.GetDefaultAudioEndpoint(0, 1, out d2) >= 0 && d2 != null) { d2.GetId(out id2); Marshal.ReleaseComObject(d2); } if (id2 != id) return; } // zmiana głośników na słuchawki
                    Thread.Sleep(12);
                }
            }
            finally
            {
                if (cl != null) try { cl.Stop(); } catch { }
                if (fmt != IntPtr.Zero) Marshal.FreeCoTaskMem(fmt); foreach (var o in new[] { go, co, dev, eo }) if (o != null && Marshal.IsComObject(o)) Marshal.ReleaseComObject(o);
            }
        }
        public void Dispose() { stop = true; }
    }
}
