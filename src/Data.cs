using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;

namespace Ekranik
{
    public class Reading
    {
        public double Num = double.NaN;
        public string Text;      // dla źródeł tekstowych
        public string Unit = "";
        public string Format(int decimals, CultureInfo c) { return double.IsNaN(Num) ? "–" : Num.ToString("F" + decimals, c); }
    }

    /// Wszystko, co motyw może pokazać. Dane prawdziwe albo przykładowe (miniatury motywów).
    public abstract class DataView
    {
        public abstract double Num(string id);
        public abstract string Str(string id);
        public abstract double[] History(string id);
        public abstract int WeatherCode(int day, out bool night);
        public abstract Image Cover { get; }
        public abstract int CoverVersion { get; }
        public virtual Alert AlertFor(string app) { return new Alert(); }
        public virtual DateTime Now { get { return DateTime.Now; } }

        public Reading Read(string id)
        {
            var s = Sources.Get(id);
            if (s == null) return new Reading { Text = "?" };
            if (!s.IsNumber) return new Reading { Text = Str(id) ?? "–" };
            double v = Num(id);
            var r = new Reading { Num = v, Unit = s.Unit };
            if (id == "net.down" || id == "net.up")
            {
                if (v < 0.95) { r.Num = v * 1024; r.Unit = "KB/s"; }
                r.Text = r.Format(r.Unit == "KB/s" || v >= 100 ? 0 : 1, L.Culture);
            }
            else r.Text = r.Format(s.Decimals, L.Culture);
            return r;
        }

        protected string TimeText(string id)
        {
            var n = Now;
            switch (id)
            {
                case "time": return n.ToString("HH:mm", L.Culture);
                case "seconds": return n.ToString("ss", L.Culture);
                case "date": return L.Date(n, false, true);
                case "weekday": return L.Date(n, true, false);
                case "datelong": return L.Date(n, true, true);
            }
            return null;
        }
    }

    /// Przykładowe odczyty do pokazu zestawu, z prawdziwą godziną.
    public class TourData : DemoData { public override DateTime Now { get { return DateTime.Now; } } }

    public class DemoData : DataView
    {
        static readonly Bitmap cover = MakeCover();
        public override DateTime Now { get { return new DateTime(2026, 12, 25, 21, 47, 8); } }
        public override double Num(string id) { var s = Sources.Get(id); return s == null ? 0 : s.Demo; }
        public override string Str(string id) { return TimeText(id) ?? Sources.Get(id).DemoText; }
        public override Alert AlertFor(string app) { return new Alert { Count = app == "slack" ? 1 : app == "discord" ? 2 : 3, Last = DateTime.UtcNow, From = app == "slack" ? L.T("Anna w #projekt") : app == "discord" ? "Tomek" : "Kasia Nowak" }; }
        public override double[] History(string id)
        {
            var s = Sources.Get(id); var h = new double[60];
            var r = new Random(id.GetHashCode() & 0xff);
            double v = s.Demo, top = s.Max > 0 ? s.Max : s.Demo * 2;
            for (int i = 59; i >= 0; i--)
            {
                h[i] = v;
                v = Math.Max(0, Math.Min(top, v + (r.NextDouble() - .5) * top * .22 + (s.Demo - v) * .15));
            }
            return h;
        }
        public override int WeatherCode(int day, out bool night) { night = day == 0; return new[] { 2, 61, 71, 0 }[day]; }
        public override Image Cover { get { return cover; } }
        public override int CoverVersion { get { return 1; } }

        static Bitmap MakeCover()
        {
            var b = new Bitmap(200, 200);
            using (var g = Graphics.FromImage(b))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.Clear(Color.FromArgb(0x1F, 0x3A, 0x5F));
                using (var x = new SolidBrush(Color.FromArgb(0xF2, 0x7D, 0x52))) g.FillEllipse(x, 95, 30, 70, 70);
                using (var x = new SolidBrush(Color.FromArgb(0x14, 0x26, 0x40)))
                    g.FillPolygon(x, new[] { new Point(0, 130), new Point(60, 85), new Point(110, 125), new Point(150, 100), new Point(200, 140), new Point(200, 200), new Point(0, 200) });
                using (var p = new Pen(Color.FromArgb(0xF6, 0xD8, 0xA8), 4)) { g.DrawLine(p, 0, 168, 200, 158); g.DrawLine(p, 0, 182, 200, 170); }
            }
            return b;
        }
    }
}
