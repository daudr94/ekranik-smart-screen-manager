using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
namespace Ekranik
{
    static class Dev
    {
        /// Ekranik.exe --render folder  → zapisuje wszystkie motywy jako PNG
        public static void RenderAll(string dir)
        {
            Directory.CreateDirectory(dir);
            var d = new DemoData();
            foreach (var t in Builtin.All())
                using (var r = new Renderer { Still = true }) using (var b = new Bitmap(t.Width, t.Height)) using (var g = Graphics.FromImage(b))
                { r.Draw(g, t, d); b.Save(Path.Combine(dir, t.Id + ".png"), ImageFormat.Png); }
        }
    }
}
