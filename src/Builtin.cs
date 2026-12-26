using System.Collections.Generic;
using System.Linq;

namespace Auxel
{
    public static partial class Builtin
    {
        static Element T(int x, int y, int w, int h, string text, string font, int size, string col, int al = 0)
        { return new Element { Kind = Kind.Text, X = x, Y = y, W = w, H = h, Text = text, Font = font, Size = size, Color = col, Align = al }; }
        static Element V(int x, int y, int w, int h, string src, string font, int size, string col, int al = 0, int warn = 0, string wc = "#FF5A4F")
        { return new Element { Kind = Kind.Value, X = x, Y = y, W = w, H = h, Source = src, Font = font, Size = size, Color = col, Align = al, Warn = warn, WarnColor = wc }; }
        static Element B(int x, int y, int w, int h, string src, string col, string track, int warn = 0)
        { return new Element { Kind = Kind.Bar, X = x, Y = y, W = w, H = h, Source = src, Color = col, Color2 = track, Radius = 4, Warn = warn }; }
        static Element R(int x, int y, int s, string src, string col, string track, int th, int warn = 0)
        { return new Element { Kind = Kind.Ring, X = x, Y = y, W = s, H = s, Source = src, Color = col, Color2 = track, Thickness = th, Warn = warn }; }
        static Element P(int x, int y, int w, int h, string col, int rad = 0)
        { return new Element { Kind = Kind.Panel, X = x, Y = y, W = w, H = h, Color = col, Radius = rad }; }
        static Element C(int x, int y, int w, int h, string src, string col, string grid)
        { return new Element { Kind = Kind.Chart, X = x, Y = y, W = w, H = h, Source = src, Color = col, Color2 = grid }; }
        static Element W(int x, int y, int s, int day, string col, string col2)
        { return new Element { Kind = Kind.WeatherIcon, X = x, Y = y, W = s, H = s, Source = day.ToString(), Color = col, Color2 = col2 }; }

        public static List<Theme> All()
        { return new List<Theme> { Noc(), Neon(), NeonGra(), NeonMuzyka(), NeonPogoda(), NeonWiadomosc(), NeonNoc(), Kokpit(), Dwa(), Papier(), Plyta(), Pogoda(), Wykresy(), Wieza(), Ramka(), Greet(false, false), Greet(true, false) }.Concat(Greetings()).ToList(); }

        /// Poprawka układu z 1.20: w motywach zapisanych wcześniej zbliża "Wysyłanie" do liczby, o ile nikt tych pól nie ruszał.
        public static void Tidy(Theme t)
        {
            foreach (var e in t.Items) if (e.Kind == Kind.Text && !e.Own && e.Text == "EKRANIK") e.Text = "AUXEL"; // dawna nazwa programu
            System.Func<Element, int[], bool> At = (e, r) => e.X == r[0] && e.Y == r[1] && e.W == r[2] && e.H == r[3];
            System.Action<Element, int[], int> Put = (e, r, al) => { e.X = r[0]; e.Y = r[1]; e.W = r[2]; e.H = r[3]; e.Align = al; };
            foreach (var m in new[] { new[] { new[] { 256, 280, 90, 26 }, new[] { 346, 280, 116, 26 }, new[] { 252, 280, 99, 26 }, new[] { 364, 280, 102, 26 } }, new[] { new[] { 250, 272, 80, 30 }, new[] { 338, 272, 122, 30 }, new[] { 240, 272, 96, 30 }, new[] { 348, 272, 116, 30 } } })
            {
                var a = t.Items.Find(e => e.Kind == Kind.Text && e.Align == 0 && At(e, m[0])); var b = t.Items.Find(e => e.Kind == Kind.Value && e.Source == "net.up" && e.Align == 2 && At(e, m[1]));
                if (a != null && b != null) { Put(a, m[2], 2); Put(b, m[3], 0); }
            }
        }

        static Theme Noc()
        {
            var t = new Theme { Id = "noc", Name = "Noc", Back = "#0F161E", Back2 = "#0A0E13", Enter = 1, EnterMs = 450, EnterGap = 35, EnterOrder = 1 };
            var i = t.Items; const string ink = "#F1EEE6", dim = "#7F8C99", acc = "#8FD0C1", warm = "#F3C36B", tr = "#1E2832";
            i.Add(With(V(24, 28, 322, 110, "time", "Barlow Light", 128, ink), e => { e.Digits = 1; e.DigitMs = 600; }));
            i.Add(V(28, 152, 300, 30, "datelong", "Barlow", 24, dim));
            i.Add(With(W(372, 26, 72, 0, ink, warm), e => { e.Move = 5; e.MoveMs = 6000; }));
            i.Add(With(V(352, 100, 112, 44, "weather.temp", "Barlow Light", 46, ink, 1), e => e.Digits = 3));
            i.Add(V(352, 152, 112, 30, "weather.city", "Barlow", 19, dim, 1));
            i.Add(With(V(28, 185, 424, 22, "music.title", "Barlow", 17, acc), e => { e.Cond = 3; e.Overflow = 1; })); // tylko gdy gra muzyka
            string[] n = { "Procesor", "Karta", "RAM", "Dysk" }, l = { "cpu.load", "gpu.load", "ram.load", "disk.load" };
            for (int k = 0; k < 4; k++)
            {
                int x = 28 + k * 109;
                i.Add(T(x, 214, 97, 22, n[k], "Barlow", 17, dim));
                i.Add(With(V(x, 240, 97, 32, l[k], "Barlow", 34, ink, 0, k == 3 ? 92 : 90), e => e.Digits = 4));
                i.Add(With(B(x, 284, 97, 6, l[k], acc, tr, k == 3 ? 92 : 90), e => { e.Grad = 2; e.Color4 = acc; e.Color3 = warm; e.WarnFx = 1; }));
            }
            return t;
        }

        // ---------- Neonowe miasto: własny projekt w stylu cyberpunk ----------

        public static readonly string[] PaletteNames = { "Żółty", "Czerwony", "Turkusowy", "Różowy" };
        /// Kolor główny, drugi i ostrzegawczy w każdym wariancie.
        public static readonly string[][] Palettes = { new[] { "#F7E516", "#35E3EE", "#FF3B55" }, new[] { "#FF3B55", "#F7E516", "#FF8A1F" }, new[] { "#35E3EE", "#FF4FA3", "#FFB020" }, new[] { "#FF4FA3", "#35E3EE", "#FFD21F" } };
        // Trzy kolejne motywy w tym samym stylu, razem z powyższym tworzą gotowy zestaw.
        const string NK = "#08090D", NC = "#141821", NT = "#2B313D", NI = "#E8EEF2", ND = "#8B97A6", NF = "Chakra Petch", NB = "Chakra Petch Bold";
        static Element Plate(int x, int y, int w, int h, string col, int cut, int style = 0, string col2 = NK) { return new Element { Kind = Kind.Panel, X = x, Y = y, W = w, H = h, Color = col, Color2 = col2, Radius = cut, Cut = true, Style = style, Thickness = 2 }; }
        static Element Blocks(int x, int y, int w, int h, string src, string col, int n, int warn, string bad) { var e = B(x, y, w, h, src, col, NT, warn); e.WarnColor = bad; e.Segments = n; e.Cut = true; return e; }
        static Element Glitch(Element e) { e.Fx = 3; e.Seconds = 8; return e; }

        public const string Logo = "auxel:logo.png"; // obrazek wbudowany w program
        public const string Hello = "powitanie", Bye = "pozegnanie";
        static Theme Kokpit()
        {
            var t = new Theme { Id = "kokpit", Name = "Kokpit", Back = "#1B140D", Back2 = "#0F0B07", Enter = 6, EnterMs = 350, EnterGap = 30, EnterOrder = 2 };
            var i = t.Items; const string a = "#FFA62B", hot = "#FF5A2E", dim = "#A08A6C", tr = "#33281B", ink = "#FFE9CB";
            string[] src = { "cpu.load", "gpu.load", "ram.load" }, sub = { "cpu.temp", "gpu.temp", "ram.used" }, n = { "CPU", "GPU", "RAM" };
            for (int k = 0; k < 3; k++)
            {
                int x = 14 + k * 154;
                i.Add(With(R(x, 58, 144, src[k], a, tr, 13, 90), e => { e.Grad = 1; e.Color3 = hot; e.Smooth = 700; e.WarnFx = 1; }));
                i.Add(With(R(x + 18, 76, 108, sub[k], dim, "#221A11", 3, k < 2 ? 85 : 0), e => { e.Smooth = 900; })); // cienki łuk: temperatura
                i.Add(With(V(x + 22, 96, 100, 48, src[k], "Chakra Petch", 40, ink, 1), e => e.Digits = 4));
                i.Add(T(x + 32, 174, 80, 22, n[k], "Chakra Petch", 20, dim, 1));
                i.Add(With(V(x + 12, 206, 120, 34, sub[k], "Chakra Petch", 28, a, 1, k < 2 ? 85 : 0), e => e.WarnFx = 1));
            }
            i.Add(With(V(20, 14, 160, 30, "time", "Chakra Petch", 28, ink), e => e.Digits = 1));
            i.Add(V(200, 14, 260, 30, "datelong", "Chakra Petch", 19, dim, 2));
            i.Add(With(P(20, 255, 440, 2, tr), e => { e.Move = 3; e.MoveMs = 7000; e.MoveSize = 25; e.MoveColor = a; }));
            i.Add(T(20, 272, 90, 30, "Pobieranie", "Barlow", 17, dim));
            i.Add(V(112, 272, 120, 30, "net.down", "Chakra Petch", 24, ink));
            i.Add(T(240, 272, 96, 30, "Wysyłanie", "Barlow", 17, dim, 2));
            i.Add(V(348, 272, 116, 30, "net.up", "Chakra Petch", 24, ink));
            return t;
        }

        static Theme Dwa()
        {
            var t = new Theme { Id = "dwa", Name = "Dwie liczby", Back = "#F0532D", Enter = 4, EnterMs = 400, EnterGap = 30, EnterOrder = 2 };
            var i = t.Items; const string dark = "#1B1240", light = "#FFF3E6";
            i.Add(P(240, 0, 240, 320, dark)); string[] n = { "Procesor", "Karta graficzna" }, d = { "cpu.temp", "gpu.temp" }, l = { "cpu.load", "gpu.load" };
            for (int k = 0; k < 2; k++)
            {
                int x = k * 240; string c = k == 0 ? dark : light, half = k == 0 ? "#331B1240" : "#33FFF3E6";
                i.Add(T(x + 22, 18, 200, 30, n[k], "Barlow Bold", 25, c));
                i.Add(With(V(x + 14, 66, 216, 124, d[k], "Barlow Condensed Bold", 158, c, 0, 85, k == 0 ? light : "#FF7A4D"), e => { e.Digits = 1; e.DigitMs = 450; e.WarnFx = 1; }));
                i.Add(With(B(x + 22, 222, 196, 14, l[k], c, half), e => e.Smooth = 700));
                i.Add(With(V(x + 22, 252, 92, 42, l[k], "Barlow Condensed Bold", 42, c), e => e.Digits = 4));
                i.Add(With(C(x + 118, 250, 100, 46, l[k], c, "#00000000"), e => { e.Span = 60; e.Line = 3; }));
            }
            return t;
        }

        static Theme Papier()
        {
            var t = new Theme { Id = "papier", Name = "Kartka z kalendarza", Back = "#E9ECE8", Back2 = "#DDE2DD", Enter = 1, EnterMs = 500, EnterGap = 40 };
            var i = t.Items; const string ink = "#18211E", dim = "#64716C", red = "#C8322B";
            i.Add(With(V(24, 26, 210, 74, "time", "DM Serif", 88, ink), e => { e.Digits = 3; e.DigitMs = 500; }));
            i.Add(V(26, 116, 210, 32, "weekday", "DM Serif", 30, red));
            i.Add(V(26, 148, 210, 28, "date", "Barlow", 23, dim));
            i.Add(P(26, 192, 196, 1, "#B9C2BD"));
            i.Add(With(W(22, 206, 58, 0, "#8C9994", red), e => { e.Move = 5; e.MoveMs = 6000; }));
            i.Add(With(V(92, 208, 100, 36, "weather.temp", "DM Serif", 38, ink), e => e.Digits = 3));
            i.Add(V(92, 246, 136, 44, "weather.desc", "Barlow", 18, dim));
            i.Add(P(246, 0, 234, 320, "#F6F8F5")); i.Add(P(246, 0, 234, 8, red)); // czerwony grzbiet jak w kalendarzu do zrywania
            i.Add(new Element { Kind = Kind.Calendar, X = 258, Y = 18, W = 210, H = 284, Font = "Barlow", Size = 21, Color = ink, Color2 = "#8C9994", WarnColor = red });
            return t;
        }

        static Theme Plyta()
        {
            var t = new Theme { Id = "plyta", Name = "Teraz gra", Back = "#2A1626", Back2 = "#170C16", CoverBack = true, Enter = 1, EnterMs = 500, EnterGap = 50 };
            var i = t.Items; const string ink = "#FBEFF3", dim = "#C9AEBD", acc = "#FF8FA3", tr = "#40FFFFFF";
            i.Add(new Element { Kind = Kind.Cover, X = 24, Y = 24, W = 196, H = 196, Radius = 10, Color = ink, Color2 = "#4A2C42" });
            i.Add(With(V(242, 22, 216, 88, "music.title", "Barlow Bold", 33, ink), e => { e.Digits = 3; e.Shadow = 2; }));
            i.Add(V(242, 112, 216, 28, "music.artist", "Barlow", 22, dim));
            i.Add(With(B(242, 150, 216, 8, "music.progress", acc, tr), e => { e.CoverTint = 1; e.Smooth = 900; }));
            i.Add(V(242, 164, 216, 22, "music.time", "Barlow", 17, dim));
            i.Add(With(Spec(242, 192, 216, 42, 24, 0, acc, "#00000000"), e => { e.CoverTint = 1; e.Peaks = false; }));
            i.Add(With(V(24, 246, 150, 52, "time", "Barlow Light", 60, ink), e => e.Digits = 1));
            string[] n = { "CPU", "GPU", "RAM" }, s = { "cpu.load", "gpu.load", "ram.load" };
            for (int k = 0; k < 3; k++)
            {
                i.Add(T(242 + k * 76, 246, 64, 20, n[k], "Barlow", 16, dim));
                i.Add(With(V(242 + k * 76, 268, 70, 30, s[k], "Barlow", 28, ink, 0, 90), e => e.Digits = 4));
            }
            return t;
        }

        static Theme Pogoda()
        {
            var t = new Theme { Id = "pogoda", Name = "Pogoda", Back = "#1C5D8C", Back2 = "#7DB6CF", Enter = 1, EnterMs = 450, EnterGap = 35, EnterOrder = 1 };
            var i = t.Items; const string w = "#FFFFFF", soft = "#D8ECF5", sun = "#FFD766";
            i.Add(V(24, 18, 250, 28, "weather.city", "Barlow Bold", 24, w));
            i.Add(With(V(300, 18, 156, 28, "time", "Barlow Bold", 24, w, 2), e => e.Digits = 1));
            i.Add(With(W(300, 48, 140, 0, w, sun), e => { e.Move = 5; e.MoveMs = 4500; }));
            i.Add(With(V(18, 56, 250, 84, "weather.temp", "Barlow Light", 102, w), e => e.Digits = 3));
            i.Add(V(24, 146, 270, 26, "weather.desc", "Barlow", 22, w));
            string[] n = { "Odczuwalna", "Wiatr", "Wilgotność" }, s = { "weather.feels", "weather.wind", "weather.humidity" }; int[] at = { 24, 172, 304 }, wide = { 88, 42, 84 };
            for (int k = 0; k < 3; k++) { i.Add(T(at[k], 182, wide[k], 22, n[k], "Barlow", 17, soft)); i.Add(V(at[k] + wide[k] + 4, 182, k == 1 ? 78 : 60, 22, s[k], "Barlow Bold", 17, w)); }
            i.Add(P(0, 212, 480, 108, "#38103A5A")); i.Add(P(0, 212, 480, 1, "#50FFFFFF"));
            for (int k = 1; k < 4; k++)
            {
                int x = 24 + (k - 1) * 150;
                i.Add(V(x, 222, 76, 24, "weather.day" + k, "Barlow", 18, soft));
                i.Add(With(W(x - 4, 248, 60, k, w, sun), e => { e.Move = 5; e.MoveMs = 6000; }));
                i.Add(V(x + 64, 250, 60, 28, "weather.max" + k, "Barlow Bold", 27, w));
                i.Add(V(x + 64, 280, 60, 24, "weather.min" + k, "Barlow", 20, soft));
            }
            return t;
        }

        static Theme Wykresy()
        {
            var t = new Theme { Id = "wykresy", Name = "Wykresy", Back = "#07191B", Enter = 7, EnterMs = 500, EnterGap = 40 };
            var i = t.Items; const string dim = "#7FA3A2", ink = "#E6F5F2", grid = "#17353A";
            string[] n = { "Procesor", "Karta graficzna", "RAM", "Pobieranie" }, s = { "cpu.load", "gpu.load", "ram.load", "net.down" }, c = { "#4FD6C2", "#F7C548", "#B69CFF", "#FF7F6B" };
            string[] m = { "Temperatura", "Temperatura", "VRAM", "Wysyłanie" }, s2 = { "cpu.temp", "gpu.temp", "gpu.vram", "net.up" }, c2 = { "#FF7FA6", "#FF7FA6", "#7FB4FF", "#FFD08A" };
            for (int k = 0; k < 4; k++)
            {
                int x = 18 + k % 2 * 232, y = 12 + k / 2 * 156, q = k;
                i.Add(T(x, y + 4, 126, 24, n[k], "Plex Mono", 14, dim));
                i.Add(With(V(x + 98, y, 114, 30, s[k], "Plex Mono", 25, ink, 2, k < 3 ? 95 : 0), e => { if (q < 3) e.Digits = 4; }));
                i.Add(With(C(x, y + 38, 212, 82, s[k], c[k], grid), e => { e.Source2 = s2[q]; e.Line2 = c2[q]; e.Scroll = true; }));
                i.Add(T(x, y + 122, 110, 18, m[k], "Plex Mono", 12, c2[k])); i.Add(V(x + 112, y + 121, 100, 20, s2[k], "Plex Mono", 14, c2[k], 2, k < 2 ? 85 : 0));
            }
            return t;
        }

        static Theme Wieza()
        {
            var t = new Theme { Id = "wieza", Name = "Wieża (pionowy)", Portrait = true, Back = "#171B28", Back2 = "#0E1018", Enter = 5, EnterMs = 400, EnterGap = 30, EnterOrder = 1 };
            var i = t.Items; const string ink = "#F3F4F8", dim = "#8890A6", tr = "#262C3E", hot = "#FF6B5E";
            i.Add(With(V(20, 20, 280, 84, "time", "Barlow Condensed Bold", 112, ink, 1), e => { e.Digits = 1; e.DigitMs = 500; }));
            i.Add(V(20, 116, 280, 28, "datelong", "Barlow", 21, dim, 1));
            string[] n = { "Procesor", "Karta graficzna", "RAM" }, l = { "cpu.load", "gpu.load", "ram.load" }, s = { "cpu.temp", "gpu.temp", "ram.used" }, c = { "#6EA8FF", "#A6E36E", "#FFB86B" }, c3 = { "#A58BFF", "#4FD6C2", "#FF8FA3" };
            for (int k = 0; k < 3; k++)
            {
                int y = 164 + k * 78, q = k;
                i.Add(T(20, y, 170, 24, n[k], "Barlow", 19, dim));
                i.Add(With(V(180, y, 120, 24, s[k], "Barlow Bold", 22, c[k], 2, k < 2 ? 85 : 0, hot), e => e.WarnFx = 1));
                i.Add(With(V(20, y + 28, 92, 34, l[k], "Barlow Bold", 36, ink), e => e.Digits = 4));
                i.Add(With(B(120, y + 38, 180, 14, l[k], c[k], tr, 90), e => { e.Grad = 1; e.Color3 = c3[q]; e.WarnFx = 1; e.Smooth = 700; }));
            }
            i.Add(P(20, 400, 280, 1, tr));
            i.Add(With(W(16, 412, 56, 0, ink, "#FFD166"), e => { e.Move = 5; e.MoveMs = 5500; }));
            i.Add(V(84, 416, 80, 48, "weather.temp", "Barlow Bold", 42, ink));
            i.Add(V(160, 412, 140, 56, "weather.desc", "Barlow", 18, dim, 2));
            return t;
        }

        static Theme Ramka()
        {
            var t = new Theme { Id = "ramka", Name = "Ramka na zdjęcia", Back = "#000000" };
            var i = t.Items;
            i.Add(new Element { Kind = Kind.Picture, X = 0, Y = 0, W = 480, H = 320, Seconds = 20 });
            i.Add(P(18, 226, 214, 76, "#8C0A0C14", 12)); i.Add(With(P(18, 226, 214, 76, "#38FFFFFF", 12), e => { e.Style = 1; e.Thickness = 1; }));
            i.Add(With(V(34, 234, 110, 36, "time", "Barlow Bold", 40, "#FFFFFF"), e => e.Digits = 3));
            i.Add(V(34, 272, 186, 22, "datelong", "Barlow", 17, "#E3E3EA"));
            i.Add(V(150, 234, 68, 36, "weather.temp", "Barlow", 32, "#FFFFFF", 2));
            // podpis utworu: widać go tylko, gdy gra muzyka
            i.Add(With(P(242, 260, 220, 42, "#8C0A0C14", 12), e => e.Cond = 3)); i.Add(With(P(242, 260, 220, 42, "#38FFFFFF", 12), e => { e.Style = 1; e.Thickness = 1; e.Cond = 3; })); i.Add(With(V(256, 268, 192, 26, "music.title", "Barlow", 18, "#FFFFFF"), e => { e.Cond = 3; e.Overflow = 1; }));
            return t;
        }
    }
}
