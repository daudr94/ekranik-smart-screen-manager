using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Serialization;

namespace Auxel
{
    public enum Kind { Text, Value, Bar, Ring, Chart, Clock, WeatherIcon, Calendar, Cover, Picture, Panel, Notify }

    public class Element
    {
        [XmlAttribute] public Kind Kind;
        [XmlAttribute] public int X, Y, W = 100, H = 40;
        [XmlAttribute] public string Source = "";
        [XmlAttribute] public string Text = "";
        [XmlAttribute] public string Font = "Barlow";
        [XmlAttribute] public int Size = 24;
        [XmlAttribute] public int Align;             // 0 lewo, 1 środek, 2 prawo
        [XmlAttribute] public string Color = "#FFFFFF";
        [XmlAttribute] public string Color2 = "#33FFFFFF"; // tło paska, siatka, drugi kolor
        [XmlAttribute] public string WarnColor = "#FF5A4F";
        [XmlAttribute] public int Warn;              // 0 = wyłączone
        [XmlAttribute] public bool Unit = true;
        [XmlAttribute] public bool H12;              // godzina 12-godzinna; Unit decyduje wtedy o AM/PM
        [XmlAttribute] public int Thickness = 10;
        [XmlAttribute] public int Radius;
        [XmlAttribute] public int Seconds = 20;      // co ile zmienia się zdjęcie z folderu
        [XmlAttribute] public string Path = "";
        [XmlAttribute] public int Overflow;          // gdy tekst się nie mieści: 0 po kawałku, 1 płynnie, 2 utnij
        [XmlAttribute] public int Opacity = 100;     // krycie całego elementu w %
        [XmlAttribute] public int Show;              // powiadomienia: 0 zawsze, 1 gdy są nieprzeczytane, 2 tylko przez chwilę
        [XmlAttribute] public bool Sender;           // powiadomienia: pokaż nadawcę
        [XmlAttribute] public bool Cut;              // rogi ścięte zamiast zaokrąglonych, segmenty paska pochylone
        [XmlAttribute] public int Style;             // prostokąt: 0 pełny, 1 ramka, 2 pasy ostrzegawcze, 3 linie
        [XmlAttribute] public int Segments;          // pasek z klocków; 0 = ciągły
        [XmlAttribute] public int Fx;                // napis: 0 bez efektu, 1 neon, 2 rozszczepienie barw, 3 zakłócenia co Seconds
        [XmlAttribute] public bool Solo;             // zakłócenia niezależne od innych elementów; domyślnie wszystkie naraz
        [XmlAttribute] public bool Own;              // użytkownik sam wpisał napis, więc nie jest tłumaczony
        [XmlIgnore] public string Shown { get { return Own ? Text : L.T(Text); } }
        [XmlAttribute] public int Group;             // elementy z tym samym numerem (nie 0) zaznacza się i przesuwa razem
        public Element Copy() { return (Element)MemberwiseClone(); }
        [XmlIgnore] public Rectangle Rect { get { return new Rectangle(X, Y, W, H); } }
    }

    public class Theme
    {
        [XmlAttribute] public string Id = "";
        [XmlAttribute] public string Name = "Motyw";
        [XmlAttribute] public bool Portrait;
        [XmlAttribute] public string Back = "#101214";
        [XmlAttribute] public string Back2 = "";     // pusty = jednolite tło
        [XmlAttribute] public string BackImage = "";
        [XmlAttribute] public int Dim;               // przyciemnienie obrazu tła w %
        [XmlAttribute] public string Folder = "";    // identyfikator zestawu, do którego należy ta kopia; pusty = "Moje motywy"
        [XmlAttribute] public string Stock = "";     // z którego motywu domyślnego powstała
        [XmlAttribute] public bool Touched;          // zmieniana przez użytkownika, więc nie znika po cichu
        [XmlAttribute] public int Palette;           // 0 = motyw bez gotowych wariantów kolorów, inaczej numer wariantu
        public List<Element> Items = new List<Element>();
        [XmlIgnore] public bool BuiltIn, Modified;
        /// Motyw z folderu "Start i koniec": pokazywany tylko na chwilę, jako powitanie albo pożegnanie.
        [XmlIgnore] public bool Greeting { get { return BuiltIn ? Id == Builtin.Hello || Id == Builtin.Bye : Folder == App.GreetFolder; } }
        [XmlIgnore] public string Title { get { return BuiltIn || Stock != "" ? L.T(Name) : Name; } }

        [XmlIgnore] public int Width { get { return Portrait ? 320 : 480; } }
        [XmlIgnore] public int Height { get { return Portrait ? 480 : 320; } }

        [XmlIgnore] public List<Element> Glitchy { get { return Items.Where(i => i.Fx == 3 && (i.Kind == Kind.Text || i.Kind == Kind.Value)).ToList(); } }

        public Theme Copy()
        {
            var t = (Theme)MemberwiseClone();
            t.Items = Items.Select(i => i.Copy()).ToList();
            return t;
        }
    }

    public class Settings
    {
        public string Lang; // brak = ustawienia sprzed wyboru języka
        public string ThemeId = "noc";
        public int Brightness = 70;
        public bool Flip;
        public string Port = "auto";
        public string City = "Warszawa";
        public double Lat = 52.2298, Lon = 21.0118; public int CityId; // numer miasta w Open-Meteo, żeby znać jego nazwę w innym języku
        public List<string> Recent = new List<string>(); // ostatnio wybrane kolory
        public bool FillOn = true, FillBlack, FillWhite, PureBlack = true; // szybkie zamalowywanie ekranu, potwierdzone przez użytkownika
        public double CmdMs; public int LinkChunk, LinkBaud; public bool LinkRts = true; // wynik testu łącza
        public string ChipOwn = "", ChipFactory = ""; // ekran, który odpowiedział jak nasz program, i ekran z programem fabrycznym
        public List<string> AlertRules = new List<string>(); // powiadomienia wskazane ręcznie
        public bool AutoUpdate = true; public string SkipVersion = "";
        public bool CpuTemp; // włączona temperatura procesora = start jako administrator
        public bool TrayHintShown;
        public bool Advanced; public string SettingsPage = "ekran"; // okno Ustawienia: tryb i ostatnia kategoria
        public bool HelloOn = true, ByeOn = true; public int HelloSec = 5, ByeSec = 3; public string HelloId = Builtin.Hello, ByeId = Builtin.Bye; // powitanie i pożegnanie na ekranie
    }

    public static class Store
    {
        public static string Dir = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Auxel");
        static readonly string New = Dir, Old = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Ekranik");
        /// Do wersji 2.0 program nazywał się Ekranik. Dopóki ustawienia nie są skopiowane, czytamy je ze starego folderu.
        static Store() { if (!Directory.Exists(New) && Directory.Exists(Old)) Dir = Old; }
        /// Kopiuje ustawienia i motywy do nowego folderu. Stary zostaje nietknięty jako kopia zapasowa.
        public static void MoveIn()
        {
            if (Dir != Old) return;
            try
            {
                string tmp = New + ".tmp"; if (Directory.Exists(tmp)) Directory.Delete(tmp, true); CopyAll(Old, tmp);
                foreach (var f in Directory.GetFiles(tmp, "*.xml", SearchOption.AllDirectories)) { string s = File.ReadAllText(f), t = s.Replace(System.Security.SecurityElement.Escape(Old + System.IO.Path.DirectorySeparatorChar), System.Security.SecurityElement.Escape(New + System.IO.Path.DirectorySeparatorChar)); if (t != s) File.WriteAllText(f, t); } // obrazy wskazane w starym folderze
                Directory.Move(tmp, New); Dir = New; Log.Add("Ustawienia i motywy skopiowane do " + New);
            }
            catch (Exception e) { Log.Add("Przenoszenie ustawień: " + e); } // zostajemy przy starym folderze, następny start spróbuje ponownie
        }
        static void CopyAll(string from, string to)
        {
            Directory.CreateDirectory(to); foreach (var f in Directory.GetFiles(from)) File.Copy(f, System.IO.Path.Combine(to, System.IO.Path.GetFileName(f)), true);
            foreach (var d in Directory.GetDirectories(from)) CopyAll(d, System.IO.Path.Combine(to, System.IO.Path.GetFileName(d)));
        }
        static string ThemeDir { get { return System.IO.Path.Combine(Dir, "motywy"); } }
        static readonly object Gate = new object();

        static T Read<T>(string f) where T : class
        {
            try { using (var s = File.OpenRead(f)) return (T)new XmlSerializer(typeof(T)).Deserialize(s); }
            catch { return null; }
        }

        // Zapis przez plik tymczasowy: nagłe wyłączenie komputera nie uszkodzi ustawień.
        static void Write<T>(string f, T o)
        {
            lock (Gate)
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(f));
                string tmp = f + ".tmp";
                using (var s = File.Create(tmp)) new XmlSerializer(typeof(T)).Serialize(s, o);
                if (File.Exists(f)) File.Delete(f);
                File.Move(tmp, f);
            }
        }

        static string SettingsFile { get { return System.IO.Path.Combine(Dir, "ustawienia.xml"); } }
        public static Settings LoadSettings()
        {
            var s = Read<Settings>(SettingsFile) ?? Read<Settings>(SettingsFile + ".tmp") ?? new Settings();
            if (Array.IndexOf(L.Codes, s.Lang) < 0) s.Lang = "pl"; return s;
        }
        /// Pierwsza rzecz po starcie. Nowy użytkownik dostaje angielski; kto miał Auxel przed wyborem języka, zostaje przy polskim.
        public static void ChooseLanguage()
        {
            try
            {
                if (!File.Exists(SettingsFile) && !File.Exists(SettingsFile + ".tmp") && !File.Exists(Log.File) && !Directory.Exists(ThemeDir))
                    Save(new Settings { Lang = "en", City = "Warsaw", CityId = 756135 });
            }
            catch (Exception e) { Log.Add(e); }
            L.Set(LoadSettings().Lang);
        }
        public static void Save(Settings s) { try { Write(SettingsFile, s); } catch (Exception e) { Log.Add(e); } }

        /// Znak, że program sam skończył pracę z ekranem. Ważny chwilę: wystarcza na ponowne uruchomienie albo aktualizację,
        /// a po starcie komputera go nie ma, więc ekran dostaje najpierw restart.
        static string CleanFile { get { return System.IO.Path.Combine(Dir, "ekran-ok"); } }
        public static void LeaveClean() { try { File.WriteAllText(CleanFile, ""); } catch (Exception e) { Log.Add(e); } }
        public static bool TookClean()
        {
            try { if (!File.Exists(CleanFile)) return false; double min = (DateTime.UtcNow - File.GetLastWriteTimeUtc(CleanFile)).TotalMinutes; File.Delete(CleanFile); return min >= 0 && min < 2; }
            catch (Exception e) { Log.Add(e); return false; }
        }

        static string SetsFile { get { return System.IO.Path.Combine(Dir, "zestawy.xml"); } }
        public static SetFile LoadSets() { return Read<SetFile>(SetsFile) ?? Read<SetFile>(SetsFile + ".tmp") ?? new SetFile(); }
        public static void Save(SetFile s) { try { Write(SetsFile, s); } catch (Exception e) { Log.Add(e); } }
        /// Jednorazowa kopia ustawień i motywów sprzed zestawów.
        public static void Backup()
        {
            try
            {
                string to = System.IO.Path.Combine(Dir, "kopia-1.20"); if (Directory.Exists(to) || File.Exists(SetsFile) || !File.Exists(SettingsFile)) return;
                Directory.CreateDirectory(System.IO.Path.Combine(to, "motywy")); File.Copy(SettingsFile, System.IO.Path.Combine(to, "ustawienia.xml"));
                if (Directory.Exists(ThemeDir)) foreach (var f in Directory.GetFiles(ThemeDir, "*.xml")) File.Copy(f, System.IO.Path.Combine(to, "motywy", System.IO.Path.GetFileName(f)));
                Log.Add("Kopia ustawień i motywów: " + to);
            }
            catch (Exception e) { Log.Add(e); }
        }

        static string FileOf(string id) { return System.IO.Path.Combine(ThemeDir, id + ".xml"); }

        public static List<Theme> LoadThemes()
        {
            var list = new List<Theme>();
            foreach (var b in Builtin.All())
            {
                var over = File.Exists(FileOf(b.Id)) ? Read<Theme>(FileOf(b.Id)) : null;
                var t = over ?? b; Builtin.Tidy(t);
                t.Id = b.Id; t.BuiltIn = true; t.Modified = over != null;
                list.Add(t);
            }
            if (Directory.Exists(ThemeDir))
                foreach (var f in Directory.GetFiles(ThemeDir, "*.xml").OrderBy(x => x))
                {
                    string id = System.IO.Path.GetFileNameWithoutExtension(f);
                    if (list.Any(t => t.Id == id)) continue;
                    var t2 = Read<Theme>(f);
                    if (t2 != null) { t2.Id = id; Builtin.Tidy(t2); list.Add(t2); }
                }
            return list;
        }
        public static void Save(Theme t) { try { Write(FileOf(t.Id), t); t.Modified = true; } catch (Exception e) { Log.Add(e); } }
        public static void Delete(Theme t) { try { File.Delete(FileOf(t.Id)); } catch (Exception e) { Log.Add(e); } }
        public static void Export(Theme t, string file) { Write(file, t); }
        public static Theme Import(string file)
        {
            var t = Read<Theme>(file);
            if (t != null) { t.Id = NewId(); t.Folder = ""; t.Touched = true; }
            return t;
        }
        static string lastId; static int more;
        public static string NewId() { string s = "moj-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"); if (s == lastId) return s + "-" + ++more; lastId = s; more = 0; return s; } // kilka kopii naraz też ma różne numery
    }

    public static class Log
    {
        static readonly object Gate = new object();
        static readonly HashSet<string> seen = new HashSet<string>();
        public static string File { get { return System.IO.Path.Combine(Store.Dir, "dziennik.txt"); } }
        public static void Add(object o)
        {
            lock (Gate)
            {
                string s = o.ToString();
                if (seen.Count > 200 || !seen.Add(s)) return; // ten sam błąd w kółko nie zapełnia dysku
                try
                {
                    Directory.CreateDirectory(Store.Dir);
                    var fi = new FileInfo(File);
                    if (fi.Exists && fi.Length > 300000) fi.Delete();
                    System.IO.File.AppendAllText(File, DateTime.Now.ToString("s") + "  " + s + Environment.NewLine);
                }
                catch { }
            }
        }
    }

    public class SourceInfo
    {
        public string Id, Unit = ""; string name, group, demo; // nazwy zawsze w bieżącym języku
        public string Name { get { return L.T(name); } set { name = value; } }
        public string Group { get { return L.T(group); } set { group = value; } }
        public double Max = 100, Demo;
        public string DemoText { get { return L.T(demo); } set { demo = value; } }
        public int Decimals;
        public bool IsNumber { get { return DemoText == null; } }
    }

    public static class Sources
    {
        public static readonly List<SourceInfo> All = new List<SourceInfo>();
        static readonly Dictionary<string, SourceInfo> Map = new Dictionary<string, SourceInfo>();

        static void N(string id, string g, string n, string u, double max, double demo, int dec = 0)
        { Put(new SourceInfo { Id = id, Group = g, Name = n, Unit = u, Max = max, Demo = demo, Decimals = dec }); }
        static void T(string id, string g, string n, string demo)
        { Put(new SourceInfo { Id = id, Group = g, Name = n, DemoText = demo }); }
        static void Put(SourceInfo s) { All.Add(s); Map[s.Id] = s; }
        public static SourceInfo Get(string id) { SourceInfo s; return id != null && Map.TryGetValue(id, out s) ? s : null; }

        static Sources()
        {
            N("cpu.load", "Procesor", "Obciążenie procesora", "%", 100, 34);
            N("cpu.temp", "Procesor", "Temperatura procesora", "°C", 100, 58);
            N("cpu.clock", "Procesor", "Taktowanie procesora", "GHz", 6, 4.6, 1);
            N("cpu.power", "Procesor", "Pobór mocy procesora", "W", 200, 71);
            N("gpu.load", "Karta graficzna", "Obciążenie karty", "%", 100, 72);
            N("gpu.temp", "Karta graficzna", "Temperatura karty", "°C", 100, 64);
            N("gpu.clock", "Karta graficzna", "Taktowanie karty", "GHz", 3.5, 2.5, 1);
            N("gpu.power", "Karta graficzna", "Pobór mocy karty", "W", 400, 186);
            N("gpu.vram", "Karta graficzna", "Zajęta pamięć karty", "%", 100, 47);
            N("gpu.vramgb", "Karta graficzna", "Zajęta pamięć karty (GB)", "GB", 24, 5.6, 1);
            N("fps.now", "Gry", "FPS ze wszystkimi klatkami", "FPS", 144, 117);
            N("fps.real", "Gry", "FPS bez wygenerowanych klatek", "FPS", 144, 59);
            T("fps.gen", "Gry", "Generowanie klatek (np. ×2)", "×2");
            N("fps.low", "Gry", "Najwolniejszy 1% klatek (1% low)", "FPS", 144, 84);
            N("ram.load", "Pamięć RAM", "Zajęty RAM", "%", 100, 51);
            N("ram.used", "Pamięć RAM", "Zajęty RAM (GB)", "GB", 64, 16.3, 1);
            N("ram.free", "Pamięć RAM", "Wolny RAM (GB)", "GB", 64, 15.6, 1);
            N("disk.load", "Dysk i sieć", "Zajęty dysk C", "%", 100, 63);
            N("disk.free", "Dysk i sieć", "Wolne miejsce na dysku C", "GB", 2000, 342);
            N("net.down", "Dysk i sieć", "Pobieranie", "MB/s", 0, 12.4, 1);
            N("net.up", "Dysk i sieć", "Wysyłanie", "MB/s", 0, 1.8, 1);
            T("time", "Czas", "Godzina", "21:47");
            T("seconds", "Czas", "Sekundy", "08");
            T("date", "Czas", "Data (25 grudnia)", "25 grudnia");
            T("weekday", "Czas", "Dzień tygodnia", "piątek");
            T("datelong", "Czas", "Dzień i data", "piątek, 25 grudnia");
            T("uptime", "Czas", "Czas pracy komputera", "3 godz. 12 min");
            N("weather.temp", "Pogoda", "Temperatura", "°", 40, 4);
            N("weather.feels", "Pogoda", "Temperatura odczuwalna", "°", 40, 1);
            T("weather.desc", "Pogoda", "Opis pogody", "Lekkie zachmurzenie");
            T("weather.city", "Pogoda", "Miasto", "Warszawa");
            N("weather.wind", "Pogoda", "Wiatr", "km/h", 100, 14);
            N("weather.humidity", "Pogoda", "Wilgotność", "%", 100, 81);
            for (int i = 0; i < 4; i++)
            {
                string w = i == 0 ? "dziś" : i == 1 ? "jutro" : "za " + i + " dni";
                N("weather.max" + i, "Prognoza", "Najwyższa " + w, "°", 40, new[] { 5, 7, 3, 2 }[i]);
                N("weather.min" + i, "Prognoza", "Najniższa " + w, "°", 40, new[] { -1, 2, -2, -4 }[i]);
                T("weather.day" + i, "Prognoza", "Nazwa dnia: " + w, new[] { "pt.", "sob.", "niedz.", "pon." }[i]);
            }
            T("music.title", "Muzyka", "Tytuł", "Nocny pociąg");
            T("music.artist", "Muzyka", "Wykonawca", "Przykładowy Zespół");
            N("music.progress", "Muzyka", "Postęp utworu", "%", 100, 42);
            T("music.time", "Muzyka", "Czas utworu", "1:36 / 3:48");
        }
    }

    public static class Col
    {
        public static Color Parse(string s) { return Parse(s, Color.White); }
        public static Color Parse(string s, Color dflt)
        {
            uint v;
            if (string.IsNullOrEmpty(s) || !uint.TryParse(s.TrimStart('#'), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v)) return dflt;
            if (s.TrimStart('#').Length <= 6) v |= 0xFF000000;
            return Color.FromArgb(unchecked((int)v));
        }
        public static string Hex(Color c)
        { return c.A == 255 ? "#" + (c.ToArgb() & 0xFFFFFF).ToString("X6") : "#" + unchecked((uint)c.ToArgb()).ToString("X8"); }
        public static Color Alpha(Color c, int a) { return Color.FromArgb(a, c); }
        public static Color Mix(Color a, Color b, double t)
        { return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t)); }
    }
}
