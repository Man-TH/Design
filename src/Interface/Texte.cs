using System;
using System.Globalization;

namespace Design.Interface
{
    // Windows envoie les caractères hors du plan de base en deux WM_CHAR. On attend le second avant de
    // transmettre.
    internal struct Saisie
    {
        char attente;

        public void Reinitialiser() { attente = '\0'; }

        public string Recevoir(char c)
        {
            char avant = attente;
            attente = '\0';
            if (char.IsHighSurrogate(c)) { attente = c; return null; }
            if (char.IsLowSurrogate(c)) return avant == '\0' ? null : new string(new[] { avant, c });
            return char.IsControl(c) ? null : c.ToString();
        }
    }

    // Frontières de texte du Framework, complétées pour les drapeaux, les tons de peau et les séquences
    // liées.
    internal static class Texte
    {
        public static int[] Debuts(string texte)
        {
            var d = StringInfo.ParseCombiningCharacters(texte);
            int n = 0, region = 0;
            for (int i = 0; i < d.Length; i++)
            {
                int k = d[i];
                int c = char.IsSurrogatePair(texte, k) ? char.ConvertToUtf32(texte, k) : texte[k];
                bool drapeau = c >= 0x1F1E6 && c <= 0x1F1FF;
                bool lie = k > 0 && (c == 0x200D || texte[k - 1] == '\u200D' ||
                    (c >= 0x1F3FB && c <= 0x1F3FF) || (drapeau && region % 2 == 1));
                if (!lie) d[n++] = k;
                region = drapeau ? region + 1 : 0;
            }
            if (n != d.Length) Array.Resize(ref d, n);
            return d;
        }

        public static string SansDernier(string t)
        {
            if (t.Length == 0) return t;
            var d = Debuts(t);
            return t.Substring(0, d[d.Length - 1]);
        }

        public static string Initiale(string t)
        {
            var d = Debuts(t);
            return d.Length > 1 ? t.Substring(0, d[1]) : t;
        }

        public static int Coupure(string t, int max)
        {
            if (t.Length <= max) return t.Length;
            // Un élément de plus suffit pour connaître la frontière précédente.
            int i = 0;
            foreach (var k in Debuts(t.Substring(0, Math.Min(t.Length, max + 2))))
            {
                if (k > max) break;
                i = k;
            }
            return i;
        }
    }
}
