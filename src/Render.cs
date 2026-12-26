using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Auxel
{
    public static class Fonts
    {
        static readonly Dictionary<string, FontFamily> map = new Dictionary<string, FontFamily>();
        static readonly List<PrivateFontCollection> keep = new List<PrivateFontCollection>();
        static readonly Dictionary<string, Font> cache = new Dictionary<string, Font>();
        public static readonly List<string> Names = new List<string>();

        // które znaki ma czcionka; dla czcionek systemowych nie wiadomo, więc zakładamy zwykłe pismo
        static readonly Dictionary<string, HashSet<int>> cover = new Dictionary<string, HashSet<int>>();
        static readonly Dictionary<Font, string> names = new Dictionary<Font, string>();
        public static string Id(Font f) { string n; return names.TryGetValue(f, out n) ? n : ""; }
        public static bool Has(Font f, int cp) { HashSet<int> c; string id = Id(f); return cover.TryGetValue(id, out c) ? c.Contains(cp) : cp < 0x2190 || cp >= 0x2E80 && cp < 0xAC00 && id.StartsWith(Cjk); }
        /// Czcionka Windows dla znaków, których nie ma wybrana (cyrylica, strzałki, pismo azjatyckie).
        public static Font Spare(Font f, string s)
        {
            string id = Id(f);
            if (s.Any(c => c >= 0xAC00 && c < 0xD7B0 || c >= 0x1100 && c < 0x1200)) return Get("*Malgun Gothic", f.Size);
            if (s.Any(c => c >= 0x2E80)) return Get(id.Contains("Bold") || id == "Impact" ? Cjk + "|b" : id.Contains("Light") ? Cjk + " Light" : Cjk, f.Size);
            return Get(s.Any(c => c >= 0x2010 && c < 0x2C00) ? "*Segoe UI Symbol" : "*Segoe UI", f.Size);
        }
        /// Pismo chińskie i japońskie; jest w każdym Windows 10 i 11.
        public const string Cjk = "*Microsoft YaHei UI";

        static void Embedded(string name, string file)
        {
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Auxel", "czcionki");
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, file);
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(file))
                    if (!File.Exists(path) || new FileInfo(path).Length != s.Length)
                        using (var o = File.Create(path)) s.CopyTo(o);
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(file)) using (var ms = new MemoryStream()) { s.CopyTo(ms); try { cover[name] = Glyphs.Coverage(ms.ToArray()); } catch (Exception x) { Log.Add(x); } }
                if (Type.GetType("Mono.Runtime") != null && Path.DirectorySeparatorChar == '/')
                {
                    // test na Linuksie: czcionki zainstalowane w systemie
                    map[name] = new FontFamily(System.Text.RegularExpressions.Regex.Replace(Path.GetFileNameWithoutExtension(file), "(?<=[a-z])(?=[A-Z])", " "));
                    Names.Add(name); return;
                }
                var c = new PrivateFontCollection();
                c.AddFontFile(path);
                keep.Add(c);
                map[name] = c.Families[0];
                Names.Add(name);
            }
            catch (Exception e) { Log.Add(e); }
        }

        static Fonts()
        {
            Embedded("Barlow", "AuxelSans.ttf");
            Embedded("Barlow Light", "AuxelSansLight.ttf");
            Embedded("Barlow Bold", "AuxelSansStrong.ttf");
            Embedded("Barlow Condensed", "AuxelNarrow.ttf");
            Embedded("Barlow Condensed Bold", "AuxelNarrowStrong.ttf");
            Embedded("Chakra Petch", "AuxelTech.ttf");
            Embedded("Chakra Petch Bold", "AuxelTechStrong.ttf");
            Embedded("Plex Mono", "AuxelMono.ttf");
            Embedded("DM Serif", "AuxelSerif.ttf");
            foreach (var n in new[] { "Segoe UI", "Bahnschrift", "Consolas", "Georgia", "Impact" })
                try { var f = new FontFamily(n); if (f.Name == n) { map[n] = f; Names.Add(n); } } catch { }
        }

        static readonly Dictionary<Font, float> asc = new Dictionary<Font, float>();
        public static float Ascent(Font f) { lock (cache) { float a; return asc.TryGetValue(f, out a) ? a : f.Size; } }

        public static Font Get(string name, float px)
        {
            string key = name + "|" + px;
            lock (Renderer.Gdi) lock (cache)
            {
                Font f;
                if (cache.TryGetValue(key, out f)) return f;
                FontFamily fam;
                if (name != null && name.StartsWith("*") && !map.ContainsKey(name)) 
                {
                    string n = name.Substring(1).Split('|')[0]; if (Path.DirectorySeparatorChar == '/' && n.StartsWith("Microsoft YaHei")) n = "Noto Sans CJK SC"; // test na Linuksie
                    try { map[name] = new FontFamily(n); } catch { map[name] = FontFamily.GenericSansSerif; }
                }
                if (!map.TryGetValue(name ?? "", out fam) && !map.TryGetValue("Barlow", out fam)) fam = FontFamily.GenericSansSerif;
                var st = name != null && name.EndsWith("|b") && fam.IsStyleAvailable(FontStyle.Bold) ? FontStyle.Bold : fam.IsStyleAvailable(FontStyle.Regular) ? FontStyle.Regular : FontStyle.Bold;
                f = new Font(fam, Math.Max(1, px), st, GraphicsUnit.Pixel);
                float k;
                try { k = (float)fam.GetCellAscent(st) / fam.GetEmHeight(st); }
                catch { k = 1f; }
                asc[f] = f.Size * k; names[f] = name != null && map.ContainsKey(name) ? name : "Barlow";
                return cache[key] = f;
            }
        }
    }

    /// Rysuje motyw. Każdy użytkownik (ekran, podgląd, miniatury) ma własną kopię,
    /// a samo rysowanie jest pod jedną blokadą, bo GDI+ nie lubi wielu wątków naraz.
    public partial class Renderer : IDisposable
    {
        public static readonly object Gdi = new object();
        class Pic
        {
            public Image Img; public Gif Anim;
            public void Free() { if (Anim != null) Anim.Dispose(); else Img.Dispose(); }
        }
        class Dir { public string[] Files; public DateTime Read; }
        readonly Dictionary<string, Pic> pics = new Dictionary<string, Pic>();
        readonly Dictionary<string, Dir> dirs = new Dictionary<string, Dir>();
        Bitmap back; string backKey;
        readonly DateTime start = DateTime.UtcNow;

        public void Dispose()
        {
            lock (Gdi)
            {
                foreach (var p in pics.Values) if (p != null) p.Free();
                pics.Clear();
                if (back != null) back.Dispose();
                if (layer != null) layer.Dispose();
                back = layer = null; backKey = null;
            }
        }

        static readonly StringFormat Fmt = MakeFmt(false), FmtTrim = MakeFmt(true);
        static StringFormat MakeFmt(bool trim)
        {
            var f = new StringFormat(StringFormat.GenericTypographic);
            f.FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces;
            f.Trimming = trim ? StringTrimming.EllipsisCharacter : StringTrimming.None;
            return f;
        }

        public static bool IsAnimated(string file) { return (file ?? "").EndsWith(".gif", StringComparison.OrdinalIgnoreCase); }
        public static bool NeedsAnimation(Theme t)
        { return t.Items.Any(i => i.Kind == Kind.Picture && IsAnimated(i.Path)) || IsAnimated(t.BackImage); }

        public void Draw(Graphics g, Theme t, DataView d)
        {
            lock (Gdi)
            {
                NextMs = int.MaxValue; seen = d;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                Background(g, t, d);
                foreach (var e in t.Items)
                {
                    if (e.W < 1 || e.H < 1) continue;
                    var st = g.Save();
                    try { Element1(g, t, e, d); }
                    catch (Exception x) { Log.Add(x); }
                    g.Restore(st);
                }
            }
        }

        void Background(Graphics g, Theme t, DataView d)
        {
            if (t.CoverBack && d.Playing) { var p = FromCover(d); if (p != null) { t = t.Copy(false); t.Back = Col.Hex(p[2]); t.Back2 = Col.Hex(Col.Mix(Color.Black, p[2], .35)); t.BackImage = ""; } }
            if (IsAnimated(t.BackImage)) { Fill(g, t); return; }
            string key = t.Width + "|" + t.Back + "|" + t.Back2 + "|" + t.BackImage + "|" + t.Dim + PureBlack;
            if (key != backKey || back == null)
            {
                if (back != null) back.Dispose();
                back = new Bitmap(t.Width, t.Height, PixelFormat.Format32bppPArgb);
                using (var b = Graphics.FromImage(back)) { b.InterpolationMode = InterpolationMode.HighQualityBicubic; b.PixelOffsetMode = PixelOffsetMode.Half; Fill(b, t); }
                backKey = key;
            }
            g.DrawImage(back, new Rectangle(0, 0, t.Width, t.Height), 0, 0, t.Width, t.Height, GraphicsUnit.Pixel);
        }

        /// Bardzo ciemne, jednolite tło rysowane jako czysta czerń: wtedy ekran maluje je sam.
        public static volatile bool PureBlack;
        static bool Dark(Theme t) { var c = Col.Parse(t.Back, Color.Black); return PureBlack && string.IsNullOrEmpty(t.Back2) && string.IsNullOrEmpty(t.BackImage) && Math.Max(c.R, Math.Max(c.G, c.B)) <= 40; }
        void Fill(Graphics g, Theme t)
        {
            var r = new Rectangle(0, 0, t.Width, t.Height);
            var c = Dark(t) ? Color.Black : Col.Parse(t.Back, Color.Black);
            g.Clear(Color.FromArgb(255, c));
            if (!string.IsNullOrEmpty(t.Back2))
                using (var b = new LinearGradientBrush(new Rectangle(-1, -1, r.Width + 2, r.Height + 2), Color.FromArgb(255, c), Color.FromArgb(255, Col.Parse(t.Back2, c)), 90f)) g.FillRectangle(b, r);
            if (!string.IsNullOrEmpty(t.BackImage))
            {
                Cover(g, t.BackImage, r, 0);
                if (t.Dim > 0) using (var b = new SolidBrush(Color.FromArgb(Math.Min(255, t.Dim * 255 / 100), 0, 0, 0))) g.FillRectangle(b, r);
            }
        }

        // ---------- obrazy ----------

        static byte[] Inside(string name) { using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)) using (var m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); } }
        Pic Load(string file)
        {
            Pic p;
            if (pics.TryGetValue(file, out p)) return p;
            if (pics.Count > 6) { foreach (var o in pics.Values) if (o != null) o.Free(); pics.Clear(); }
            try
            {
                var raw = file == Builtin.Logo ? Inside("logo.png") : File.ReadAllBytes(file); // plik na dysku nie zostaje zablokowany
                if (IsAnimated(file)) { var gif = new Gif(raw); p = new Pic { Anim = gif, Img = gif.Image }; }
                else
                {
                    var img = Image.FromStream(new MemoryStream(raw)); p = new Pic { Img = img };
                    Orient(img);
                    // duże zdjęcia zmniejszamy raz, żeby nie skalować ich co klatkę
                    double k = Math.Max(960.0 / img.Width, 960.0 / img.Height);
                    if (k < 1)
                    {
                        var small = new Bitmap((int)(img.Width * k), (int)(img.Height * k), PixelFormat.Format32bppPArgb);
                        using (var g = Graphics.FromImage(small)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(img, new Rectangle(0, 0, small.Width, small.Height)); }
                        img.Dispose(); p.Img = small;
                    }
                }
            }
            catch (Exception e) { Log.Add("Nie można otworzyć obrazu " + file + ": " + e.Message); p = null; }
            pics[file] = p;
            return p;
        }

        static void Orient(Image i)
        {
            try
            {
                if (!i.PropertyIdList.Contains(0x112)) return;
                int o = i.GetPropertyItem(0x112).Value[0];
                if (o == 3) i.RotateFlip(RotateFlipType.Rotate180FlipNone);
                else if (o == 6) i.RotateFlip(RotateFlipType.Rotate90FlipNone);
                else if (o == 8) i.RotateFlip(RotateFlipType.Rotate270FlipNone);
            }
            catch { }
        }

        string Pick(string path, int seconds)
        {
            if (path == Builtin.Logo) return path;
            if (!Directory.Exists(path)) return path;
            Dir d;
            if (!dirs.TryGetValue(path, out d) || (DateTime.UtcNow - d.Read).TotalSeconds > 60)
            {
                var ext = new[] { ".jpg", ".jpeg", ".png", ".bmp" };
                string[] f;
                try { f = Directory.GetFiles(path).Where(x => ext.Contains(Path.GetExtension(x).ToLowerInvariant())).OrderBy(x => x).ToArray(); }
                catch { f = new string[0]; }
                dirs[path] = d = new Dir { Files = f, Read = DateTime.UtcNow };
            }
            if (d.Files.Length == 0) return "";
            return d.Files[(int)((long)(DateTime.UtcNow - new DateTime(2020, 1, 1)).TotalSeconds / Math.Max(2, seconds) % d.Files.Length)];
        }

        bool Cover(Graphics g, string path, Rectangle r, int seconds)
        {
            string f = Pick(path, seconds);
            if (string.IsNullOrEmpty(f)) return false;
            var p = Load(f);
            if (p == null) return false;
            if (p.Anim != null) p.Anim.Seek((long)(DateTime.UtcNow - start).TotalMilliseconds);
            Crop(g, p.Img, r);
            return true;
        }

        static void Crop(Graphics g, Image img, Rectangle r)
        {
            float k = Math.Max((float)r.Width / img.Width, (float)r.Height / img.Height);
            float w = r.Width / k, h = r.Height / k;
            g.DrawImage(img, r, (img.Width - w) / 2, (img.Height - h) / 2, w, h, GraphicsUnit.Pixel);
        }

        // ---------- pomocnicze ----------

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            rad = Math.Min(rad, Math.Min(r.Width, r.Height) / 2);
            if (rad < .5f) { p.AddRectangle(r); return p; }
            float d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure(); return p;
        }

        /// Kształt elementu: rogi zaokrąglone albo ścięte (lewy górny i prawy dolny).
        static GraphicsPath Shape(RectangleF r, Element e)
        {
            if (!e.Cut) return Round(r, e.Radius);
            float c = Math.Min(e.Radius, Math.Min(r.Width, r.Height) * .7f); var p = new GraphicsPath(); if (c < .5f) { p.AddRectangle(r); return p; }
            p.AddPolygon(new[] { new PointF(r.X + c, r.Y), new PointF(r.Right, r.Y), new PointF(r.Right, r.Bottom - c), new PointF(r.Right - c, r.Bottom), new PointF(r.X, r.Bottom), new PointF(r.X, r.Y + c) }); return p;
        }

        void Panel(Graphics g, Element e, Color c, Color c2)
        {
            var r = (RectangleF)e.Rect;
            if (e.Style == 1) { float th = Math.Max(1, Math.Min(e.Thickness, Math.Min(e.W, e.H) / 2f)); r.Inflate(-th / 2, -th / 2); using (var p = Shape(r, e)) using (var k = Ink(e, c, e.Rect)) using (var q = new Pen(k, th)) g.DrawPath(q, p); return; }
            if (e.Style < 2) { using (var p = Shape(r, e)) using (var b = Ink(e, c, e.Rect)) g.FillPath(b, p); return; }
            if (e.Style == 4)
            {   // siatka w perspektywie; płynie w stronę patrzącego
                using (var p = Shape(r, e)) { using (var b = new SolidBrush(c2)) g.FillPath(b, p); g.SetClip(p, CombineMode.Intersect); }
                float mid = r.X + r.Width / 2, gap = Math.Max(10, r.Width / 9); bool run = e.Move == 1 && Live && Motion.Decor && !Motion.Slow; double go = 0; if (run) { double step = 100.0 / Math.Max(200, e.MoveMs); go = Math.Floor(Turn(e) / step) * step; Next(100); } // duża powierzchnia, więc 10 klatek/s
                for (int i = -14; i <= 14; i++) using (var q = new Pen(c, 1.3f)) g.DrawLine(q, mid + i * gap * .32f, r.Y, mid + i * gap * 2.4f, r.Bottom);
                for (int i = 0; i < 9; i++) { double z = (i + go) / 9; float y = r.Y + (float)(r.Height * Math.Pow(z, 2.2)); using (var q = new Pen(Col.Alpha(c, (int)(c.A * Math.Min(1, .25 + z))), (float)(.8 + z * 1.4))) g.DrawLine(q, r.X, y, r.Right, y); } return;
            }
            // wzór jako powtarzany kafelek: krawędzie kształtu zostają czyste, bez przycinania
            int w = e.Style == 3 ? 2 : (int)Math.Max(6, Math.Min(18, r.Height * .9f)), n = 2 * w;
            using (var tile = new Bitmap(n, n, PixelFormat.Format32bppPArgb))
            {
                using (var t = Graphics.FromImage(tile)) using (var b = new SolidBrush(c2))
                {
                    t.Clear(c); t.SmoothingMode = SmoothingMode.AntiAlias; t.PixelOffsetMode = PixelOffsetMode.Half;
                    if (e.Style == 3) t.FillRectangle(b, 0, w, n, w);
                    else for (int x = -n; x <= n; x += n) t.FillPolygon(b, new[] { new PointF(x + n, 0), new PointF(x + n + w, 0), new PointF(x + w, n), new PointF(x, n) });
                }
                using (var p = Shape(r, e)) using (var b = new TextureBrush(tile, WrapMode.Tile)) { float go = 0; if (e.Move == 1 && Live && Motion.Decor) { go = (float)Math.Round(Turn(e) * n * 2) / 2; Next(Math.Max(Motion.Frame, Math.Max(200, e.MoveMs) / (2 * n))); } b.TranslateTransform(r.X + (e.Style == 3 ? 0 : go), r.Y + (e.Style == 3 ? go : 0)); g.FillPath(b, p); }
            }
        }

        void Blocks(Graphics g, Element e, double k, Color on, Color off)
        {
            bool vert = e.H > e.W; float len = vert ? e.H : e.W, side = vert ? e.W : e.H, lean = e.Cut ? Math.Min(side * .5f, len / e.Segments) : 0;
            int n = Math.Max(1, Math.Min(e.Segments, (int)(len / 3))), lit = k <= .004 ? 0 : Math.Max(1, (int)Math.Round(k * n)); float gap = len / n > 7 ? 2.5f : 1.5f, w = (len - lean - gap * (n - 1)) / n;
            using (var a = new SolidBrush(on)) using (var b = new SolidBrush(off))
                for (int i = 0; i < n; i++)
                {
                    float p = i * (w + gap); var q = i < lit ? a : b; if (i < lit && (e.Grad == 1 || e.Grad == 3) && on.ToArgb() == Main(e).ToArgb()) a.Color = Along(e, n < 2 ? 0 : i / (n - 1.0));
                    if (vert) { float y = e.Y + e.H - p; g.FillPolygon(q, new[] { new PointF(e.X, y), new PointF(e.X + side, y - lean), new PointF(e.X + side, y - lean - w), new PointF(e.X, y - w) }); }
                    else g.FillPolygon(q, new[] { new PointF(e.X + p + lean, e.Y), new PointF(e.X + p + lean + w, e.Y), new PointF(e.X + p + w, e.Y + side), new PointF(e.X + p, e.Y + side) });
                }
        }

        // ---------- efekty napisów ----------

        public bool Still; // miniatury: efekt bez ruchu
        static readonly Color ShiftA = Color.FromArgb(0xFF, 0x2D, 0x55), ShiftB = Color.FromArgb(0x1F, 0xDD, 0xEE);
        void Words(Graphics g, string s, string unit, Element e, Color c)
        {
            if (string.IsNullOrEmpty(s)) return;
            if (e.Shadow > 0) { var sh = Col.Parse(e.ShadowColor); Moved(g, e.Shadow, e.Shadow, () => Typed2(e, s, () => TextIn(g, s, unit, e, sh))); }
            if (e.Outline > 0) { var o = Col.Parse(e.OutlineColor); int n = e.Outline > 2 ? 16 : 8; for (int i = 0; i < n; i++) { double a = i * Math.PI * 2 / n; Moved(g, e.Outline * (float)Math.Cos(a), e.Outline * (float)Math.Sin(a), () => Typed2(e, s, () => TextIn(g, s, unit, e, o))); } }
            if (e.Fx < 1 || e.Fx > 3) { Typed2(e, s, () => TextIn(g, s, unit, e, c)); return; }
            if (e.Fx == 1)
            {
                float d = Math.Max(1.2f, e.Size * .045f);
                for (int ring = 3; ring > 0; ring--) for (int i = 0; i < 8; i++) Moved(g, d * ring * (float)Math.Cos(i * Math.PI / 4 + ring), d * ring * (float)Math.Sin(i * Math.PI / 4 + ring), () => TextIn(g, s, unit, e, Col.Alpha(c, c.A * 16 / 255)));
                TextIn(g, s, unit, e, c); return;
            }
            float off = (float)Math.Max(1, Math.Round(e.Size * .022f));
            Action all = () => { Moved(g, -off, 0, () => TextIn(g, s, unit, e, Col.Alpha(ShiftA, c.A * 215 / 255))); Moved(g, off, 0, () => TextIn(g, s, unit, e, Col.Alpha(ShiftB, c.A * 215 / 255))); TextIn(g, s, unit, e, c); };
            if (e.Fx != 3 || Still) { all(); return; }
            var hit = Play == null ? null : Play.Find(b => b.E == e); // na ekranie tempo dyktuje łącze (ScreenLink.Glitch), w podglądzie zwykły zegar
            if (!Paced)
            {
                const int step = 160; long period = Math.Max(3, e.Seconds) * 1000L, now = Millis() + (e.Solo ? (e.X * 37 + e.Y * 101) * 13L : 0), t = now % period; int fr = (int)(t / step);
                if (fr >= Burst.Frames) { Next(period - t); hit = null; } else { Next(step - t % step); hit = new Burst(e, (int)(now / period % 100000), 16) { Frame = fr }; }
            }
            if (hit == null) { all(); return; }
            var outer = g.Save(); foreach (var b in hit.Bands) g.SetClip(b, CombineMode.Exclude); all(); g.Restore(outer);
            for (int i = 0; i < hit.Bands.Length; i++) { var st = g.Save(); g.SetClip(hit.Bands[i], CombineMode.Intersect); Moved(g, hit.Shift(i), 0, all); g.Restore(st); }
        }

        void Typed2(Element e, string s, Action a) { if (e.Fx == 4 || e.Fx == 5) Typed(e, s, a); else a(); }
        public bool Paced; public List<Burst> Play;
        /// Jedna seria zakłóceń. Wszystkie klatki ruszają te same wiersze, więc nie trzeba osobno naprawiać miejsc po poprzedniej.
        public class Burst
        {
            public const int Frames = 3; public readonly Element E; public readonly Rectangle[] Bands; public int Frame; readonly int[] dx;
            /// rows: ile wierszy pikseli łącze zdąży przesłać na jedną klatkę
            public Burst(Element e, int seed, int rows)
            {
                E = e; var r = new Random(seed * 31 + 7); int cap = Math.Max(6, (int)(Math.Min(e.Size, e.H) * .7f)), top = e.Y + (e.H - cap) / 2, half = cap / 2;
                rows = Math.Max(4, Math.Min(rows, (int)(cap * .45f))); int a = Math.Max(2, (int)(rows * (.35 + .3 * r.NextDouble()))), b = Math.Max(2, rows - a), pad = Reach(e);
                Bands = new[] { new Rectangle(e.X - pad, top + r.Next(Math.Max(1, half - a)), e.W + 2 * pad, a), new Rectangle(e.X - pad, top + half + r.Next(Math.Max(1, cap - half - b)), e.W + 2 * pad, b) };
                int d1 = Math.Max(3, (int)(e.Size * (.07 + .05 * r.NextDouble()))), d2 = Math.Max(3, (int)(e.Size * (.05 + .05 * r.NextDouble()))), z = r.Next(2) == 0 ? 1 : -1;
                dx = new[] { z * d1, -z * d2, -z * d2 / 2, z * d1, z * d1 / 3, -z * d2 / 3 };
            }
            public int Shift(int band) { return dx[Frame * 2 + band]; }
            public static int Reach(Element e) { return Math.Max(6, (int)(e.Size * .15f)); }
        }
        static void Moved(Graphics g, float dx, float dy, Action a) { g.TranslateTransform(dx, dy); try { a(); } finally { g.TranslateTransform(-dx, -dy); } }

        static float Ascent(Font f)
        { return Fonts.Ascent(f); }

        /// GDI+ w Windows zgłasza błąd, gdy dwa wątki naraz użyją tej samej czcionki lub formatu.
        public static void NeedLock() { if (!System.Threading.Monitor.IsEntered(Gdi)) Log.Add("BRAK BLOKADY " + Environment.StackTrace); }
        public static float Measure(Graphics g, string s, Font f) { NeedLock(); var p = Glyphs.Split(s, f); return p == null ? g.MeasureString(s, f, 100000, Fmt).Width : p.Sum(x => Glyphs.Width(g, x, f, Fmt)); }

        /// Tekst ustawiony na linii bazowej: liczby o różnej wielkości równo stoją obok siebie.
        internal static void Base(Graphics g, string s, Font f, Brush b, float x, float baseline)
        { var p = Glyphs.Split(s, f); if (p == null) g.DrawString(s, f, b, x, baseline - Ascent(f), Fmt); else Glyphs.Draw(g, p, f, b, x, baseline, Fmt); }

        internal static string Fit(Graphics g, string s, Font f, float w)
        {
            if (Measure(g, s, f) <= w + 1) return s;
            int lo = 0, hi = s.Length;
            while (lo < hi) { int m = (lo + hi + 1) / 2; if (Measure(g, s.Substring(0, m).TrimEnd() + "…", f) <= w) lo = m; else hi = m - 1; }
            return s.Substring(0, Glyphs.Cut(s, lo, f, false)).TrimEnd() + "…";
        }

        static List<string> Wrap(Graphics g, string s, Font f, float w, int max)
        {
            var lines = new List<string>(); string cur = "";
            var words = s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < words.Length; i++)
            {
                string next = cur == "" ? words[i] : cur + " " + words[i];
                if (cur != "" && Measure(g, next, f) > w)
                {
                    if (lines.Count == max - 1) { lines.Add(Fit(g, cur + " " + string.Join(" ", words.Skip(i).ToArray()), f, w)); return lines; }
                    lines.Add(cur); cur = words[i];
                }
                else cur = next;
            }
            if (cur != "") lines.Add(Fit(g, cur, f, w));
            return lines;
        }

        void TextIn(Graphics g, string s, string unit, Element e, Color c)
        {
            if (string.IsNullOrEmpty(s)) return;
            if (e.Card != "" && Counted(e, s)) { Flaps(g, s, unit, e, c); return; }
            var f = Fonts.Get(e.Font, e.Size);
            const float cap = .7f, lead = 1.12f;
            using (var b = Ink(e, c, e.Rect))
            {
                if (string.IsNullOrEmpty(unit))
                {
                    float size0 = e.Size;
                    Func<float, int> rowsAt = z => Math.Max(1, (int)((e.H + z * (lead - 1)) / (z * lead)));
                    int rows = rowsAt(size0); List<string> lines = null;
                    if (e.Overflow != 1)
                        // Najlepszy ruch to brak ruchu: najpierw lekko zmniejsza czcionkę, do 80%.
                        for (float k = 1; k > .79f && lines == null; k -= .05f)
                        {
                            float z = k > .99f ? e.Size : (float)Math.Floor(e.Size * k); var fz = Fonts.Get(e.Font, z); int n = rowsAt(z);
                            // zegar liczony jak dla samych zer, więc nie zmienia wielkości co minutę
                            var l = Lines(g, e.Kind == Kind.Value ? Zeros(s) : s, fz, e.W);
                            if (l.Count <= n) { f = fz; size0 = z; rows = n; lines = l.Count == 1 ? new List<string> { s } : Lines(g, s, fz, e.W); }
                        }
                    if (lines == null && e.Overflow == 2) lines = rows == 1 ? new List<string> { Fit(g, s, f, e.W) } : Wrap(g, s, f, e.W, rows);
                    if (lines == null && e.Overflow == 1)
                    {
                        float full = Measure(g, s, f);
                        if (full > e.W + 1) { Marquee(g, s, f, b, e, full, e.Y + (e.H + size0 * cap) / 2f); return; }
                        lines = new List<string> { s };
                    }
                    if (lines == null)
                    {   // mniejsza czcionka = mniej porcji do obejrzenia
                        size0 = (float)Math.Floor(e.Size * .8f); f = Fonts.Get(e.Font, size0); rows = rowsAt(size0);
                        lines = Page(Lines(g, s, f, e.W - Measure(g, "…", f)), rows, e, s);
                    }
                    float y = e.Y + (e.H - (lines.Count - 1) * size0 * lead + size0 * cap) / 2f;
                    foreach (var l in lines)
                    {
                        float w = Measure(g, l, f);
                        if (lines.Count == 1) Put(g, l, f, b, e.X + (e.W - w) * e.Align / 2f, y, e); else Base(g, Mask(l, f), f, b, e.X + (e.W - w) * e.Align / 2f, y);
                        y += size0 * lead;
                    }
                    return;
                }
                bool degree = unit == "°", clock = unit == "AM" || unit == "PM"; // zegar trzyma jedną wielkość przez całą dobę
                s = s.Replace('-', '−');
                float size = e.Size, gap, wn, wu; Font u;
                while (true)
                {
                    f = Fonts.Get(e.Font, size); u = degree ? f : Fonts.Get(e.Font, Math.Max(13, size * .46f));
                    gap = degree ? 0 : Math.Max(3, size * .09f); wn = Measure(g, clock ? "00:00" : Zeros(s), f); wu = clock ? Math.Max(Measure(g, "AM", u), Measure(g, "PM", u)) : Measure(g, unit, u);
                    if (wn + gap + wu <= e.W + 1 || size <= 12) break; // np. 100 °C zmniejsza się, zamiast wyjść poza pole
                    size = Math.Max(12, (float)Math.Floor(Math.Min(size - 1, size * e.W / (wn + gap + wu))));
                }
                wn = Measure(g, s, f); wu = Measure(g, unit, u);
                float x = e.X + (e.W - wn - gap - wu) * e.Align / 2f, bl = e.Y + (e.H + size * cap) / 2f;
                if (degree && e.Align == 1) x = e.X + (e.W - wn) / 2f; // znak stopnia nie przesuwa liczby
                Put(g, s, f, b, x, bl, e); if (typed != int.MaxValue && typed <= 0) return;
                using (var b2 = new SolidBrush(degree ? c : Col.Alpha(c, c.A * 165 / 255))) Base(g, unit, u, b2, x + wn + gap, bl);
            }
        }

        // ---------- tekst, który się nie mieści ----------

        /// Kiedy obraz tekstu zmieni się następnym razem (ms). Ekran i podgląd śpią do tej chwili.
        public int NextMs = int.MaxValue;
        public static Func<long> Millis = () => (long)(System.Diagnostics.Stopwatch.GetTimestamp() * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
        class Run { public string Text; public long Start; }
        readonly Dictionary<Element, Run> runs = new Dictionary<Element, Run>();
        long Age(Element e, string s)
        {
            Run r; if (runs.Count > 200) runs.Clear();
            if (!runs.TryGetValue(e, out r) || r.Text != s) runs[e] = r = new Run { Text = s, Start = Millis() }; // nowy utwór zaczyna od początku
            return Millis() - r.Start;
        }
        void Next(long ms) { NextMs = (int)Math.Min(NextMs, Math.Max(1, ms)); }

        /// Pokazuje kolejne wiersze porcjami. Między zmianami obraz stoi, więc łącze ekranu odpoczywa.
        List<string> Page(List<string> all, int rows, Element e, string s)
        {
            int n = all.Count; if (n <= rows) return all;
            int pages = (n + rows - 1) / rows, p = 0; long t = Age(e, s), total = 0; var dur = new long[pages + 1];
            for (int i = 0; i < pages; i++) { dur[i] = 1500 + 70 * all.Skip(Math.Min(i * rows, n - rows)).Take(rows).Sum(x => x.Length); if (dur[i] < 3000) dur[i] = 3000; total += dur[i]; }
            dur[pages] = 12000; total += dur[pages]; // po całości odpoczynek na początku tytułu, żeby nic nie migało bez przerwy
            t %= total; while (p < pages && t >= dur[p]) t -= dur[p++];
            Next(dur[p] - t); if (p == pages) p = 0;
            int from = Math.Min(p * rows, n - rows); // ostatnia porcja zawsze pełna, z wierszem powtórzonym dla kontekstu
            var l = all.Skip(from).Take(rows).ToList(); if (from + rows < n) l[rows - 1] = l[rows - 1].TrimEnd('.', ',') + "…";
            return l;
        }

        /// Klasyczne przewijanie w jednym wierszu: 3 s postoju na początku, potem stałe tempo.
        void Marquee(Graphics g, string s, Font f, Brush b, Element e, float full, float y)
        {
            float gap = f.Size * 1.6f, speed = Math.Max(30, f.Size * 1.3f); long rest = 3000, move = (long)((full + gap) / speed * 1000), t = Age(e, s) % (rest + move);
            float x = 0; if (t < rest) Next(rest - t); else { x = (float)Math.Round((t - rest) * speed / 1000); Next(50); }
            g.SetClip(e.Rect, CombineMode.Intersect); Base(g, s, f, b, e.X - x, y); if (x > 0) Base(g, s, f, b, e.X - x + full + gap, y);
        }

        /// Dzieli tekst na wiersze; słowo szersze niż pole też jest dzielone, nic nie ginie.
        static List<string> Lines(Graphics g, string s, Font f, float w)
        {
            var r = new List<string>(); string cur = "";
            foreach (var word in s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string next = cur == "" ? word : cur + " " + word;
                if (Measure(g, next, f) <= w + 1) { cur = next; continue; }
                if (cur != "") r.Add(cur); cur = word;
                while (cur.Length > 1 && Measure(g, cur, f) > w + 1)
                {
                    int k = cur.Length - 1; while (k > 1 && Measure(g, cur.Substring(0, k), f) > w + 1) k--;
                    k = Glyphs.Cut(cur, k, f, true); if (k >= cur.Length) break;
                    r.Add(cur.Substring(0, k)); cur = cur.Substring(k);
                }
            }
            if (cur != "") r.Add(cur);
            return r;
        }

        /// Odliczanie do daty z elementu.
        static string Countdown(Element e, DateTime now)
        {
            DateTime to; if (!DateTime.TryParse(e.Until, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out to)) return "–"; var t = to - now; if (t.Ticks < 0) t = TimeSpan.Zero;
            if (e.Style == 1) return Math.Ceiling(t.TotalDays).ToString("0"); if (e.Style == 2 || t.TotalDays < 1) return (int)t.TotalHours + ":" + t.Minutes.ToString("00") + ":" + t.Seconds.ToString("00"); return string.Format(L.T("{0} d {1} godz."), (int)t.TotalDays, t.Hours);
        }
        static string Zeros(string s) { return new string(s.Select(ch => char.IsDigit(ch) ? '0' : ch).ToArray()); }

        static double Part(string src, double v, DataView d)
        {
            if (double.IsNaN(v)) return 0;
            var s = Sources.Get(src);
            double max = s != null && s.Max > 0 ? s.Max : Top(d.History(src));
            return Math.Max(0, Math.Min(1, v / max));
        }

        static double Top(double[] h)
        {
            double m = 0.1;
            foreach (var x in h) if (!double.IsNaN(x) && x > m) m = x;
            return m * 1.1;
        }

        // ---------- elementy ----------

        void One(Graphics g, Element e, DataView d)
        {
            if (Live && (e.Source == "greet" || e.Source == "greet.left")) Tick(); if (Still && (e.Source == "greet" || e.Source == "greet.left")) d = Fixed;
            var r = e.Rect; var c = Main(e); var c2 = Col.Parse(e.Color2);
            switch (e.Kind)
            {
                case Kind.Text: Words(g, e.Shown, null, e, c); break;

                case Kind.Value:
                    if (e.Source == "time" && e.H12)
                    {
                        var now = d.Now;
                        Words(g, now.ToString("h:mm", System.Globalization.CultureInfo.InvariantCulture), e.Unit ? now.Hour < 12 ? "AM" : "PM" : null, e, Tone(e, double.NaN)); break;
                    }
                    if (e.Source == "countdown") { string left = Countdown(e, d.Now); Words(g, left, null, e, c); break; }
                    var v = d.Read(e.Source); if (e.Digits == 4 && !double.IsNaN(v.Num)) v = d.Read(e.Source, Glide(e, "n", d.Num(e.Source), e.DigitMs));
                    Words(g, v.Text, e.Unit && v.Text != "–" ? v.Unit : null, e, Tone(e, v.Raw));
                    break;

                case Kind.Panel:
                    Panel(g, e, c, c2); Decorate(g, e, r);
                    break;

                case Kind.Bar:
                {
                    double v1 = d.Num(e.Source), k = Glide(e, "", Part(e.Source, v1, d), e.Smooth); bool vert = e.H > e.W; float fill = (float)((vert ? e.H : e.W) * k); var lit = vert ? new RectangleF(e.X, e.Y + e.H - fill, e.W, fill) : new RectangleF(e.X, e.Y, fill, e.H);
                    if (e.Segments > 0) { Blocks(g, e, k, Tone(e, v1), c2); Decorate(g, e, lit); break; }
                    using (var p = Shape(r, e)) using (var b = new SolidBrush(c2)) g.FillPath(b, p);
                    if (fill < 1) break; var clip = g.Save();
                    using (var p = Shape(r, e))
                    {
                        g.SetClip(lit, CombineMode.Intersect);
                        using (var b = Ink(e, Tone(e, v1), r, vert)) g.FillPath(b, p); g.Restore(clip); Decorate(g, e, lit);
                    }
                    break;
                }

                case Kind.Ring: case Kind.Gauge: RingOrGauge(g, e, d); break;
                case Kind.Spectrum: Spectrum(g, e, d, c, c2); break;

                case Kind.Chart: Chart(g, e, d, c, c2); break;
                case Kind.Clock: Clock(g, e, d.Now, c, c2); break;
                case Kind.Calendar: Calendar(g, e, d.Now, c, c2); break;

                case Kind.WeatherIcon:
                {
                    int day; int.TryParse(e.Source, out day); bool night;
                    int code = d.WeatherCode(Math.Max(0, Math.Min(3, day)), out night);
                    if (code >= 0) Weather(g, r, code, night, c, c2, e.Move == 5 && Live && Motion.Decor ? Turn(e) : -1); if (e.Move == 5 && Live && Motion.Decor) Tick();
                    break;
                }

                case Kind.Cover:
                {
                    using (var p = Shape(r, e))
                    {
                        using (var b = new SolidBrush(c2)) g.FillPath(b, p);
                        g.SetClip(p);
                        var img = d.Cover;
                        if (img != null) Crop(g, img, r); else Note(g, r, c); Decorate(g, e, r);
                    }
                    break;
                }

                case Kind.Notify: Notify(g, e, d, c, c2); break;

                case Kind.Picture:
                {
                    using (var p = Shape(r, e))
                    {
                        if (e.Radius > 0) g.SetClip(p); else g.SetClip(r);
                        if (!Cover(g, e.Path, r, e.Seconds)) Scene(g, r); Decorate(g, e, r);
                    }
                    break;
                }
            }
        }

        public bool Editing; // w edytorze ukryty widget jest widoczny jako cień, żeby dało się go złapać
        void Notify(Graphics g, Element e, DataView d, Color text, Color card)
        {
            var a = d.AlertFor(e.Source); double left = Math.Max(1, e.Seconds) - (DateTime.UtcNow - a.Last).TotalSeconds; int count = a.Count; string from = a.From;
            bool visible = e.Show == 0 || (e.Show == 1 ? a.Count > 0 : left > 0);
            if (e.Show == 2 && left > 0) { Next((long)(left * 1000) + 20); count = Math.Max(1, count); }
            float dim = 1;
            if (!visible) { if (!Editing) return; dim = .35f; count = 1; from = L.T("Nadawca"); }
            else if (count == 0) dim = .5f;
            bool room = e.Sender && e.W > e.H * 1.5f, wide = room && (count > 0 || Editing); float s = Math.Min(e.W, e.H), pad = room ? s * .14f : s * .1f; Func<Color, Color> F = q => Col.Alpha(q, (int)(q.A * dim));
            var ic = room ? new RectangleF(e.X + pad, e.Y + (e.H - s) / 2 + pad, s - 2 * pad, s - 2 * pad) : new RectangleF(e.X + (e.W - s) / 2f, e.Y + (e.H - s) / 2f + pad, s - pad, s - pad);
            if (wide) using (var p = Shape(e.Rect, e)) using (var b = new SolidBrush(F(card))) g.FillPath(b, p);
            Image img = null; if (!string.IsNullOrEmpty(e.Path)) { var q = Load(e.Path); if (q != null) img = q.Img; } if (img == null) img = a.Icon;
            if (img != null)
                using (var at = new ImageAttributes())
                {
                    at.SetColorMatrix(new ColorMatrix { Matrix33 = dim }); float k = Math.Min(ic.Width / img.Width, ic.Height / img.Height), w = img.Width * k, h = img.Height * k;
                    g.DrawImage(img, Rectangle.Round(new RectangleF(ic.X + (ic.Width - w) / 2, ic.Y + (ic.Height - h) / 2, w, h)), 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, at);
                }
            else Bubble(g, ic, Alerts.Label(e.Source), F(e.Source == "slack" ? Color.FromArgb(0x2F, 0x9E, 0x7A) : e.Source == "messenger" ? Color.FromArgb(0x5B, 0x6C, 0xFF) : e.Source == "discord" ? Color.FromArgb(0x9A, 0x55, 0xC8) : Color.FromArgb(0xC9, 0x7A, 0x3A)), F(Color.White));
            if (count > 0)
            {
                string t = count > 99 ? "99+" : count.ToString(); float bh = Math.Max(13, s * .4f); var f = Fonts.Get("Barlow Bold", (float)Math.Round(bh * .74f)); float bw = Math.Max(bh, Measure(g, t, f) + bh * .5f);
                float bx = Math.Min(ic.Right + pad - bw, e.X + e.W - bw), by = Math.Max(e.Y, ic.Y - pad); var r = new RectangleF(bx, by, bw, bh);
                using (var p = Round(r, bh / 2)) using (var b = new SolidBrush(F(Col.Parse(e.WarnColor)))) g.FillPath(b, p);
                Center(g, t, f, F(Color.White), bx + bw / 2, by + bh / 2);
            }
            if (!wide) return;
            float tx = ic.Right + pad * 1.3f, tw = e.X + e.W - pad - tx, z = (float)Math.Round(e.H * .27f); var f1 = Fonts.Get("Barlow Bold", z); var f2 = Fonts.Get("Barlow", z); float my = e.Y + e.H / 2f;
            using (var b = new SolidBrush(F(text))) Base(g, Fit(g, Alerts.Label(e.Source), f1, tw), f1, b, tx, my - z * .22f);
            using (var b = new SolidBrush(F(Col.Alpha(text, text.A * 180 / 255)))) Base(g, Fit(g, from == "" ? L.T("Nowa wiadomość") : from, f2, tw), f2, b, tx, my + z * .95f);
        }
        /// Własny, neutralny znak: dymek z pierwszą literą nazwy.
        static void Bubble(Graphics g, RectangleF r, string name, Color c, Color ink)
        {
            using (var b = new SolidBrush(c)) { using (var p = Round(new RectangleF(r.X, r.Y, r.Width, r.Height * .86f), r.Width * .26f)) g.FillPath(b, p); g.FillPolygon(b, new[] { new PointF(r.X + r.Width * .22f, r.Y + r.Height * .86f), new PointF(r.X + r.Width * .5f, r.Y + r.Height * .86f), new PointF(r.X + r.Width * .22f, r.Bottom) }); }
            Center(g, name.Substring(0, 1).ToUpper(), Fonts.Get("Barlow Bold", (float)Math.Round(r.Height * .56f)), ink, r.X + r.Width / 2, r.Y + r.Height * .43f);
        }

        static void Clock(Graphics g, Element e, DateTime t, Color c, Color c2)
        {
            float s = Math.Min(e.W, e.H) / 2f, cx = e.X + e.W / 2f, cy = e.Y + e.H / 2f;
            for (int i = 0; i < 60; i++)
            {
                bool big = i % 5 == 0; if (!big && s < 60) continue;
                double a = i * Math.PI / 30;
                float r1 = s * (big ? .86f : .94f), r2 = s * .98f, sx = (float)Math.Sin(a), cs = -(float)Math.Cos(a);
                using (var p = new Pen(big ? c : c2, big ? Math.Max(1.5f, s * .025f) : 1)) g.DrawLine(p, cx + sx * r1, cy + cs * r1, cx + sx * r2, cy + cs * r2);
            }
            Hand(g, cx, cy, (t.Hour % 12 + t.Minute / 60.0) / 12, s * .5f, s * .07f, c);
            Hand(g, cx, cy, (t.Minute + t.Second / 60.0) / 60, s * .76f, s * .045f, c);
            var w = Col.Parse(e.WarnColor);
            Hand(g, cx, cy, t.Second / 60.0, s * .84f, Math.Max(1.2f, s * .016f), w);
            using (var b = new SolidBrush(w)) g.FillEllipse(b, cx - s * .045f, cy - s * .045f, s * .09f, s * .09f);
        }
        static void Hand(Graphics g, float cx, float cy, double turn, float len, float w, Color c)
        {
            double a = turn * Math.PI * 2;
            using (var p = new Pen(c, w)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawLine(p, cx - (float)Math.Sin(a) * len * .15f, cy + (float)Math.Cos(a) * len * .15f, cx + (float)Math.Sin(a) * len, cy - (float)Math.Cos(a) * len); }
        }

        static void Calendar(Graphics g, Element e, DateTime now, Color c, Color c2)
        {
            var first = new DateTime(now.Year, now.Month, 1);
            int lead = ((int)first.DayOfWeek + 6) % 7, days = DateTime.DaysInMonth(now.Year, now.Month), rows = (lead + days + 6) / 7;
            float cw = e.W / 7f, ch = e.H / (rows + 1f);
            var f = Fonts.Get(e.Font, Math.Min(e.Size, ch * .92f)); var fs = Fonts.Get(e.Font, Math.Min(e.Size * .8f, ch * .8f));
            var names = new[] { L.T("pn"), L.T("wt"), L.T("śr"), L.T("cz"), L.T("pt"), L.T("sb"), L.T("nd") };
            var mark = Col.Parse(e.WarnColor);
            for (int i = 0; i < 7; i++) Center(g, names[i], fs, c2, e.X + cw * (i + .5f), e.Y + ch * .5f);
            for (int i = 1; i <= days; i++)
            {
                int k = lead + i - 1; float x = e.X + cw * (k % 7 + .5f), y = e.Y + ch * (k / 7 + 1.5f);
                var col = k % 7 == 6 ? mark : c;
                if (i == now.Day)
                {
                    float r = Math.Min(cw, ch) * .52f;
                    using (var b = new SolidBrush(mark)) g.FillEllipse(b, x - r, y - r, r * 2, r * 2);
                    col = mark.GetBrightness() > .62f ? Color.Black : Color.White;
                }
                Center(g, i.ToString(), f, col, x, y);
            }
        }
        static void Center(Graphics g, string s, Font f, Color c, float x, float y)
        { using (var b = new SolidBrush(c)) Base(g, s, f, b, x - Measure(g, s, f) / 2, y + f.Size * .35f); }

        // ---------- rysunki ----------

        static void Weather(Graphics g, Rectangle r, int code, bool night, Color c, Color c2, double t = -1)
        {
            bool go = t >= 0; if (!go) t = 0; float s = Math.Min(r.Width, r.Height) / 100f;
            g.TranslateTransform(r.X + (r.Width - 100 * s) / 2, r.Y + (r.Height - 100 * s) / 2);
            g.ScaleTransform(s, s);
            bool clear = code <= 1, part = code == 2, fog = code == 45 || code == 48;
            bool snow = (code >= 71 && code <= 77) || code == 85 || code == 86, storm = code >= 95;
            bool rain = !snow && !storm && code >= 51;
            using (var sun = new SolidBrush(c2)) using (var cl = new SolidBrush(c)) using (var ray = new Pen(c2, 6) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                if (clear || part)
                {
                    float cx = clear ? 50 : 66, cy = clear ? 50 : 34, q = clear ? 21 : 15;
                    if (night)
                    {
                        float m = q * 1.35f;
                        using (var p = new GraphicsPath())
                        {
                            // sierp: łuk zewnętrzny i wewnętrzny
                            p.AddArc(cx - m, cy - m, m * 2, m * 2, 40, 250);
                            p.AddArc(cx - m * .28f, cy - m * 1.02f, m * 1.5f, m * 1.5f, 252, -184);
                            p.CloseFigure(); g.FillPath(sun, p);
                        }
                    }
                    else
                    {
                        g.FillEllipse(sun, cx - q, cy - q, q * 2, q * 2);
                        for (int i = 0; i < 8; i++)
                        {
                            double a = i * Math.PI / 4 + t * Math.PI / 4; float x = (float)Math.Cos(a), y = (float)Math.Sin(a);
                            g.DrawLine(ray, cx + x * q * 1.45f, cy + y * q * 1.45f, cx + x * q * 1.85f, cy + y * q * 1.85f);
                        }
                    }
                }
                if (clear) return; if (go && !storm) g.TranslateTransform((float)Math.Sin(t * Math.PI * 2) * 3, 0);
                float up = part ? 12 : rain || snow || storm || fog ? -10 : 0;
                g.FillEllipse(cl, 12, 44 + up, 34, 34); g.FillEllipse(cl, 30, 28 + up, 42, 42); g.FillEllipse(cl, 56, 42 + up, 36, 36); g.FillRectangle(cl, 29, 55 + up, 45, 23);
                if (go && (rain || snow))
                {   // krople i płatki spadają w kółko, każda kolumna trochę inaczej
                    g.SetClip(new RectangleF(0, 70 + 0, 110, 32), CombineMode.Intersect);
                    for (int i = 0; i < 3; i++) for (int k = 0; k < 2; k++)
                        {
                            float q = (float)((t * 2 + i * .37 + k * .5) % 1), y = 58 + q * 46; if (rain) g.DrawLine(ray, 40 + i * 17 - q * 18, y, 36 + i * 17 - q * 18, y + 9); else g.FillEllipse(sun, 26 + i * 19 + (float)Math.Sin((q + i * .3) * 6.28) * 3, y, 8, 8);
                        } return;
                }
                if (rain) for (int i = 0; i < 3; i++) g.DrawLine(ray, 36 + i * 17, 76, 30 + i * 17, 91);
                if (snow) for (int i = 0; i < 3; i++) g.FillEllipse(sun, 26 + i * 19, i == 1 ? 83 : 75, 9, 9);
                if (fog) for (int i = 0; i < 2; i++) g.DrawLine(ray, 20 + i * 8, 78 + i * 12, 72 + i * 8, 78 + i * 12);
                if (storm && (!go || t < .12 || t > .2 && t < .26 || t > .62)) g.FillPolygon(sun, new[] { new PointF(54, 60), new PointF(38, 82), new PointF(50, 82), new PointF(44, 99), new PointF(64, 74), new PointF(52, 74) });
            }
        }

        static void Note(Graphics g, Rectangle r, Color c)
        {
            float s = Math.Min(r.Width, r.Height) / 100f;
            var st = g.Save(); // to, co rysuje się po nutce, ma zostać na swoim miejscu
            g.TranslateTransform(r.X + r.Width / 2f - 53 * s, r.Y + r.Height / 2f - 51 * s); g.ScaleTransform(s, s);
            using (var b = new SolidBrush(Col.Alpha(c, 130))) using (var p = new GraphicsPath(FillMode.Winding)) // jeden kształt, więc miejsca styku nie prześwitują
            {
                foreach (var o in new[] { new PointF(38, 69.5f), new PointF(68, 63.5f) }) p.AddPolygon(Enumerable.Range(0, 48).Select(i => new PointF(o.X + 10 * (float)Math.Cos(i * Math.PI / 24), o.Y + 7.5f * (float)Math.Sin(i * Math.PI / 24))).ToArray());
                p.AddPolygon(new[] { new PointF(42, 31), new PointF(48, 30), new PointF(48, 70), new PointF(42, 70) }); p.AddPolygon(new[] { new PointF(72, 25), new PointF(78, 24), new PointF(78, 64), new PointF(72, 64) });
                p.AddPolygon(new[] { new PointF(42, 31), new PointF(78, 24), new PointF(78, 31), new PointF(42, 38) }); g.FillPath(b, p);
            }
            g.Restore(st);
        }

        /// Własny krajobraz, dopóki użytkownik nie wybierze zdjęcia.
        static void Scene(Graphics g, Rectangle r)
        {
            using (var b = new LinearGradientBrush(new Rectangle(r.X, r.Y - 1, r.Width, r.Height + 2), Color.FromArgb(0x23, 0x2B, 0x55), Color.FromArgb(0xF0, 0x9A, 0x7A), 90f)) g.FillRectangle(b, r);
            Func<float, float, PointF> P = (x, y) => new PointF(r.X + x * r.Width, r.Y + y * r.Height);
            float q = Math.Min(r.Width, r.Height) * .16f; var o = P(.68f, .5f);
            using (var b = new SolidBrush(Color.FromArgb(0xFF, 0xE3, 0xB8))) g.FillEllipse(b, o.X - q / 2, o.Y - q / 2, q, q);
            Action<int, float[]> hill = (rgb, h) =>
            {
                var pts = h.Select((y, i) => P(i / (h.Length - 1f), y)).ToList(); pts.Add(P(1, 1)); pts.Add(P(0, 1));
                using (var b = new SolidBrush(Color.FromArgb(255, Color.FromArgb(rgb)))) g.FillPolygon(b, pts.ToArray());
            };
            hill(0x7A5676, new[] { .68f, .55f, .64f, .5f, .62f, .57f, .7f });
            hill(0x4A3B62, new[] { .75f, .7f, .76f, .66f, .74f, .78f, .69f, .73f });
            hill(0x231F3D, new[] { .86f, .82f, .88f, .85f, .79f, .86f, .9f, .84f });
        }
    }
}
