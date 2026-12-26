using System.Collections.Generic;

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
        { return new List<Theme> { Noc(), Neon(), NeonGra(), NeonMuzyka(), NeonPogoda(), NeonWiadomosc(), NeonNoc(), Kokpit(), Dwa(), Papier(), Plyta(), Pogoda(), Wykresy(), Wieza(), Ramka(), Greet(false, false), Greet(true, false) }; }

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
            var t = new Theme { Id = "noc", Name = "Noc", Back = "#0D1218" };
            var i = t.Items; const string ink = "#F1EEE6", dim = "#7F8C99", acc = "#8FD0C1", tr = "#1E2832";
            i.Add(V(24, 28, 322, 110, "time", "Barlow Light", 128, ink));
            i.Add(V(28, 152, 300, 30, "datelong", "Barlow", 24, dim));
            i.Add(W(372, 26, 72, 0, ink, "#F3C36B"));
            i.Add(V(352, 100, 112, 44, "weather.temp", "Barlow Light", 46, ink, 1));
            i.Add(V(352, 152, 112, 30, "weather.city", "Barlow", 19, dim, 1));
            string[] n = { "Procesor", "Karta", "RAM", "Dysk" }, l = { "cpu.load", "gpu.load", "ram.load", "disk.load" };
            for (int k = 0; k < 4; k++)
            {
                int x = 28 + k * 109;
                i.Add(T(x, 214, 97, 22, n[k], "Barlow", 17, dim));
                i.Add(V(x, 240, 97, 32, l[k], "Barlow", 34, ink, 0, k == 3 ? 92 : 90));
                i.Add(B(x, 284, 97, 6, l[k], acc, tr, k == 3 ? 92 : 90));
            }
            return t;
        }

        // ---------- Neonowe miasto: własny projekt w stylu cyberpunk ----------

        public static readonly string[] PaletteNames = { "Żółty", "Czerwony", "Turkusowy", "Różowy" };
        /// Kolor główny, drugi i ostrzegawczy w każdym wariancie.
        public static readonly string[][] Palettes = { new[] { "#F7E516", "#35E3EE", "#FF3B55" }, new[] { "#FF3B55", "#F7E516", "#FF8A1F" }, new[] { "#35E3EE", "#FF4FA3", "#FFB020" }, new[] { "#FF4FA3", "#35E3EE", "#FFD21F" } };
        /// Zamienia tylko kolory z wariantu, więc to, co użytkownik przemalował sam, zostaje.
        public static void Recolor(Theme t, int to)
        {
            var all = PalettesOf(t); if (t.Palette < 1 || t.Palette > all.Length || to < 1 || to > all.Length) return; var a = all[t.Palette - 1]; var b = all[to - 1];
            System.Func<string, string> M = c => { if (c == null || c.Length < 7) return c; string rgb = "#" + c.Substring(c.Length - 6); int k = System.Array.IndexOf(a, rgb); return k < 0 ? c : c.Substring(0, c.Length - 6) + b[k].Substring(1); }; // przezroczystość zostaje
            t.Back = M(t.Back); t.Back2 = M(t.Back2);
            foreach (var e in t.Items) { e.Color = M(e.Color); e.Color2 = M(e.Color2); e.Color3 = M(e.Color3); e.Color4 = M(e.Color4); e.WarnColor = M(e.WarnColor); e.MoveColor = M(e.MoveColor); e.Needle = M(e.Needle); e.Line2 = M(e.Line2); e.Line3 = M(e.Line3); e.Card = M(e.Card); e.ShadowColor = M(e.ShadowColor); }
            t.Palette = to;
        }

        static Theme Neon()
        {
            var t = new Theme { Id = "neon", Name = "Neonowe miasto", Back = "#08090D", Palette = 1 };
            var i = t.Items; const string black = "#08090D", card = "#141821", tr = "#2B313D", ink = "#E8EEF2", dim = "#8B97A6", fn = "Chakra Petch", fb = "Chakra Petch Bold"; string main = Palettes[0][0], sec = Palettes[0][1], bad = Palettes[0][2];
            System.Func<int, int, int, int, string, int, int, string, Element> Plate = (x, y, w, h, col, cut, style, col2) => new Element { Kind = Kind.Panel, X = x, Y = y, W = w, H = h, Color = col, Color2 = col2, Radius = cut, Cut = true, Style = style, Thickness = 2 };
            i.Add(Plate(14, 14, 292, 128, main, 18, 0, tr));
            var clock = V(29, 20, 264, 84, "time", fb, 104, black, 0); clock.Fx = 3; clock.Seconds = 8; i.Add(clock);
            i.Add(V(32, 106, 256, 26, "datelong", fb, 19, black));
            i.Add(Plate(316, 14, 150, 128, sec, 18, 1, tr));
            i.Add(W(328, 24, 58, 0, ink, main));
            var temp = V(384, 28, 72, 48, "weather.temp", fb, 42, ink, 2); i.Add(temp);
            i.Add(V(330, 90, 124, 40, "weather.desc", fn, 17, sec));
            i.Add(Plate(14, 152, 452, 8, main, 0, 2, black));
            string[] n = { "CPU", "GPU", "RAM" }, s = { "cpu.load", "gpu.load", "ram.load" }, u = { "cpu.temp", "gpu.temp", "ram.used" };
            for (int k = 0; k < 3; k++)
            {
                int x = 14 + k * 153;
                i.Add(Plate(x, 170, 146, 98, card, 14, 0, tr));
                i.Add(T(x + 14, 177, 50, 22, n[k], fb, 18, sec));
                i.Add(V(x + 62, 177, 74, 22, u[k], fn, 18, dim, 2, k < 2 ? 85 : 0, bad));
                i.Add(V(x + 13, 201, 122, 40, s[k], fb, 42, ink, 0, 90, bad));
                var bar = B(x + 14, 247, 118, 11, s[k], main, tr, 90); bar.WarnColor = bad; bar.Segments = 14; bar.Cut = true; i.Add(bar);
            }
            i.Add(T(18, 280, 92, 26, "Pobieranie", fn, 16, dim));
            i.Add(V(110, 280, 116, 26, "net.down", fb, 21, ink));
            i.Add(T(252, 280, 99, 26, "Wysyłanie", fn, 16, dim, 2));
            i.Add(V(364, 280, 102, 26, "net.up", fb, 21, ink));
            return t;
        }

        // Trzy kolejne motywy w tym samym stylu, razem z powyższym tworzą gotowy zestaw.
        const string NK = "#08090D", NC = "#141821", NT = "#2B313D", NI = "#E8EEF2", ND = "#8B97A6", NF = "Chakra Petch", NB = "Chakra Petch Bold";
        static Element Plate(int x, int y, int w, int h, string col, int cut, int style = 0, string col2 = NK) { return new Element { Kind = Kind.Panel, X = x, Y = y, W = w, H = h, Color = col, Color2 = col2, Radius = cut, Cut = true, Style = style, Thickness = 2 }; }
        static Element Blocks(int x, int y, int w, int h, string src, string col, int n, int warn, string bad) { var e = B(x, y, w, h, src, col, NT, warn); e.WarnColor = bad; e.Segments = n; e.Cut = true; return e; }
        static Element Glitch(Element e) { e.Fx = 3; e.Seconds = 8; return e; }

        static Theme NeonGra()
        {
            var t = new Theme { Id = "neon-gra", Name = "Neon: gra", Back = NK, Palette = 2 }; var i = t.Items; string main = Palettes[1][0], sec = Palettes[1][1], bad = Palettes[1][2];
            i.Add(Plate(14, 14, 452, 38, main, 12)); i.Add(V(30, 19, 120, 28, "time", NB, 28, NK)); i.Add(V(190, 21, 262, 24, "datelong", NB, 18, NK, 2));
            string[] n = { "GPU", "CPU" }, l = { "gpu.load", "cpu.load" }, d = { "gpu.temp", "cpu.temp" };
            for (int k = 0; k < 2; k++)
            {
                int x = 14 + k * 231; i.Add(Plate(x, 62, 221, 146, main, 18, 1)); i.Add(T(x + 24, 72, 70, 26, n[k], NB, 22, sec)); i.Add(V(x + 110, 72, 95, 26, d[k], NF, 22, NI, 2, 85, bad));
                i.Add(Glitch(V(x + 18, 104, 188, 66, l[k], NB, 84, NI, 0, 95, bad))); i.Add(Blocks(x + 20, 180, 181, 13, l[k], main, 18, 95, bad));
            }
            i.Add(Plate(14, 218, 452, 8, main, 0, 2));
            string[] m = { "FPS", "RAM", "VRAM" }, s = { "fps.now", "ram.load", "gpu.vram" };
            for (int k = 0; k < 3; k++) { int x = 14 + k * 153; i.Add(Plate(x, 236, 146, 70, NC, 12)); i.Add(T(x + 14, 242, 120, 22, m[k], NF, 16, ND)); var v = V(x + 14, 266, 122, 34, s[k], NB, 30, NI, 0, k > 0 ? 92 : 0, bad); v.Unit = k > 0; i.Add(v); if (k == 0) i.Add(V(x + 80, 242, 54, 22, "fps.gen", NB, 18, sec, 2)); }
            return t;
        }

        static Theme NeonMuzyka()
        {
            var t = new Theme { Id = "neon-muzyka", Name = "Neon: muzyka", Back = NK, Palette = 4 }; var i = t.Items; string main = Palettes[3][0], sec = Palettes[3][1], bad = Palettes[3][2];
            i.Add(new Element { Kind = Kind.Cover, X = 14, Y = 14, W = 202, H = 202, Radius = 26, Cut = true, Color = main, Color2 = NC });
            i.Add(Glitch(V(232, 16, 234, 92, "music.title", NB, 34, NI))); i.Add(V(232, 114, 234, 28, "music.artist", NF, 21, sec));
            i.Add(Blocks(232, 156, 234, 16, "music.progress", main, 22, 0, bad)); i.Add(V(232, 182, 234, 26, "music.time", NF, 20, ND));
            i.Add(Plate(14, 228, 452, 8, main, 0, 2)); i.Add(Plate(14, 246, 202, 60, main, 16)); i.Add(V(32, 251, 172, 50, "time", NB, 54, NK));
            string[] n = { "CPU", "GPU", "RAM" }, s = { "cpu.load", "gpu.load", "ram.load" };
            for (int k = 0; k < 3; k++) { int x = 232 + k * 80; i.Add(T(x, 248, 72, 20, n[k], NB, 16, sec)); i.Add(V(x, 272, 74, 32, s[k], NB, 29, NI, 0, 92, bad)); }
            return t;
        }

        static Theme NeonWiadomosc()
        {
            var t = new Theme { Id = "neon-wiadomosc", Name = "Neon: wiadomości", Back = NK, Palette = 1 }; var i = t.Items; string main = Palettes[0][0], sec = Palettes[0][1], bad = Palettes[0][2];
            i.Add(Plate(14, 14, 452, 48, main, 16)); i.Add(Glitch(T(32, 20, 280, 36, "Wiadomości", NB, 28, NK))); i.Add(V(330, 20, 118, 36, "time", NB, 28, NK, 2));
            string[] s = { "discord", "messenger", "slack" };
            for (int k = 0; k < 3; k++) i.Add(new Element { Kind = Kind.Notify, Source = s[k], X = 14, Y = 72 + k * 66, W = 452, H = 58, Sender = true, Cut = true, Radius = 14, Color = NI, Color2 = NC, WarnColor = bad });
            i.Add(Plate(14, 272, 452, 8, main, 0, 2)); i.Add(V(18, 286, 300, 24, "datelong", NF, 17, sec)); i.Add(V(380, 286, 84, 24, "weather.temp", NB, 20, NI, 2));
            return t;
        }

        /// Spokojny, ciemny ekran na noc: bez zakłóceń i bez jasnych płaszczyzn.
        static Theme NeonNoc()
        {
            var t = new Theme { Id = "neon-noc", Name = "Neon: noc", Back = "#050508" }; var i = t.Items;
            i.Add(Plate(14, 14, 452, 292, "#3A1820", 28, 1)); i.Add(V(30, 66, 420, 120, "time", NB, 136, "#B8324A", 1)); i.Add(V(30, 206, 420, 32, "datelong", NF, 23, "#8A4A57", 1)); i.Add(Plate(170, 258, 140, 7, "#3A1820", 0, 2, "#050508"));
            return t;
        }

        public const string Logo = "auxel:logo.png"; // obrazek wbudowany w program
        public const string Hello = "powitanie", Bye = "pozegnanie";
        /// Powitanie i pożegnanie. Dużo czystej czerni: ekran maluje ją sam, więc napis pojawia się szybciej.
        public static Theme Greet(bool bye, bool tall)
        {
            int pal = bye ? 1 : 0; string main = Palettes[pal][0], sec = Palettes[pal][1]; var t = new Theme { Id = bye ? Bye : Hello, Name = bye ? "Pożegnanie" : "Powitanie", Back = "#000000", Palette = pal + 1, Portrait = tall }; var i = t.Items;
            int w = t.Width, h = t.Height, mid = tall ? 206 : 132; string one = bye ? "WYPINANIE" : "INICJACJA POŁĄCZENIA", two = bye ? "Z SIECI..." : "NEURONOWEGO...", line = bye ? "Zrywanie połączenia" : "Synchronizacja";
            int s1 = bye ? tall ? 44 : 58 : tall ? 22 : 35, s2 = bye ? tall ? 44 : 58 : tall ? 32 : 52, h1 = s1 * 11 / 10, h2 = s2 * 11 / 10, top = mid - (h1 + h2) / 2;
            i.Add(Plate(14, 14, w - 28, 10, main, 0, 2)); i.Add(new Element { Kind = Kind.Picture, X = 16, Y = 33, W = 28, H = 28, Path = Logo }); i.Add(T(52, 34, 130, 26, "AUXEL", NB, 21, NI)); i.Add(V(w - 136, 32, 120, 30, "time", NB, 26, NI, 2));
            i.Add(Glitch(T(10, top, w - 20, h1, one, NB, s1, main, 1))); i.Add(Glitch(T(10, top + h1, w - 20, h2, two, NB, s2, main, 1)));
            i.Add(Plate(tall ? 40 : 110, mid + 80, w - (tall ? 80 : 220), 38, sec, 12)); i.Add(T(tall ? 46 : 116, mid + 84, w - (tall ? 92 : 232), 30, line, NB, 22, "#000000", 1));
            i.Add(V(16, h - 58, w - 32, 26, "datelong", NF, 19, ND, 1)); i.Add(Plate(14, h - 24, w - 28, 10, main, 0, 2));
            return t;
        }

        static Theme NeonPogoda()
        {
            var t = new Theme { Id = "neon-pogoda", Name = "Neon: pogoda", Back = NK, Palette = 3 }; var i = t.Items; string main = Palettes[2][0], sec = Palettes[2][1];
            i.Add(Plate(14, 14, 292, 124, main, 18)); i.Add(Glitch(V(30, 20, 152, 80, "weather.temp", NB, 100, NK))); i.Add(V(32, 104, 156, 26, "weather.city", NB, 20, NK));
            i.Add(T(188, 22, 104, 20, "Wiatr", NF, 15, NK, 2)); i.Add(V(188, 41, 104, 26, "weather.wind", NB, 21, NK, 2)); i.Add(T(188, 70, 104, 20, "Wilgotność", NF, 15, NK, 2)); i.Add(V(188, 89, 104, 26, "weather.humidity", NB, 21, NK, 2));
            i.Add(Plate(316, 14, 150, 124, sec, 18, 1)); i.Add(W(341, 24, 100, 0, NI, main)); i.Add(Plate(14, 148, 452, 8, main, 0, 2));
            i.Add(V(18, 163, 290, 26, "weather.desc", NF, 20, sec)); i.Add(V(320, 163, 144, 26, "time", NB, 24, NI, 2));
            for (int k = 1; k < 4; k++) { int x = 14 + (k - 1) * 153; i.Add(Plate(x, 198, 146, 108, NC, 14)); i.Add(V(x + 16, 205, 80, 22, "weather.day" + k, NB, 17, main)); i.Add(W(x + 12, 234, 62, k, NI, main)); i.Add(V(x + 80, 234, 58, 32, "weather.max" + k, NB, 29, NI)); i.Add(V(x + 80, 270, 58, 26, "weather.min" + k, NF, 21, ND)); }
            return t;
        }

        static Theme Kokpit()
        {
            var t = new Theme { Id = "kokpit", Name = "Kokpit", Back = "#16110C" };
            var i = t.Items; const string a = "#FFA62B", dim = "#A08A6C", tr = "#33281B", ink = "#FFE9CB";
            string[] src = { "cpu.load", "gpu.load", "ram.load" }, sub = { "cpu.temp", "gpu.temp", "ram.used" }, n = { "CPU", "GPU", "RAM" };
            for (int k = 0; k < 3; k++)
            {
                int x = 14 + k * 154;
                i.Add(R(x, 58, 144, src[k], a, tr, 13, 90));
                i.Add(V(x + 22, 96, 100, 48, src[k], "Chakra Petch", 42, ink, 1));
                i.Add(T(x + 32, 174, 80, 22, n[k], "Chakra Petch", 20, dim, 1));
                i.Add(V(x + 12, 206, 120, 34, sub[k], "Chakra Petch", 28, a, 1, k < 2 ? 85 : 0));
            }
            i.Add(V(20, 14, 160, 30, "time", "Chakra Petch", 28, ink));
            i.Add(V(200, 14, 260, 30, "datelong", "Chakra Petch", 19, dim, 2));
            i.Add(P(20, 256, 440, 1, tr));
            i.Add(T(20, 272, 90, 30, "Pobieranie", "Barlow", 17, dim));
            i.Add(V(112, 272, 120, 30, "net.down", "Chakra Petch", 24, ink));
            i.Add(T(240, 272, 96, 30, "Wysyłanie", "Barlow", 17, dim, 2));
            i.Add(V(348, 272, 116, 30, "net.up", "Chakra Petch", 24, ink));
            return t;
        }

        static Theme Dwa()
        {
            var t = new Theme { Id = "dwa", Name = "Dwie liczby", Back = "#F0532D" };
            var i = t.Items; const string dark = "#1B1240", light = "#FFF3E6";
            i.Add(P(240, 0, 240, 320, dark));
            i.Add(T(22, 18, 200, 30, "Procesor", "Barlow Bold", 25, dark));
            i.Add(V(14, 66, 216, 124, "cpu.temp", "Barlow Condensed Bold", 158, dark, 0, 85, "#FFF3E6"));
            i.Add(B(22, 222, 196, 14, "cpu.load", dark, "#331B1240"));
            i.Add(V(22, 252, 196, 42, "cpu.load", "Barlow Condensed Bold", 42, dark));
            i.Add(T(262, 18, 200, 30, "Karta graficzna", "Barlow Bold", 25, light));
            i.Add(V(254, 66, 216, 124, "gpu.temp", "Barlow Condensed Bold", 158, light, 0, 85, "#FF7A4D"));
            i.Add(B(262, 222, 196, 14, "gpu.load", light, "#33FFF3E6"));
            i.Add(V(262, 252, 196, 42, "gpu.load", "Barlow Condensed Bold", 42, light));
            return t;
        }

        static Theme Papier()
        {
            var t = new Theme { Id = "papier", Name = "Kartka z kalendarza", Back = "#E4E8E4" };
            var i = t.Items; const string ink = "#18211E", dim = "#64716C", red = "#C8322B";
            i.Add(V(24, 26, 210, 74, "time", "DM Serif", 88, ink));
            i.Add(V(26, 116, 210, 32, "weekday", "DM Serif", 30, red));
            i.Add(V(26, 148, 210, 28, "date", "Barlow", 23, dim));
            i.Add(P(26, 192, 196, 1, "#B9C2BD"));
            i.Add(W(22, 206, 58, 0, "#8C9994", red));
            i.Add(V(92, 208, 100, 36, "weather.temp", "DM Serif", 38, ink));
            i.Add(V(92, 246, 136, 44, "weather.desc", "Barlow", 18, dim));
            i.Add(P(246, 0, 234, 320, "#F6F8F5"));
            i.Add(new Element { Kind = Kind.Calendar, X = 258, Y = 18, W = 210, H = 284, Font = "Barlow", Size = 21, Color = ink, Color2 = "#8C9994", WarnColor = red });
            return t;
        }

        static Theme Plyta()
        {
            var t = new Theme { Id = "plyta", Name = "Teraz gra", Back = "#2A1626", Back2 = "#170C16" };
            var i = t.Items; const string ink = "#FBEFF3", dim = "#B995A8", acc = "#FF8FA3", tr = "#4A2C42";
            i.Add(new Element { Kind = Kind.Cover, X = 24, Y = 24, W = 196, H = 196, Radius = 10, Color = ink, Color2 = tr });
            i.Add(V(242, 26, 216, 100, "music.title", "Barlow Bold", 33, ink));
            i.Add(V(242, 134, 216, 30, "music.artist", "Barlow", 22, dim));
            i.Add(B(242, 180, 216, 8, "music.progress", acc, tr));
            i.Add(V(242, 196, 216, 24, "music.time", "Barlow", 17, dim));
            i.Add(V(24, 246, 150, 52, "time", "Barlow Light", 60, ink));
            string[] n = { "CPU", "GPU", "RAM" }, s = { "cpu.load", "gpu.load", "ram.load" };
            for (int k = 0; k < 3; k++)
            {
                i.Add(T(242 + k * 76, 246, 64, 20, n[k], "Barlow", 16, dim));
                i.Add(V(242 + k * 76, 268, 70, 30, s[k], "Barlow", 28, ink, 0, 90));
            }
            return t;
        }

        static Theme Pogoda()
        {
            var t = new Theme { Id = "pogoda", Name = "Pogoda", Back = "#1C5D8C", Back2 = "#7DB6CF" };
            var i = t.Items; const string w = "#FFFFFF", soft = "#D8ECF5", sun = "#FFD766";
            i.Add(V(24, 18, 250, 28, "weather.city", "Barlow Bold", 24, w));
            i.Add(V(300, 18, 156, 28, "time", "Barlow Bold", 24, w, 2));
            i.Add(W(300, 56, 146, 0, w, sun));
            i.Add(V(18, 62, 250, 94, "weather.temp", "Barlow Light", 124, w));
            i.Add(V(24, 168, 290, 28, "weather.desc", "Barlow", 22, w));
            i.Add(P(0, 212, 480, 108, "#38103A5A"));
            for (int k = 1; k < 4; k++)
            {
                int x = 24 + (k - 1) * 150;
                i.Add(V(x, 222, 76, 24, "weather.day" + k, "Barlow", 18, soft));
                i.Add(W(x - 4, 248, 60, k, w, sun));
                i.Add(V(x + 64, 250, 60, 28, "weather.max" + k, "Barlow Bold", 27, w));
                i.Add(V(x + 64, 280, 60, 24, "weather.min" + k, "Barlow", 20, soft));
            }
            return t;
        }

        static Theme Wykresy()
        {
            var t = new Theme { Id = "wykresy", Name = "Wykresy", Back = "#07191B" };
            var i = t.Items; const string dim = "#7FA3A2", ink = "#E6F5F2", grid = "#17353A";
            string[] n = { "Procesor", "Karta graficzna", "RAM", "Pobieranie" }, s = { "cpu.load", "gpu.load", "ram.load", "net.down" }, c = { "#4FD6C2", "#F7C548", "#B69CFF", "#FF7F6B" };
            for (int k = 0; k < 4; k++)
            {
                int x = 18 + k % 2 * 232, y = 12 + k / 2 * 156;
                i.Add(T(x, y + 4, 126, 24, n[k], "Plex Mono", 14, dim));
                i.Add(V(x + 98, y, 114, 30, s[k], "Plex Mono", 25, ink, 2));
                i.Add(C(x, y + 38, 212, 96, s[k], c[k], grid));
            }
            return t;
        }

        static Theme Wieza()
        {
            var t = new Theme { Id = "wieza", Name = "Wieża (pionowy)", Portrait = true, Back = "#12151F" };
            var i = t.Items; const string ink = "#F3F4F8", dim = "#8890A6", tr = "#262C3E";
            i.Add(V(20, 20, 280, 84, "time", "Barlow Condensed Bold", 112, ink, 1));
            i.Add(V(20, 116, 280, 28, "datelong", "Barlow", 21, dim, 1));
            string[] n = { "Procesor", "Karta graficzna", "RAM" }, l = { "cpu.load", "gpu.load", "ram.load" }, s = { "cpu.temp", "gpu.temp", "ram.used" }, c = { "#6EA8FF", "#A6E36E", "#FFB86B" };
            for (int k = 0; k < 3; k++)
            {
                int y = 164 + k * 78;
                i.Add(T(20, y, 170, 24, n[k], "Barlow", 19, dim));
                i.Add(V(180, y, 120, 24, s[k], "Barlow Bold", 22, c[k], 2, k < 2 ? 85 : 0));
                i.Add(V(20, y + 28, 92, 34, l[k], "Barlow Bold", 36, ink));
                i.Add(B(120, y + 38, 180, 14, l[k], c[k], tr, 90));
            }
            i.Add(P(20, 400, 280, 1, tr));
            i.Add(W(16, 412, 56, 0, ink, "#FFD166"));
            i.Add(V(84, 416, 80, 48, "weather.temp", "Barlow Bold", 42, ink));
            i.Add(V(160, 412, 140, 56, "weather.desc", "Barlow", 18, dim, 2));
            return t;
        }

        static Theme Ramka()
        {
            var t = new Theme { Id = "ramka", Name = "Ramka na zdjęcia", Back = "#000000" };
            var i = t.Items;
            i.Add(new Element { Kind = Kind.Picture, X = 0, Y = 0, W = 480, H = 320, Seconds = 20 });
            i.Add(P(18, 226, 214, 76, "#8C0A0C14", 12));
            i.Add(V(34, 234, 110, 36, "time", "Barlow Bold", 40, "#FFFFFF"));
            i.Add(V(34, 272, 186, 22, "datelong", "Barlow", 17, "#E3E3EA"));
            i.Add(V(150, 234, 68, 36, "weather.temp", "Barlow", 32, "#FFFFFF", 2));
            return t;
        }
    }
}
