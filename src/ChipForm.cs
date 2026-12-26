using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
namespace Auxel
{
    /// Wgrywanie naszego programu do ekranu: co daje, na czym polega ryzyko, plik i kroki. Samo wgranie robi narzędzie producenta układu.
    public class ChipForm : Form
    {
        /// Numer programu w firmware/auxel-ekran.hex. Musi zgadzać się z VER w firmware/fw.c.
        public const int Newest = 4, Safe = 2; // Safe: firmware/auxel-ekran-awaryjny.hex, wersja sprawdzona na prawdziwym ekranie
        const string Tool = "https://www.wch.cn/downloads/WCHISPTool_Setup_exe.html", Guide = "https://github.com/daudr94/auxel-smart-screen/blob/main/firmware/";
        readonly App app; int y; static int U(int v) { return Ui.U(v); }
        public ChipForm(App a)
        {
            app = a; Text = L.T("Własny program ekranu"); Icon = App.AppIcon(); BackColor = Ui.Side; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false; AutoScaleMode = AutoScaleMode.None; Ui.DarkTitle(this); Build();
        }
        int left, colW; // bieżąca kolumna
        void Put(Control c, int h, int x = 0, int w = 0) { c.SetBounds(left + x, y, w > 0 ? w : colW, h); Controls.Add(c); }
        void Head(string s) { y += U(10); Put(new Lbl(s, 17, true) { Tint = Ui.Ink }, U(24)); y += U(30); }
        void Note(string s, bool strong = false) { var l = new Lbl(s, 14, strong) { Wrap = true }; if (strong) l.Tint = Ui.Ink; int h = l.Fit(colW); Put(l, h); y += h + U(7); }
        void Pair(Btn a, Btn b) { int w = (colW - U(8)) / 2; Put(a, U(34), 0, w); if (b != null) Put(b, U(34), w + U(8), w); y += U(42); }

        /// Dwie kolumny: po lewej to, co trzeba wiedzieć, po prawej to, co trzeba zrobić.
        void Build()
        {
            bool own = app.Link.Own, wait = !own && Isp.Waiting(); int top = U(12), tall; colW = U(396); left = U(26); y = top;
            var guide = new Btn(L.T("Instrukcja ze zdjęciem"), () => Open(Guide + (L.Code == "pl" ? "README.pl.md" : L.Code == "zh" ? "README.zh.md" : "README.md"))); var tool = new Btn(L.T("Pobierz WCHISPStudio"), () => Open(Tool)); var save = new Btn(L.T("Zapisz plik programu…"), Save);
            Head(app.Link.ChipText == "" ? wait ? L.T("Ekran czeka na program") : L.T("Ekran nie jest połączony") : app.Link.ChipText.TrimEnd('.', '。'));
            if (own || wait)
            {
                if (own) Note(app.Link.ChipVer < Newest ? L.T("Możesz wgrać nowszy program, numer ") + Newest + L.T(". Obudowy nie trzeba otwierać. Zajmie to kilka sekund.") : L.T("To najnowsza wersja. Nic nie musisz robić."));
                Note(L.T("Auxel wgrywa program sam, ale korzysta ze sterownika z WCHISPStudio. Nie odinstalowuj WCHISPStudio, a na czas wgrywania je zamknij.")); y += U(4);
                Put(new Btn(L.T("Wgraj program numer ") + Newest, () => Flash(false)) { Primary = wait || app.Link.ChipVer < Newest }, U(36)); y += U(42); Put(new Btn(L.T("Przywróć pewną wersję, numer ") + Safe, () => Flash(true)), U(34)); y += U(42);
                tall = y; left += colW + U(40); y = top; Head(L.T("Gdyby to nie zadziałało"));
                Note("1. " + L.T("Zapisz plik programu.") + "\n2. " + L.T("W WCHISPStudio wybierz CH55x, CH552, USB. Jako Object File1 wskaż zapisany plik i zostaw Download Cfg Pin na P3.6. Zaznacz Automatic Download When Device Connect.") + "\n3. " + L.T("Kliknij niżej „Przejdź w tryb wgrywania” i poczekaj na Succeed.") + "\n4. " + L.T("Odznacz automatyczne wgrywanie, odłącz ekran i podłącz go ponownie.")); y += U(4);
                Pair(save, new Btn(L.T("Przejdź w tryb wgrywania"), Boot) { Enabled = own }); Pair(guide, tool);
            }
            else
            {
                Note(L.T("To nieobowiązkowe. Auxel w pełni obsługuje fabryczny program. Nasz przyjmuje skompresowany obraz, więc zmiana motywu trwa ułamek sekundy zamiast około dwóch sekund."));
                Head(L.T("Robisz to na własne ryzyko"));
                Note(L.T("Fabryczny program znika na zawsze. Nie da się go wcześniej skopiować z układu, a my nie mamy pliku, z którego można by go przywrócić."), true);
                Note(L.T("Zły układ, inna płytka albo przerwane wgrywanie mogą zostawić ekran niedziałający. Możesz też stracić gwarancję, a program producenta może przestać działać z ekranem. Autorzy Auxela nie odpowiadają za uszkodzenia."));
                Head(L.T("Czy Twój ekran pasuje"));
                Note((ScreenLink.Serial == "" ? "" : L.T("Ekran przedstawia się jako ") + ScreenLink.Serial + (ScreenLink.Serial.StartsWith("USB35INCHIPSV2", StringComparison.OrdinalIgnoreCase) ? L.T(", tak samo jak ten, na którym to sprawdziliśmy. ") : L.T(", inaczej niż ten, na którym to sprawdziliśmy. "))) + L.T("To za mało, żeby mieć pewność, bo pod tą samą nazwą sprzedawane są różne płytki. Otwórz obudowę i porównaj z naszym zdjęciem:"));
                Note(L.T("• napis na największym układzie U1 to CH552T,\n• na płytce jest napis Turing Smart Screen i dwa gniazda USB-C,\n• rozkład elementów jest taki sam."));
                Note(L.T("Inny układ, na przykład CH552G, CH551, CH554 albo inna firma: nie wgrywaj. Sprawdziliśmy to na jednej płytce, z wyświetlaczem ILI9488."), true);
                tall = y; left += colW + U(40); y = top; Head(L.T("Jak wgrać"));
                foreach (var s in new[] { L.T("Przeczytaj całą instrukcję ze zdjęciem płytki. Za pierwszym razem trzeba otworzyć obudowę i na sekundę dotknąć przewodem dwóch miejsc."), L.T("Zainstaluj WCHISPStudio. Auxel potrzebuje tylko jego sterownika, więc go nie uruchamiaj ani nie odinstalowuj."), L.T("Zaznacz zgodę niżej i kliknij „Wgraj do ekranu”. Auxel zacznie czekać."), L.T("Wprowadź ekran w tryb wgrywania według instrukcji. Resztę Auxel zrobi sam."), L.T("Odłącz ekran, złóż go i podłącz. Auxel sam rozpozna wyświetlacz.") }.Select((x, i) => i + 1 + ". " + x)) Note(s);
                y += U(4); Pair(guide, tool);
                var flash = new Btn(L.T("Wgraj do ekranu"), () => { using (var f = new FlashForm(app, false, true)) f.ShowDialog(this); Close(); }) { Enabled = false }; save.Enabled = false; y += U(6);
                Put(new Toggle(L.T("Sprawdziłem płytkę i robię to na własne ryzyko"), false, v => { save.Enabled = flash.Enabled = flash.Primary = v; save.Invalidate(); flash.Invalidate(); }), U(32)); y += U(40); Put(flash, U(36)); y += U(42); Pair(save, null);
            }
            y = Math.Max(y, tall) + U(6); var close = new Btn(L.T("Zamknij"), Close); Put(close, U(34), colW - U(130), U(130)); y += U(50);
            int max = Screen.FromPoint(Cursor.Position).WorkingArea.Height - U(60); AutoScroll = y > max; ClientSize = new Size(left + colW + U(26) + (y > max ? SystemInformation.VerticalScrollBarWidth : 0), Math.Min(y, max));
        }
        void Open(string url) { try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch (Exception e) { Log.Add(e); MessageBox.Show(this, url, "Auxel"); } }
        void Save()
        {
            using (var d = new SaveFileDialog { FileName = "auxel-ekran-" + Newest + ".hex", Filter = "HEX|*.hex", InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { using (var r = Assembly.GetExecutingAssembly().GetManifestResourceStream("auxel-ekran.hex")) using (var f = File.Create(d.FileName)) r.CopyTo(f); app.Link.Forget(); }
                catch (Exception e) { Log.Add(e); MessageBox.Show(this, L.T("Nie udało się zapisać pliku: ") + e.Message, "Auxel"); }
            }
        }
        void Flash(bool safe)
        {
            if (MessageBox.Show(this, L.T("Auxel skasuje program w ekranie i wgra wersję ") + (safe ? Safe : Newest) + L.T(". Zajmie to kilka sekund. Nie odłączaj wtedy ekranu. Jeśli nowa wersja zawiedzie, Auxel sam przywróci starszą, sprawdzoną.\n\nRobisz to na własne ryzyko. Zaczynamy?"), "Auxel", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            using (var f = new FlashForm(app, safe)) f.ShowDialog(this); Close();
        }
        void Boot() { if (MessageBox.Show(this, L.T("Ekran zniknie z systemu i będzie czekał na nowy program. Aby wrócić do obecnego, odłącz go i podłącz.\n\nPrzejść w tryb wgrywania?"), "Auxel", MessageBoxButtons.YesNo) == DialogResult.Yes) app.Link.Service(); }
    }
}
