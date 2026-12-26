using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
namespace Auxel
{
    static class Dev
    {
        /// Auxel.exe --check → wartości w gotowych motywach, których nie da się ustawić w edytorze. Pusto = wszystko da się odtworzyć.
        public static int Check()
        {
            int bad = 0; var all = Builtin.All(); all.AddRange(Builtin.More()); foreach (var t in all) foreach (var side in new[] { false, true })
            {
                if (side) { t.Stock = t.Id; Arrange.Turn(t, !t.Portrait); }
                foreach (var e in t.Items)
                {
                    System.Action<string, int, int, int> R = (n, v, a, b) => { if (v < a || v > b) { bad++; System.Console.WriteLine(t.Id + (side ? " (druga orientacja) " : " ") + e.Kind + " " + n + "=" + v); } }; bool text = e.Kind == Kind.Text || e.Kind == Kind.Value;
                    if (text) R("Size", e.Size, 9, 180); if (e.Kind == Kind.Ring || e.Kind == Kind.Gauge) { R("Thickness", e.Thickness, 3, 40); if (e.Sweep > 0) R("Sweep", e.Sweep, 60, 360); } if (e.Kind == Kind.Panel && e.Style == 1) R("Thickness", e.Thickness, 1, 20); if (e.Kind != Kind.Spectrum) R("Segments", e.Segments, 0, 60); else R("Segments", e.Segments, 4, 64);
                    if (e.Kind == Kind.Panel || e.Kind == Kind.Cover) R("Radius", e.Radius, 0, System.Math.Max(20, System.Math.Min(e.W, e.H) / 2 + 1)); R("Smooth", e.Smooth, 0, 2000); R("DigitMs", e.DigitMs, 100, 1500); R("MoveMs", e.MoveMs, 300, 15000); R("MoveSize", e.MoveSize, 5, 100); R("Span", e.Span, 15, 90); R("Line", e.Line, 1, 8); R("FxMs", e.FxMs, 20, 300); R("Repeat", e.Repeat, 0, 120); R("Shadow", e.Shadow, 0, 12); R("Outline", e.Outline, 0, 6); R("Opacity", e.Opacity, 5, 100); R("Gain", e.Gain, 30, 200);
                    if (!e.Locked && (e.X < -2 || e.Y < -2 || e.X + e.W > t.Width + 2 || e.Y + e.H > t.Height + 2)) { bad++; System.Console.WriteLine(t.Id + (side ? " (druga orientacja)" : "") + ": poza ekranem " + e.Kind + " " + e.Source + e.Text + " " + e.Rect); }
                }
            }
            return bad;
        }
        /// Auxel.exe --render folder  → zapisuje wszystkie motywy jako PNG
        public static void RenderAll(string dir)
        {
            Directory.CreateDirectory(dir);
            var d = new DemoData();
            var all = Builtin.All(); all.AddRange(Builtin.More()); foreach (var t in all)
                using (var r = new Renderer { Still = true }) using (var b = new Bitmap(t.Width, t.Height)) using (var g = Graphics.FromImage(b))
                { r.Draw(g, t, d); b.Save(Path.Combine(dir, t.Id + ".png"), ImageFormat.Png); }
            foreach (var t in all)
            {
                t.Stock = t.Id; Arrange.Turn(t, !t.Portrait); using (var r = new Renderer { Still = true }) using (var b = new Bitmap(t.Width, t.Height)) using (var g = Graphics.FromImage(b)) { r.Draw(g, t, d); b.Save(Path.Combine(dir, t.Id + "_2.png"), ImageFormat.Png); }
            }
        }
    }
}
