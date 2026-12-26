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
        class Bar : Control { public int Pct; public Bar() { DoubleBuffered = true; } protected override void OnPaint(PaintEventArgs e) { Ui.Quality(e.Graphics); Ui.Box(e.Graphics, new RectangleF(0, 0, Width, Height), Height / 2f, Ui.Field); if (Pct > 0) Ui.Box(e.Graphics, new RectangleF(0, 0, Math.Max(Height, Width * Pct / 100f), Height), Height / 2f, Ui.Acc); } }

        public FlashForm(App a)
        {
            app = a; Text = L.T("Wgrywanie programu ekranu"); Icon = App.AppIcon(); BackColor = Ui.Side; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false; AutoScaleMode = AutoScaleMode.None; Ui.DarkTitle(this);
            int y = U(18); var ms = new System.Collections.Generic.List<Lbl>(); rows = Names.Select(n => { var k = new Lbl("", 15); k.SetBounds(U(22), y, U(22), U(24)); Controls.Add(k); ms.Add(k); var l = new Lbl(n, 15); l.SetBounds(U(46), y, U(432), U(24)); y += U(26); Controls.Add(l); return l; }).ToArray(); marks = ms.ToArray(); y += U(8);
            bar = new Bar(); bar.SetBounds(U(22), y, U(456), U(8)); Controls.Add(bar); y += U(20);
            result = new Lbl("", 14) { Wrap = true }; result.SetBounds(U(22), y, U(456), U(132)); Controls.Add(result); y += U(140);
            go = new Btn(L.T("Spróbuj ponownie"), Start) { Primary = true }; copy = new Btn(L.T("Kopiuj raport"), () => { try { Clipboard.SetText(report); copy.Text = L.T("Skopiowano"); } catch { } }); open = new Btn(L.T("Otwórz raport"), () => { try { Process.Start("notepad.exe", "\"" + isp.Log.File + "\""); } catch { } }); close = new Btn(L.T("Zamknij"), Close);
            int x = U(22); foreach (var b in new[] { copy, open, go, close }) { int w = b == go ? 132 : b == close ? 84 : 108; b.SetBounds(x, y, U(w), U(32)); x += U(w + 8); b.Enabled = false; Controls.Add(b); } go.Visible = false;
            ClientSize = new Size(U(500), y + U(50)); Shown += (s, e) => Start(); FormClosing += (s, e) => { if (busy) e.Cancel = true; };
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
            if (busy) return; busy = true; ended = good = false; at = Isp.Step.File; result.Text = L.T("Nie odłączaj ekranu i nie usypiaj komputera."); result.Tint = Ui.Ink; bar.Pct = 0; bar.Invalidate(); go.Visible = false; foreach (var b in new[] { copy, open, go, close }) b.Enabled = false; Mark();
            bool gone = isp != null && isp.Touched && !isp.Verified; // poprzednia próba skasowała program
            isp = new Isp((s, p) => On(() => { at = s; bar.Pct = s == Isp.Step.Write ? p / 2 : s == Isp.Step.Verify ? 50 + p / 2 : (int)s > (int)Isp.Step.Verify ? 100 : 0; bar.Invalidate(); Mark(); }), TestPort == null ? null : TestPort()) { Touched = gone };
            var me = isp; new Thread(() => Work(me)) { IsBackground = true, Name = "wgrywanie" }.Start();
        }
        void Work(Isp p)
        {
            string err = null; int before = app.Link.Meets, was = app.Link.ChipVer; try { SetThreadExecutionState(0x80000001); } catch { }
            try
            {
                p.Log.Add("Ekran przed: " + app.Link.ChipText + " " + ScreenLink.Serial); bool waiting = TestPort == null ? Isp.Waiting() : p.Touched; if (waiting) p.Log.Add("Ekran już czeka w trybie wgrywania");
                p.Run(Isp.Bundled(), waiting ? (Action)null : () => { var why = app.Link.Hand(); if (why != null) throw new IspError(why); });
                p.At = Isp.Step.Answer; On(() => { at = Isp.Step.Answer; Mark(); }); app.Link.Resume(); var t = Stopwatch.StartNew(); while (t.ElapsedMilliseconds < 30000 && !(app.Link.Meets > before && app.Link.Own && app.Link.ChipVer == ChipForm.Newest && app.Link.State == LinkState.Connected)) Thread.Sleep(150);
                p.Log.Add("Po starcie: połączeń " + (app.Link.Meets - before) + ", program " + app.Link.ChipVer + ", stan " + app.Link.State + ", " + app.Link.ChipText + " " + app.Link.Detail);
                if (app.Link.Meets == before) err = L.T("Ekran nie zgłosił się po wgraniu."); else if (app.Link.ChipVer != ChipForm.Newest) err = L.T("Ekran zgłasza inny numer programu: ") + app.Link.ChipVer; else if (app.Link.State != LinkState.Connected) err = L.T("Program odpowiada, ale obraz się nie pojawił: ") + app.Link.Detail;
            }
            catch (IspError e) { err = e.Message; }
            catch (Exception e) { err = e.Message; p.Log.Add(e.ToString()); }
            finally { try { SetThreadExecutionState(0x80000000); } catch { } }
            string advice = err == null ? "" : p.Verified ? L.T("Nowy program jest zapisany i sprawdzony. Odłącz ekran na kilka sekund i podłącz go ponownie.")
                : p.Touched ? L.T("Stary program jest już skasowany, a nowy nie zapisał się do końca. Nie odłączaj ekranu i kliknij „Spróbuj ponownie”. Jeśli to nie pomoże, użyj WCHISPStudio.")
                : L.T("Niczego nie skasowano, stary program nadal jest w ekranie. Odłącz ekran i podłącz go ponownie.");
            p.Log.Add(err == null ? "WYNIK: UDAŁO SIĘ, z " + was + " na " + app.Link.ChipVer : "WYNIK: BŁĄD na kroku " + p.At + " (skasowano " + p.Touched + ", sprawdzono " + p.Verified + "): " + err);
            Log.Add("Wgrywanie programu ekranu: " + (err ?? "udało się") + ", raport " + System.IO.Path.GetFileName(p.Log.File)); if (err != null && !p.Touched) app.Link.Resume();
            On(() =>
            {
                busy = false; ended = true; good = err == null; at = p.At; report = p.Log.Text; Mark(); if (good) { bar.Pct = 100; bar.Invalidate(); }
                result.Text = good ? L.T("Gotowe. W ekranie działa program numer ") + app.Link.ChipVer + "." : err + "\n\n" + advice; result.Tint = Ui.Ink; copy.Text = L.T("Kopiuj raport"); go.Visible = !good; foreach (var b in new[] { copy, open, go, close }) b.Enabled = true;
            });
        }
    }
}
