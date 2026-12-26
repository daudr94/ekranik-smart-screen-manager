using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Serialization;

namespace Auxel
{
    public enum Kind { Text, Value, Bar, Ring, Chart, Clock, WeatherIcon, Calendar, Cover, Picture, Panel, Notify, Gauge, Spectrum }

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
        // ruch i wygląd; każda wartość domyślna oznacza "tak jak przed wersją 2.7"
        [XmlAttribute] public int Smooth = 500;      // pasek, pierścień, zegar ze wskazówką: ile ms płynie do nowej wartości; 0 = od razu
        [XmlAttribute] public int Digits;            // zmiana cyfr: 0 od razu, 1 przewijanie, 2 klapki, 3 przenikanie, 4 płynne liczenie
        [XmlAttribute] public int DigitMs = 400;
        [XmlAttribute] public string Card = "";      // kolor płytki pod każdą cyfrą; pusty = bez płytek
        [XmlAttribute] public int WarnFx;            // przy ostrzeżeniu: 0 sam kolor, 1 pulsuje, 2 miga, 3 zmienia kolory na przemian
        [XmlAttribute] public int WarnMs = 900;
        [XmlAttribute] public int Move;              // 0 stoi, 1 płynący wzór, 2 biegnące światło, 3 błysk, 4 oddychanie, 5 żywa pogoda
        [XmlAttribute] public int MoveMs = 3000;     // jeden cykl
        [XmlAttribute] public int MoveSize = 40;     // długość światła, szerokość błysku albo siła oddychania, w %
        [XmlAttribute] public bool MoveBack;
        [XmlAttribute] public string MoveColor = "#FFFFFF";
        [XmlAttribute] public int Enter = -1;        // wejście: -1 jak w motywie, 0 brak, dalej jak Theme.Enter
        [XmlAttribute] public int EnterDelay;        // dodatkowe opóźnienie w ms
        [XmlAttribute] public int FxMs = 60;         // pisanie i odszyfrowanie: ms na znak
        [XmlAttribute] public int Repeat;            // powtórz pisanie co tyle sekund; 0 = tylko nowy tekst
        [XmlAttribute] public int Shadow, Outline;   // przesunięcie cienia i grubość obrysu napisu
        [XmlAttribute] public string ShadowColor = "#99000000", OutlineColor = "#000000";
        [XmlAttribute] public int Grad;              // 0 jeden kolor, 1 przejście w poziomie lub wzdłuż, 2 zależnie od wartości, 3 w pionie
        [XmlAttribute] public string Color3 = "#FF5A4F", Color4 = ""; // koniec i środek przejścia; pusty środek = dwa kolory
        [XmlAttribute] public string Source2 = "", Source3 = "", Line2 = "#F7C548", Line3 = "#B69CFF"; // dodatkowe linie wykresu
        [XmlAttribute] public int Line = 2;          // grubość linii wykresu
        [XmlAttribute] public int Span = 90;         // ile ostatnich sekund pokazuje wykres
        [XmlAttribute] public bool Scroll;           // wykres przesuwa się płynnie
        [XmlAttribute] public int Sweep;             // rozpiętość łuku w stopniach; 0 = zwykła
        [XmlAttribute] public string Needle = "#FFFFFF";
        [XmlAttribute] public int CoverTint;         // kolor z okładki utworu: 0 nie, 1 główny, 2 drugi, 3 ciemny
        [XmlAttribute] public int Cond;              // widoczny: 0 zawsze, 1 odczyt od, 2 odczyt poniżej, 3 gra muzyka, 4 cisza, 5 trwa gra, 6 nie ma gry
        [XmlAttribute] public string CondSource = "cpu.temp"; [XmlAttribute] public int CondValue = 80;
        [XmlAttribute] public string Link = "";      // które kolory idą z palety motywu, np. "Color:0,Color2:7"
        [XmlAttribute] public string Name = "";      // własna nazwa na liście elementów
        [XmlAttribute] public bool Hidden;           // ukryty na ekranie, na podglądzie przygaszony
        [XmlAttribute] public bool Locked;           // nie daje się złapać na podglądzie
        [XmlAttribute] public string Until = "";     // odliczanie: data i godzina, rrrr-MM-dd HH:mm
        [XmlAttribute] public string Hear = "";      // widmo dźwięku: "" program z muzyką, "*" cały komputer, inaczej nazwa programu
        [XmlAttribute] public int Gain = 100;        // widmo dźwięku: czułość w %
        [XmlAttribute] public bool Peaks = true;     // widmo dźwięku: opadające szczyty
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
        [XmlAttribute] public int Enter;             // wejście: 0 brak, 1 pojawianie, 2 z lewej, 3 z prawej, 4 z dołu, 5 z góry, 6 powiększenie, 7 odsłanianie
        [XmlAttribute] public int EnterMs = 500, EnterGap = 60, EnterOrder; // kolejność: 0 warstwami, 1 z góry na dół, 2 od lewej
        [XmlAttribute] public int Sec;               // powitanie lub pożegnanie: czas na ekranie; 0 = zwykły
        [XmlAttribute] public bool CoverBack;        // tło w ciemnym kolorze okładki, gdy gra muzyka
        [XmlAttribute] public string Ink = "";       // paleta motywu: dziewięć kolorów w kolejności ról (Roles)
        [XmlAttribute] public int Family;            // z której rodziny są warianty kolorów
        public List<Element> Items = new List<Element>();
        public List<Element> Alt;                    // ten sam motyw ułożony w drugiej orientacji
        public bool ShouldSerializeAlt() { return Alt != null && Alt.Count > 0; }
        public List<Blob> Pics; // tylko w pliku do przekazania komuś
        public bool ShouldSerializePics() { return Pics != null && Pics.Count > 0; }
        [XmlIgnore] public bool BuiltIn, Modified;
        /// Motyw z folderu "Start i koniec": pokazywany tylko na chwilę, jako powitanie albo pożegnanie.
        [XmlIgnore] public bool Greeting { get { return BuiltIn ? Builtin.IsGreet(Id) : Folder == App.GreetFolder; } }
        [XmlIgnore] public string Title { get { return BuiltIn || Stock != "" ? L.T(Name) : Name; } }

        [XmlIgnore] public int Width { get { return Portrait ? 320 : 480; } }
        [XmlIgnore] public int Height { get { return Portrait ? 480 : 320; } }

        [XmlIgnore] public List<Element> Glitchy { get { return Items.Where(i => i.Fx == 3 && (i.Kind == Kind.Text || i.Kind == Kind.Value)).ToList(); } }

        public Theme Copy(bool deep)
        { return deep ? Copy() : (Theme)MemberwiseClone(); }
        public Theme Copy()
        {
            var t = (Theme)MemberwiseClone();
            t.Items = Items.Select(i => i.Copy()).ToList(); if (Alt != null) t.Alt = Alt.Select(i => i.Copy()).ToList();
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
        public int Motion = 2, MotionFps = 20; public bool MotionGame = true; // animacje: 0 wyłączone, 1 oszczędne, 2 pełne; limit klatek; oszczędzanie w grze
        public List<SavedPalette> Palettes = new List<SavedPalette>();
        public bool NightOn; public string NightFrom = "22:00", NightTo = "07:00"; public int NightBright = 20;
        public bool IdleLock, IdleBusy = true; public int IdleMin, IdleDim; // wygaszanie: po blokadzie, po minutach bezczynności; 0 w IdleDim = zgaś całkiem
        public bool GreetReady, HelloAuto = true, ByeAuto = true; public List<GreetLink> Greets = new List<GreetLink>(); // powitania: dopasowane do stylu motywu albo wskazane ręcznie
        public bool Fahrenheit, Mph; public string PingHost = "1.1.1.1"; public List<int> HotKeys = new List<int>(); public List<OwnSource> Own = new List<OwnSource>();
        public string MusicFirst = ""; public List<MusicApp> MusicApps = new List<MusicApp>(); // muzyka: program z pierwszeństwem i poznane programy
        public bool HistOn; public int HistEvery = 5, HistDays = 30; public List<string> HistIds = new List<string>();
        public bool Advanced; public string SettingsPage = "ekran"; // okno Ustawienia: tryb i ostatnia kategoria
        public bool HelloOn = true, ByeOn = true; public int HelloSec = 5, ByeSec = 3; public string HelloId = Builtin.Hello, ByeId = Builtin.Bye; // powitanie i pożegnanie na ekranie
    }

    /// Powitanie i pożegnanie przypięte do motywu albo zestawu. Puste = nie ustawiono, "-" = żadne.
    public class GreetLink { [XmlAttribute] public string Target = "", Hello = "", Bye = ""; }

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
        public static volatile bool Frozen; // po wczytaniu kopii nic już nie nadpisuje plików
        static void Write<T>(string f, T o)
        {
            if (Frozen) return;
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
                var t = over ?? b; Builtin.Tidy(t); Roles.Ready(t);
                t.Id = b.Id; t.BuiltIn = true; t.Modified = over != null;
                list.Add(t);
            }
            if (Directory.Exists(ThemeDir))
                foreach (var f in Directory.GetFiles(ThemeDir, "*.xml").OrderBy(x => x))
                {
                    string id = System.IO.Path.GetFileNameWithoutExtension(f);
                    if (list.Any(t => t.Id == id)) continue;
                    var t2 = Read<Theme>(f);
                    if (t2 != null) { t2.Id = id; Builtin.Tidy(t2); Roles.Ready(t2); list.Add(t2); }
                }
            return list;
        }
        public static void Save(Theme t) { try { Write(FileOf(t.Id), t); t.Modified = true; } catch (Exception e) { Log.Add(e); } }
        public static void Delete(Theme t) { try { File.Delete(FileOf(t.Id)); } catch (Exception e) { Log.Add(e); } }
        public static void Export(Theme t, string file) { t = t.Copy(); PackPics(t); Write(file, t); }
        static string PicDir { get { return System.IO.Path.Combine(Dir, "obrazy"); } }
        static readonly string[] PicExt = { ".png", ".jpg", ".jpeg", ".bmp", ".gif" };
        /// Obrazki z dysku idą do pliku razem z motywem. Foldery ze zdjęciami nie, bo mogą być ogromne.
        public static void PackPics(Theme t)
        {
            t.Pics = new List<Blob>(); Func<string, string> add = p => { if (string.IsNullOrEmpty(p) || p == Builtin.Logo || !System.IO.File.Exists(p) || new FileInfo(p).Length > 20 << 20) return p; string n = "plik:" + System.IO.Path.GetFileName(p); if (!t.Pics.Any(x => x.Name == n)) t.Pics.Add(new Blob { Name = n, Data = System.IO.File.ReadAllBytes(p) }); return n; };
            t.BackImage = add(t.BackImage); foreach (var e in t.Items) e.Path = add(e.Path);
        }
        public static void UnpackPics(Theme t)
        {
            var map = new Dictionary<string, string>();
            foreach (var b in t.Pics ?? new List<Blob>())
            {
                string x = System.IO.Path.GetExtension(b.Name ?? "").ToLowerInvariant(); if (Array.IndexOf(PicExt, x) < 0 || b.Data == null) continue; string h; using (var sha = System.Security.Cryptography.SHA256.Create()) h = BitConverter.ToString(sha.ComputeHash(b.Data)).Replace("-", "").Substring(0, 16).ToLowerInvariant();
                Directory.CreateDirectory(PicDir); string f = System.IO.Path.Combine(PicDir, h + x); if (!System.IO.File.Exists(f)) System.IO.File.WriteAllBytes(f, b.Data); map[b.Name] = f; // własna nazwa, więc plik z motywu nie trafi poza ten folder
            }
            Func<string, string> put = p => { string f; return p != null && map.TryGetValue(p, out f) ? f : p != null && p.StartsWith("plik:") ? "" : p; }; t.BackImage = put(t.BackImage); foreach (var e in t.Items) e.Path = put(e.Path); t.Pics = null;
        }
        public static Theme Import(string file)
        {
            var t = Read<Theme>(file);
            if (t != null) { Roles.Ready(t); UnpackPics(t); t.Id = NewId(); t.Folder = ""; t.Touched = true; }
            return t;
        }
        static string PartDir { get { return System.IO.Path.Combine(Dir, "klocki"); } }
        public static List<Theme> LoadParts() { var l = new List<Theme>(); if (Directory.Exists(PartDir)) foreach (var f in Directory.GetFiles(PartDir, "*.xml").OrderBy(x => x)) { var t = Read<Theme>(f); if (t != null && t.Items.Count > 0) { t.Id = System.IO.Path.GetFileNameWithoutExtension(f); l.Add(t); } } return l; }
        public static void SavePart(Theme t) { try { Write(System.IO.Path.Combine(PartDir, t.Id + ".xml"), t); } catch (Exception e) { Log.Add(e); } }
        public static void DeletePart(Theme t) { try { File.Delete(System.IO.Path.Combine(PartDir, t.Id + ".xml")); } catch (Exception e) { Log.Add(e); } }
        public static Theme ImportPart(string file) { var t = Import(file); if (t == null || t.Items.Count == 0) return null; SavePart(t); return t; }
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
        public static volatile List<SourceInfo> All = new List<SourceInfo>();
        static volatile Dictionary<string, SourceInfo> Map = new Dictionary<string, SourceInfo>();

        static void N(string id, string g, string n, string u, double max, double demo, int dec = 0)
        { Put(new SourceInfo { Id = id, Group = g, Name = n, Unit = u, Max = max, Demo = demo, Decimals = dec }); }
        static void T(string id, string g, string n, string demo)
        { Put(new SourceInfo { Id = id, Group = g, Name = n, DemoText = demo }); }
        static void Put(SourceInfo s) { All.Add(s); Map[s.Id] = s; }
        public static SourceInfo Get(string id) { SourceInfo s; return id != null && Map.TryGetValue(id, out s) ? s : null; }

        public const string OwnGroup = "Własne";
        /// Podmienia całe listy naraz, bo wątek ekranu czyta je w tym samym czasie.
        public static void SetOwn(List<OwnSource> own)
        {
            var all = All.Where(s => !s.Id.StartsWith("own.")).ToList(); foreach (var o in own) all.Add(new SourceInfo { Id = o.Id, Group = OwnGroup, Name = o.Name, Unit = o.Unit ?? "", Max = o.Max, Decimals = Math.Max(0, Math.Min(3, o.Decimals)), DemoText = o.Text ? "abc" : null, Demo = o.Max > 0 ? Math.Round(o.Max * .42) : 42 });
            var map = all.ToDictionary(s => s.Id); All = all; Map = map;
        }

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
            N("gpu.fan", "Wentylatory", "Wentylator karty", "RPM", 3500, 1240); N("cpu.fan", "Wentylatory", "Wentylator procesora", "RPM", 2500, 910); N("case.fan", "Wentylatory", "Wentylator obudowy", "RPM", 2500, 760);
            N("ram.load", "Pamięć RAM", "Zajęty RAM", "%", 100, 51);
            N("ram.used", "Pamięć RAM", "Zajęty RAM (GB)", "GB", 64, 16.3, 1);
            N("ram.free", "Pamięć RAM", "Wolny RAM (GB)", "GB", 64, 15.6, 1);
            N("disk.load", "Dysk i sieć", "Zajęty dysk C", "%", 100, 63);
            N("disk.free", "Dysk i sieć", "Wolne miejsce na dysku C", "GB", 2000, 342);
            N("net.down", "Dysk i sieć", "Pobieranie", "MB/s", 0, 12.4, 1);
            N("net.up", "Dysk i sieć", "Wysyłanie", "MB/s", 0, 1.8, 1);
            N("ping.ms", "Dysk i sieć", "Ping", "ms", 200, 14);
            N("bat.low", "Baterie", "Najsłabsza bateria Bluetooth", "%", 100, 64); T("bat.name", "Baterie", "Nazwa tego urządzenia", "Słuchawki"); N("bat.pc", "Baterie", "Bateria laptopa", "%", 100, 82);
            T("time", "Czas", "Godzina", "21:47");
            T("seconds", "Czas", "Sekundy", "08");
            T("date", "Czas", "Data (25 grudnia)", "25 grudnia");
            T("weekday", "Czas", "Dzień tygodnia", "piątek");
            T("datelong", "Czas", "Dzień i data", "piątek, 25 grudnia");
            T("hello", "Czas", "Powitanie zależne od pory dnia", "Dzień dobry"); N("greet", "Start i koniec", "Postęp powitania", "%", 100, 60); N("greet.left", "Start i koniec", "Czas, który został", "%", 100, 60);
            T("countdown", "Czas", "Odliczanie do daty", "6 d 2 godz.");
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
