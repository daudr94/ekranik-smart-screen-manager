using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Ekranik
{
    /// Własny odtwarzacz GIF: systemowy gubi się na plikach, w których klatki zawierają tylko zmiany.
    /// Klatki dekoduje na bieżąco, więc nawet długa animacja zajmuje mało pamięci.
    public class Gif : IDisposable
    {
        class Frame { public int X, Y, W, H, Delay, Dispose, Trans = -1, Data, MinCode; public bool Lace; public int[] Pal; }
        readonly byte[] d; readonly List<Frame> frames = new List<Frame>(); readonly int w, h; readonly int[] canvas; int[] saved;
        readonly Bitmap bmp; int current = -1; public readonly int Total;
        public Bitmap Image { get { return bmp; } }

        public Gif(byte[] data)
        {
            d = data; if (d.Length < 13 || d[0] != 'G' || d[1] != 'I' || d[2] != 'F') throw new FormatException("To nie jest plik GIF");
            w = U16(6); h = U16(8); if (w < 1 || h < 1 || (long)w * h > 16000000) throw new FormatException("Zły rozmiar GIF-a");
            int p = 13; int[] global = null; if ((d[10] & 0x80) != 0) { int n = 2 << (d[10] & 7); global = Pal(p, n); p += n * 3; }
            int delay = 100, disp = 0, trans = -1;
            while (p < d.Length)
            {
                int b = d[p++];
                if (b == 0x3B) break;
                if (b == 0x21)
                {
                    if (p + 6 < d.Length && d[p] == 0xF9) { int f = d[p + 2]; delay = U16(p + 3) * 10; disp = f >> 2 & 7; trans = (f & 1) != 0 ? d[p + 5] : -1; }
                    p = Skip(p + 1);
                }
                else if (b == 0x2C)
                {
                    if (p + 9 >= d.Length) break;
                    var f = new Frame { X = U16(p), Y = U16(p + 2), W = U16(p + 4), H = U16(p + 6), Delay = delay < 20 ? 100 : delay, Dispose = disp, Trans = trans, Pal = global }; int fl = d[p + 8]; p += 9; f.Lace = (fl & 0x40) != 0;
                    if ((fl & 0x80) != 0) { int n = 2 << (fl & 7); f.Pal = Pal(p, n); p += n * 3; }
                    if (p >= d.Length) break;
                    f.MinCode = d[p++]; f.Data = p; p = Skip(p); if (f.Pal != null && f.MinCode >= 1 && f.MinCode <= 11) { frames.Add(f); Total += f.Delay; }
                    delay = 100; disp = 0; trans = -1;
                }
                else break;
            }
            if (frames.Count == 0) throw new FormatException("GIF bez klatek");
            canvas = new int[w * h]; bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        }
        public void Dispose() { bmp.Dispose(); }
        int U16(int p) { return d[p] | d[p + 1] << 8; }
        int[] Pal(int p, int n) { var r = new int[n]; for (int i = 0; i < n && p + i * 3 + 2 < d.Length; i++) r[i] = unchecked((int)0xFF000000) | d[p + i * 3] << 16 | d[p + i * 3 + 1] << 8 | d[p + i * 3 + 2]; return r; }
        int Skip(int p) { while (p < d.Length && d[p] != 0) p += d[p] + 1; return p + 1; }

        public void Seek(long ms)
        {
            ms %= Total; int i = 0; while (i < frames.Count - 1 && ms >= frames[i].Delay) ms -= frames[i++].Delay;
            if (i == current) return;
            if (i < current) { Array.Clear(canvas, 0, canvas.Length); current = -1; }
            while (current < i) { if (current >= 0) After(frames[current]); current++; var f = frames[current]; if (f.Dispose == 3) saved = (int[])canvas.Clone(); Draw(f); }
            var l = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            for (int y = 0; y < h; y++) Marshal.Copy(canvas, y * w, new IntPtr(l.Scan0.ToInt64() + (long)y * l.Stride), w);
            bmp.UnlockBits(l);
        }
        void After(Frame f)
        {
            if (f.Dispose == 2) { int x1 = Math.Min(w, f.X + f.W); for (int y = f.Y; y < Math.Min(h, f.Y + f.H); y++) if (x1 > f.X) Array.Clear(canvas, y * w + f.X, x1 - f.X); }
            else if (f.Dispose == 3 && saved != null) Array.Copy(saved, canvas, canvas.Length);
        }

        readonly short[] prefix = new short[4096]; readonly byte[] suffix = new byte[4096], stack = new byte[4097];
        void Draw(Frame f)
        {
            int clear = 1 << f.MinCode, end = clear + 1, next = end + 1, size = f.MinCode + 1, old = -1, first = 0, bits = 0, acc = 0, p = f.Data, left = 0, x = 0, y = 0, pass = 0;
            for (int i = 0; i < clear && i < 4096; i++) { prefix[i] = -1; suffix[i] = (byte)i; }
            while (true)
            {
                while (bits < size) { if (left == 0) { if (p >= d.Length || (left = d[p++]) == 0) return; } if (p >= d.Length) return; acc |= d[p++] << bits; bits += 8; left--; }
                int code = acc & (1 << size) - 1; acc >>= size; bits -= size;
                if (code == clear) { size = f.MinCode + 1; next = end + 1; old = -1; continue; }
                if (code == end) return;
                int c = code, sp = 0;
                if (old < 0) { if (code >= clear) return; }
                else if (code >= next) { if (code > next) return; stack[sp++] = (byte)first; c = old; }
                while (c >= clear) { stack[sp++] = suffix[c]; c = prefix[c]; }
                first = suffix[c]; stack[sp++] = (byte)first;
                if (old >= 0 && next < 4096) { prefix[next] = (short)old; suffix[next] = (byte)first; next++; if (next == 1 << size && size < 12) size++; }
                old = code;
                while (sp > 0)
                {
                    int v = stack[--sp];
                    if (v != f.Trans && f.X + x < w && f.Y + y < h && v < f.Pal.Length) canvas[(f.Y + y) * w + f.X + x] = f.Pal[v];
                    if (++x < f.W) continue;
                    x = 0; if (!f.Lace) y++; else { y += new[] { 8, 8, 4, 2 }[pass]; while (y >= f.H && pass < 3) { pass++; y = new[] { 0, 4, 2, 1 }[pass]; } }
                    if (y >= f.H) return;
                }
            }
        }
    }
}
