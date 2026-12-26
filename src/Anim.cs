using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;

namespace Auxel
{
    /// Siła animacji wspólna dla całego programu.
    public static class Motion
    {
        public static volatile int Level = 2, Fps = 20; public static volatile bool Saving, Slow; // Saving: trwa gra; Slow: fabryczny program ekranu, dużo wolniejszy
        public static bool On { get { return Level > 0; } }
        /// Ozdobny ruch, który nic nie mówi o komputerze. Przy oszczędzaniu stoi.
        public static bool Decor { get { return Level == 2 && !Saving; } }
        public static int Frame { get { int f = Saving ? Math.Min(6, Fps) : Level == 1 ? Math.Min(10, Fps) : Fps; return 1000 / Math.Max(1, f); } }
    }

    public partial class Renderer
    {
        // ---------- czas ----------

        bool Live { get { return Motion.On && !Still; } }
        /// Miniatury: powitanie w środku drogi.
        class Half : DemoData { public override double Num(string id) { return id == "greet" || id == "greet.left" ? 60 : base.Num(id); } }
        static readonly DataView Fixed = new Half();
        void Tick() { Next(Motion.Frame); }
        static double Out(double p) { p = Math.Max(0, Math.Min(1, p)); return 1 - Math.Pow(1 - p, 3); }

        class Flow { public double Now; public long At; }
        readonly Dictionary<string, Flow> flows = new Dictionary<string, Flow>(); readonly Dictionary<Element, int> ids = new Dictionary<Element, int>(); int lastIdent;
        string Key(Element e, string what) { int i; if (ids.Count > 400) { ids.Clear(); flows.Clear(); } if (!ids.TryGetValue(e, out i)) ids[e] = i = ++lastIdent; return i + what; }
        /// Wartość goniąca cel. Cel może uciekać w każdej klatce (np. postęp utworu), dlatego ruch nie ma początku ani końca, tylko zbliża się o część odległości.
        double Glide(Element e, string what, double target, int ms)
        {
            if (!Live || ms < 20 || double.IsNaN(target)) return target; string k = Key(e, what); Flow f; long now = Millis();
            if (!flows.TryGetValue(k, out f) || double.IsNaN(f.Now)) flows[k] = f = new Flow { Now = entering ? 0 : target, At = now }; double dt = now - f.At; f.At = now;
            f.Now += (target - f.Now) * (1 - Math.Exp(-Math.Min(dt, 100) * 5 / ms)); if (Math.Abs(target - f.Now) <= .003 * Math.Max(1, Math.Abs(target))) return f.Now = target; Tick(); return f.Now;
        }

        // ---------- wejście motywu ----------

        long enterAt; bool entering, held; readonly Dictionary<Element, int> turns = new Dictionary<Element, int>();
        /// Nowy motyw: najpierw samo tło, elementy czekają, aż Go ruszy z wejściem.
        public void Hold(Theme t) { held = Live && Enters(t); if (!held) entering = false; else { runs.Clear(); typing.Clear(); } }
        public void Go(Theme t) { if (!held) return; held = false; Play2(t); }
        public void Play2(Theme t)
        {
            if (!Live || !Enters(t)) { entering = false; return; } entering = true; enterAt = Millis(); turns.Clear(); flows.Clear(); typing.Clear();
            var l = t.Items.ToList(); if (t.EnterOrder == 1) l = l.OrderBy(x => x.Y / 12).ThenBy(x => x.X).ToList(); else if (t.EnterOrder == 2) l = l.OrderBy(x => x.X / 12).ThenBy(x => x.Y).ToList();
            // grupa wchodzi razem
            int n = -1; var g = new Dictionary<int, int>(); foreach (var e in l) { int k; if (e.Group != 0 && g.TryGetValue(e.Group, out k)) turns[e] = k; else { turns[e] = ++n; if (e.Group != 0) g[e.Group] = n; } }
        }
        static bool Enters(Theme t) { return t.Items.Any(e => Way(t, e) > 0); }
        static int Way(Theme t, Element e) { return e.Enter < 0 ? t.Enter : e.Enter; }

        /// Jak pokazać element w tej chwili: krycie, przesunięcie, skala i odsłonięta część.
        struct Look { public double Alpha, Scale, Part; public float X, Y; }
        Look Now(Theme t, Element e, DataView d)
        {
            var k = new Look { Alpha = e.Opacity / 100.0, Scale = 1, Part = 1 }; int way = Way(t, e);
            if (held) { if (way > 0) k.Alpha = 0; return k; }
            if (entering && way > 0)
            {
                int n; turns.TryGetValue(e, out n); double p = (Millis() - enterAt - n * t.EnterGap - e.EnterDelay) / (double)Math.Max(50, t.EnterMs);
                if (p < 1)
                {
                    Tick(); if (p <= 0) { k.Alpha = 0; return k; } double q = Out(p); k.Alpha *= way == 7 ? 1 : Math.Min(1, p * 1.8); float r = (float)(1 - q), far = 70;
                    if (way == 2) k.X = -far * r; else if (way == 3) k.X = far * r; else if (way == 4) k.Y = far * r; else if (way == 5) k.Y = -far * r; else if (way == 6) k.Scale = .6 + .4 * q; else if (way == 7) k.Part = q;
                }
            }
            if (Live && e.WarnFx > 0 && e.WarnFx < 3 && Alarm(e, d))
            {
                int ms = Math.Max(200, e.WarnMs); double w = Millis() % ms / (double)ms;
                if (e.WarnFx == 1) { Tick(); k.Alpha *= .35 + .65 * (.5 + .5 * Math.Cos(w * Math.PI * 2)); } else { Next((long)((w < .5 ? .5 - w : 1 - w) * ms) + 1); if (w >= .5) k.Alpha *= .12; }
            }
            if (e.Move == 4 && Live && Motion.Decor) { Tick(); k.Alpha *= 1 - Math.Min(95, e.MoveSize) / 100.0 * (.5 - .5 * Math.Cos(Turn(e) * Math.PI * 2)); }
            return k;
        }
        static bool Alarm(Element e, DataView d) { if (e.Warn <= 0 || e.Kind != Kind.Value && e.Kind != Kind.Bar && e.Kind != Kind.Ring && e.Kind != Kind.Gauge && e.Kind != Kind.Chart) return false; var s = Sources.Get(e.Source); if (s == null || !s.IsNumber) return false; double v = d.Num(e.Source); return !double.IsNaN(v) && v >= e.Warn; }
        /// Położenie w cyklu ruchu ozdoby, 0..1. Bez ozdobnego ruchu stoi w miejscu.
        double Turn(Element e) { if (!Live || !Motion.Decor) return 0; long ms = Math.Max(200, e.MoveMs); double p = Millis() % ms / (double)ms; return e.MoveBack ? 1 - p : p; }

        /// Warunek widoczności.
        public static bool Shown(Element e, DataView d)
        {
            switch (e.Cond)
            {
                case 1: { double v = d.Num(e.CondSource); return !double.IsNaN(v) && v >= e.CondValue; }
                case 2: { double v = d.Num(e.CondSource); return !double.IsNaN(v) && v < e.CondValue; }
                case 3: return d.Playing; case 4: return !d.Playing; case 5: return d.Gaming; case 6: return !d.Gaming; default: return true;
            }
        }

        void Element1(Graphics g, Theme t, Element e, DataView d)
        {
            var k = Now(t, e, d); if (e.Hidden || !Shown(e, d)) { if (!Editing) return; k.Alpha *= .3; }
            if (k.Alpha <= 0) return; if (entering) entering = Millis() - enterAt < t.EnterMs + t.EnterGap * (long)t.Items.Count + t.Items.Max(x => x.EnterDelay) + 200;
            if (k.Alpha >= .999 && k.Scale == 1 && k.Part >= 1 && k.X == 0 && k.Y == 0) One(g, e, d); else Layered(g, t, e, d, k);
        }

        Bitmap layer;
        /// Element rysowany osobno i nakładany z kryciem jako całość, więc nakładające się części nie prześwitują.
        void Layered(Graphics g, Theme t, Element e, DataView d, Look k)
        {
            if (layer == null || layer.Width != t.Width || layer.Height != t.Height) { if (layer != null) layer.Dispose(); layer = new Bitmap(t.Width, t.Height, PixelFormat.Format32bppPArgb); }
            int m = 8 + e.Shadow + e.Outline + (e.Move == 2 ? 6 : 0); var r = e.Rect; r.Inflate(m, m + e.Size / 2); r.Intersect(new Rectangle(0, 0, t.Width, t.Height)); if (r.Width < 1 || r.Height < 1) return;
            using (var l = Graphics.FromImage(layer))
            {
                l.CompositingMode = CompositingMode.SourceCopy; using (var b = new SolidBrush(Color.Transparent)) l.FillRectangle(b, r); l.CompositingMode = CompositingMode.SourceOver;
                l.SmoothingMode = SmoothingMode.AntiAlias; l.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias; l.InterpolationMode = InterpolationMode.HighQualityBicubic; l.PixelOffsetMode = PixelOffsetMode.Half;
                One(l, e, d);
            }
            using (var a = new ImageAttributes())
            {
                a.SetColorMatrix(new ColorMatrix { Matrix33 = (float)Math.Min(1, k.Alpha) }); var q = r;
                if (k.Part < 1) { q.Width = Math.Max(1, (int)(r.Width * k.Part)); r.Width = q.Width; }
                q.Offset((int)Math.Round(k.X), (int)Math.Round(k.Y));
                if (k.Scale != 1) { int w = Math.Max(1, (int)(q.Width * k.Scale)), h = Math.Max(1, (int)(q.Height * k.Scale)); q = new Rectangle(q.X + (q.Width - w) / 2, q.Y + (q.Height - h) / 2, w, h); g.InterpolationMode = InterpolationMode.Bilinear; } else g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.DrawImage(layer, q, r.X, r.Y, r.Width, r.Height, GraphicsUnit.Pixel, a);
            }
        }

        // ---------- kolory ----------

        int coverVer = -1; Image coverOf; Color[] coverPal;
        /// Trzy kolory z okładki: główny, drugi i ciemny na tło. null, gdy okładki nie ma.
        Color[] FromCover(DataView d)
        {
            var img = d.Cover; if (img == null) return null; if (coverVer == d.CoverVersion && coverOf == img) return coverPal; coverVer = d.CoverVersion; coverOf = img;
            var sum = new double[12]; var mean = new double[12, 3]; double gray = 0; const int N = 24;
            using (var b = new Bitmap(N, N, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.DrawImage(img, new Rectangle(0, 0, N, N)); }
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                    { var c = b.GetPixel(x, y); double v = Math.Max(c.R, Math.Max(c.G, c.B)) / 255.0, s = v == 0 ? 0 : 1 - Math.Min(c.R, Math.Min(c.G, c.B)) / 255.0 / v, w = s * v; gray += v; if (w < .12) continue; int h = (int)(c.GetHue() / 30) % 12; w *= w; sum[h] += w; mean[h, 0] += c.R * w; mean[h, 1] += c.G * w; mean[h, 2] += c.B * w; }
            }
            int one = Array.IndexOf(sum, sum.Max()), two = -1; for (int i = 0; i < 12; i++) { int gap = Math.Abs(i - one); gap = Math.Min(gap, 12 - gap); if (gap > 1 && sum[i] > sum[one] * .06 && (two < 0 || sum[i] > sum[two])) two = i; }
            Func<int, Color> C = i => Color.FromArgb((int)(mean[i, 0] / sum[i]), (int)(mean[i, 1] / sum[i]), (int)(mean[i, 2] / sum[i]));
            Color a = sum[one] < .5 ? Color.FromArgb(0xD8, 0xDC, 0xE2) : Bright(C(one)), z = two < 0 ? Col.Mix(a, Color.White, .55) : Bright(C(two));
            return coverPal = new[] { a, z, Col.Mix(Color.Black, a, .16) };
        }
        /// Rozjaśnia do poziomu czytelnego na ciemnym tle.
        static Color Bright(Color c) { double m = Math.Max(1, (int)Math.Max(c.R, Math.Max(c.G, c.B))), k = Math.Max(1, 225 / m); var q = Color.FromArgb((int)Math.Min(255, c.R * k), (int)Math.Min(255, c.G * k), (int)Math.Min(255, c.B * k)); double l = q.R * .3 + q.G * .59 + q.B * .11; return l < 105 ? Col.Mix(q, Color.White, (105 - l) / 200) : q; }

        DataView seen;
        Color Main(Element e) { var c = Col.Parse(e.Color); if (e.CoverTint < 1 || seen == null) return c; var p = FromCover(seen); return p == null ? c : Color.FromArgb(c.A, p[Math.Min(3, e.CoverTint) - 1]); }
        Color Tone(Element e, double v)
        {
            if (e.Warn > 0 && !double.IsNaN(v) && v >= e.Warn)
            {
                if (e.WarnFx == 3 && Live) { int ms = Math.Max(200, e.WarnMs); long w = Millis() % ms; Next((w < ms / 2 ? ms / 2 - w : ms - w) + 1); if (w >= ms / 2) return Main(e); }
                return Col.Parse(e.WarnColor);
            }
            if (e.Grad == 2 && !double.IsNaN(v)) { var s = Sources.Get(e.Source); double m = s != null && s.Max > 0 ? s.Max : seen == null ? 100 : Top(seen.History(e.Source)); return Along(e, Math.Max(0, Math.Min(1, v / m))); }
            return Main(e);
        }
        Color Along(Element e, double k)
        {
            var a = Main(e); var z = Col.Parse(e.Color3); if (string.IsNullOrEmpty(e.Color4)) return Col.Mix(a, z, k);
            var m = Col.Parse(e.Color4); return k < .5 ? Col.Mix(a, m, k * 2) : Col.Mix(m, z, k * 2 - 1);
        }
        /// Pędzel z przejściem kolorów, o ile element je ma i nie trwa ostrzeżenie (wtedy kolor jest inny niż główny).
        Brush Ink(Element e, Color c, RectangleF r, bool up = false)
        {
            if (e.Grad != 1 && e.Grad != 3 || c.ToArgb() != Main(e).ToArgb() || r.Width < 1 || r.Height < 1) return new SolidBrush(c);
            r.Inflate(1, 1); var b = new LinearGradientBrush(r, c, Col.Parse(e.Color3), e.Grad == 3 || up ? up ? 270f : 90f : 0f);
            if (!string.IsNullOrEmpty(e.Color4)) b.InterpolationColors = new ColorBlend { Colors = new[] { c, Col.Parse(e.Color4), Col.Parse(e.Color3) }, Positions = new[] { 0f, .5f, 1f } }; return b;
        }

        // ---------- ruch ozdób ----------

        /// Światło i błysk rysowane na gotowym elemencie. area: część, po której błysk może iść (np. wypełnienie paska).
        void Decorate(Graphics g, Element e, RectangleF area)
        {
            if (e.Move != 2 && e.Move != 3 || !Live || !Motion.Decor) return; var c = Col.Parse(e.MoveColor); double p = Turn(e);
            if (e.Move == 3)
            {
                double run = .45; if (e.MoveBack) p = 1 - p; if (p > run) { Next((long)((1 - p) * Math.Max(200, e.MoveMs)) + 1); return; } Tick(); p /= run; if (e.MoveBack) p = 1 - p;
                if (area.Width < 2 || area.Height < 2) return; float w = Math.Max(8, e.W * Math.Max(5, Math.Min(100, e.MoveSize)) / 100f), lean = Math.Min(e.H * .5f, 60), x = (float)(e.X - w - lean + (e.W + w + lean) * p); var st = g.Save();
                using (var s = Shape(e.Rect, e)) g.SetClip(s, CombineMode.Intersect); g.SetClip(area, CombineMode.Intersect); g.TranslateTransform(x, e.Y);
                using (var m = new Matrix(1, 0, -lean / Math.Max(1, e.H), 1, lean, 0)) g.MultiplyTransform(m);
                using (var b = new LinearGradientBrush(new RectangleF(-1, -1, w + 2, e.H + 2), Color.Transparent, Color.Transparent, 0f))
                { b.InterpolationColors = new ColorBlend { Colors = new[] { Col.Alpha(c, 0), Col.Alpha(c, c.A * 150 / 255), Col.Alpha(c, 0) }, Positions = new[] { 0f, .5f, 1f } }; g.FillRectangle(b, 0, 0, w, e.H); }
                g.Restore(st); return;
            }
            Tick(); float th = e.Kind == Kind.Panel && e.Style == 1 ? Math.Max(2, e.Thickness) : 2.5f; var r = (RectangleF)e.Rect; r.Inflate(-th / 2, -th / 2); if (r.Width < 2 || r.Height < 2) return;
            PointF[] pts; using (var s = Shape(r, e)) { s.Flatten(null, .4f); pts = s.PathPoints; } int n = pts.Length; var at = new float[n + 1];
            for (int i = 0; i < n; i++) { var a = pts[i]; var b = pts[(i + 1) % n]; at[i + 1] = at[i] + (float)Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)); }
            float all = at[n], len = all * Math.Max(5, Math.Min(100, e.MoveSize)) / 100f; const int parts = 14; if (all < 4) return;
            Func<float, PointF> P = q => { q = (q % all + all) % all; int i = Array.BinarySearch(at, q); if (i < 0) i = ~i - 1; i = Math.Min(n - 1, i); float d = at[i + 1] - at[i], k = d < .001f ? 0 : (q - at[i]) / d; var a = pts[i]; var b = pts[(i + 1) % n]; return new PointF(a.X + (b.X - a.X) * k, a.Y + (b.Y - a.Y) * k); };
            for (int i = 0; i < parts; i++)
            {
                float f = (float)(p * all), s0 = len * i / parts, s1 = len * (i + 1) / parts + .6f; int al = (int)(c.A * Math.Pow(1 - i / (double)parts, 1.6)); var l = new List<PointF>();
                for (float q = s0; q < s1; q += 3) l.Add(P(e.MoveBack ? f + q : f - q)); l.Add(P(e.MoveBack ? f + s1 : f - s1));
                using (var pen = new Pen(Col.Alpha(c, al), th) { StartCap = i == 0 ? LineCap.Round : LineCap.Flat, LineJoin = LineJoin.Round }) g.DrawLines(pen, l.ToArray());
            }
        }

        // ---------- pisanie, odszyfrowanie i zmiana cyfr ----------

        readonly Dictionary<Element, Run> typing = new Dictionary<Element, Run>(); int typed = int.MaxValue; bool scramble;
        void Typed(Element e, string s, Action draw)
        {
            if (!Live) { draw(); return; } var src = e.Kind == Kind.Value ? Sources.Get(e.Source) : null; string key = src != null && (src.IsNumber || e.Source == "seconds" || e.Source == "music.time" || e.Source == "countdown") ? "" : s; // liczba nie pisze się od nowa co sekundę
            Run r; if (typing.Count > 200) typing.Clear(); long now = Millis(); if (!typing.TryGetValue(e, out r) || r.Text != key) typing[e] = r = new Run { Text = key, Start = now };
            int ms = Math.Max(10, e.FxMs); long run = (long)ms * s.Length, t = now - r.Start; if (e.Repeat > 0) { long all = run + e.Repeat * 1000L; t %= all; if (t >= run) Next(all - t); }
            if (t >= run) { draw(); return; } typed = (int)(t / ms); scramble = e.Fx == 5; Next(Math.Max(Motion.Frame, Math.Min(ms, 80)));
            try { draw(); } finally { typed = int.MaxValue; }
        }
        const string Abc = "ABCDEFGHJKLMNPRSTUVWXYZ0123456789#%&/<>";
        string Mask(string l, Font f)
        {
            if (typed == int.MaxValue) return l; int n = Math.Min(l.Length, typed); typed -= n; if (n < l.Length) n = Glyphs.Cut(l, n, f, false); if (n >= l.Length) return l; if (!scramble) return l.Substring(0, n);
            long beat = Millis() / 70; var c = l.ToCharArray(); for (int i = n; i < c.Length; i++) { if (!char.IsLetterOrDigit(c[i])) continue; int k = (int)((beat * 31 + i * 17 + beat * i) % 997); c[i] = c[i] > 0x2E80 ? l[k % l.Length] : char.IsDigit(c[i]) ? (char)('0' + k % 10) : Abc[k % Abc.Length]; } return new string(c);
        }

        class Dial { public string Cur, Old; public long At; }
        readonly Dictionary<Element, Dial> dials = new Dictionary<Element, Dial>();
        Dial Wheel(Element e, string s) { Dial k; if (dials.Count > 200) dials.Clear(); if (!dials.TryGetValue(e, out k)) dials[e] = k = new Dial { Cur = s, Old = s, At = long.MinValue / 2 }; if (k.Cur != s) { k.Old = k.Cur; k.Cur = s; k.At = Millis(); } return k; }
        static bool Counted(Element e, string s) { return e.Kind == Kind.Value && s.Length <= 12 && s.Any(char.IsDigit); }

        /// Napis na linii bazowej, w razie potrzeby z ruchem cyfr. Porównuje znaki od prawej, więc 99 → 100 przewija tylko to, co trzeba.
        void Put(Graphics g, string s, Font f, Brush b, float x, float bl, Element e)
        {
            if (typed != int.MaxValue) { Base(g, Mask(s, f), f, b, x, bl); return; }
            if (e.Digits < 1 || e.Digits > 3 || !Counted(e, s) || !Live) { Base(g, s, f, b, x, bl); return; }
            var k = Wheel(e, s); double p = (Millis() - k.At) / (double)Math.Max(50, e.DigitMs); if (p >= 1) { Base(g, s, f, b, x, bl); return; } Tick();
            for (int i = 0; i < s.Length; i++)
            {
                int j = k.Old.Length - (s.Length - i); string now = s.Substring(i, 1), old = j >= 0 && j < k.Old.Length ? k.Old.Substring(j, 1) : ""; float cx = x + (i == 0 ? 0 : Measure(g, s.Substring(0, i), f)), w = Measure(g, now, f);
                if (now == old) { Base(g, now, f, b, cx, bl); continue; }
                Cell(g, new RectangleF(cx - 1, bl - f.Size * .86f, w + 2, f.Size * 1.02f), old, now, p, e.Digits, (q, part) => { if (q == "") return; Base(g, q, f, b, cx + (w - Measure(g, q, f)) / 2, bl); });
            }
        }
        /// Jedna cyfra w trakcie zmiany.
        void Cell(Graphics g, RectangleF r, string old, string now, double p, int how, Action<string, int> face)
        {
            var st = g.Save(); g.SetClip(r, CombineMode.Intersect); float mid = r.Y + r.Height / 2;
            if (how == 1) { float q = (float)Out(p) * r.Height; Moved(g, 0, -q, () => face(old, 0)); Moved(g, 0, r.Height - q, () => face(now, 0)); }
            else if (how == 3) face(p < .5 ? old : now, 0);
            else
            {
                var top = new RectangleF(r.X, r.Y, r.Width, r.Height / 2); var low = new RectangleF(r.X, mid, r.Width, r.Height / 2);
                Action<RectangleF, string, float> half = (c, q, k) => { var s2 = g.Save(); g.TranslateTransform(0, mid); g.ScaleTransform(1, Math.Max(.02f, k)); g.TranslateTransform(0, -mid); g.SetClip(c, CombineMode.Intersect); face(q, 1); g.Restore(s2); };
                half(top, now, 1); half(low, old, 1); if (p < .5) half(top, old, (float)(1 - p * 2)); else half(low, now, (float)(p * 2 - 1));
            }
            g.Restore(st);
        }

        /// Cyfry na płytkach, jak na dworcowej tablicy.
        void Flaps(Graphics g, string s, string unit, Element e, Color c)
        {
            var card = Col.Parse(e.Card); float z = e.Size, cw, sw, gap, wu, all; Font f, u; unit = unit ?? "";
            while (true)
            {
                f = Fonts.Get(e.Font, z); u = Fonts.Get(e.Font, Math.Max(12, z * .42f)); cw = Measure(g, "0", f) + z * .3f; sw = z * .34f; gap = Math.Max(2, z * .07f); wu = unit == "" ? 0 : Measure(g, unit, u) + gap * 2;
                all = wu - gap; foreach (char q in s) all += (char.IsLetterOrDigit(q) ? cw : sw) + gap; if (all <= e.W + 1 || z <= 10) break; z = Math.Max(10, (float)Math.Floor(Math.Min(z - 1, z * e.W / all)));
            }
            float h = z * 1.16f, x = e.X + (e.W - all) * e.Align / 2f, y = e.Y + (e.H - h) / 2f, bl = y + h / 2 + z * .35f; var k = Wheel(e, s); double p = Live && e.Digits > 0 && e.Digits < 4 ? (Millis() - k.At) / (double)Math.Max(50, e.DigitMs) : 1; if (p < 1) Tick();
            using (var ink = Ink(e, c, e.Rect)) using (var cb = new SolidBrush(card)) using (var seam = new Pen(Color.FromArgb(card.GetBrightness() > .5 ? 60 : 130, 0, 0, 0), Math.Max(1, z * .025f)))
            {
                for (int i = 0; i < s.Length; i++)
                {
                    string now = s.Substring(i, 1); bool tile = char.IsLetterOrDigit(s[i]); float w = tile ? cw : sw, cx = x; x += w + gap; if (!tile) { Base(g, now, f, ink, cx + (w - Measure(g, now, f)) / 2, bl); continue; }
                    int j = k.Old.Length - (s.Length - i); string old = j >= 0 && j < k.Old.Length && char.IsLetterOrDigit(k.Old[j]) ? k.Old.Substring(j, 1) : ""; var r = new RectangleF(cx, y, w, h);
                    Action plate = () => { using (var q = Round(r, Math.Max(e.Radius, 0))) g.FillPath(cb, q); }; Action<string, int> face = (q, part) => { if (part == 1) plate(); if (q != "") Base(g, q, f, ink, cx + (w - Measure(g, q, f)) / 2, bl); };
                    plate(); if (p < 1 && now != old) Cell(g, r, old, now, p, e.Digits, face); else face(now, 0); g.DrawLine(seam, cx, y + h / 2, cx + w, y + h / 2);
                }
                if (unit != "") using (var b2 = new SolidBrush(Col.Alpha(c, c.A * 190 / 255))) Base(g, unit, u, b2, x + gap, bl);
            }
        }

        // ---------- pierścień i zegar ze wskazówką ----------

        void Arc(Graphics g, Element e, double k, Color tone, RectangleF q, float from, float sweep, float th)
        {
            var flat = sweep >= 360 ? LineCap.Flat : LineCap.Round; if (e.Segments > 0)
            {
                int n = e.Segments, lit = k <= .004 ? 0 : Math.Max(1, (int)Math.Round(k * n)); float gap = Math.Min(sweep / n * .35f, 4), one = (sweep - gap * (n - (sweep >= 360 ? 0 : 1))) / n; bool grad = (e.Grad == 1 || e.Grad == 3) && tone.ToArgb() == Main(e).ToArgb();
                for (int i = 0; i < n; i++) using (var p = new Pen(i < lit ? grad ? Along(e, n < 2 ? 0 : i / (n - 1.0)) : tone : Col.Parse(e.Color2), th)) g.DrawArc(p, q, from + i * (one + gap), one); return;
            }
            using (var p = new Pen(Col.Parse(e.Color2), th)) { p.StartCap = p.EndCap = flat; g.DrawArc(p, q, from, sweep); } if (k <= .004) return;
            if ((e.Grad == 1 || e.Grad == 3) && tone.ToArgb() == Main(e).ToArgb())
            {   // przejście wzdłuż łuku: krótkie odcinki, bo GDI+ nie ma takiego pędzla
                int n = Math.Max(2, (int)(sweep * k / 4)); float one = (float)(sweep * k / n);
                for (int i = n - 1; i >= 0; i--) using (var p = new Pen(Along(e, k * (i + .5) / n), th)) { if (i == 0) p.StartCap = LineCap.Round; if (i == n - 1) p.EndCap = LineCap.Round; g.DrawArc(p, q, from + i * one, one + (i == n - 1 ? 0 : .8f)); } return;
            }
            using (var p = new Pen(tone, th)) { p.StartCap = p.EndCap = flat; g.DrawArc(p, q, from, (float)(sweep * k)); }
        }
        void RingOrGauge(Graphics g, Element e, DataView d)
        {
            bool gauge = e.Kind == Kind.Gauge; double v = d.Num(e.Source), k = Glide(e, "", Part(e.Source, v, d), e.Smooth); float sweep = Math.Max(30, Math.Min(360, e.Sweep > 0 ? e.Sweep : gauge ? 180 : 270)), from = 270 - sweep / 2; var tone = Tone(e, v);
            // największe koło, którego widoczny wycinek mieści się w ramce
            double half = Math.Min(180, sweep / 2) * Math.PI / 180, down = Math.Max(0, -Math.Cos(half)), wide = half >= Math.PI / 2 ? 1 : Math.Sin(half); float th = e.Thickness, R;
            if (!gauge && e.Sweep == 0) { th = Math.Min(th, Math.Min(e.W, e.H) / 2f - 1); R = (Math.Min(e.W, e.H) - th - 1) / 2; down = 1; }
            else { float room = gauge && e.Style != 2 ? Math.Max(3, th * .5f) : th / 2; R = (float)Math.Min((e.W - th - 1) / 2 / wide, (e.H - th / 2 - 1 - (down > 0 ? th / 2 : room)) / (1 + down)); th = Math.Min(th, R); }
            if (R < 2 || th < .5f) return; float cx = e.X + e.W / 2f, cy = e.Y + (e.H - (float)((1 + down) * R + (gauge || e.Sweep > 0 ? th / 2 + (down > 0 ? th / 2 : Math.Max(3, th / 2)) : th))) / 2 + th / 2 + R; if (!gauge && e.Sweep == 0) cy = e.Y + e.H / 2f;
            var q = new RectangleF(cx - R, cy - R, 2 * R, 2 * R);
            if (!gauge || e.Style != 1) Arc(g, e, k, tone, q, from, sweep, th);
            else using (var p = new Pen(Col.Parse(e.Color2), 2)) for (int i = 0, n = Math.Max(2, e.Segments > 0 ? e.Segments : 10); i <= n; i++) { double a = (from + sweep * i / n) * Math.PI / 180; float r1 = R - th * (i % 5 == 0 ? 1 : .55f), r2 = R; p.Color = i / (double)n <= k ? e.Grad == 1 || e.Grad == 3 ? Along(e, i / (double)n) : tone : Col.Parse(e.Color2); g.DrawLine(p, cx + (float)Math.Cos(a) * r1, cy + (float)Math.Sin(a) * r1, cx + (float)Math.Cos(a) * r2, cy + (float)Math.Sin(a) * r2); }
            if (!gauge || e.Style == 2) return;
            double t = (from + sweep * k) * Math.PI / 180; float len = R - th * .5f - 3, w = Math.Max(2.5f, R * .055f); if (e.Style == 1) len = R - th * 1.1f; float dx = (float)Math.Cos(t), dy = (float)Math.Sin(t);
            using (var b = new SolidBrush(Col.Parse(e.Needle))) { g.FillPolygon(b, new[] { new PointF(cx - dy * w, cy + dx * w), new PointF(cx + dx * len, cy + dy * len), new PointF(cx + dy * w, cy - dx * w) }); g.FillEllipse(b, cx - w * 1.7f, cy - w * 1.7f, w * 3.4f, w * 3.4f); }
        }

        // ---------- wykres ----------

        void Chart(Graphics g, Element e, DataView d, Color c, Color c2)
        {
            using (var p = new Pen(c2, 1)) if (c2.A > 0) for (int i = 0; i <= 2; i++) { float y = e.Y + .5f + (e.H - 1) * i / 2f; g.DrawLine(p, e.X, y, e.X + e.W, y); }
            var many = new[] { e.Source, e.Source2, e.Source3 }.Where(x => !string.IsNullOrEmpty(x)).ToList(); var set = many.Select(d.History).ToList();
            // linie z tą samą jednostką bez stałego maksimum (np. pobieranie i wysyłanie) mają wspólną skalę
            double free = .1; for (int i = 0; i < many.Count; i++) { var s = Sources.Get(many[i]); if (s == null || s.Max <= 0) free = Math.Max(free, Top(set[i])); }
            float slide = 0; if (e.Scroll && Live && Motion.Decor && !Motion.Slow) { double age = d.HistoryAge; if (age < 1) { slide = (float)(1 - age); Next(Math.Max(100, Motion.Frame)); } }
            var st = g.Save(); if (slide > 0) g.SetClip(e.Rect, CombineMode.Intersect);
            for (int i = many.Count - 1; i >= 0; i--)
            {
                var s = Sources.Get(many[i]); var h = set[i]; int n = Math.Max(5, Math.Min(h.Length, e.Span)); h = h.Skip(h.Length - n).ToArray(); double top = s != null && s.Max > 0 ? s.Max : free; var ink = i == 0 ? Tone(e, h[n - 1]) : Col.Parse(i == 1 && many.Count > 1 && e.Source2 != "" ? e.Line2 : e.Line3);
                float step = e.W / (float)(n - 1); Func<double, float> Y = v => e.Y + 1.5f + (float)((1 - Math.Max(0, Math.Min(1, v / top))) * (e.H - 3));
                if (e.Style == 2)
                {
                    float w = e.W / (float)n, gap = w > 4 ? 1.5f : w > 2 ? .7f : 0; if (i > 0) continue;
                    using (var b = Ink(e, ink, e.Rect, true)) for (int k = 0; k < n; k++) if (!double.IsNaN(h[k])) { float y = Y(h[k]); g.FillRectangle(b, e.X + (k + slide) * w, y, w - gap, e.Y + e.H - y); } continue;
                }
                var pts = new List<PointF>(); for (int k = 0; k < n; k++) if (!double.IsNaN(h[k])) pts.Add(new PointF(e.X + (k + slide) * step, Y(h[k]))); if (pts.Count < 2) continue;
                if (e.Style == 0) using (var p = new GraphicsPath())
                {
                    p.AddLines(pts.ToArray()); p.AddLine(pts[pts.Count - 1].X, e.Y + e.H, pts[0].X, e.Y + e.H); p.CloseFigure(); int k = many.Count > 1 ? 2 : 1;
                    using (var b = new LinearGradientBrush(new Rectangle(e.X, e.Y - 1, Math.Max(1, e.W), e.H + 2), Col.Alpha(ink, 110 / k), Col.Alpha(ink, 8), 90f)) g.FillPath(b, p);
                }
                using (var b = i == 0 ? Ink(e, ink, e.Rect, e.Grad == 3) : new SolidBrush(ink)) using (var p = new Pen(b, Math.Max(1, e.Line)) { LineJoin = LineJoin.Round }) g.DrawLines(p, pts.ToArray());
            }
            g.Restore(st);
        }

        // ---------- widmo dźwięku ----------

        class Bars { public float[] Now, Peak; public long At; }
        readonly Dictionary<Element, Bars> bars = new Dictionary<Element, Bars>();
        void Spectrum(Graphics g, Element e, DataView d, Color c, Color c2)
        {
            int n = Math.Max(4, Math.Min(64, e.Segments > 0 ? e.Segments : 20)); Bars s; if (bars.Count > 50) bars.Clear(); if (!bars.TryGetValue(e, out s) || s.Now.Length != n) bars[e] = s = new Bars { Now = new float[n], Peak = new float[n], At = Millis() };
            var raw = d.Spectrum(n, e.Hear); long now = Millis(); float dt = Math.Min(.2f, (now - s.At) / 1000f); s.At = now; bool busy = false;
            for (int i = 0; i < n; i++)
            {
                float v = raw == null ? 0 : Math.Max(0, Math.Min(1, raw[i] * e.Gain / 100f)); if (Still) { s.Now[i] = v; s.Peak[i] = Math.Min(1, v + .06f); continue; }
                s.Now[i] = v > s.Now[i] ? v : Math.Max(v, s.Now[i] - dt * 1.9f); s.Peak[i] = s.Now[i] > s.Peak[i] ? s.Now[i] : Math.Max(s.Now[i], s.Peak[i] - dt * .55f); if (s.Now[i] > .004f || s.Peak[i] > .004f) busy = true;
            }
            if (!Still && Motion.On) { if (busy) Tick(); else Next(250); }
            float w = e.W / (float)n, gap = w > 6 ? 2 : 1;
            if (e.Style == 2)
            {
                var pts = new List<PointF>(); for (int i = 0; i < n; i++) pts.Add(new PointF(e.X + e.W * i / (n - 1f), e.Y + e.H - 2 - s.Now[i] * (e.H - 4)));
                using (var p = new GraphicsPath()) { p.AddCurve(pts.ToArray(), .4f); p.AddLine(e.X + e.W, e.Y + e.H, e.X, e.Y + e.H); p.CloseFigure(); using (var b = new LinearGradientBrush(new Rectangle(e.X, e.Y - 1, e.W, e.H + 2), Col.Alpha(c, c.A * 120 / 255), Col.Alpha(c, 6), 90f)) { g.SetClip(e.Rect, CombineMode.Intersect); g.FillPath(b, p); } }
                using (var b = Ink(e, c, e.Rect)) using (var p = new Pen(b, Math.Max(1, e.Line)) { LineJoin = LineJoin.Round }) g.DrawCurve(p, pts.ToArray(), .4f); return;
            }
            using (var ink = Ink(e, c, e.Rect, e.Grad == 3)) using (var off = new SolidBrush(c2)) using (var pk = new SolidBrush(Col.Parse(e.MoveColor)))
                for (int i = 0; i < n; i++)
                {
                    float x = e.X + i * w, bw = Math.Max(1, w - gap), hh = s.Now[i] * e.H, ph = s.Peak[i] * e.H;
                    if (e.Style == 1) { hh = Math.Max(2, hh); g.FillRectangle(ink, x, e.Y + (e.H - hh) / 2, bw, hh); continue; }
                    if (e.Style == 3)
                    {
                        float cell = Math.Max(4, Math.Min(12, bw * .7f)); int m = Math.Max(2, (int)(e.H / cell)); cell = e.H / (float)m; int lit = (int)Math.Round(s.Now[i] * m), top = (int)Math.Round(s.Peak[i] * m) - 1;
                        for (int q = 0; q < m; q++) { var b = q < lit ? ink : e.Peaks && q == top && top >= 0 ? pk : off; g.FillRectangle(b, x, e.Y + e.H - (q + 1) * cell, bw, cell - 1.5f); } continue;
                    }
                    hh = Math.Max(1.5f, hh); if (e.Radius > 0 && hh > 3) using (var q = Round(new RectangleF(x, e.Y + e.H - hh, bw, hh), Math.Min(e.Radius, bw / 2))) g.FillPath(ink, q); else g.FillRectangle(ink, x, e.Y + e.H - hh, bw, hh);
                    if (e.Peaks && ph > 3) g.FillRectangle(pk, x, e.Y + e.H - ph - 2, bw, 2);
                }
        }
    }
}
