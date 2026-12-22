using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace Design.Widgets
{
    public struct Ferie
    {
        public DateTime Date; public string Nom;
        public Ferie(DateTime date, string nom) { Date = date; Nom = nom; }
    }

    // Calendrier : Pâques, jours fériés de la France, jours ajoutés par l'utilisateur (« feries.txt »),
    // semaines ISO 8601.
    public static class Calendrier
    {
        // Dimanche de Pâques, calcul de Meeus, Jones et Butcher.
        public static DateTime Paques(int annee)
        {
            int a = annee % 19, b = annee / 100, c = annee % 100, d = b / 4, e = b % 4, f = (b + 8) / 25, g = (b - f + 1) / 3;
            int h = (19 * a + b - d - g + 15) % 30, i = c / 4, k = c % 4, l = (32 + 2 * e + 2 * i - h - k) % 7, m = (a + 11 * h + 22 * l) / 451;
            int n = h + l - 7 * m + 114;
            return new DateTime(annee, n / 31, n % 31 + 1);
        }

        // Jours fériés de l'année, par date : ceux du pays (code ISO à deux lettres), puis ceux de
        // l'utilisateur. Aucun pour un pays inconnu.
        public static List<Ferie> Feries(string pays, int annee, IEnumerable<string> propres = null)
        {
            var l = pays == "FR" ? France(annee) : new List<Ferie>();
            Ferie propre;
            foreach (var ligne in propres ?? new string[0]) if (Propre(ligne, annee, out propre)) l.Add(propre);
            l.Sort((x, y) => x.Date.CompareTo(y.Date));
            return l;
        }

        // Lit une ligne de « feries.txt » : « 06-24 Fête du village » pour une date fixe, « paques-2 Vendredi
        // saint » pour un jour compté depuis Pâques. Faux si la ligne est vide, commentée (#) ou illisible.
        public static bool Propre(string ligne, int annee, out Ferie ferie)
        {
            ferie = new Ferie(DateTime.MinValue, null);
            var m = Regex.Match(ligne ?? "", @"^\s*(?:(\d\d)-(\d\d)|paques([+-]\d{1,3}))\s+(\S.*?)\s*$", RegexOptions.IgnoreCase);
            if (!m.Success) return false;
            if (m.Groups[3].Success) { ferie = new Ferie(Paques(annee).AddDays(int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture)), m.Groups[4].Value); return true; }
            DateTime d;
            if (!DateTime.TryParseExact(annee.ToString("0000") + "-" + m.Groups[1].Value + "-" + m.Groups[2].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) return false;
            ferie = new Ferie(d, m.Groups[4].Value);
            return true;
        }

        static List<Ferie> France(int annee)
        {
            var l = new List<Ferie>();
            var p = Paques(annee);
            l.Add(new Ferie(new DateTime(annee, 1, 1), Langue.T("Jour de l’an", "New Year’s Day")));
            l.Add(new Ferie(p.AddDays(1), Langue.T("Lundi de Pâques", "Easter Monday")));
            l.Add(new Ferie(new DateTime(annee, 5, 1), Langue.T("Fête du travail", "Labour Day")));
            l.Add(new Ferie(new DateTime(annee, 5, 8), Langue.T("Victoire 1945", "Victory in Europe Day")));
            l.Add(new Ferie(p.AddDays(39), Langue.T("Ascension", "Ascension Day")));
            l.Add(new Ferie(p.AddDays(50), Langue.T("Lundi de Pentecôte", "Whit Monday")));
            l.Add(new Ferie(new DateTime(annee, 7, 14), Langue.T("Fête nationale", "Bastille Day")));
            l.Add(new Ferie(new DateTime(annee, 8, 15), Langue.T("Assomption", "Assumption Day")));
            l.Add(new Ferie(new DateTime(annee, 11, 1), Langue.T("Toussaint", "All Saints’ Day")));
            l.Add(new Ferie(new DateTime(annee, 11, 11), Langue.T("Armistice", "Armistice Day")));
            l.Add(new Ferie(new DateTime(annee, 12, 25), Langue.T("Noël", "Christmas Day")));
            return l;
        }

        // Prochain jour férié, ce jour compris. Date = MinValue s'il n'y en a pas.
        public static Ferie Prochain(string pays, DateTime jour, IEnumerable<string> propres = null)
        {
            for (int an = jour.Year; an <= jour.Year + 1; an++)
                foreach (var f in Feries(pays, an, propres)) if (f.Date >= jour.Date) return f;
            return new Ferie(DateTime.MinValue, null);
        }

        // Semaine ISO 8601 : celle qui contient le jeudi. La semaine 1 contient le premier jeudi de l'année.
        public static int Semaine(DateTime jour)
        {
            int rang = ((int)jour.DayOfWeek + 6) % 7;   // lundi 0 … dimanche 6
            var jeudi = jour.Date.AddDays(3 - rang);
            return (jeudi.DayOfYear - 1) / 7 + 1;
        }

        // Les sept jours de la semaine qui contient ce jour, dans l'ordre de la région.
        public static DateTime[] SemaineDe(DateTime jour, DayOfWeek premier)
        {
            var debut = jour.Date.AddDays(-(((int)jour.DayOfWeek - (int)premier + 7) % 7));
            var l = new DateTime[7];
            for (int i = 0; i < 7; i++) l[i] = debut.AddDays(i);
            return l;
        }

        // Semaines du mois, à partir du premier jour de la semaine ; 0 pour un jour hors du mois.
        public static List<int[]> Grille(DateTime jour, DayOfWeek premier = DayOfWeek.Monday)
        {
            var l = new List<int[]>();
            int jours = DateTime.DaysInMonth(jour.Year, jour.Month);
            int col = ((int)new DateTime(jour.Year, jour.Month, 1).DayOfWeek - (int)premier + 7) % 7;
            var rangee = new int[7];
            for (int j = 1; j <= jours; j++)
            {
                rangee[col] = j;
                if (++col == 7 || j == jours) { l.Add(rangee); rangee = new int[7]; col = 0; }
            }
            return l;
        }

        // « dans 9 j », « demain », « aujourd'hui ».
        public static string Dans(DateTime jour, DateTime aujourdhui)
        {
            int n = (int)(jour.Date - aujourdhui.Date).TotalDays;
            return n == 0 ? Langue.T("aujourd’hui", "today") : n == 1 ? Langue.T("demain", "tomorrow") : Langue.T("dans " + n + " j", "in " + n + " d");
        }

        // Pays réglé dans Windows (code ISO à deux lettres), ou null.
        public static string PaysDeWindows()
        {
            int geo = GetUserGeoID(GEOCLASS_NATION);
            var sb = new StringBuilder(8);
            return geo > 0 && GetGeoInfo(geo, GEO_ISO2, sb, sb.Capacity, 0) > 0 ? sb.ToString() : null;
        }

        const int GEOCLASS_NATION = 16, GEO_ISO2 = 4;
        [DllImport("kernel32.dll")] static extern int GetUserGeoID(int classe);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetGeoInfo(int geo, int type, StringBuilder donnees, int taille, int langue);
    }
}
