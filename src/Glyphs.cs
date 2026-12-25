using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace Ekranik
{
    /// Dzieli tekst na kawałki: zwykła czcionka, kolorowe emoji (obrazki Twemoji) i znaki, których czcionka nie ma.
    /// Wszystko tu działa pod blokadą Renderer.Gdi.
    public static class Glyphs
    {
        public class Part { public string Text, Emoji; public bool Other; public int Start, Len; }

        static Dictionary<string, int[]> index; static byte[] data;
        static void LoadIndex()
        {
            if (index != null) return; var d = new Dictionary<string, int[]>();
            try
            {
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("emoji.bin")) using (var r = new BinaryReader(s))
                {
                    int n = r.ReadInt32();
                    for (int i = 0; i < n; i++) { string k = Encoding.ASCII.GetString(r.ReadBytes(r.ReadByte())); int off = r.ReadInt32(), len = r.ReadInt32(); d[k] = new[] { off, len }; }
                    data = r.ReadBytes((int)(s.Length - s.Position));
                }
            }
            catch (Exception e) { Log.Add(e); d.Clear(); }
            index = d;
        }

        /// Najdłuższe emoji zaczynające się w tym miejscu, razem z odcieniem skóry, flagą czy rodziną.
        static string EmojiAt(string s, int i, Font f, out int len)
        {
            string best = null; len = 0; var key = new StringBuilder(); int p = i, first = 0, n = 0;
            while (p < s.Length && n < 16)
            {
                if (char.IsSurrogate(s[p]) && !(p + 1 < s.Length && char.IsSurrogatePair(s, p))) break;
                int cp = char.ConvertToUtf32(s, p), step = cp > 0xFFFF ? 2 : 1; if (n++ == 0) first = cp; p += step;
                if (cp != 0xFE0F) { if (key.Length > 0) key.Append('-'); key.Append(cp.ToString("x")); }
                else if (best != null && len == p - i - 1) { len = p - i; continue; }
                string k = key.ToString();
                if (!index.ContainsKey(k)) continue;
                // ©, ™ i podobne zostają zwykłym znakiem, jeśli czcionka je ma i nikt nie poprosił o obrazek
                if (n == 1 && Fonts.Has(f, first) && !(p < s.Length && s[p] == '\uFE0F')) continue;
                best = k; len = p - i;
            }
            return best;
        }

        static readonly Dictionary<string, List<Part>> cache = new Dictionary<string, List<Part>>();
        /// null = zwykły tekst, który czcionka ma w całości.
        public static List<Part> Split(string s, Font f)
        {
            if (string.IsNullOrEmpty(s)) return null; bool plain = true;
            foreach (char c in s) if (c < 32 ? c != '\n' && c != '\r' && c != '\t' : c >= 127 && (c >= 0x2000 && c != '…' && c != '−' && c != '–' && c != '„' && c != '”' && c != '’' || !Fonts.Has(f, c))) { plain = false; break; }
            if (plain && s.IndexOf('\u20E3') < 0) return null;
            LoadIndex(); string id = Fonts.Id(f) + "|" + s; List<Part> r;
            if (cache.TryGetValue(id, out r)) return r;
            if (cache.Count > 600) cache.Clear();
            r = new List<Part>(); int i = 0;
            Action<string, bool, int, int> text = (t, other, at, len) =>
            {
                var l = r.Count > 0 ? r[r.Count - 1] : null;
                if (l != null && l.Emoji == null && (l.Other == other || t == "")) { l.Text += t; l.Len = at + len - l.Start; }
                else r.Add(new Part { Text = t, Other = other, Start = at, Len = len });
            };
            while (i < s.Length)
            {
                int len; string em = EmojiAt(s, i, f, out len);
                if (em != null) { r.Add(new Part { Emoji = em, Start = i, Len = len }); i += len; continue; }
                bool pair = i + 1 < s.Length && char.IsSurrogatePair(s, i); len = pair ? 2 : 1;
                if (char.IsSurrogate(s[i]) && !pair) { text("", false, i, 1); i++; continue; }
                int cp = char.ConvertToUtf32(s, i); var cat = CharUnicodeInfo.GetUnicodeCategory(s, i);
                // znaki sterujące (łączniki, kierunek pisma, warianty) nie mają własnego obrazka
                bool hidden = cat == UnicodeCategory.Format || cat == UnicodeCategory.Control && cp != 10 && cp != 13 && cp != 9 || cp >= 0xFE00 && cp <= 0xFE0F || cp >= 0xE0000;
                // znaki łączone (np. akcent dopisany do litery) trzymają się poprzedniej litery
                bool mark = cat == UnicodeCategory.NonSpacingMark || cat == UnicodeCategory.EnclosingMark || cat == UnicodeCategory.SpacingCombiningMark;
                if (hidden) text("", false, i, len);
                else if (mark && r.Count > 0 && r[r.Count - 1].Emoji == null) text(s.Substring(i, len), r[r.Count - 1].Other, i, len);
                else text(s.Substring(i, len), cp > 32 && cp != 0xA0 && !Fonts.Has(f, cp), i, len);
                i += len;
            }
            return cache[id] = r;
        }

        /// Najbliższe miejsce cięcia nie dalej niż k, które nie rozrywa emoji. Co najmniej jeden cały znak, gdy atLeastOne.
        public static int Cut(string s, int k, Font f, bool atLeastOne)
        {
            if (k <= 0 || k >= s.Length) return k; int c = k;
            var parts = Split(s, f); if (parts != null) foreach (var p in parts) if (p.Emoji != null && k > p.Start && k < p.Start + p.Len) { c = p.Start; if (c == 0 && atLeastOne) return p.Len; }
            if (c == k && char.IsLowSurrogate(s[k]) && char.IsHighSurrogate(s[k - 1])) { c = k - 1; if (c == 0 && atLeastOne) return 2; }
            return c;
        }

        static float Side(Font f) { return (float)Math.Max(6, Math.Round(f.Size * 1.02f)); }
        public static float Width(Graphics g, Part p, Font f, StringFormat fmt)
        {
            if (p.Emoji != null) return Side(f) + (float)Math.Max(1, Math.Round(f.Size * .08f));
            return p.Text == "" ? 0 : g.MeasureString(p.Text, p.Other ? Fonts.Spare(f, p.Text) : f, 100000, fmt).Width;
        }
        public static void Draw(Graphics g, List<Part> parts, Font f, Brush b, float x, float baseline, StringFormat fmt)
        {
            foreach (var p in parts)
            {
                float w = Width(g, p, f, fmt);
                if (p.Emoji != null)
                {
                    int px = (int)Side(f); var im = Picture(p.Emoji, px); var sb = b as SolidBrush; int al = sb == null ? 255 : sb.Color.A;
                    if (im != null)
                        using (var at = new ImageAttributes())
                        {
                            at.SetColorMatrix(new ColorMatrix { Matrix33 = al / 255f });
                            g.DrawImage(im, new Rectangle((int)Math.Round(x + (w - px) / 2), (int)Math.Round(baseline - f.Size * .35f - px / 2f), px, px), 0, 0, px, px, GraphicsUnit.Pixel, at);
                        }
                }
                else if (p.Text != "") { var u = p.Other ? Fonts.Spare(f, p.Text) : f; g.DrawString(p.Text, u, b, x, baseline - Fonts.Ascent(u), fmt); }
                x += w;
            }
        }

        static readonly Dictionary<string, Bitmap> pics = new Dictionary<string, Bitmap>();
        static Bitmap Picture(string key, int px)
        {
            string id = key + "|" + px; Bitmap r; if (pics.TryGetValue(id, out r)) return r;
            if (pics.Count > 300) { foreach (var q in pics.Values) if (q != null) q.Dispose(); pics.Clear(); }
            try
            {
                var at = index[key];
                using (var ms = new MemoryStream(data, at[0], at[1])) using (var src = new Bitmap(ms))
                {
                    r = new Bitmap(px, px, PixelFormat.Format32bppPArgb);
                    using (var g = Graphics.FromImage(r)) using (var ia = new ImageAttributes())
                    { ia.SetWrapMode(WrapMode.TileFlipXY); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(src, new Rectangle(0, 0, px, px), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel, ia); }
                }
            }
            catch (Exception e) { Log.Add(e); r = null; }
            return pics[id] = r;
        }

        /// Kody znaków obecne w pliku czcionki (tabela cmap, formaty 4 i 12).
        public static HashSet<int> Coverage(byte[] b)
        {
            Func<int, int> U2 = o => b[o] << 8 | b[o + 1]; Func<int, int> U4 = o => b[o] << 24 | b[o + 1] << 16 | b[o + 2] << 8 | b[o + 3];
            var r = new HashSet<int>(); int cm = 0; for (int i = 0, n = U2(4); i < n; i++) if (U4(12 + i * 16) == 0x636D6170) cm = U4(12 + i * 16 + 8);
            for (int i = 0, n = U2(cm + 2); i < n; i++)
            {
                int t = cm + U4(cm + 4 + i * 8 + 4), fm = U2(t), plat = U2(cm + 4 + i * 8); if (plat != 0 && plat != 3) continue;
                if (fm == 12) for (int k = 0, m = U4(t + 12); k < m; k++) for (int c = U4(t + 16 + k * 12), e = U4(t + 20 + k * 12); c <= e; c++) r.Add(c);
                if (fm != 4) continue; int sc = U2(t + 6) / 2;
                for (int k = 0; k < sc; k++)
                {
                    int end = U2(t + 14 + k * 2), st = U2(t + 16 + sc * 2 + k * 2), dl = U2(t + 16 + sc * 4 + k * 2), ro = t + 16 + sc * 6 + k * 2, rg = U2(ro);
                    for (int c = st; c <= end && c != 0xFFFF; c++) { int gl = rg == 0 ? c + dl & 0xFFFF : U2(ro + rg + (c - st) * 2); if (gl != 0) r.Add(c); }
                }
            }
            return r;
        }
    }
}
