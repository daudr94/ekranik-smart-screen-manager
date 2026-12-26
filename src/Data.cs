using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;

namespace Auxel
{
    public class Reading
    {
        public double Num = double.NaN, Raw = double.NaN; // Raw: przed zamianą jednostek, do progów i kolorów
        public string Text;      // dla źródeł tekstowych
        public string Unit = "";
        public string Format(int decimals, CultureInfo c) { return double.IsNaN(Num) ? "–" : Num.ToString("F" + decimals, c); }
    }

    /// Ile powitania już minęło. Poza powitaniem krąży w kółko, żeby w edytorze było widać ruch.
    public static class GreetClock
    {
        static long from; static int span; public static void Run(int ms) { span = ms; from = Renderer.Millis(); } public static void Stop() { span = 0; }
        public static double Part { get { long now = Renderer.Millis(); if (span > 0) return Math.Max(0, Math.Min(100, (now - from) * 100.0 / (span * .85))); return Math.Min(100, now % 5000 / 40.0); } }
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

        public virtual bool Playing { get { return false; } }
        public virtual bool Gaming { get { return false; } }
        public virtual double HistoryAge { get { return 1; } } // ile sekund temu doszedł ostatni punkt wykresu
        /// Poziomy 0..1 w tylu pasmach; null = nie ma dźwięku.
        public virtual float[] Spectrum(int bands, string from) { return null; }

        public Reading Read(string id, double? instead = null)
        {
            var s = Sources.Get(id);
            if (s == null) return new Reading { Text = "?" };
            if (!s.IsNumber) return new Reading { Text = Str(id) ?? "–" };
            double v = instead ?? Num(id);
            string unit = s.Unit; double raw = v; Units.Turn(ref v, ref unit); var r = new Reading { Num = v, Raw = instead == null ? raw : Num(id), Unit = unit };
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
                case "hello": return n.Hour >= 5 && n.Hour < 18 ? L.T("Dzień dobry") : L.T("Dobry wieczór");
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
        public override double Num(string id) { if (id == "greet" || id == "greet.left") return id == "greet" ? GreetClock.Part : 100 - GreetClock.Part; var s = Sources.Get(id); return s == null ? 0 : s.Demo; }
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
        public override bool Playing { get { return true; } }
        public override float[] Spectrum(int n, string from)
        {
            var r = new float[n]; double t = Renderer.Millis() / 1000.0; for (int i = 0; i < n; i++) { double x = i / (double)n; r[i] = (float)Math.Max(.03, (.86 - x * .5) * (.55 + .45 * Math.Sin(x * 23 + Math.Sin(t * 2.1 + x * 9) * 2.2) * Math.Cos(t * 3.3 + x * 5))); } return r;
        }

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
