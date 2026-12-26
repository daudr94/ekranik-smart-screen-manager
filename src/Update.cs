using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace Auxel
{
    public class NewVersion { public Version Number; public string File, Sha, Notes; public long Size; }

    /// Aktualizacje z publicznego repozytorium na GitHubie: plik aktualizacja/auxel.json i program obok niego.
    public static class Updater
    {
        /// Nowa nazwa repozytorium i dawna, na wypadek gdyby jeszcze nie było przemianowane. Repo to ta, która ostatnio odpowiedziała.
        static readonly string[] Repos = { "daudr94/auxel", "daudr94/ekranik-smart-screen-manager" }; static volatile string Repo = Repos[0];
        public static Version Mine { get { return Assembly.GetExecutingAssembly().GetName().Version; } }
        public static string Short(Version v) { return v.Major + "." + v.Minor + (v.Build > 0 ? "." + v.Build : ""); }
        static string Base { get { return Environment.GetEnvironmentVariable("AUXEL_AKTUALIZACJE") ?? "https://raw.githubusercontent.com/" + Repo + "/main/aktualizacja/"; } }

        static byte[] Get(string url, long max, Action<int> progress, long expect, string accept = null)
        {
            var r = (HttpWebRequest)WebRequest.Create(url); r.UserAgent = "Auxel/" + Mine; if (accept != null) r.Accept = accept; r.Timeout = 20000; r.ReadWriteTimeout = 30000; r.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            using (var a = r.GetResponse()) using (var s = a.GetResponseStream())
            {
                var m = new MemoryStream(); var b = new byte[65536]; int n;
                while ((n = s.Read(b, 0, b.Length)) > 0) { m.Write(b, 0, n); if (m.Length > max) throw new InvalidDataException(L.T("Plik jest za duży")); if (progress != null && expect > 0) progress((int)Math.Min(100, m.Length * 100 / expect)); }
                return m.ToArray();
            }
        }

        static string Text(Dictionary<string, object> j, string k) { object v; return j.TryGetValue(k, out v) ? v as string : null; }
        /// Zwykły adres pliku GitHub trzyma w pamięci do 5 minut po wydaniu, API najwyżej minutę. API ma limit zapytań, więc zwykły adres zostaje w zapasie.
        static byte[] Description()
        {
            if (Environment.GetEnvironmentVariable("AUXEL_AKTUALIZACJE") != null) return Get(Base + "auxel.json", 100000, null, 0);
            WebException last = null;
            foreach (bool api in new[] { true, false })
                foreach (var r in Repos)
                    try { var d = api ? Get("https://api.github.com/repos/" + r + "/contents/aktualizacja/auxel.json?ref=main", 100000, null, 0, "application/vnd.github.raw") : Get("https://raw.githubusercontent.com/" + r + "/main/aktualizacja/auxel.json?t=" + DateTime.UtcNow.Ticks, 100000, null, 0); Repo = r; return d; }
                    catch (WebException e) { last = e; if (e.Response == null) throw; } // brak internetu: dalsze próby nic nie dadzą
            Log.Add("Aktualizacje: żaden adres nie odpowiada"); throw last;
        }
        /// null = masz najnowszą
        public static NewVersion Check()
        {
            var j = (Dictionary<string, object>)Json.Parse(Encoding.UTF8.GetString(Description()).TrimStart('\uFEFF'));
            var v = new NewVersion { Number = Version.Parse((string)j["wersja"]), File = (string)j["plik"], Sha = ((string)j["sha256"]).ToLowerInvariant(), Size = (long)(double)j["rozmiar"], Notes = Text(j, "zmiany_" + L.Code) ?? Text(j, "zmiany") ?? "" };
            if (!Regex.IsMatch(v.File, @"^[A-Za-z0-9][A-Za-z0-9._-]*\.exe$") || !Regex.IsMatch(v.Sha, "^[0-9a-f]{64}$") || v.Size < 1 || v.Size > 60000000) throw new InvalidDataException("Nieprawidłowy opis wersji");
            return v.Number > Mine ? v : null;
        }

        /// Pobiera, sprawdza i podmienia program. Działający plik exe Windows pozwala przemianować, więc nie trzeba nic zamykać wcześniej.
        public static void Install(NewVersion v, Action<int> progress)
        {
            var data = Get(Base + v.File, v.Size + 1, progress, v.Size);
            string sha; using (var h = SHA256.Create()) sha = BitConverter.ToString(h.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
            if (data.Length != v.Size || sha != v.Sha) throw new InvalidDataException(L.T("Pobrany plik jest uszkodzony albo niepełny. Nic nie zmieniłem."));
            string me = Application.ExecutablePath, fresh = me + ".nowy", old = me + ".stary";
            File.WriteAllBytes(fresh, data);
            try
            {
                var n = AssemblyName.GetAssemblyName(fresh);
                if (n.Name != "Auxel" || n.Version != v.Number) throw new InvalidDataException(L.T("Pobrany plik to nie ta wersja programu. Nic nie zmieniłem."));
                if (File.Exists(old)) File.Delete(old);
                File.Move(me, old);
                try { File.Move(fresh, me); } catch { File.Move(old, me); throw; }
            }
            finally { try { if (File.Exists(fresh)) File.Delete(fresh); } catch { } }
            Log.Add("Zaktualizowano " + Mine + " -> " + v.Number);
        }
        /// Poprzednia wersja znika dopiero, gdy nowa popracuje minutę bez kłopotów.
        public static void CleanUp() { try { string old = Application.ExecutablePath + ".stary"; if (File.Exists(old)) File.Delete(old); } catch (Exception e) { Log.Add("Stara wersja: " + e.Message); } }
    }

    public class UpdateForm : Form
    {
        readonly App app; readonly NewVersion v; readonly Lbl info; readonly Btn go, later, skip; bool busy;
        static int U(int x) { return Ui.U(x); }
        public UpdateForm(App a, NewVersion n)
        {
            app = a; v = n; Text = L.T("Aktualizacja Auxela"); Icon = App.AppIcon(); BackColor = Ui.Side; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; StartPosition = FormStartPosition.CenterScreen; AutoScaleMode = AutoScaleMode.None; Ui.DarkTitle(this);
            int x = U(22), w = U(416), y = U(18);
            Controls.Add(new Lbl(L.T("Jest nowa wersja ") + Updater.Short(v.Number), 20, true) { Tint = Ui.Ink, Bounds = new Rectangle(x, y, w, U(28)) }); y += U(32);
            Controls.Add(new Lbl(L.T("Masz ") + Updater.Short(Updater.Mine) + L.T(". Motywy i ustawienia zostaną."), 15) { Bounds = new Rectangle(x, y, w, U(22)) }); y += U(32);
            var notes = new Lbl(v.Notes.Length > 600 ? v.Notes.Substring(0, 600) + "…" : v.Notes, 15) { Wrap = true, Tint = Ui.Ink }; int h = Math.Min(U(240), notes.Fit(w)); notes.Bounds = new Rectangle(x, y, w, h); Controls.Add(notes); y += h + U(12);
            info = new Lbl("", 14) { Wrap = true, Bounds = new Rectangle(x, y, w, U(38)) }; Controls.Add(info); y += U(42);
            skip = new Btn(L.T("Pomiń tę wersję"), () => { app.Cfg.SkipVersion = v.Number.ToString(); Store.Save(app.Cfg); Close(); }) { Quiet = true, Bounds = new Rectangle(x, y, U(140), U(34)) }; later = new Btn(L.T("Później"), Close) { Bounds = new Rectangle(x + U(148), y, U(110), U(34)) }; go = new Btn(L.T("Zaktualizuj"), Go) { Primary = true, Bounds = new Rectangle(x + U(266), y, U(150), U(34)) };
            Controls.AddRange(new Control[] { skip, later, go }); ClientSize = new Size(w + 2 * x, y + U(52));
        }
        protected override void OnFormClosing(FormClosingEventArgs e) { if (busy && e.CloseReason == CloseReason.UserClosing) e.Cancel = true; base.OnFormClosing(e); }
        void Go()
        {
            busy = true; go.Enabled = later.Enabled = skip.Enabled = false; info.Text = L.T("Pobieram…"); int shown = -1;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string err = null;
                try { Updater.Install(v, p => { if (p / 5 == shown) return; shown = p / 5; try { BeginInvoke((Action)(() => info.Text = L.T("Pobieram… ") + p + "%")); } catch { } }); }
                catch (UnauthorizedAccessException) { err = L.T("Nie mogę zapisać pliku w folderze programu. Przenieś Auxel.exe na przykład do Dokumentów i spróbuj ponownie."); }
                catch (Exception e) { Log.Add(e); err = e is WebException ? L.T("Nie udało się pobrać nowej wersji. Sprawdź internet i spróbuj ponownie.") : e.Message; }
                try { BeginInvoke((Action)(() => { busy = false; if (err == null) { Close(); app.Relaunch(); return; } info.Text = err; info.Tint = Ui.Bad; info.Invalidate(); go.Enabled = later.Enabled = skip.Enabled = true; })); } catch { }
            });
        }
    }
}
