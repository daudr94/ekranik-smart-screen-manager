using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
namespace Auxel
{
    /// Okno wgrywania: kroki, postęp, wynik i raport. Nie da się go zamknąć w trakcie zapisu.
    public class FlashForm : Form
    {
        [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint f);
        readonly App app; static int U(int v) { return Ui.U(v); }
        readonly Lbl[] rows, marks; readonly Lbl result; readonly Bar bar; readonly Btn go, copy, open, close; Isp isp; volatile bool busy; Isp.Step at; bool ended, good; string report = "";
        static string[] Names { get { return new[] { L.T("Sprawdzam plik"), L.T("Przełączam ekran w tryb wgrywania"), L.T("Łączę się z układem"), L.T("Sprawdzam, czy to właściwy układ"), L.T("Kasuję stary program"), L.T("Zapisuję nowy program"), L.T("Porównuję zapis z plikiem"), L.T("Uruchamiam ekran"), L.T("Czekam, aż zgłosi się nowy program") }; } }
        public static Func<IIspPort> TestPort; // tylko testy
        class Bar : Ctl { public int Pct; protected override void OnPaint(PaintEventArgs e) { Ui.Quality(e.Graphics); Ui.Box(e.Graphics, new RectangleF(0, 0, Width, Height), Height / 2f, Ui.Field); if (Pct > 0) Ui.Box(e.Graphics, new RectangleF(0, 0, Math.Max(Height, Width * Pct / 100f), Height), Height / 2f, Ui.Acc); } }

        readonly bool safe, first; bool leave; // first: ekran z fabrycznym programem, tryb wgrywania włącza użytkownik przewodem
        public FlashForm(App a, bool safe = false, bool first = false)
        {
            app = a; this.safe = safe; this.first = first; Text = L.T("Wgrywanie programu ekranu"); Icon = App.AppIcon(); BackColor = Ui.Side; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false; AutoScaleMode = AutoScaleMode.None; Ui.DarkTitle(this);
            int y = U(18); var ms = new System.Collections.Generic.List<Lbl>(); rows = Names.Select(n => { var k = new Lbl("", 15); k.SetBounds(U(22), y, U(22), U(24)); Controls.Add(k); ms.Add(k); var l = new Lbl(n, 15); l.SetBounds(U(46), y, U(432), U(24)); y += U(26); Controls.Add(l); return l; }).ToArray(); marks = ms.ToArray(); y += U(8);
            bar = new Bar(); bar.SetBounds(U(22), y, U(456), U(8)); Controls.Add(bar); y += U(20);
            result = new Lbl("", 14) { Wrap = true }; result.SetBounds(U(22), y, U(456), U(132)); Controls.Add(result); y += U(140);
            go = new Btn(L.T("Spróbuj ponownie"), Start) { Primary = true }; copy = new Btn(L.T("Kopiuj raport"), () => { try { Clipboard.SetText(report); copy.Text = L.T("Skopiowano"); } catch { } }); open = new Btn(L.T("Otwórz raport"), () => { try { Process.Start("notepad.exe", "\"" + log.File + "\""); } catch { } }); close = new Btn(L.T("Zamknij"), Close);
            int x = U(22); foreach (var b in new[] { copy, open, go, close }) { int w = b == go ? 132 : b == close ? 84 : 108; b.SetBounds(x, y, U(w), U(32)); x += U(w + 8); b.Enabled = false; Controls.Add(b); } go.Visible = false;
            ClientSize = new Size(U(500), y + U(50)); Shown += (s, e) => Start(); FormClosing += (s, e) => { if (!busy) return; e.Cancel = true; var i = isp; if (first && i != null && i.At == Isp.Step.Connect && !i.Touched) { leave = true; i.Cancel = true; } };
        }
        void On(Action a) { try { if (IsHandleCreated && !IsDisposed) BeginInvoke(a); } catch { } }
        void Mark()
        {
            for (int i = 0; i < rows.Length; i++)
            {
                bool past = i < (int)at || ended && good, now = i == (int)at && !past; marks[i].Text = past ? "✓" : now ? (ended ? "✗" : "›") : "";
                rows[i].Tint = now ? (ended ? Color.FromArgb(255, 110, 100) : Ui.Ink) : past ? Color.FromArgb(120, 200, 140) : Ui.Dim; marks[i].Tint = rows[i].Tint; marks[i].Invalidate(); rows[i].Invalidate();
            }
        }
        void Start()
        {
            if (busy) return; busy = true; ended = good = false; at = Isp.Step.File; Say(first ? L.T("Teraz wprowadź ekran w tryb wgrywania, tak jak w instrukcji: przytrzymaj przewód i podłącz kabel do komputera. Auxel czeka 5 minut i sam zrobi resztę.") : L.T("Nie odłączaj ekranu i nie usypiaj komputera.")); bar.Pct = 0; bar.Invalidate(); go.Visible = false; foreach (var b in new[] { copy, open, go, close }) b.Enabled = false; Mark();
            new Thread(Work) { IsBackground = true, Name = "wgrywanie" }.Start();
        }
        void Say(string s) { result.Text = s; result.Tint = Ui.Ink; }
        void Show(Isp.Step s, int p) { On(() => { at = s; bar.Pct = s == Isp.Step.Write ? p / 2 : s == Isp.Step.Verify ? 50 + p / 2 : (int)s > (int)Isp.Step.Verify ? 100 : 0; bar.Invalidate(); Mark(); }); }
        bool Waiting { get { return TestPort == null ? Isp.Waiting() : TestWaiting(); } }
        public static Func<bool> TestWaiting; public static int Patience = 75000;

        /// Jedno wgranie razem z czekaniem na odpowiedź. null = działa.
        string Install(int ver, bool hand)
        {
            string err = null; int before = app.Link.Meets; log.Add("######## Wersja " + ver);
            isp = new Isp(Show, TestPort == null ? null : TestPort(), log); var p = isp; if (first && !gone) p.WaitMs = 300000;
            try
            {
                p.Run(Isp.Bundled(ver == ChipForm.Safe), hand ? (Action)(() => { var why = app.Link.Hand(); if (why != null) throw new IspError(why); }) : null);
                p.At = Isp.Step.Answer; Show(Isp.Step.Answer, 0); app.Link.Resume(); err = Answer(ver, before, 25000);
            }
            catch (IspError e) { err = e.Message; }
            catch (Exception e) { err = e.Message; log.Add(e.ToString()); }
            gone |= p.Touched; if (p.Verified) gone = false; if (err != null) log.Add("Wersja " + ver + ": błąd na kroku " + p.At + " (skasowano " + p.Touched + ", sprawdzono " + p.Verified + "): " + err); return err;
        }
        string Answer(int ver, int before, int ms)
        {
            var t = Stopwatch.StartNew(); while (t.ElapsedMilliseconds < (app.Link.Learning ? 150000 : ms) && !(app.Link.Meets > before && app.Link.Own && app.Link.ChipVer == ver && (first || app.Link.State == LinkState.Connected))) { if (t.ElapsedMilliseconds > 3000 && app.Link.Meets == before && Waiting) break; Thread.Sleep(150); }
            answered = app.Link.Meets > before; log.Add("Po starcie: połączeń " + (app.Link.Meets - before) + ", program " + app.Link.ChipVer + ", stan " + app.Link.State + ", " + app.Link.ChipText + " " + app.Link.Detail);
            return app.Link.Meets == before ? L.T("Ekran nie zgłosił się po wgraniu.") : app.Link.ChipVer != ver ? L.T("Ekran zgłasza inny numer programu: ") + app.Link.ChipVer : !first && app.Link.State != LinkState.Connected ? L.T("Program odpowiada, ale obraz się nie pojawił: ") + app.Link.Detail : null;
        }
        IspLog log; bool answered, gone; // gone: stary program skasowany, a żaden nie zapisał się do końca
        void Work()
        {
            log = new IspLog(); int was = app.Link.ChipVer, target = safe ? ChipForm.Safe : ChipForm.Newest; string err, text; bool ok = false, saved = false, waiting = Waiting; try { SetThreadExecutionState(0x80000001); } catch { }
            log.Add("Ekran przed: " + app.Link.ChipText + " " + ScreenLink.Serial + (waiting ? ", już czeka w trybie wgrywania" : "") + (gone ? ", poprzednia próba skasowała program" : ""));
            if (first && !waiting) log.Add("Pierwsze wgranie, czekam na ekran w trybie wgrywania"); err = Install(target, !waiting && !first); bool touched = isp.Touched, written = isp.Verified; ok = err == null;
            if (ok) text = L.T("Gotowe. W ekranie działa program numer ") + app.Link.ChipVer + "." + (first ? "\n\n" + L.T("Odłącz oba kable, wepnij taśmę wyświetlacza i podłącz ekran. Auxel sam rozpozna wyświetlacz, to potrwa do dwóch minut.") : "");
            else if (!touched && !gone) { app.Link.Resume(); text = err + "\n\n" + (waiting || first ? L.T("Niczego nie skasowano. Odłącz ekran i podłącz go ponownie.") : L.T("Niczego nie skasowano, stary program nadal jest w ekranie. Odłącz ekran i podłącz go ponownie.")); }
            else
            {
                saved = target != ChipForm.Safe && Rescue(written);
                if (saved) text = L.T("Nowy program zawiódł, więc Auxel przywrócił sprawdzoną wersję ") + ChipForm.Safe + (first ? "." : L.T(". Ekran działa.")) + "\n\n" + L.T("Powód: ") + err;
                else if (app.Link.Own && (first || app.Link.State == LinkState.Connected) && answered && app.Link.ChipVer == target) { ok = true; text = L.T("Gotowe. W ekranie działa program numer ") + app.Link.ChipVer + "."; }
                else text = err + "\n\n" + (isp.Verified ? L.T("Program jest zapisany i sprawdzony, ale ekran nie odpowiada. Odłącz go na kilka sekund, podłącz i spróbuj ponownie.") : L.T("W ekranie nie ma teraz działającego programu. Nie odłączaj go i kliknij „Spróbuj ponownie”. Jeśli to nie pomoże, użyj WCHISPStudio."));
                if (saved) log.Add("WYNIK: PRZYWRÓCONO wersję " + ChipForm.Safe + " po błędzie: " + err);
            }
            try { SetThreadExecutionState(0x80000000); } catch { }
            if (ok) log.Add("WYNIK: UDAŁO SIĘ, z " + was + " na " + app.Link.ChipVer); else if (!saved) log.Add("WYNIK: BŁĄD: " + err);
            Log.Add("Wgrywanie programu ekranu: " + (ok ? "udało się" : err) + ", działa wersja " + (app.Link.State == LinkState.Connected ? app.Link.ChipVer.ToString() : "żadna") + ", raport " + System.IO.Path.GetFileName(log.File));
            On(() => { busy = false; ended = true; good = ok || saved; at = isp.At; report = log.Text; Mark(); if (good) { bar.Pct = 100; bar.Invalidate(); } Say(text); copy.Text = L.T("Kopiuj raport"); go.Visible = !ok; foreach (var b in new[] { copy, open, go, close }) b.Enabled = true; if (leave) Close(); });
        }

        /// Awaryjny powrót do sprawdzonej wersji. true = działa.
        bool Rescue(bool written)
        {
            log.Add("######## Powrót do wersji " + ChipForm.Safe); On(() => Say(L.T("Nowy program zawiódł. Przywracam sprawdzoną wersję. Nie odłączaj ekranu.")));
            if (written && !Waiting)
            {
                // Program się zapisał, ale nie działa jak trzeba. Jeśli odpowiada, poprosimy go o tryb wgrywania; jeśli milczy, po czterech nieudanych startach przejdzie w niego sam.
                if (answered) { log.Add("Program odpowiada, przełączam go w tryb wgrywania"); if (Install(ChipForm.Safe, true) == null) return true; if (isp.Touched) return false; }
                log.Add("Program milczy, czekam, aż układ sam przejdzie w tryb wgrywania"); On(() => Say(L.T("Nowy program nie odpowiada. Ekran powinien sam przejść w tryb wgrywania, to potrwa do minuty. Nie odłączaj go.")));
                int before = app.Link.Meets; var t = Stopwatch.StartNew(); while (!Waiting)
                {
                    if (app.Link.Meets > before && app.Link.State == LinkState.Connected && app.Link.ChipVer != ChipForm.Safe) { log.Add("Ekran jednak się zgłosił i działa"); return false; }
                    if (t.ElapsedMilliseconds > Patience) { log.Add("Układ nie przeszedł w tryb wgrywania przez " + Patience / 1000 + " s"); return false; } Thread.Sleep(200);
                }
                log.Add("Układ sam przeszedł w tryb wgrywania po " + t.ElapsedMilliseconds + " ms");
            }
            return Install(ChipForm.Safe, false) == null;
        }
    }
}
