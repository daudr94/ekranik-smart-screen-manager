using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
namespace Auxel
{
    static class Dev
    {
        /// Auxel.exe --render folder  → zapisuje wszystkie motywy jako PNG
        public static void RenderAll(string dir)
        {
            Directory.CreateDirectory(dir);
            var d = new DemoData();
            var all = Builtin.All(); all.AddRange(Builtin.More()); foreach (var t in all)
                using (var r = new Renderer { Still = true }) using (var b = new Bitmap(t.Width, t.Height)) using (var g = Graphics.FromImage(b))
                { r.Draw(g, t, d); b.Save(Path.Combine(dir, t.Id + ".png"), ImageFormat.Png); }
        }
    }
}
