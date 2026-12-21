using System;
using System.Collections.Generic;
using System.Globalization;

namespace Design.Widgets
{
    // Évalue un calcul ou une conversion : « 12,5 * (3 + 4) », « 2^10 », « 15 % de 80 », « 12 km en mi »,
    // « 30 °C en °F », « 4 Go en Mo ». Accepte la virgule ou le point, « × », « ÷ » et « x ».
    public static class Calculs
    {
        sealed class Unite { public string Genre; public double Facteur; public Unite(string g, double f) { Genre = g; Facteur = f; } }

        static readonly Dictionary<string, Unite> Unites = new Dictionary<string, Unite>(StringComparer.OrdinalIgnoreCase)
        {
            { "mm", new Unite("l", .001) }, { "cm", new Unite("l", .01) }, { "m", new Unite("l", 1) }, { "km", new Unite("l", 1000) },
            { "in", new Unite("l", .0254) }, { "po", new Unite("l", .0254) }, { "ft", new Unite("l", .3048) }, { "pi", new Unite("l", .3048) },
            { "yd", new Unite("l", .9144) }, { "mi", new Unite("l", 1609.344) }, { "nmi", new Unite("l", 1852) },
            { "mg", new Unite("p", .001) }, { "g", new Unite("p", 1) }, { "kg", new Unite("p", 1000) }, { "t", new Unite("p", 1e6) },
            { "oz", new Unite("p", 28.349523125) }, { "lb", new Unite("p", 453.59237) },
            { "ml", new Unite("v", .001) }, { "cl", new Unite("v", .01) }, { "dl", new Unite("v", .1) }, { "l", new Unite("v", 1) },
            { "gal", new Unite("v", 3.785411784) }, { "m3", new Unite("v", 1000) },
            { "s", new Unite("d", 1) }, { "min", new Unite("d", 60) }, { "h", new Unite("d", 3600) }, { "j", new Unite("d", 86400) }, { "d", new Unite("d", 86400) },
            { "sem", new Unite("d", 604800) }, { "wk", new Unite("d", 604800) },
            { "o", new Unite("o", 1) }, { "ko", new Unite("o", 1e3) }, { "mo", new Unite("o", 1e6) }, { "go", new Unite("o", 1e9) }, { "to", new Unite("o", 1e12) },
            { "b", new Unite("o", 1) }, { "kb", new Unite("o", 1e3) }, { "mb", new Unite("o", 1e6) }, { "gb", new Unite("o", 1e9) }, { "tb", new Unite("o", 1e12) },
            { "kio", new Unite("o", 1024) }, { "mio", new Unite("o", 1048576) }, { "gio", new Unite("o", 1073741824) },
            { "kib", new Unite("o", 1024) }, { "mib", new Unite("o", 1048576) }, { "gib", new Unite("o", 1073741824) },
            { "km/h", new Unite("s", 1 / 3.6) }, { "m/s", new Unite("s", 1) }, { "mph", new Unite("s", .44704) }, { "nd", new Unite("s", .514444) }, { "kn", new Unite("s", .514444) },
            { "°c", new Unite("c", 0) }, { "c", new Unite("c", 0) }, { "°f", new Unite("c", 1) }, { "f", new Unite("c", 1) }, { "k", new Unite("c", 2) },
        };

        // Null si l'expression n'est pas comprise.
        public static double? Evaluer(string texte)
        {
            if (string.IsNullOrWhiteSpace(texte)) return null;
            string s = texte.Trim().Replace('×', '*').Replace('÷', '/').Replace('\u2212', '-');
            // Conversion : « <calcul> <unité> en <unité> ».
            foreach (var sep in new[] { " en ", " in ", " to ", " vers " })
            {
                int i = s.LastIndexOf(sep, StringComparison.OrdinalIgnoreCase);
                if (i <= 0) continue;
                string avant = s.Substring(0, i).Trim(), cible = s.Substring(i + sep.Length).Trim();
                Unite u2; if (!Unites.TryGetValue(cible, out u2)) continue;
                int j = avant.Length;
                while (j > 0 && !char.IsDigit(avant[j - 1]) && avant[j - 1] != ')' && avant[j - 1] != ' ') j--;
                string source = avant.Substring(j).Trim();
                Unite u1; if (!Unites.TryGetValue(source, out u1) || u1.Genre != u2.Genre) return null;
                double? v = Calculer(avant.Substring(0, j));
                if (v == null) return null;
                return u1.Genre == "c" ? Temperature(v.Value, (int)u1.Facteur, (int)u2.Facteur) : v.Value * u1.Facteur / u2.Facteur;
            }
            // « 15 % de 80 », « 15% of 80 ».
            int de = s.IndexOf("% de ", StringComparison.OrdinalIgnoreCase);
            if (de < 0) de = s.IndexOf("% of ", StringComparison.OrdinalIgnoreCase);
            if (de > 0)
            {
                double? a = Calculer(s.Substring(0, de)), b = Calculer(s.Substring(de + 5));
                return a == null || b == null ? null : (double?)(a.Value / 100 * b.Value);
            }
            return Calculer(s);
        }

        // Températures : 0 Celsius, 1 Fahrenheit, 2 kelvins.
        static double Temperature(double v, int de, int vers)
        {
            double c = de == 0 ? v : de == 1 ? (v - 32) * 5 / 9 : v - 273.15;
            return vers == 0 ? c : vers == 1 ? c * 9 / 5 + 32 : c + 273.15;
        }

        static double? Calculer(string s)
        {
            int i = 0;
            try
            {
                double v = Somme(s, ref i);
                Blancs(s, ref i);
                if (i != s.Length || double.IsNaN(v) || double.IsInfinity(v)) return null;
                return v;
            }
            catch (FormatException) { return null; }
        }

        static void Blancs(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

        static double Somme(string s, ref int i)
        {
            double v = Produit(s, ref i);
            for (;;)
            {
                Blancs(s, ref i);
                if (i < s.Length && (s[i] == '+' || s[i] == '-')) { char o = s[i++]; double d = Produit(s, ref i); v = o == '+' ? v + d : v - d; }
                else return v;
            }
        }

        static double Produit(string s, ref int i)
        {
            double v = Puissance(s, ref i);
            for (;;)
            {
                Blancs(s, ref i);
                if (i < s.Length && (s[i] == '*' || s[i] == '/' || s[i] == 'x')) { char o = s[i++]; double d = Puissance(s, ref i); v = o == '/' ? v / d : v * d; }
                else return v;
            }
        }

        static double Puissance(string s, ref int i)
        {
            double b = Unaire(s, ref i);
            Blancs(s, ref i);
            if (i < s.Length && s[i] == '^') { i++; return Math.Pow(b, Puissance(s, ref i)); }
            return b;
        }

        static double Unaire(string s, ref int i)
        {
            Blancs(s, ref i);
            if (i < s.Length && s[i] == '-') { i++; return -Unaire(s, ref i); }
            if (i < s.Length && s[i] == '+') { i++; return Unaire(s, ref i); }
            double v;
            if (i < s.Length && s[i] == '(')
            {
                i++; v = Somme(s, ref i); Blancs(s, ref i);
                if (i >= s.Length || s[i] != ')') throw new FormatException();
                i++;
            }
            else
            {
                int d = i;
                while (i < s.Length && (char.IsDigit(s[i]) || s[i] == ',' || s[i] == '.' || s[i] == '\u00A0' || s[i] == '\u202F')) i++;
                if (i == d) throw new FormatException();
                string n = s.Substring(d, i - d).Replace("\u00A0", "").Replace("\u202F", "");
                // La virgule sépare les milliers en anglais, les décimales en français.
                n = Langue.Anglais ? n.Replace(",", "") : n.Replace(',', '.');
                if (!double.TryParse(n, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) throw new FormatException();
            }
            Blancs(s, ref i);
            if (i < s.Length && s[i] == '%') { i++; v /= 100; }
            return v;
        }

        // Résultat arrondi pour le widget : deux décimales à partir de 1, quatre chiffres significatifs en
        // dessous. La copie garde le résultat entier.
        public static string Lisible(string resultat)
        {
            double v;
            if (!double.TryParse((resultat ?? "").Replace("\u202F", "").Replace("\u00A0", ""), System.Globalization.NumberStyles.Float | System.Globalization.NumberStyles.AllowThousands, Langue.Culture, out v)) return resultat;
            if (v == 0 || Math.Abs(v) >= 1e15) return resultat;
            int decimales = Math.Abs(v) >= 1 ? 2 : Math.Min(10, 3 - (int)Math.Floor(Math.Log10(Math.Abs(v))));
            return Math.Round(v, decimales).ToString("#,##0.##########", Langue.Culture);
        }

        // Le même nombre sans séparateur de milliers, pour le coller dans un tableur.
        public static string Brut(double v)
        {
            return Ecrire(v).Replace("\u00A0", "").Replace("\u202F", "").Replace(Langue.Culture.NumberFormat.NumberGroupSeparator, "");
        }

        // Dix chiffres significatifs au plus, sans zéros inutiles.
        public static string Ecrire(double v)
        {
            if (Math.Abs(v) >= 1e15 || (v != 0 && Math.Abs(v) < 1e-6)) return v.ToString("0.######E+0", Langue.Culture);
            double r = Math.Round(v, Math.Max(0, 10 - (int)Math.Floor(Math.Log10(Math.Max(1e-9, Math.Abs(v)))) - 1));
            return r.ToString("#,##0.##########", Langue.Culture);
        }
    }
}
