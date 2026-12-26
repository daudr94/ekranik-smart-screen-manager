using System;
using System.Collections.Generic;
using System.Linq;

namespace Auxel
{
    /// Zestaw Neon: własny projekt w stylu cyberpunk. Ścięte płyty, pasy ostrzegawcze, segmentowe łuki i zakłócenia.
    public static partial class Builtin
    {
        static Theme City(string id, string name, int pal) { return new Theme { Id = id, Name = name, Back = NK, Palette = pal, Enter = 7, EnterMs = 260, EnterGap = 35, EnterOrder = 1 }; }
        /// Elementy na wspólnej płycie tworzą klocek.
        static Theme Cards(Theme t) { int g = 0; foreach (var b in Arrange.Blocks(t.Items.Where(e => !e.Locked).ToList())) { g++; foreach (var e in b.Items) e.Group = b.Items.Count > 1 && b.Items.Any(x => x.Kind == Kind.Panel) ? g : 0; } return t; }
        static Element Hazard(int x, int y, int w, int h, string col) { return With(Plate(x, y, w, h, col, 0, 2), e => { e.Move = 1; e.MoveMs = 1800; }); }
        static Element Edge(int x, int y, int w, int h, string col, string light, int cut = 18, int ms = 5000) { return With(Plate(x, y, w, h, col, cut, 1), e => { e.Move = 2; e.MoveMs = ms; e.MoveSize = 18; e.MoveColor = light; }); }
        static Element Shine(Element e) { e.Move = 3; e.MoveMs = 9000; e.MoveSize = 22; return e; }
        static Element Code(int x, int y, int w, string s, string col) { return With(T(x, y, w, 18, s, NF, 13, col), e => { e.Own = true; e.Fx = 4; e.FxMs = 50; e.Repeat = 45; }); }
        /// Kontrolka: widać ją tylko, gdy karta się przegrzewa.
        static Element Lamp(int x, int y, int w, string bad) { return With(T(x, y, w, 18, "PRZEGRZANIE", NB, 13, bad, 2), e => { e.Cond = 1; e.CondSource = "gpu.temp"; e.CondValue = 85; e.Move = 4; e.MoveMs = 900; e.MoveSize = 70; }); }
        static Element Core(int x, int y, int w, int h, string src, string main, string bad, int th, int seg, int warn) { return With(Gau(x, y, w, h, src, 2, 260, th, main, NT, NI, warn), e => { e.Segments = seg; e.Grad = 1; e.Color3 = bad; e.WarnColor = bad; e.WarnFx = 1; }); }

        static Theme Neon()
        {
            var t = City("neon", "Neonowe miasto", 1); var i = t.Items; string main = Palettes[0][0], sec = Palettes[0][1], bad = Palettes[0][2];
            i.Add(Code(14, 6, 230, "SYS//AUXEL  LINK:OK", ND)); i.Add(Lamp(330, 6, 138, bad));
            i.Add(Shine(Plate(12, 28, 300, 112, main, 20))); i.Add(Glitch(V(28, 34, 232, 78, "time", NB, 94, NK))); i.Add(V(30, 112, 234, 22, "datelong", NB, 17, NK)); i.Add(With(Plate(276, 42, 22, 84, main, 0, 2), e => { e.Move = 1; e.MoveMs = 2600; }));
            i.Add(Edge(322, 28, 146, 112, sec, "#FFFFFF")); i.Add(With(W(330, 34, 58, 0, NI, main), e => { e.Move = 5; e.MoveMs = 5000; })); i.Add(V(386, 38, 72, 46, "weather.temp", NB, 40, NI, 2)); i.Add(With(V(334, 94, 124, 40, "weather.desc", NF, 16, sec), e => { e.Fx = 5; e.FxMs = 45; }));
            i.Add(Hazard(12, 148, 456, 8, main));
            for (int k = 0; k < 3; k++)
            {
                int x = 12 + k * 154; i.Add(Plate(x, 164, 148, 110, NC, 16)); i.Add(P(x + 24, 164, 50, 3, main)); i.Add(Core(x + 6, 172, 84, 80, Load3[k], main, bad, 9, 22, 90)); i.Add(With(V(x + 20, 196, 56, 32, Load3[k], NB, 27, NI, 1, 90, bad), e => { e.Unit = false; e.Digits = 1; }));
                i.Add(T(x + 94, 174, 48, 24, Name3[k], NB, 20, sec)); i.Add(With(V(x + 88, 202, 52, 22, Sub3[k], NF, 16, ND, 2, k < 2 ? 85 : 0, bad), e => e.WarnFx = 2)); i.Add(With(Blocks(x + 14, 256, 120, 9, Load3[k], main, 16, 90, bad), e => { e.Grad = 1; e.Color3 = bad; }));
            }
            i.Add(With(C(12, 284, 130, 28, "net.down", sec, "#00000000"), e => { e.Style = 2; e.Span = 30; })); string[] n = { "Pobieranie", "Wysyłanie", "Dysk" }, s = { "net.down", "net.up", "disk.load" };
            for (int k = 0; k < 3; k++) { int x = 152 + k * 110; i.Add(T(x, 279, 102, 16, n[k], NF, 13, ND)); i.Add(V(x, 294, 104, 22, s[k], NB, 19, NI)); } return Cards(t);
        }
        static Theme NeonGra()
        {
            var t = City("neon-gra", "Neon: gra", 2); var i = t.Items; string main = Palettes[1][0], sec = Palettes[1][1], bad = Palettes[1][2]; i.Add(Code(14, 6, 230, "MODE//COMBAT  SYNC:OK", ND)); i.Add(Lamp(330, 6, 138, bad));
            i.Add(Shine(Plate(156, 28, 168, 124, main, 22))); i.Add(T(172, 34, 60, 22, "FPS", NB, 18, NK)); i.Add(V(246, 34, 62, 22, "fps.gen", NB, 18, NK, 2)); i.Add(With(Glitch(V(162, 54, 156, 72, "fps.now", NB, 82, NK, 1)), e => e.Unit = false)); i.Add(T(180, 126, 58, 20, "1% low", NF, 14, NK, 2)); i.Add(With(V(244, 126, 56, 20, "fps.low", NB, 15, NK), e => e.Unit = false));
            string[] n = { "GPU", "CPU" }, l = { "gpu.load", "cpu.load" }, d = { "gpu.temp", "cpu.temp" };
            for (int k = 0; k < 2; k++) { int x = k == 0 ? 8 : 330; i.Add(Core(x, 26, 142, 132, l[k], main, bad, 13, 30, 97)); i.Add(With(V(x + 26, 62, 90, 42, l[k], NB, 36, NI, 1), e => e.Digits = 1)); i.Add(T(x + 26, 104, 90, 20, n[k], NB, 17, sec, 1)); i.Add(With(V(x + 26, 128, 90, 26, d[k], NB, 21, NI, 1, 85, bad), e => e.WarnFx = 2)); }
            i.Add(Hazard(12, 166, 456, 8, main)); i.Add(Plate(12, 182, 456, 66, NC, 16)); i.Add(With(C(24, 206, 432, 38, "gpu.load", main, "#1E2B313D"), e => { e.Source2 = "cpu.load"; e.Line2 = sec; e.Line = 2; e.Span = 60; })); i.Add(T(30, 186, 40, 18, "GPU", NB, 13, main)); i.Add(T(74, 186, 40, 18, "CPU", NB, 13, sec));
            string[] m = { "VRAM", "RAM", "Moc" }, s = { "gpu.vram", "ram.load", "gpu.power" }; for (int k = 0; k < 3; k++) { int x = 12 + k * 115; i.Add(Plate(x, 256, 109, 56, NC, 12)); i.Add(T(x + 12, 260, 90, 18, m[k], NF, 14, ND)); i.Add(V(x + 12, 278, 92, 30, s[k], NB, 26, NI, 0, k < 2 ? 92 : 0, bad)); }
            i.Add(Plate(357, 256, 111, 56, sec, 12)); i.Add(V(362, 264, 102, 40, "time", NB, 37, NK, 1)); return Cards(t);
        }
        static Theme NeonMuzyka()
        {
            var t = City("neon-muzyka", "Neon: muzyka", 4); var i = t.Items; string main = Palettes[3][0], sec = Palettes[3][1], bad = Palettes[3][2];
            i.Add(new Element { Kind = Kind.Cover, X = 12, Y = 12, W = 200, H = 200, Radius = 26, Cut = true, Color = main, Color2 = NC, Move = 2, MoveMs = 4500, MoveSize = 22, MoveColor = sec }); i.Add(With(V(226, 14, 242, 74, "music.title", NB, 32, NI), e => { e.Fx = 5; e.FxMs = 40; })); i.Add(V(226, 92, 242, 26, "music.artist", NF, 21, sec));
            i.Add(With(Blocks(226, 126, 242, 16, "music.progress", main, 24, 0, bad), e => { e.Grad = 1; e.Color3 = sec; })); i.Add(V(226, 148, 140, 24, "music.time", NF, 18, ND)); i.Add(V(368, 144, 100, 32, "time", NB, 29, NI, 2)); i.Add(Hazard(226, 184, 242, 6, main));
            string[] n = { "CPU", "GPU", "RAM" }; for (int k = 0; k < 3; k++) { int x = 226 + k * 82; i.Add(T(x, 194, 34, 20, n[k], NB, 14, sec)); i.Add(V(x + 36, 194, 44, 20, Load3[k], NF, 15, NI, 0, 92, bad)); }
            i.Add(Edge(12, 222, 456, 88, NT, main, 18, 7000)); i.Add(With(Spec(24, 232, 432, 68, 40, 3, main, "#802B313D"), e => { e.Grad = 3; e.Color3 = sec; e.MoveColor = bad; })); return t;
        }
        static Theme NeonPogoda()
        {
            var t = City("neon-pogoda", "Neon: pogoda", 3); var i = t.Items; string main = Palettes[2][0], sec = Palettes[2][1]; i.Add(Shine(Plate(12, 12, 292, 130, main, 20))); i.Add(Glitch(V(28, 18, 152, 84, "weather.temp", NB, 104, NK))); i.Add(V(30, 106, 160, 28, "weather.city", NB, 21, NK));
            i.Add(T(186, 24, 104, 20, "Wiatr", NF, 15, NK, 2)); i.Add(V(186, 43, 104, 26, "weather.wind", NB, 21, NK, 2)); i.Add(T(186, 76, 104, 20, "Wilgotność", NF, 15, NK, 2)); i.Add(V(186, 95, 104, 26, "weather.humidity", NB, 21, NK, 2));
            i.Add(Edge(314, 12, 154, 130, sec, "#FFFFFF")); i.Add(With(W(336, 22, 110, 0, NI, main), e => { e.Move = 5; e.MoveMs = 4500; })); i.Add(Hazard(12, 150, 456, 8, main)); i.Add(With(V(14, 165, 310, 26, "weather.desc", NF, 20, sec), e => { e.Fx = 4; e.FxMs = 50; })); i.Add(V(340, 165, 128, 26, "time", NB, 25, NI, 2));
            for (int k = 1; k < 4; k++) { int x = 12 + (k - 1) * 154; i.Add(Plate(x, 198, 148, 112, NC, 16)); i.Add(P(x + 24, 198, 50, 3, main)); i.Add(V(x + 16, 207, 110, 22, "weather.day" + k, NB, 17, main)); i.Add(With(W(x + 12, 236, 64, k, NI, main), e => { })); i.Add(V(x + 82, 236, 60, 32, "weather.max" + k, NB, 30, NI)); i.Add(V(x + 82, 273, 60, 26, "weather.min" + k, NF, 21, ND)); } return Cards(t);
        }
        static Theme NeonWiadomosc()
        {
            var t = City("neon-wiadomosc", "Neon: wiadomości", 1); var i = t.Items; string main = Palettes[0][0], sec = Palettes[0][1], bad = Palettes[0][2]; i.Add(Shine(Plate(12, 12, 456, 50, main, 16))); i.Add(Glitch(T(30, 19, 290, 36, "Wiadomości", NB, 29, NK))); i.Add(V(332, 19, 118, 36, "time", NB, 29, NK, 2));
            string[] s = { "messenger", "discord", "slack" }; for (int k = 0; k < 3; k++) { i.Add(Msg(s[k], 12, 72 + k * 66, 456, 58, NI, NC, bad, 14, true)); i.Add(Edge(12, 72 + k * 66, 456, 58, NT, k == 1 ? main : sec, 14, 4200 + k * 900)); }
            i.Add(Hazard(12, 274, 456, 8, main)); i.Add(V(16, 288, 300, 24, "datelong", NF, 17, sec)); i.Add(V(384, 288, 82, 24, "weather.temp", NB, 20, NI, 2)); return Cards(t);
        }
        /// Spokojny, ciemny ekran na noc: bez zakłóceń, bez jasnych płaszczyzn i bez ciągłego ruchu.
        static Theme NeonNoc()
        {
            var t = new Theme { Id = "neon-noc", Name = "Neon: noc", Back = "#050508", Enter = 1, EnterMs = 900 }; var i = t.Items; i.Add(Plate(14, 14, 452, 292, "#3A1820", 28, 1)); i.Add(P(38, 14, 90, 3, "#7A2434")); i.Add(P(352, 303, 90, 3, "#7A2434"));
            i.Add(With(V(30, 62, 420, 124, "time", NB, 138, "#B8324A", 1), e => { e.Digits = 1; e.DigitMs = 700; })); i.Add(V(30, 206, 420, 32, "datelong", NF, 23, "#8A4A57", 1)); i.Add(Plate(170, 258, 140, 7, "#3A1820", 0, 2, "#050508")); return t;
        }

        // ---------- start i koniec ----------

        /// Powitanie i pożegnanie w stylu Neon. Dużo czystej czerni: ekran maluje ją sam, więc napis pojawia się szybciej.
        public static Theme Greet(bool bye, bool tall)
        {
            int pal = bye ? 1 : 0; string main = Palettes[pal][0], sec = Palettes[pal][1], bad = Palettes[pal][2]; var t = new Theme { Id = bye ? Bye : Hello, Name = bye ? "Pożegnanie" : "Powitanie", Back = "#000000", Palette = pal + 1, Portrait = tall, Enter = 7, EnterMs = 220, EnterGap = 45, EnterOrder = 1 }; var i = t.Items;
            int w = t.Width, h = t.Height, mid = tall ? 206 : 132; string one = bye ? "WYPINANIE" : "INICJACJA POŁĄCZENIA", two = bye ? "Z SIECI..." : "NEURONOWEGO...", line = bye ? "Zrywanie połączenia" : "Synchronizacja"; int s1 = bye ? tall ? 44 : 58 : tall ? 22 : 35, s2 = bye ? tall ? 44 : 58 : tall ? 32 : 52, h1 = s1 * 11 / 10, h2 = s2 * 11 / 10, top = mid - (h1 + h2) / 2;
            i.Add(Hazard(14, 14, w - 28, 10, main)); i.Add(new Element { Kind = Kind.Picture, X = 16, Y = 33, W = 28, H = 28, Path = Logo }); i.Add(T(52, 34, 130, 26, "AUXEL", NB, 21, NI)); i.Add(V(w - 136, 32, 120, 30, "time", NB, 26, NI, 2)); i.Add(Glitch(T(10, top, w - 20, h1, one, NB, s1, main, 1))); i.Add(Glitch(T(10, top + h1, w - 20, h2, two, NB, s2, main, 1)));
            int px = tall ? 40 : 110, pw = w - (tall ? 80 : 220); i.Add(With(Plate(px, mid + 74, pw, 38, sec, 12), e => { e.Move = 3; e.MoveMs = 1600; e.MoveSize = 30; })); i.Add(T(px + 6, mid + 78, pw - 12, 30, line, NB, 22, "#000000", 1));
            i.Add(With(Blocks(16, h - 62, w - 32, 18, bye ? "greet.left" : "greet", main, tall ? 24 : 36, 0, bad), e => { e.Grad = 1; e.Color3 = sec; })); i.Add(Hazard(14, h - 24, w - 28, 10, main)); return t;
        }
        public static bool IsGreet(string id) { return id == Hello || id == Bye || id != null && (id.StartsWith("start-") || id.StartsWith("koniec-")); }
        /// Który ekran startu albo końca pasuje do stylu motywu.
        public static string GreetFor(Theme t, bool bye) { return t.Palette > 0 && t.Family > 0 && t.Family < Styles.Length ? (bye ? "koniec-" : "start-") + Styles[t.Family] : bye ? Bye : Hello; }
        static readonly string[] Styles = { "neon", "szklo", "terminal", "fala", "zegary" };
        static IEnumerable<Theme> Greetings() { foreach (bool bye in new[] { false, true }) { yield return GreetSzklo(bye); yield return GreetTerm(bye); yield return GreetFala(bye); yield return GreetZegary(bye); } }
        const string Later = "Do zobaczenia";
        static string Way(bool bye) { return bye ? "greet.left" : "greet"; }
        static string GreetId(bool bye, string style) { return (bye ? "koniec-" : "start-") + style; }

        static Theme GreetSzklo(bool bye)
        {
            var t = Glass(GreetId(bye, "szklo"), bye ? "Szkło: koniec" : "Szkło: start", bye ? 1 : 0); t.EnterMs = 350; t.EnterGap = 60; var i = t.Items; string acc = Families[1][0][2], two = Families[1][0][3];
            Pane(t, 80, 44, 320, 232, 28); foreach (var b in i.Where(e => e.W == 320)) { b.Move = 3; b.MoveMs = 2600; b.MoveSize = 16; b.MoveColor = "#40FFFFFF"; } i.Add(new Element { Kind = Kind.Picture, X = 208, Y = 64, W = 64, H = 64, Path = Logo }); i.Add(bye ? T(92, 138, 296, 48, Later, GL, 42, GI, 1) : V(92, 138, 296, 48, "hello", GL, 42, GI, 1)); i.Add(V(92, 190, 296, 28, bye ? "time" : "datelong", GN, 20, GS, 1));
            i.Add(With(B(130, 238, 220, 8, Way(bye), acc, "#30FFFFFF"), e => { e.Grad = 1; e.Color3 = two; e.Smooth = 200; })); return t;
        }
        static Theme GreetTerm(bool bye)
        {
            var t = Tty(GreetId(bye, "terminal"), bye ? "Terminal: koniec" : "Terminal: start", bye ? "shutdown" : "./auxel --start"); t.EnterGap = 20; t.Items.First(e => e.Text.StartsWith("auxel@")).FxMs = 35; var i = t.Items; string a = Families[2][0][0]; string[] l = bye ? new[] { "sensors ............ stop", "link ............. closed", "screen .............. off" } : new[] { "display .............. ok", "sensors .............. ok", "themes ............... ok" };
            for (int k = 0; k < 3; k++) { int n = k; i.Add(With(T(20, 58 + k * 30, 440, 26, l[k], TF, 18, Families[2][0][1]), e => { e.Own = true; e.Fx = 4; e.FxMs = 20; e.Enter = 1; e.EnterDelay = 250 + n * 300; })); }
            i.Add(With(bye ? T(20, 158, 440, 64, Later, TF, 46, a) : V(20, 158, 440, 64, "hello", TF, 52, a), e => { e.Fx = 5; e.FxMs = 55; e.Enter = 1; e.EnterDelay = 500; })); i.Add(With(Led(20, 246, 440, 24, Way(bye), 40, 0), e => { e.WarnFx = 0; e.Smooth = 150; })); i.Add(Tv(20, 280, 440, 24, bye ? "uptime" : "datelong", 16, 0, 0, true)); return Scan(t);
        }
        static Theme GreetFala(bool bye)
        {
            var t = Wave(GreetId(bye, "fala"), bye ? "Synthwave: koniec" : "Synthwave: start", 176, true); t.EnterMs = 350; t.EnterGap = 25; var i = t.Items; var p = Families[3][0];
            i.Add(With(Chrome(T(10, 44, 460, 100, bye ? Later : "AUXEL", SB, bye ? 62 : 112, p[1], 1)), e => e.Outline = 2)); i.Add(With(bye ? V(40, 198, 400, 44, "time", SB, 38, SI, 1) : V(40, 198, 400, 44, "hello", SB, 38, SI, 1), e => { e.Shadow = 3; e.Fx = 1; e.Color = p[0]; }));
            i.Add(With(B(60, 266, 360, 16, Way(bye), p[1], "#602A4F70"), e => { e.Segments = 30; e.Grad = 1; e.Color3 = p[0]; e.Radius = 0; e.Smooth = 200; })); return t;
        }
        static Theme GreetZegary(bool bye)
        {
            var t = Dash(GreetId(bye, "zegary"), bye ? "Zegary: koniec" : "Zegary: start"); t.EnterMs = 350; t.EnterGap = 90; var i = t.Items; var p = Families[4][0]; Meter(t, 122, 8, 236, Way(bye), null, bye ? "STOP" : "START", 0, 0, 50); foreach (var e in i) if (e.Kind == Kind.Gauge) { e.Smooth = 250; e.Grad = 1; e.Color3 = p[0]; }
            foreach (int x in new[] { 14, 378 }) i.Add(With(Hazard2(x, 40, 88, 6, p[0], p[2]), e => { })); i.Add(V(8, 60, 100, 40, "time", ZB, 38, ZI, 1)); i.Add(V(372, 60, 100, 40, "weather.temp", ZB, 38, ZI, 1)); i.Add(bye ? T(20, 256, 440, 52, Later, ZB, 46, ZI, 1) : V(20, 256, 440, 52, "hello", ZB, 46, ZI, 1)); return t;
        }
        static Element Hazard2(int x, int y, int w, int h, string a, string b) { return new Element { Kind = Kind.Panel, X = x, Y = y, W = w, H = h, Color = a, Color2 = b, Style = 2, Move = 1, MoveMs = 1500 }; }
    }
}
