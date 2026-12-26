using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Xml.Serialization;

namespace Auxel
{
    /// Paleta zapisana przez użytkownika.
    public class SavedPalette { [XmlAttribute] public string Name = "", Colors = ""; }

    /// Kolory motywu mają role (główny, tekst, tło…). Pole elementu pamięta, z której roli bierze kolor, więc jedna zmiana przemalowuje cały motyw.
    /// Sam kolor zawsze leży też wprost w elemencie, dzięki czemu rysowanie i stare pliki działają bez zmian.
    public static class Roles
    {
        public static readonly string[] Names = { "Główny", "Drugi", "Trzeci", "Tekst", "Opis", "Tło", "Tło na dole", "Płyta", "Ostrzeżenie" };
        public const int Main = 0, Second = 1, Third = 2, Text = 3, Soft = 4, Back = 5, Back2 = 6, Card = 7, Warn = 8, Count = 9;
        static readonly FieldInfo[] fields = new[] { "Color", "Color2", "Color3", "Color4", "WarnColor", "MoveColor", "Needle", "Line2", "Line3", "Card", "ShadowColor", "OutlineColor" }.Select(n => typeof(Element).GetField(n)).ToArray();
        static FieldInfo F(string n) { return fields.First(f => f.Name == n); }
        static string Rgb(string c) { return c == null || c.Length < 7 ? "" : "#" + c.Substring(c.Length - 6).ToUpperInvariant(); }
        static string With(string old, string rgb) { return old != null && old.Length == 9 ? old.Substring(0, 3) + rgb.Substring(1) : rgb; } // przezroczystość elementu zostaje

        public static string[] Of(Theme t) { var c = (t.Ink ?? "").Split(','); return c.Length == Count ? c : null; }
        /// Z której roli korzysta pole; -1 = własny kolor.
        public static int Link(Element e, string field) { foreach (var p in (e.Link ?? "").Split(',')) { int i = p.IndexOf(':'), r; if (i > 0 && p.Substring(0, i) == field && int.TryParse(p.Substring(i + 1), out r) && r >= 0 && r < Count) return r; } return -1; }
        public static void SetLink(Element e, string field, int role) { var l = (e.Link ?? "").Split(',').Where(p => p != "" && !p.StartsWith(field + ":")).ToList(); if (role >= 0) l.Add(field + ":" + role); e.Link = string.Join(",", l.ToArray()); }
        /// Element dostaje kolor z palety i od tej pory za nią podąża.
        public static void Use(Theme t, Element e, string field, int role) { var c = Of(t); var f = F(field); SetLink(e, field, role); if (role >= 0) f.SetValue(e, With((string)f.GetValue(e), c[role])); }

        static IEnumerable<Element> All(Theme t) { return t.Alt == null ? t.Items : t.Items.Concat(t.Alt); }
        public static void Set(Theme t, int role, string rgb) { var c = Of(t); if (c == null) { Ready(t); c = Of(t); } c[role] = Rgb(rgb); Apply(t, c); }
        public static void Apply(Theme t, string[] c)
        {
            t.Ink = string.Join(",", c); t.Back = c[Back]; if (t.Back2 != "") t.Back2 = c[Back2];
            foreach (var e in All(t)) foreach (var f in fields) { int r = Link(e, f.Name); if (r >= 0) f.SetValue(e, With((string)f.GetValue(e), c[r])); }
        }

        /// Motyw bez palety (gotowy albo sprzed wersji 3.1) dostaje ją z kolorów, których już używa. Wygląd się nie zmienia.
        public static void Ready(Theme t)
        {
            if (Of(t) != null) return; var c = new string[Count]; var used = new Dictionary<string, int>(); c[Back] = Rgb(t.Back); c[Back2] = t.Back2 == "" ? c[Back] : Rgb(t.Back2);
            if (t.Palette > 0) { var map = FamilyMap[t.Family >= 0 && t.Family < FamilyMap.Length ? t.Family : 0]; var pal = Builtin.PalettesOf(t); if (t.Palette <= pal.Length) for (int i = 0; i < map.Length && i < pal[t.Palette - 1].Length; i++) c[map[i]] = Rgb(pal[t.Palette - 1][i]); }
            Func<Func<Element, IEnumerable<string>>, string> top = pick => { var g = t.Items.SelectMany(pick).Select(Rgb).Where(x => x != "" && Array.IndexOf(c, x) < 0).GroupBy(x => x).OrderByDescending(x => x.Count()).FirstOrDefault(); return g == null ? null : g.Key; };
            Func<Element, bool> num = e => e.Kind == Kind.Bar || e.Kind == Kind.Ring || e.Kind == Kind.Gauge || e.Kind == Kind.Chart || e.Kind == Kind.Spectrum; Func<Element, bool> txt = e => e.Kind == Kind.Value || e.Kind == Kind.Text;
            if (c[Text] == null) c[Text] = top(e => e.Kind == Kind.Value && e.Size >= 24 ? new[] { e.Color } : new string[0]) ?? top(e => txt(e) ? new[] { e.Color } : new string[0]);
            if (c[Main] == null) c[Main] = top(e => num(e) ? new[] { e.Color } : new string[0]); if (c[Warn] == null) c[Warn] = top(e => e.Warn > 0 || e.Kind == Kind.Notify ? new[] { e.WarnColor } : new string[0]) ?? "#FF5A4F";
            if (c[Soft] == null) c[Soft] = top(e => txt(e) ? new[] { e.Color } : new string[0]); if (c[Card] == null) c[Card] = top(e => e.Kind == Kind.Panel ? new[] { e.Color } : num(e) || e.Kind == Kind.Notify ? new[] { e.Color2 } : new string[0]);
            if (c[Main] == null) c[Main] = top(e => e.Kind == Kind.Panel ? new[] { e.Color } : new[] { e.WarnColor }) ?? c[Text]; if (c[Second] == null) c[Second] = top(e => e.Kind == Kind.WeatherIcon ? new[] { e.Color2 } : new[] { e.Color }); if (c[Third] == null) c[Third] = top(e => new[] { e.Color, e.Color3 });
            // czego motyw nie używa, to dobieramy do reszty
            var back = Col.Parse(c[Back]); bool light = back.GetBrightness() > .6; if (c[Text] == null) c[Text] = light ? "#1C2024" : "#FFFFFF"; if (c[Main] == null) c[Main] = "#4FC3F7"; Fill(c); t.Ink = string.Join(",", c);
            foreach (var e in All(t)) foreach (var f in fields)
                {
                    if (!Uses(e, f.Name)) continue; string v = Rgb((string)f.GetValue(e)); if (v == "") continue; int r = -1; bool word = txt(e) && f.Name == "Color";
                    foreach (int k in word ? new[] { Text, Soft, Main, Second, Third, Warn, Back, Card, Back2 } : f.Name == "WarnColor" ? new[] { Warn, Main, Second, Third } : new[] { Main, Second, Third, Card, Text, Soft, Back, Back2, Warn }) if (c[k] == v) { r = k; break; } SetLink(e, f.Name, r);
                }
        }
        static void Fill(string[] c)
        {
            Color a = Col.Parse(c[Main]), b = Col.Parse(c[Back]), x = Col.Parse(c[Text]); if (c[Second] == null) c[Second] = Rgb(Col.Hex(Col.Mix(a, x, .45))); if (c[Third] == null) c[Third] = Rgb(Col.Hex(Col.Mix(a, Col.Parse(c[Second]), .5)));
            if (c[Soft] == null) c[Soft] = Rgb(Col.Hex(Col.Mix(x, b, .42))); if (c[Card] == null) c[Card] = Rgb(Col.Hex(Col.Mix(b, x, .1))); if (c[Back2] == null) c[Back2] = c[Back]; if (c[Warn] == null) c[Warn] = "#FF5A4F";
        }
        /// Pomija pola, których ten element nie używa, żeby nie wiązać przypadkowych wartości domyślnych.
        static bool Uses(Element e, string f)
        {
            bool text = e.Kind == Kind.Text || e.Kind == Kind.Value;
            switch (f)
            {
                case "Color2": return !text && !(e.Kind == Kind.Panel && e.Style < 2); case "Color3": case "Color4": return e.Grad > 0; case "WarnColor": return e.Warn > 0 || e.Kind == Kind.Clock || e.Kind == Kind.Calendar || e.Kind == Kind.Notify;
                case "MoveColor": return e.Move == 2 || e.Move == 3 || e.Kind == Kind.Spectrum; case "Needle": return e.Kind == Kind.Gauge; case "Line2": return e.Source2 != ""; case "Line3": return e.Source3 != ""; case "Card": return e.Card != ""; case "ShadowColor": return e.Shadow > 0; case "OutlineColor": return e.Outline > 0; default: return e.Kind != Kind.Picture;
            }
        }
        /// Kolory naprawdę używane w zaznaczeniu, razem z polami, z których pochodzą.
        public static IEnumerable<KeyValuePair<Element, string>> Fields(IEnumerable<Element> l) { return l.SelectMany(e => fields.Where(f => Uses(e, f.Name)).Select(f => new KeyValuePair<Element, string>(e, f.Name))); }
        public static string Get(Element e, string f) { return (string)F(f).GetValue(e); }
        public static void Put(Element e, string f, string v) { F(f).SetValue(e, v); }

        // ---------- gotowe palety ----------

        static readonly int[][] FamilyMap = { new[] { Main, Second, Warn }, new[] { Back, Back2, Main, Second }, new[] { Main, Soft, Back, Warn }, new[] { Main, Second, Third, Back, Back2, Card }, new[] { Main, Second, Back, Card } };
        static readonly string[] Heads = { "Neon", "Szkło", "Terminal", "Synthwave", "Zegary" };
        /// Reszta ról dla każdej rodziny, żeby paleta pasowała także do cudzego motywu. null = dobierz.
        static readonly string[][] Rest = { new[] { null, null, null, "#E8EEF2", "#8B97A6", "#08090D", null, "#141821", null }, new[] { null, null, null, "#FFFFFF", "#D3D6E6", null, null, "#4A4F7A", "#FF5A4F" }, new string[] { null, null, null, null, null, null, null, null, null }, new[] { null, null, null, "#F6EEFF", "#B9A5D6", null, null, null, "#FF5A4F" }, new[] { null, null, null, "#F4F5F7", "#8D949E", null, null, null, null } };
        public class Ready1 { public string Name; public string[] C; public int Family = -1, Index; public SavedPalette Own; }
        public static List<Ready1> Gallery(IEnumerable<SavedPalette> own)
        {
            var l = own.Where(p => p.Colors.Split(',').Length == Count).Select(p => new Ready1 { Name = p.Name, C = p.Colors.Split(','), Own = p }).ToList(); var t = new Theme();
            for (int f = 0; f < FamilyMap.Length; f++) { t.Family = f; var pal = Builtin.PalettesOf(t); var nm = Builtin.NamesOf(t); for (int i = 0; i < pal.Length; i++) { var c = (string[])Rest[f].Clone(); for (int k = 0; k < FamilyMap[f].Length && k < pal[i].Length; k++) c[FamilyMap[f][k]] = pal[i][k]; if (c[Text] == null) c[Text] = c[Main]; Fill(c); l.Add(new Ready1 { Name = L.T(Heads[f]) + ": " + L.T(nm[i]).ToLower(L.Culture), C = c, Family = f, Index = i + 1 }); } } return l;
        }
        /// Paleta tej samej rodziny zmienia tylko swoje role, więc napisy i reszta zostają, jak były.
        public static void Take(Theme t, Ready1 p)
        {
            Ready(t); var c = Of(t); if (t.Palette > 0 && p.Family == t.Family) { foreach (int r in FamilyMap[p.Family]) c[r] = Rgb(p.C[r]); t.Palette = p.Index; } else c = p.C.Select(Rgb).ToArray(); Apply(t, c);
        }
        /// Klocek przejmuje kolory motywu, do którego trafia.
        public static void Adopt(Theme t, List<Element> items) { Ready(t); var c = Of(t); foreach (var e in items) foreach (var f in fields) { int r = Link(e, f.Name); if (r >= 0) f.SetValue(e, With((string)f.GetValue(e), c[r])); } }
    }
}
