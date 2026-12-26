using System;
using System.Collections.Generic;
using System.Linq;

namespace Auxel
{
    /// Gotowe zestawy w innych stylach. Leżą tylko w folderach zestawów, nie w "Domyślnych".
    public static partial class Builtin
    {
        static readonly string[][][] Families =
        {
            Palettes,
            // szkło: tło u góry, tło u dołu, kolor główny, drugi kolor
            new[] { new[] { "#1A2150", "#6A3D78", "#8FD3FF", "#FFB3D1" }, new[] { "#062A3A", "#1D7C86", "#9BF0DC", "#FFE08A" }, new[] { "#2A1430", "#B0533F", "#FFC48A", "#FF8FA3" }, new[] { "#15181D", "#3A414C", "#E6ECF5", "#9DB4D6" } },
            // terminal: jasny, przygaszony, tło, alarm
            new[] { new[] { "#4CFF88", "#1F8A48", "#020904", "#FFE14C" }, new[] { "#FFB43A", "#9A6414", "#0B0602", "#FF5A3C" }, new[] { "#6FD8FF", "#2B7396", "#02070B", "#FFB43A" }, new[] { "#E8EDE9", "#7C857F", "#060707", "#FF5A4F" } },
            // synthwave: różowy, turkus, słońce, tło u góry, tło u dołu, płyty
            new[] { new[] { "#FF4FC3", "#3DE7FF", "#FFC145", "#0D0522", "#3A0F57", "#150626" }, new[] { "#FF6A3D", "#FFD23F", "#FF3D7F", "#14060F", "#5A1631", "#1C0810" }, new[] { "#8B6BFF", "#4DFFC9", "#FF6FD8", "#060822", "#1C1F66", "#0A0C2C" }, new[] { "#39E6A0", "#5CC8FF", "#F9F871", "#04121A", "#0D4650", "#061A22" } },
            // zegary: wskazówka, opis, tło, płyta
            new[] { new[] { "#FF3B2F", "#FFA45C", "#0C0D0F", "#1A1D21" }, new[] { "#2FA8FF", "#8FD0FF", "#090C10", "#16202B" }, new[] { "#FFC21A", "#FFE08A", "#0E0C08", "#221E16" }, new[] { "#3DDC84", "#A8F0C6", "#090D0B", "#17211C" } }
        };
        static readonly string[][] FamilyNames = { PaletteNames, new[] { "Zmierzch", "Laguna", "Zachód", "Grafit" }, new[] { "Zielony", "Bursztynowy", "Niebieski", "Biały" }, new[] { "Różowy", "Pomarańczowy", "Fioletowy", "Miętowy" }, new[] { "Czerwony", "Niebieski", "Żółty", "Zielony" } };
        public static string[][] PalettesOf(Theme t) { return Families[t.Family >= 0 && t.Family < Families.Length ? t.Family : 0]; }
        public static string[] NamesOf(Theme t) { return FamilyNames[t.Family >= 0 && t.Family < FamilyNames.Length ? t.Family : 0]; }

        public static List<Theme> More()
        {
            var l = new List<Theme> { Szklo(), SzkloGra(), SzkloMuzyka(), SzkloPogoda(), SzkloWiadomosc(), SzkloNoc(), Term(), TermGra(), TermMuzyka(), TermPogoda(), TermWiadomosc(), TermNoc(), Fala(), FalaGra(), FalaMuzyka(), FalaPogoda(), FalaWiadomosc(), FalaNoc(), Zegary(), ZegaryGra(), ZegaryMuzyka(), ZegaryPogoda(), ZegaryWiadomosc(), ZegaryNoc() }; foreach (var t in l) Whole(t); return l;
        }
        /// Karta razem z tym, co na niej leży, jest jednym klockiem.
        static void Whole(Theme t)
        {
            if (t.Family != 1 && t.Family != 3) return; var l = t.Items.Where(e => !e.Locked).ToList(); if (!l.Any(e => e.Group != 0)) return; int g = 0;
            foreach (var b in Arrange.Blocks(l)) { g++; bool card = b.Items.Any(e => e.Kind == Kind.Panel); foreach (var e in b.Items) e.Group = card && b.Items.Count > 1 ? g : 0; }
        }
        /// Świeży egzemplarz gotowego motywu.
        public static Theme Find(string id) { var r = string.IsNullOrEmpty(id) ? null : All().FirstOrDefault(t => t.Id == id) ?? More().FirstOrDefault(t => t.Id == id); if (r != null) Roles.Ready(r); return r; }

        static Element With(Element e, Action<Element> a) { a(e); return e; }
        static Element Spec(int x, int y, int w, int h, int n, int style, string col, string back) { return new Element { Kind = Kind.Spectrum, X = x, Y = y, W = w, H = h, Segments = n, Style = style, Color = col, Color2 = back }; }
        static Element Gau(int x, int y, int w, int h, string src, int style, int sweep, int th, string col, string back, string needle, int warn = 0) { return new Element { Kind = Kind.Gauge, X = x, Y = y, W = w, H = h, Source = src, Style = style, Sweep = sweep, Thickness = th, Color = col, Color2 = back, Needle = needle, Warn = warn, Smooth = 700 }; }
        static Element Msg(string s, int x, int y, int w, int h, string ink, string card, string badge, int rad, bool cut = false) { return new Element { Kind = Kind.Notify, Source = s, X = x, Y = y, W = w, H = h, Sender = true, Cut = cut, Radius = rad, Color = ink, Color2 = card, WarnColor = badge }; }
        static readonly string[] Load3 = { "cpu.load", "gpu.load", "ram.load" }, Name3 = { "CPU", "GPU", "RAM" }, Sub3 = { "cpu.temp", "gpu.temp", "ram.used" };

        // ---------- Szkło ----------

        const string GI = "#FFFFFF", GS = "#C8FFFFFF", GB = "Barlow Bold", GL = "Barlow Light", GN = "Barlow";
        static Theme Glass(string id, string name, int blob)
        {
            var p = Families[1][0]; var t = new Theme { Id = id, Name = name, Back = p[0], Back2 = p[1], Palette = 1, Family = 1, Enter = 4, EnterMs = 550, EnterGap = 45, EnterOrder = 1 }; Element a, b;
            // rozmyte plamy światła pod szkłem
            int[][] at = { new[] { -50, -60, 250, 300, 150, 250 }, new[] { 270, -90, 280, -80, 170, 240 }, new[] { 120, 90, 300, -100, 60, 210 } }; var q = at[blob % 3];
            a = P(q[0], q[1], q[2], q[2], "#2EFFB3D1", q[2] / 2); b = P(q[3], q[4], q[5], q[5], "#2E8FD3FF", q[5] / 2); foreach (var z in new[] { a, b }) { z.Grad = 3; z.Color3 = "#04" + z.Color.Substring(3); z.Color = "#4A" + z.Color.Substring(3); } a.Enter = b.Enter = 0; a.Locked = b.Locked = true; t.Items.Add(a); t.Items.Add(b); return t;
        }
        static int pane = 1;
        /// Szyba: półprzezroczysta płyta z jaśniejszą krawędzią u góry.
        static void Pane(Theme t, int x, int y, int w, int h, int rad = 18)
        {
            int g = pane++; t.Items.Add(With(P(x, y, w, h, "#2CFFFFFF", rad), e => { e.Grad = 3; e.Color3 = "#12FFFFFF"; e.Group = g; })); t.Items.Add(With(P(x, y, w, h, "#70FFFFFF", rad), e => { e.Style = 1; e.Thickness = 1; e.Grad = 3; e.Color3 = "#14FFFFFF"; e.Group = g; }));
        }
        static Element Glide(Element e, int fx = 1) { e.WarnFx = fx; return e; }
        static Theme Szklo()
        {
            var t = Glass("szklo", "Szkło", 0); var i = t.Items; string acc = Families[1][0][2], two = Families[1][0][3]; Pane(t, 14, 14, 296, 176); Pane(t, 320, 14, 146, 176);
            i.Add(With(V(30, 26, 264, 104, "time", GL, 104, GI), e => e.Digits = 3)); i.Add(V(34, 142, 262, 30, "datelong", GN, 22, GS));
            i.Add(With(W(352, 22, 82, 0, GI, two), e => { e.Move = 5; e.MoveMs = 5000; })); i.Add(V(330, 104, 126, 44, "weather.temp", GL, 46, GI, 1)); i.Add(V(330, 152, 126, 26, "weather.city", GN, 18, GS, 1));
            for (int k = 0; k < 3; k++)
            {
                int x = 14 + k * 155; Pane(t, x, 200, 142, 106); i.Add(Glide(With(R(x + 10, 214, 78, Load3[k], acc, "#26FFFFFF", 7, 90), e => { e.Grad = 1; e.Color3 = two; e.Smooth = 800; })));
                i.Add(With(V(x + 20, 236, 58, 34, Load3[k], GB, 25, GI, 1), e => e.Unit = false)); i.Add(T(x + 90, 222, 46, 22, Name3[k], GN, 17, GS)); i.Add(V(x + 90, 248, 48, 30, Sub3[k], GB, 21, GI, 0, k < 2 ? 85 : 0));
            }
            return t;
        }
        static Theme SzkloGra()
        {
            var t = Glass("szklo-gra", "Szkło: gra", 1); var i = t.Items; string acc = Families[1][0][2], two = Families[1][0][3];
            Pane(t, 14, 14, 200, 144); i.Add(T(32, 24, 100, 24, "FPS", GN, 19, GS)); i.Add(With(V(28, 50, 172, 84, "fps.now", GL, 88, GI), e => { e.Unit = false; e.Digits = 4; })); i.Add(V(130, 24, 68, 24, "fps.gen", GB, 19, two, 2)); i.Add(With(V(32, 130, 160, 20, "fps.low", GN, 15, GS), e => e.Unit = true));
            for (int k = 0; k < 2; k++)
            {
                int x = 224 + k * 126; Pane(t, x, 14, 116, 144); i.Add(Glide(With(R(x + 12, 24, 92, Load3[k], k == 0 ? acc : two, "#26FFFFFF", 8, 95), e => e.Smooth = 800))); i.Add(With(V(x + 24, 52, 68, 36, Load3[k], GB, 30, GI, 1), e => e.Unit = false)); i.Add(T(x + 12, 124, 40, 24, Name3[k], GN, 18, GS)); i.Add(Glide(V(x + 50, 124, 56, 24, Sub3[k], GB, 21, GI, 2, 85)));
            }
            Pane(t, 14, 168, 452, 138); i.Add(With(C(28, 200, 424, 94, "gpu.load", two, "#1AFFFFFF"), e => { e.Source2 = "cpu.load"; e.Line2 = acc; e.Line = 3; })); i.Add(T(30, 174, 60, 22, "GPU", GB, 16, two)); i.Add(T(84, 174, 60, 22, "CPU", GB, 16, acc)); i.Add(T(258, 174, 60, 22, "VRAM", GN, 16, GS, 2)); i.Add(V(324, 174, 54, 22, "gpu.vram", GB, 17, GI)); i.Add(V(380, 174, 72, 22, "time", GB, 17, GI, 2));
            return t;
        }
        static Theme SzkloMuzyka()
        {
            var t = Glass("szklo-muzyka", "Szkło: muzyka", 2); t.CoverBack = true; var i = t.Items; string acc = Families[1][0][2], two = Families[1][0][3]; Pane(t, 14, 14, 452, 204, 22);
            i.Add(new Element { Kind = Kind.Cover, X = 28, Y = 28, W = 176, H = 176, Radius = 14, Color = GI, Color2 = "#33FFFFFF", Move = 3, MoveMs = 7000, MoveSize = 35 }); i.Add(V(222, 32, 230, 74, "music.title", GB, 30, GI)); i.Add(V(222, 110, 230, 28, "music.artist", GN, 21, GS));
            i.Add(With(B(222, 156, 230, 8, "music.progress", acc, "#30FFFFFF"), e => { e.CoverTint = 1; e.Grad = 1; e.Color3 = two; })); i.Add(V(222, 172, 230, 24, "music.time", GN, 17, GS));
            Pane(t, 14, 228, 316, 78); i.Add(With(Spec(28, 238, 288, 58, 32, 1, acc, "#00FFFFFF"), e => e.CoverTint = 1)); Pane(t, 340, 228, 126, 78); i.Add(V(346, 240, 114, 54, "time", GL, 44, GI, 1)); return t;
        }
        static Theme SzkloPogoda()
        {
            var t = Glass("szklo-pogoda", "Szkło: pogoda", 1); var i = t.Items; string acc = Families[1][0][2], two = Families[1][0][3]; Pane(t, 14, 14, 452, 160, 22);
            i.Add(With(W(28, 22, 144, 0, GI, two), e => { e.Move = 5; e.MoveMs = 5000; })); i.Add(V(184, 24, 150, 92, "weather.temp", GL, 96, GI)); i.Add(V(186, 128, 270, 32, "weather.desc", GN, 21, GS)); i.Add(V(334, 28, 118, 26, "weather.city", GB, 19, GI, 2)); i.Add(V(334, 58, 118, 24, "time", GN, 20, GS, 2)); i.Add(V(334, 92, 118, 24, "weather.wind", GN, 18, GS, 2));
            for (int k = 1; k < 4; k++) { int x = 14 + (k - 1) * 155; Pane(t, x, 184, 142, 122); i.Add(V(x + 14, 192, 116, 24, "weather.day" + k, GB, 18, GS, 1)); i.Add(W(x + 10, 222, 66, k, GI, two)); i.Add(V(x + 80, 224, 54, 32, "weather.max" + k, GB, 28, GI)); i.Add(V(x + 80, 260, 54, 26, "weather.min" + k, GN, 21, acc)); }
            return t;
        }
        static Theme SzkloWiadomosc()
        {
            var t = Glass("szklo-wiadomosc", "Szkło: wiadomości", 0); var i = t.Items; i.Add(T(26, 14, 260, 40, "Wiadomości", GL, 34, GI)); i.Add(V(330, 14, 124, 40, "time", GL, 34, GI, 2)); string[] s = { "messenger", "discord", "slack" };
            for (int k = 0; k < 3; k++) { Pane(t, 14, 64 + k * 82, 452, 74, 20); i.Add(Msg(s[k], 18, 66 + k * 82, 444, 70, GI, "#00FFFFFF", "#FF4F6D", 18)); } return t;
        }
        static Theme SzkloNoc()
        {
            var t = new Theme { Id = "szklo-noc", Name = "Szkło: noc", Back = "#05070D", Enter = 1, EnterMs = 900 }; t.Items.Add(With(P(40, 60, 400, 200, "#141C2A", 40), e => { e.Style = 1; e.Thickness = 1; })); t.Items.Add(V(50, 82, 380, 120, "time", GL, 124, "#5D7391", 1)); t.Items.Add(V(50, 212, 380, 28, "datelong", GN, 21, "#3C4B61", 1)); return t;
        }

        // ---------- Terminal ----------

        const string TF = "Plex Mono", TN = "Terminal";
        static Theme Tty(string id, string name, string cmd)
        {
            var p = Families[2][0]; var t = new Theme { Id = id, Name = name, Back = p[2], Palette = 1, Family = 2, Enter = 7, EnterMs = 260, EnterGap = 50, EnterOrder = 1 }; var i = t.Items;
            i.Add(With(P(6, 6, 468, 308, p[1], 10), e => { e.Style = 1; e.Thickness = 1; e.Move = 2; e.MoveMs = 9000; e.MoveSize = 18; e.MoveColor = p[0]; e.Locked = true; e.Enter = 0; }));
            i.Add(With(T(20, 14, 330, 24, "auxel@pc:~$ " + cmd, TF, 16, p[0]), e => { e.Fx = 4; e.FxMs = 70; e.Repeat = 30; e.Own = true; })); i.Add(V(370, 14, 92, 24, "time", TF, 17, p[0], 2)); i.Add(With(P(20, 42, 440, 1, p[1]), e => e.Enter = 7)); return t;
        }
        /// Delikatne linie kineskopu na wierzchu.
        static Theme Scan(Theme t) { t.Items.Add(With(P(0, 0, 480, 320, "#00000000"), e => { e.Style = 3; e.Color2 = "#38000000"; e.Locked = true; e.Enter = 0; })); return t; }
        static Element Led(int x, int y, int w, int h, string src, int n, int warn = 90) { var p = Families[2][0]; var e = B(x, y, w, h, src, p[0], "#1A" + "4CFF88", warn); e.Segments = n; e.Radius = 0; e.WarnColor = p[3]; e.WarnFx = 2; return e; }
        static Element Tv(int x, int y, int w, int h, string src, int size, int al = 0, int warn = 0, bool soft = false) { var p = Families[2][0]; return V(x, y, w, h, src, TF, size, soft ? p[1] : p[0], al, warn, p[3]); }
        static Element Tt(int x, int y, int w, int h, string s, int size, int al = 0) { return T(x, y, w, h, s, TF, size, Families[2][0][1], al); }
        static Theme Term()
        {
            var t = Tty("terminal", "Terminal", "status"); var i = t.Items; string[] l = { "cpu.load", "gpu.load", "ram.load", "disk.load" }, n = { "cpu", "gpu", "ram", "dsk" }, u = { "cpu.temp", "gpu.temp", "ram.used", "disk.free" };
            for (int k = 0; k < 4; k++) { int y = 54 + k * 34; i.Add(Tt(20, y, 44, 26, n[k], 18)); i.Add(Led(66, y + 5, 236, 16, l[k], 26)); i.Add(With(Tv(308, y, 64, 26, l[k], 18, 2, 90), e => e.Digits = 1)); i.Add(Tv(376, y, 86, 26, u[k], 16, 2, k < 2 ? 85 : 0, true)); }
            i.Add(P(20, 194, 440, 1, Families[2][0][1])); i.Add(With(Tv(20, 204, 226, 72, "time", 72), e => { e.Fx = 5; e.FxMs = 90; e.Repeat = 60; })); i.Add(Tv(22, 280, 230, 24, "datelong", 15, 0, 0, true));
            i.Add(Tt(262, 206, 50, 24, "rx", 17)); i.Add(Tv(300, 206, 160, 24, "net.down", 17, 2)); i.Add(Tt(262, 232, 50, 24, "tx", 17)); i.Add(Tv(300, 232, 160, 24, "net.up", 17, 2)); i.Add(Tt(262, 258, 70, 24, "temp", 17)); i.Add(Tv(330, 258, 130, 24, "weather.temp", 17, 2)); i.Add(Tt(262, 282, 50, 22, "up", 15)); i.Add(Tv(296, 282, 164, 22, "uptime", 14, 2, 0, true)); return Scan(t);
        }
        static Theme TermGra()
        {
            var t = Tty("terminal-gra", "Terminal: gra", "top --game"); var i = t.Items; string a = Families[2][0][0], b = Families[2][0][1]; i.Add(Tt(20, 50, 60, 22, "fps", 17)); i.Add(With(Tv(18, 72, 210, 86, "fps.now", 96), e => { e.Unit = false; e.Digits = 1; e.Fx = 1; })); i.Add(Tt(20, 164, 40, 24, "1%", 16)); i.Add(With(Tv(58, 164, 60, 24, "fps.low", 16), e => e.Unit = false)); i.Add(Tv(130, 164, 90, 24, "fps.gen", 16, 2, 0, true));
            for (int k = 0; k < 2; k++) { int y = 54 + k * 68; i.Add(Tt(250, y, 50, 26, k == 0 ? "gpu" : "cpu", 18)); i.Add(Tv(300, y, 70, 26, Load3[1 - k], 18, 2, 97)); i.Add(Tv(384, y, 78, 26, Sub3[1 - k], 18, 2, 85)); i.Add(Led(250, y + 32, 212, 18, Load3[1 - k], 22, 97)); }
            i.Add(P(20, 194, 440, 1, b)); i.Add(With(C(20, 204, 440, 76, "gpu.load", a, "#1A4CFF88"), e => { e.Style = 2; e.Span = 60; })); i.Add(Tt(20, 284, 60, 22, "vram", 15)); i.Add(Tv(70, 284, 90, 22, "gpu.vramgb", 15)); i.Add(Tt(190, 284, 40, 22, "ram", 15)); i.Add(Tv(232, 284, 90, 22, "ram.used", 15)); i.Add(Tt(350, 284, 40, 22, "pwr", 15)); i.Add(Tv(390, 284, 70, 22, "gpu.power", 15, 2)); return Scan(t);
        }
        static Theme TermMuzyka()
        {
            var t = Tty("terminal-muzyka", "Terminal: muzyka", "play --now"); var i = t.Items; i.Add(With(Tv(20, 52, 440, 40, "music.title", 28), e => { e.Fx = 5; e.FxMs = 45; })); i.Add(Tv(20, 94, 440, 26, "music.artist", 18, 0, 0, true));
            i.Add(With(Spec(20, 130, 440, 116, 32, 3, Families[2][0][0], "#124CFF88"), e => e.MoveColor = Families[2][0][3])); i.Add(With(Led(20, 260, 300, 14, "music.progress", 40, 0), e => e.WarnFx = 0)); i.Add(Tv(326, 254, 134, 26, "music.time", 15, 2)); i.Add(Tt(20, 284, 40, 22, "cpu", 15)); i.Add(Tv(60, 284, 60, 22, "cpu.load", 15)); i.Add(Tt(150, 284, 40, 22, "gpu", 15)); i.Add(Tv(190, 284, 60, 22, "gpu.load", 15)); i.Add(Tv(280, 284, 180, 22, "datelong", 13, 2, 0, true)); return Scan(t);
        }
        static Theme TermPogoda()
        {
            var t = Tty("terminal-pogoda", "Terminal: pogoda", "weather"); var i = t.Items; string a = Families[2][0][0], b = Families[2][0][1]; i.Add(With(W(24, 54, 112, 0, a, Families[2][0][3]), e => { e.Move = 5; e.MoveMs = 5000; })); i.Add(Tv(150, 54, 150, 76, "weather.temp", 80)); i.Add(With(Tv(152, 138, 308, 28, "weather.desc", 18), e => { e.Fx = 4; e.FxMs = 60; }));
            i.Add(Tv(310, 54, 150, 24, "weather.city", 17, 2)); i.Add(Tt(310, 82, 60, 22, "wind", 15)); i.Add(Tv(360, 82, 100, 22, "weather.wind", 15, 2)); i.Add(Tt(310, 108, 60, 22, "hum", 15)); i.Add(Tv(360, 108, 100, 22, "weather.humidity", 15, 2)); i.Add(P(20, 176, 440, 1, b));
            for (int k = 1; k < 4; k++) { int y = 186 + (k - 1) * 40; i.Add(Tv(20, y, 80, 32, "weather.day" + k, 18)); i.Add(W(104, y, 34, k, a, Families[2][0][3])); i.Add(Tv(150, y, 60, 32, "weather.min" + k, 18, 2, 0, true)); i.Add(Tt(214, y, 160, 32, "·················", 16)); i.Add(Tv(390, y, 70, 32, "weather.max" + k, 20, 2)); } return Scan(t);
        }
        static Theme TermWiadomosc()
        {
            var t = Tty("terminal-wiadomosc", "Terminal: wiadomości", "tail -f inbox"); var i = t.Items; string[] s = { "messenger", "discord", "slack" }; for (int k = 0; k < 3; k++) i.Add(With(Msg(s[k], 20, 54 + k * 76, 440, 68, Families[2][0][0], "#1A4CFF88", Families[2][0][3], 0), e => e.WarnColor = "#D8402F")); i.Add(Tv(20, 284, 440, 22, "datelong", 15, 0, 0, true)); return Scan(t);
        }
        static Theme TermNoc()
        { var t = new Theme { Id = "terminal-noc", Name = "Terminal: noc", Back = "#000000", Enter = 1, EnterMs = 900 }; t.Items.Add(V(20, 90, 440, 120, "time", TF, 124, "#1C6A38", 1)); t.Items.Add(V(20, 222, 440, 26, "datelong", TF, 17, "#154A29", 1)); return t; }

        // ---------- Synthwave ----------

        const string SF = "Chakra Petch", SB = "Chakra Petch Bold", SI = "#F6EEFF", SD = "#B9A5D6";
        static Theme Wave(string id, string name, int horizon, bool sun, int sx = 150)
        {
            var p = Families[3][0]; var t = new Theme { Id = id, Name = name, Back = p[3], Back2 = p[4], Palette = 1, Family = 3, Enter = 6, EnterMs = 450, EnterGap = 50 }; var i = t.Items; Action<Element> still = e => { e.Enter = 0; e.Locked = true; };
            if (sun) { i.Add(With(P(sx, horizon - 128, 180, 180, p[2], 90), e => { e.Grad = 3; e.Color3 = p[0]; still(e); })); for (int k = 0; k < 5; k++) i.Add(With(P(sx - 4, horizon - 70 + k * 15, 188, 3 + k, p[5]), still)); }
            i.Add(With(P(0, horizon, 480, 320 - horizon, "#90FF4FC3"), e => { e.Style = 4; e.Color2 = p[5]; e.Move = 1; e.MoveMs = 2600; still(e); })); i.Add(With(P(0, horizon - 1, 480, 2, p[0]), still)); return t;
        }
        static Element Slab(int x, int y, int w, int h, string edge, int cut = 14) { return With(Plate(x, y, w, h, edge, cut, 1), e => { e.Thickness = 2; }); }
        static void Box2(Theme t, int x, int y, int w, int h, string edge, int cut = 14) { int g = pane++; t.Items.Add(With(Plate(x, y, w, h, "#D0150626", cut), e => e.Group = g)); t.Items.Add(With(Slab(x, y, w, h, edge, cut), e => e.Group = g)); }
        static Element Chrome(Element e) { e.Grad = 3; e.Color3 = Families[3][0][0]; e.Color4 = "#FFFFFF"; e.Color = Families[3][0][1]; e.Shadow = 3; e.ShadowColor = "#B0000000"; return e; }
        static Theme Fala()
        {
            var t = Wave("fala", "Synthwave", 176, true); var i = t.Items; var p = Families[3][0]; i.Add(With(Chrome(V(20, 36, 440, 116, "time", SB, 138, p[1], 1)), e => e.Outline = 2)); i.Add(With(V(90, 8, 300, 26, "datelong", SB, 18, SI, 1), e => e.Shadow = 1));
            for (int k = 0; k < 3; k++) { int x = 14 + k * 155; Box2(t, x, 200, 142, 106, k == 1 ? p[1] : p[0]); i.Add(T(x + 14, 208, 50, 24, Name3[k], SB, 18, k == 1 ? p[1] : p[0])); i.Add(V(x + 62, 208, 68, 24, Sub3[k], SF, 17, SD, 2, k < 2 ? 85 : 0, "#FF5A4F")); i.Add(With(V(x + 12, 234, 120, 40, Load3[k], SB, 38, SI, 0, 90, "#FF5A4F"), e => { e.WarnFx = 1; e.Digits = 1; })); i.Add(With(B(x + 14, 282, 114, 12, Load3[k], p[1], "#402A4F70"), e => { e.Segments = 16; e.Grad = 1; e.Color3 = p[0]; e.Radius = 0; })); }
            return t;
        }
        static Theme FalaGra()
        {
            var t = Wave("fala-gra", "Synthwave: gra", 214, false); var i = t.Items; var p = Families[3][0];
            for (int k = 0; k < 2; k++) { int x = k == 0 ? 10 : 320; i.Add(With(Gau(x, 26, 150, 142, Load3[k], 0, 250, 12, p[1], "#50351A5C", "#FFFFFF", 95), e => { e.Grad = 1; e.Color3 = p[0]; e.Style = 2; e.WarnFx = 1; })); i.Add(V(x + 30, 72, 90, 40, Load3[k], SB, 34, SI, 1)); i.Add(T(x + 30, 116, 90, 24, Name3[k], SB, 18, p[k], 1)); i.Add(V(x + 30, 168, 90, 28, Sub3[k], SB, 24, SI, 1, 85, "#FF5A4F")); }
            i.Add(T(170, 22, 140, 26, "FPS", SB, 20, SD, 1)); i.Add(With(Chrome(V(160, 50, 160, 90, "fps.now", SB, 92, p[1], 1)), e => { e.Unit = false; e.Digits = 1; })); i.Add(V(170, 144, 140, 26, "fps.gen", SB, 20, p[2], 1)); Box2(t, 14, 232, 452, 74, p[0], 16);
            string[] n = { "1% low", "VRAM", "RAM", "Moc" }, s = { "fps.low", "gpu.vram", "ram.load", "gpu.power" }; for (int k = 0; k < 4; k++) { int x = 32 + k * 110; i.Add(T(x, 240, 96, 22, n[k], SF, 16, SD)); i.Add(With(V(x, 264, 100, 34, s[k], SB, 27, SI), e => e.Unit = k > 0)); } return t;
        }
        static Theme FalaMuzyka()
        {
            var t = Wave("fala-muzyka", "Synthwave: muzyka", 206, false); var i = t.Items; i.First(x => x.Style == 4).Move = 0; /* widmo potrzebuje całego łącza */ var p = Families[3][0]; i.Add(new Element { Kind = Kind.Cover, X = 16, Y = 16, W = 176, H = 176, Radius = 20, Cut = true, Color = p[0], Color2 = "#2A1140", Move = 2, MoveMs = 4000, MoveSize = 30, MoveColor = p[1] });
            i.Add(With(V(208, 16, 256, 82, "music.title", SB, 32, SI), e => { e.Fx = 1; e.Color = p[0]; })); i.Add(V(208, 104, 256, 28, "music.artist", SB, 21, p[1])); i.Add(With(B(208, 146, 256, 14, "music.progress", p[1], "#402A4F70"), e => { e.Segments = 28; e.Grad = 1; e.Color3 = p[0]; e.Radius = 0; })); i.Add(V(208, 168, 180, 24, "music.time", SF, 17, SD)); i.Add(V(380, 164, 84, 30, "time", SB, 27, SI, 2));
            i.Add(With(Spec(16, 214, 448, 96, 36, 0, p[1], "#00000000"), e => { e.Grad = 3; e.Color3 = p[0]; e.MoveColor = p[2]; })); return t;
        }
        static Theme FalaPogoda()
        {
            var t = Wave("fala-pogoda", "Synthwave: pogoda", 176, true, 24); var i = t.Items; var p = Families[3][0]; i.Add(With(W(48, 40, 128, 0, "#FFFFFF", p[2]), e => { e.Move = 5; e.MoveMs = 5000; })); i.Add(With(Chrome(V(216, 22, 170, 96, "weather.temp", SB, 108, p[1])), e => e.Outline = 2)); i.Add(With(V(220, 126, 246, 28, "weather.desc", SB, 20, SI), e => e.Shadow = 2)); i.Add(V(370, 20, 96, 26, "time", SB, 22, SI, 2)); i.Add(V(356, 50, 110, 24, "weather.city", SF, 17, SD, 2)); i.Add(V(356, 78, 110, 24, "weather.wind", SF, 17, SD, 2));
            for (int k = 1; k < 4; k++) { int x = 14 + (k - 1) * 155; Box2(t, x, 192, 142, 114, k == 2 ? p[1] : p[0]); i.Add(V(x + 14, 200, 114, 24, "weather.day" + k, SB, 18, k == 2 ? p[1] : p[0])); i.Add(W(x + 10, 228, 64, k, "#FFFFFF", p[2])); i.Add(V(x + 80, 226, 56, 34, "weather.max" + k, SB, 29, SI)); i.Add(V(x + 80, 264, 56, 26, "weather.min" + k, SF, 21, SD)); } return t;
        }
        static Theme FalaWiadomosc()
        {
            var t = Wave("fala-wiadomosc", "Synthwave: wiadomości", 250, false); var i = t.Items; var p = Families[3][0]; i.Add(With(T(18, 10, 300, 44, "Wiadomości", SB, 34, p[0]), e => e.Fx = 1)); i.Add(V(340, 14, 124, 38, "time", SB, 32, SI, 2)); string[] s = { "messenger", "discord", "slack" };
            for (int k = 0; k < 3; k++) { i.Add(Msg(s[k], 14, 64 + k * 74, 452, 66, SI, "#E8150828", "#FF3D6E", 16, true)); i.Add(Slab(14, 64 + k * 74, 452, 66, k == 1 ? p[1] : p[0], 16)); } i.Add(With(V(18, 288, 440, 24, "datelong", SB, 17, SI, 1), e => e.Shadow = 2)); return t;
        }
        static Theme FalaNoc()
        { var t = new Theme { Id = "fala-noc", Name = "Synthwave: noc", Back = "#050210", Enter = 1, EnterMs = 900 }; t.Items.Add(With(P(0, 226, 480, 94, "#2A1038"), e => { e.Style = 4; e.Color2 = "#050210"; e.Locked = true; e.Enter = 0; })); t.Items.Add(V(20, 50, 440, 124, "time", SB, 136, "#7A3A8C", 1)); t.Items.Add(V(20, 184, 440, 28, "datelong", SF, 21, "#5A3470", 1)); return t; }

        // ---------- Zegary ----------

        const string ZB = "Barlow Condensed Bold", ZN = "Barlow Condensed", ZI = "#F4F5F7", ZD = "#8D949E", ZT = "#4A5059";
        static Theme Dash(string id, string name) { var p = Families[4][0]; return new Theme { Id = id, Name = name, Back = p[2], Palette = 1, Family = 4, Enter = 1, EnterMs = 700, EnterGap = 60 }; }
        /// Okrągły zegar: płyta, podziałka, wskazówka, liczba i podpis.
        static void Meter(Theme t, int x, int y, int s, string src, string sub, string name, int warn, int swarn, int num)
        {
            var p = Families[4][0]; int g = pane++, c = s / 2; Action<Element> G = e => { e.Group = g; t.Items.Add(e); };
            G(With(P(x, y, s, s, p[3], c), e => { e.Grad = 3; e.Color3 = p[2]; })); G(With(P(x, y, s, s, "#3A4048", c), e => { e.Style = 1; e.Thickness = 2; })); G(With(Gau(x + 8, y + 8, s - 16, s - 16, src, 1, 270, Math.Max(8, s / 13), ZI, ZT, p[0], warn), e => { e.Segments = s > 170 ? 30 : 20; e.WarnColor = p[0]; }));
            G(T(x + c - 40, y + s * 30 / 100, 80, s / 9, name, ZN, Math.Max(13, s / 11), ZD, 1)); G(With(V(x + c - s / 4, y + s * 65 / 100, s / 2, num * 9 / 10, src, ZB, num, ZI, 1), e => { })); if (sub != null) G(With(V(x + c - s / 4, y + s * 84 / 100, s / 2, s / 9, sub, ZN, Math.Max(13, s / 10), p[1], 1, swarn, p[0]), e => e.WarnFx = 1));
        }
        static Element Tiles(int x, int y, int w, int h, int size) { return With(V(x, y, w, h, "time", ZB, size, ZI, 1), e => { e.Card = "#262A30"; e.Radius = 6; e.Digits = 2; e.DigitMs = 500; }); }
        static Theme Zegary()
        {
            var t = Dash("zegary", "Zegary"); var i = t.Items; var p = Families[4][0]; Meter(t, 6, 100, 214, "gpu.load", "gpu.temp", "GPU", 95, 85, 44); Meter(t, 260, 100, 214, "cpu.load", "cpu.temp", "CPU", 95, 85, 44); i.Add(Tiles(100, 8, 280, 84, 66)); i.Add(With(V(8, 14, 92, 60, "datelong", ZN, 18, ZD), e => { })); i.Add(V(388, 14, 84, 40, "weather.temp", ZB, 38, ZI, 2)); i.Add(V(380, 56, 92, 24, "weather.city", ZN, 17, ZD, 2));
            i.Add(T(215, 236, 50, 20, "RAM", ZN, 16, ZD, 1)); i.Add(With(V(212, 256, 56, 28, "ram.load", ZB, 24, ZI, 1), e => { })); i.Add(With(B(220, 290, 40, 8, "ram.load", p[0], "#2A2E34", 0), e => e.Radius = 4)); return t;
        }
        static Theme ZegaryGra()
        {
            var t = Dash("zegary-gra", "Zegary: gra"); var i = t.Items; var p = Families[4][0]; Meter(t, 110, 6, 260, "fps.now", null, "FPS", 0, 0, 62); i.Add(With(V(200, 230, 80, 24, "fps.gen", ZB, 22, p[1], 1), e => { }));
            for (int k = 0; k < 2; k++) { int x = k == 0 ? 6 : 374; string a = k == 0 ? "gpu" : "cpu"; i.Add(T(x, 10, 100, 26, a.ToUpper(), ZB, 22, ZD, k * 2)); i.Add(With(V(x, 38, 100, 48, a + ".temp", ZB, 46, ZI, k * 2, 85, p[0]), e => e.WarnFx = 1)); i.Add(V(x, 92, 100, 30, a + ".load", ZN, 27, p[1], k * 2)); }
            i.Add(P(6, 270, 468, 44, p[3], 10)); string[] n = { "RAM", "VRAM", "1% low" }, s = { "ram.load", "gpu.vram", "fps.low" }; for (int k = 0; k < 3; k++) { int x = 22 + k * 152; i.Add(T(x, 278, 60, 28, n[k], ZN, 20, ZD)); i.Add(With(V(x + 62, 278, 74, 28, s[k], ZB, 25, ZI, 2), e => e.Unit = k < 2)); } return t;
        }
        static Theme ZegaryMuzyka()
        {
            var t = Dash("zegary-muzyka", "Zegary: muzyka"); var i = t.Items; var p = Families[4][0]; i.Add(new Element { Kind = Kind.Ring, X = 8, Y = 8, W = 220, H = 220, Source = "music.progress", Color = p[0], Color2 = "#2A2E34", Thickness = 8, Sweep = 360 }); i.Add(new Element { Kind = Kind.Cover, X = 26, Y = 26, W = 184, H = 184, Radius = 92, Color = p[1], Color2 = p[3] });
            i.Add(V(246, 14, 224, 84, "music.title", ZB, 38, ZI)); i.Add(V(246, 102, 224, 30, "music.artist", ZN, 25, p[1])); i.Add(V(246, 136, 224, 26, "music.time", ZN, 20, ZD)); i.Add(Tiles(246, 172, 160, 54, 42)); i.Add(With(P(8, 238, 464, 74, p[3], 12), e => { })); i.Add(With(Spec(20, 246, 440, 58, 40, 0, p[0], "#00000000"), e => { e.Grad = 1; e.Color3 = p[1]; e.Radius = 3; })); return t;
        }
        static Theme ZegaryPogoda()
        {
            var t = Dash("zegary-pogoda", "Zegary: pogoda"); var i = t.Items; var p = Families[4][0]; i.Add(new Element { Kind = Kind.Clock, X = 10, Y = 10, W = 196, H = 196, Color = ZI, Color2 = ZT, WarnColor = p[0] }); i.Add(With(W(222, 10, 110, 0, ZI, p[1]), e => { e.Move = 5; e.MoveMs = 5000; })); i.Add(V(340, 14, 132, 88, "weather.temp", ZB, 96, ZI)); i.Add(V(224, 122, 246, 30, "weather.desc", ZN, 24, p[1])); i.Add(V(224, 154, 150, 26, "weather.city", ZN, 21, ZD)); i.Add(V(360, 154, 110, 26, "weather.wind", ZN, 21, ZD, 2)); i.Add(V(224, 182, 246, 24, "datelong", ZN, 20, ZD));
            for (int k = 1; k < 4; k++) { int x = 10 + (k - 1) * 156; i.Add(P(x, 218, 148, 94, p[3], 12)); i.Add(V(x + 12, 224, 60, 24, "weather.day" + k, ZN, 20, ZD)); i.Add(W(x + 10, 248, 58, k, ZI, p[1])); i.Add(V(x + 80, 230, 60, 38, "weather.max" + k, ZB, 36, ZI)); i.Add(V(x + 80, 274, 60, 28, "weather.min" + k, ZN, 25, p[1])); } return t;
        }
        static Theme ZegaryWiadomosc()
        {
            var t = Dash("zegary-wiadomosc", "Zegary: wiadomości"); var i = t.Items; var p = Families[4][0]; i.Add(T(16, 12, 230, 50, "Wiadomości", ZB, 40, ZI)); i.Add(Tiles(300, 8, 168, 58, 44)); i.Add(P(16, 68, 60, 4, p[0], 2)); string[] s = { "messenger", "discord", "slack" }; for (int k = 0; k < 3; k++) { i.Add(Msg(s[k], 14, 84 + k * 76, 452, 68, ZI, p[3], "#E5372C", 12)); i.Add(P(14, 96 + k * 76, 4, 44, p[0], 2)); } return t;
        }
        static Theme ZegaryNoc()
        { var t = new Theme { Id = "zegary-noc", Name = "Zegary: noc", Back = "#050505", Enter = 1, EnterMs = 900 }; t.Items.Add(With(V(10, 60, 460, 160, "time", ZB, 128, "#7E3A2C", 1), e => { e.Card = "#110C0B"; e.Radius = 8; e.Digits = 2; e.DigitMs = 600; })); t.Items.Add(V(20, 240, 440, 32, "datelong", ZN, 25, "#5C3A32", 1)); return t; }
    }
}
