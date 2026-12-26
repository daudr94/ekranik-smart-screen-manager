using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;

namespace Auxel
{
    /// Układanie elementów: zmiana poziomo/pionowo, wstawianie klocków i kreator. Zawsze powstają zwykłe elementy, które można dalej zmieniać.
    public static partial class Arrange
    {
        public class Block { public List<Element> Items = new List<Element>(); public Rectangle Box { get { return Around(Items); } } }
        public static Rectangle Around(IEnumerable<Element> l) { Rectangle? r = null; foreach (var e in l) r = r == null ? e.Rect : Rectangle.Union(r.Value, e.Rect); return r ?? Rectangle.Empty; }

        static bool Square(Element e)
        {
            if (e.Kind == Kind.Ring || e.Kind == Kind.Gauge || e.Kind == Kind.WeatherIcon || e.Kind == Kind.Cover || e.Kind == Kind.Clock) return true;
            return e.Kind == Kind.Panel && Math.Abs(e.W - e.H) <= 2 && e.Radius * 2 >= e.W - 2; // koło
        }
        /// Przenosi element z jednego prostokąta do drugiego. Napisy i koła nie tracą proporcji, reszta się rozciąga.
        public static void Move(Element e, RectangleF a, RectangleF b)
        {
            double kx = b.Width / Math.Max(1, a.Width), ky = b.Height / Math.Max(1, a.Height), k = Math.Min(kx, ky); Func<double, int> R = v => (int)Math.Round(v);
            if (Square(e)) { double cx = b.X + (e.X + e.W / 2.0 - a.X) * kx, cy = b.Y + (e.Y + e.H / 2.0 - a.Y) * ky; e.W = Math.Max(4, R(e.W * k)); e.H = Math.Max(4, R(e.H * k)); e.X = R(cx - e.W / 2.0); e.Y = R(cy - e.H / 2.0); }
            else { int l = R(b.X + (e.X - a.X) * kx), t = R(b.Y + (e.Y - a.Y) * ky), r = R(b.X + (e.X + e.W - a.X) * kx), q = R(b.Y + (e.Y + e.H - a.Y) * ky); e.X = l; e.Y = t; e.W = Math.Max(1, r - l); e.H = Math.Max(1, q - t); }
            if (Math.Abs(k - 1) < .02) return; e.Size = Math.Max(9, R(e.Size * k)); if (e.Thickness > 2) e.Thickness = Math.Max(2, R(e.Thickness * k)); if (e.Radius < 1000) e.Radius = R(e.Radius * k);
        }

        /// Tło i ozdoby na cały ekran nie są klockami.
        static bool Decor(Element e, int w, int h) { return e.Locked || e.W * (long)e.H > w * h * 55L / 100; }
        /// Dzieli motyw na części, które do siebie należą: grupy, elementy na wspólnej płycie i leżące tuż przy sobie.
        public static List<Block> Blocks(List<Element> items)
        {
            int n = items.Count; var id = Enumerable.Range(0, n).ToArray(); Func<int, int> F = null; F = i => id[i] == i ? i : id[i] = F(id[i]);
            for (int i = 0; i < n; i++) for (int j = i + 1; j < n; j++) { var r = items[i].Rect; r.Inflate(4, 8); if (items[i].Group != 0 && items[i].Group == items[j].Group || r.IntersectsWith(items[j].Rect)) id[F(i)] = F(j); }
            var map = new Dictionary<int, Block>(); for (int i = 0; i < n; i++) { Block b; if (!map.TryGetValue(F(i), out b)) map[F(i)] = b = new Block(); b.Items.Add(items[i]); }
            return map.Values.OrderBy(b => b.Box.Y / 24).ThenBy(b => b.Box.X).ToList();
        }

        /// Rozkłada klocki w wiersze równo wypełniające szerokość (jak galeria zdjęć) i wybiera podział, który najlepiej zapełnia ekran.
        public static void Justify(List<Block> bs, int W, int H, int margin = 10, int gap = 8)
        {
            int n = bs.Count; if (n == 0) return; if (n > 12) { while (bs.Count > 12) { int s = Enumerable.Range(0, bs.Count - 1).OrderBy(i => bs[i].Box.Height + bs[i + 1].Box.Height).First(); bs[s].Items.AddRange(bs[s + 1].Items); bs.RemoveAt(s + 1); } n = bs.Count; }
            var box = bs.Select(b => b.Box).ToArray(); double best = double.MaxValue; int pick = 0; double room = H - 2 * margin, wide = W - 2 * margin;
            Func<int, List<int[]>> rows = m => { var l = new List<int[]>(); int from = 0; for (int i = 0; i < n; i++) if (i == n - 1 || (m >> i & 1) == 1) { l.Add(new[] { from, i }); from = i + 1; } return l; };
            Func<int[], double> high = r => { double sum = 0; for (int i = r[0]; i <= r[1]; i++) sum += box[i].Width / (double)Math.Max(8, box[i].Height); double h = (wide - gap * (r[1] - r[0])) / sum, cap = 0; for (int i = r[0]; i <= r[1]; i++) cap = Math.Max(cap, box[i].Height * 1.35); return Math.Min(h, cap); };
            for (int m = 0; m < 1 << (n - 1); m++)
            {
                var rs = rows(m); double sum = rs.Sum(high) + gap * (rs.Count - 1), cost = sum > room ? (sum / room - 1) * 6 : (room / sum - 1) * 1.6;
                foreach (var r in rs) { double h = high(r); for (int i = r[0]; i <= r[1]; i++) { double k = h / Math.Max(8, box[i].Height); if (k < .8) cost += (.8 - k) * 3 * Math.Max(Math.Sqrt(box[i].Width * (double)box[i].Height) / 200, box[i].Width / 350.0); } }
                if (cost < best) { best = cost; pick = m; }
            }
            var use = rows(pick); double all = use.Sum(high), f = Math.Max(.5, Math.Min(1.4, (room - gap * (use.Count - 1)) / all)), y0 = margin + Math.Max(0, room - all * f - gap * (use.Count - 1)) / 2;
            foreach (var r in use)
            {
                double h = high(r), sum = 0; for (int i = r[0]; i <= r[1]; i++) sum += box[i].Width * h / Math.Max(8, box[i].Height); double kx = 1, x = margin + Math.Max(0, (wide - sum - gap * (r[1] - r[0])) / 2);
                for (int i = r[0]; i <= r[1]; i++)
                {
                    double w = box[i].Width * h / Math.Max(8, box[i].Height) * kx; bool plate = bs[i].Items.Any(e => e.Kind == Kind.Panel && e.W >= box[i].Width - 2 && e.H >= box[i].Height - 2 && !Square(e)); double hh = plate ? h * f : h * Math.Min(1, f);
                    var to = new RectangleF((float)x, (float)(y0 + (h * f - hh) / 2), (float)w, (float)hh); foreach (var e in bs[i].Items) Move(e, box[i], to); x += w + gap;
                }
                y0 += h * f + gap;
            }
        }

        /// Automatyczny układ dla drugiej orientacji.
        public static List<Element> Turned(List<Element> from, int w, int h, int W, int H)
        {
            var l = from.Select(e => e.Copy()).ToList(); var back = l.Where(e => Decor(e, w, h)).ToList(); foreach (var e in back) Move(e, new RectangleF(0, 0, w, h), new RectangleF(0, 0, W, H)); Justify(Blocks(l.Where(e => !back.Contains(e)).ToList()), W, H); return l;
        }

        /// Ułożenie według tabeli: "x,y,w,h>x,y,w,h; …". Element należy do pierwszego prostokąta, w którym leży jego środek. L przed prostokątem: tylko zablokowane ozdoby tła. Bez drugiego prostokąta: element znika. Liczba po gwiazdce: wielkość napisów.
        public static List<Element> ByTable(List<Element> from, string table)
        {
            var l = from.Select(e => e.Copy()).ToList(); Func<string, RectangleF> R = p => { var v = p.Split(',').Select(z => float.Parse(z, CultureInfo.InvariantCulture)).ToArray(); return new RectangleF(v[0], v[1], v[2], v[3]); };
            var rules = table.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Select(r => { bool deco = r[0] == 'L'; var q = r.TrimStart('L').Split('>'); var d = q.Length > 1 ? q[1].Split('*') : null; return new { deco, a = R(q[0]), b = d == null ? RectangleF.Empty : R(d[0]), size = d != null && d.Length > 1 ? double.Parse(d[1], CultureInfo.InvariantCulture) : 0 }; }).ToList();
            foreach (var e in l.ToList())
            {
                var m = new PointF(e.X + e.W / 2f, e.Y + e.H / 2f); var r = rules.FirstOrDefault(q => q.deco == e.Locked && q.a.Contains(m) && (q.deco || RectangleF.Inflate(q.a, 14, 14).Contains(e.Rect))); if (r == null) continue; if (r.b.IsEmpty) { l.Remove(e); continue; }
                int size = e.Size; Move(e, r.a, r.b); if (r.size > 0) e.Size = (int)Math.Round(size * r.size);
            }
            return l;
        }

        /// Zmienia orientację. Oba układy zostają w motywie, więc powrót niczego nie psuje.
        public static void Turn(Theme t, bool tall)
        {
            if (t.Portrait == tall) return; var now = t.Items; int w = t.Width, h = t.Height; t.Portrait = tall; List<Element> next = t.Alt != null && t.Alt.Count > 0 ? t.Alt : null;
            if (next == null && t.BuiltIn && !t.Modified && t.Greeting) next = Builtin.Greet(t.Id == Builtin.Bye, tall).Items;
            if (next == null)
            {   // gotowy motyw ma drugi układ przygotowany z góry; kolory przejmuje z obecnego
                string table; next = Tables.TryGetValue(t.BuiltIn ? t.Id : t.Stock ?? "", out table) && Same(t, now) ? ByTable(now, table) : Turned(now, w, h, t.Width, t.Height);
            }
            t.Alt = now; t.Items = next;
        }
        /// Czy elementy stoją tam, gdzie w oryginale (zmienione mogły być tylko kolory, czcionki itp.).
        static bool Same(Theme t, List<Element> l) { var s = Builtin.Find(t.BuiltIn ? t.Id : t.Stock); return s != null && s.Portrait != t.Portrait && s.Items.Count == l.Count && !s.Items.Where((e, i) => e.Rect != l[i].Rect).Any(); }
        /// Układa bieżącą orientację od nowa na podstawie drugiej.
        public static bool Again(Theme t) { if (t.Alt == null || t.Alt.Count == 0) return false; bool tall = t.Portrait; t.Items = t.Alt; t.Alt = null; t.Portrait = !tall; Turn(t, tall); return true; }

        static readonly Dictionary<string, string> Tables = new Dictionary<string, string>
        {
            { "noc", "24,28,322,110>18,20,284,100;28,152,300,30>22,124,276,28;372,26,72,72>30,172,88,88;352,100,112,44>126,176,170,48;352,152,112,30>126,228,170,28;26,212,101,80>20,284,134,84;135,212,101,80>166,284,134,84;244,212,101,80>20,378,134,84;353,212,101,80>166,378,134,84" },
            { "neon", "14,14,292,128>14,14,292,118;14,152,452,8>14,140,292,8;316,14,150,128>14,156,142,124;14,170,146,98>164,156,142,124;167,170,146,98>14,288,142,124;320,170,146,98>164,288,142,124;14,278,214,30>14,420,230,28;248,278,220,30>14,448,230,28" },
            { "neon-gra", "14,14,452,38>14,14,292,38;14,62,221,146>14,60,292,126;245,62,221,146>14,194,292,126;14,218,452,8>14,328,292,8;14,236,146,70>14,344,292,60;167,236,146,70>14,410,142,60;320,236,146,70>164,410,142,60" },
            { "neon-muzyka", "14,14,202,202>14,14,292,202;232,16,234,92>14,222,292,64;232,114,234,28>14,286,292,28;232,156,234,16>14,318,292,16;232,182,234,26>14,338,292,24;14,228,452,8>14,368,292,8;14,246,202,60>14,382,292,44;232,246,240,60>14,432,292,44" },
            { "neon-pogoda", "14,14,292,124>14,14,292,118;316,14,150,124>14,140,142,104;14,148,452,8>14,252,292,8;18,163,290,26>166,146,142,52*.95;320,163,144,26>166,204,140,36;14,198,146,108>12,268,144,98;167,198,146,108>164,268,144,98;320,198,146,108>12,374,296,98" },
            { "neon-wiadomosc", "14,14,452,48>14,14,292,48;14,72,452,58>14,78,292,84;14,138,452,58>14,172,292,84;14,204,452,58>14,266,292,84;14,272,452,8>14,364,292,8;18,286,300,24>14,384,292,36*1.2;380,286,84,24>14,424,292,40" },
            { "kokpit", "20,14,160,30>18,12,120,30;200,14,260,30>130,12,174,30;14,56,146,186>88,46,144,164;168,56,146,186>8,212,150,168;322,56,146,186>162,212,150,168;20,256,440,1>20,390,280,1;20,272,212,30>20,400,280,32;240,272,224,30>20,436,280,32" },
            { "dwa", "240,0,240,320>0,240,320,240;0,0,240,320>0,0,320,240" },
            { "papier", "24,26,210,74>20,16,184,72;26,116,210,32>22,98,180,32;26,148,210,28>22,132,180,28;26,190,196,5;22,206,58,58>224,18,70,70;92,208,100,36>216,96,92,36;92,246,136,44>216,132,100,44;258,18,210,284>16,206,288,262;246,0,234,320>0,194,320,286" },
            { "plyta", "24,24,196,196>44,20,232,204;242,26,216,100>20,234,280,60;242,134,216,30>20,296,280,30;242,180,216,8>20,336,280,8;242,196,216,24>20,350,280,24;24,246,150,52>20,380,280,48;242,246,222,52>20,430,280,44" },
            { "pogoda", "24,18,250,28>20,16,170,30*.95;300,18,156,28>190,16,112,30;300,56,146,146>172,58,134,134;18,62,250,94>16,72,156,100;24,168,290,28>20,204,280,30;18,220,134,90>20,256,280,68;168,220,134,90>20,329,280,68;318,220,134,90>20,402,280,68;0,212,480,108>0,246,320,234" },
            { "wykresy", "18,10,214,138>16,10,288,110;250,10,214,138>16,127,288,110;18,166,214,138>16,244,288,110;250,166,214,138>16,361,288,110" },
            { "wieza", "20,20,280,84>16,24,216,80;20,116,280,28>16,112,216,28;20,400,280,1>16,154,216,1;16,412,56,56>20,170,74,74;84,416,80,48>108,180,120,56;160,412,140,56>16,250,214,50;20,162,280,66>254,18,210,82*.88;20,240,280,66>254,116,210,82*.88;20,318,280,66>254,214,210,82*.88" },
            { "ramka", "18,226,214,76>18,388,284,76;0,0,480,320>0,0,320,480" },
            { "szklo", "14,14,296,176>12,12,296,152;320,14,146,176>12,172,144,146;14,200,142,106>164,172,144,146;169,200,142,106>12,326,144,142;324,200,142,106>164,326,144,142" },
            { "szklo-gra", "14,14,200,144>12,12,296,130;224,14,116,144>12,150,144,150;350,14,116,144>164,150,144,150;30,174,50,22>26,316,50,22*1;84,174,60,22>76,316,50,22*1;258,174,60,22>116,316,62,22*1;324,174,54,22>182,316,50,22*1;380,174,72,22>230,316,64,22*1;28,200,424,94>26,344,268,112;14,168,452,138>12,308,296,160" },
            { "szklo-muzyka", "28,28,176,176>40,26,240,198;222,32,230,74>28,232,264,58;222,110,230,28>28,290,264,28;222,156,230,8>28,328,264,8;222,172,230,24>28,340,264,22;14,14,452,204>12,12,296,356;14,228,316,78>12,376,186,92;340,228,126,78>206,376,102,92" },
            { "szklo-pogoda", "28,22,144,144>22,20,130,130;184,24,150,92>158,28,142,88*.95;334,28,118,26>158,120,134,24*1;186,128,270,32>26,156,268,28*1;334,58,118,24>26,186,60,22*1;334,92,118,24>176,186,118,22*1;14,14,452,160>12,12,296,202;14,184,142,122>12,222,144,118;169,184,142,122>164,222,144,118;324,184,142,122>12,350,296,118" },
            { "szklo-wiadomosc", "26,14,260,40>18,18,190,44;330,14,124,40>200,18,106,44;14,64,452,74>12,92,296,102;14,146,452,74>12,214,296,102;14,228,452,74>12,336,296,102" },
            { "terminal", "L0,0,480,320>0,0,320,480;20,14,330,24>16,14,214,24*1;370,14,92,24>232,14,72,24*1;20,42,440,1>16,42,288,1;20,54,44,26>16,50,44,24*1;66,58,236,18>16,76,288,14;308,54,64,26>140,50,64,24*1;376,54,86,26>212,50,92,24*1;20,88,44,26>16,102,44,24*1;66,92,236,18>16,128,288,14;308,88,64,26>140,102,64,24*1;376,88,86,26>212,102,92,24*1;20,122,44,26>16,154,44,24*1;66,126,236,18>16,180,288,14;308,122,64,26>140,154,64,24*1;376,122,86,26>212,154,92,24*1;20,156,44,26>16,206,44,24*1;66,160,236,18>16,232,288,14;308,156,64,26>140,206,64,24*1;376,156,86,26>212,206,92,24*1;20,194,440,1>16,264,288,1;20,204,226,72>16,272,288,84;22,280,230,24>18,356,284,24*1.05;262,204,200,102>16,384,288,88*1" },
            { "terminal-gra", "L0,0,480,320>0,0,320,480;20,14,330,24>16,14,214,24*1;370,14,92,24>232,14,72,24*1;20,42,440,1>16,42,288,1;20,50,60,22>16,50,60,22;18,72,210,86>14,70,292,92;20,164,40,24>16,166,40,24*1;58,164,60,24>54,166,60,24*1;130,164,90,24>200,166,104,24*1;250,54,212,52>16,200,288,54;250,122,212,52>16,262,288,54;20,194,440,1>16,328,288,1;20,204,440,76>16,338,288,84;20,284,50,22>16,428,44,20*1;70,284,90,22>62,428,90,20*1;190,284,40,22>164,428,40,20*1;232,284,90,22>204,428,100,20*1;350,284,40,22>16,450,40,20*1;390,284,70,22>40,450,70,20*1" },
            { "terminal-muzyka", "L0,0,480,320>0,0,320,480;20,14,330,24>16,14,214,24*1;370,14,92,24>232,14,72,24*1;20,42,440,1>16,42,288,1;20,52,440,40>16,52,288,46*1;20,94,440,26>16,100,288,26*1;20,130,440,116>16,140,288,180;20,260,300,14>16,336,288,14;326,254,134,26>16,358,288,24*1;20,284,40,22>16,394,44,26*1.2;60,284,60,22>66,394,80,26*1.2;150,284,40,22>172,394,44,26*1.2;190,284,60,22>222,394,80,26*1.2;280,284,180,22>16,436,288,24*1.15" },
            { "terminal-pogoda", "L0,0,480,320>0,0,320,480;20,14,330,24>16,14,214,24*1;370,14,92,24>232,14,72,24*1;20,42,440,1>16,42,288,1;24,54,112,112>20,52,110,110;150,54,150,76>140,62,164,84;152,138,308,28>16,170,288,28*1;310,54,150,24>16,202,288,24*1;310,82,150,24>16,232,136,24*1;310,108,150,24>168,232,136,24*1;20,176,440,1>16,268,288,1;20,186,80,34>16,282,76,48*1;104,186,34,34>100,282,48,48;150,186,60,34>150,282,60,48*1;214,186,160,34;390,186,70,34>228,282,76,48*1;20,226,80,34>16,344,76,48*1;104,226,34,34>100,344,48,48;150,226,60,34>150,344,60,48*1;214,226,160,34;390,226,70,34>228,344,76,48*1;20,266,80,34>16,406,76,48*1;104,266,34,34>100,406,48,48;150,266,60,34>150,406,60,48*1;214,266,160,34;390,266,70,34>228,406,76,48*1" },
            { "terminal-wiadomosc", "L0,0,480,320>0,0,320,480;20,14,330,24>16,14,214,24*1;370,14,92,24>232,14,72,24*1;20,42,440,1>16,42,288,1;20,54,440,68>16,58,288,102;20,130,440,68>16,176,288,102;20,206,440,68>16,294,288,102;20,284,440,22>16,424,288,28*1.1" },
            { "fala", "L0,174,480,3>0,229,320,2;L140,40,200,133>60,94,200,133;L0,176,480,144>0,230,320,250;20,36,440,116>4,58,312,116;90,8,300,26>10,20,300,28*1.05;14,200,142,106>12,246,296,104;169,200,142,106>12,360,144,108;324,200,142,106>164,360,144,108" },
            { "fala-gra", "L0,212,480,3>0,329,320,2;L0,214,480,106>0,330,320,150;10,26,150,172>8,148,148,172;320,26,150,172>164,148,148,172;160,20,160,152>50,8,220,138;32,240,100,60>30,352,126,52;142,240,100,60>168,352,126,52;252,240,100,60>30,408,126,52;362,240,100,60>168,408,126,52;14,232,452,74>12,344,296,124" },
            { "fala-muzyka", "L0,204,480,3>0,369,320,2;L0,206,480,114>0,370,320,110;16,16,176,176>60,14,200,200;208,16,256,82>14,222,292,56;208,104,256,28>14,280,292,28;208,146,256,14>14,314,292,14;208,168,172,24>14,336,180,24*1;380,164,84,30>206,332,100,32*1;16,214,448,96>14,378,292,96" },
            { "fala-pogoda", "L0,174,480,3>0,229,320,2;L14,40,200,133>4,94,200,133;L0,176,480,144>0,230,320,250;48,40,128,128>40,94,128,128;216,22,170,96>200,104,114,84;220,126,246,28>12,46,176,28*.85;370,20,96,26>12,16,96,28;356,50,110,24>150,16,158,26*1;356,78,110,24>198,44,110,24*1;14,192,142,114>12,242,144,108;169,192,142,114>164,242,144,108;324,192,142,114>12,360,296,108" },
            { "fala-wiadomosc", "L0,248,480,3>0,399,320,2;L0,250,480,70>0,400,320,80;18,10,300,44>14,16,206,44*.8;340,14,124,38>214,18,92,38;14,64,452,66>12,78,296,94;14,138,452,66>12,184,296,94;14,212,452,66>12,290,296,94;18,288,440,24>12,424,296,28*1" },
            { "zegary", "100,8,280,84>12,10,296,84;8,14,92,60>14,96,150,28*1;388,14,84,40>150,96,66,30;380,56,92,24>220,100,88,24*1;6,100,214,214>62,126,196,196;260,100,214,214>8,324,150,150;212,234,58,66>186,346,108,104" },
            { "zegary-gra", "110,6,260,260>30,8,260,260;6,8,100,116>16,284,140,120;374,8,100,116>164,284,140,120;22,276,60,32>22,418,84,24*1;84,276,74,32>12,440,76,28*1;174,276,60,32>120,418,84,24*1;236,276,74,32>110,440,76,28*1;326,276,60,32>218,418,84,24*1;388,276,74,32>208,440,76,28*1;6,270,468,44>10,412,300,60" },
            { "zegary-muzyka", "8,8,220,220>40,8,240,240;246,14,224,84>14,256,292,46*.9;246,102,224,30>14,304,292,30*1;246,136,224,26>14,346,130,28*1;246,172,160,54>156,340,150,46;8,238,464,74>10,398,300,74" },
            { "zegary-pogoda", "10,10,196,196>10,10,152,152;222,10,110,110>186,8,94,94;340,14,132,88>176,96,132,66;224,122,246,30>14,170,292,30*1;224,154,150,26>14,202,170,26*1;360,154,110,26>196,202,110,26*1;224,182,246,24>14,230,292,24*1;10,218,148,94>12,264,144,100;166,218,148,94>164,264,144,100;322,218,148,94>12,370,296,100" },
            { "zegary-wiadomosc", "16,12,230,50>14,10,292,46;16,68,60,4>14,60,60,4;300,8,168,58>66,74,188,56;14,84,452,68>12,148,296,98;14,160,452,68>12,258,296,98;14,236,452,68>12,368,296,98" },
        };
    }
}
