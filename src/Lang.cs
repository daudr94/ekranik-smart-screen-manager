using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;

namespace Ekranik
{
    /// Tłumaczenia. Kluczem jest polski tekst z kodu; tabela leży w jezyki/jezyki.tsv (polski, angielski, chiński).
    public static class L
    {
        public static readonly string[] Codes = { "en", "zh", "pl" };
        static readonly string[] names = { "\U0001F1EC\U0001F1E7  English", "\U0001F1E8\U0001F1F3  中文", "\U0001F1F5\U0001F1F1  Polski" };
        static readonly CultureInfo[] cultures = { Make("en-GB"), Make("zh-CN"), Make("pl-PL") };
        static readonly Dictionary<string, string>[] table = Load();
        static volatile int at;

        public static string Code { get { return Codes[at]; } }
        public static string Name(string code) { return names[Math.Max(0, Array.IndexOf(Codes, code))]; }
        public static CultureInfo Culture { get { return cultures[at]; } }
        public static void Set(string code) { at = Math.Max(0, Array.IndexOf(Codes, code)); }
        public static bool Chinese { get { return at == 1; } }
        public static string T(string pl)
        {
            int i = at; string s; return pl != null && i < 2 && table[i].TryGetValue(pl, out s) ? s : pl;
        }
        /// Data w szyku danego języka.
        public static string Date(DateTime d, bool day, bool date)
        {
            var c = Culture; string w = d.ToString("dddd", c), m = d.ToString(Chinese ? "M'月'd'日'" : "d MMMM", c);
            return !date ? w : !day ? m : Chinese ? m + " " + w : w + ", " + m;
        }

        // ustawienia regionalne użytkownika (własny separator itp.) nie zmieniają wyglądu ekranu
        static CultureInfo Make(string n) { try { return new CultureInfo(n, false); } catch { return CultureInfo.InvariantCulture; } }
        static Dictionary<string, string>[] Load()
        {
            var r = new[] { new Dictionary<string, string>(), new Dictionary<string, string>() };
            try
            {
                using (var s = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("jezyki.tsv")))
                {
                    string l;
                    while ((l = s.ReadLine()) != null) { var p = l.Replace("\\n", "\n").Split('\t'); if (p.Length == 3) { r[0][p[0]] = p[1]; r[1][p[0]] = p[2]; } }
                }
            }
            catch (Exception e) { Log.Add(e); }
            return r;
        }
    }
}
