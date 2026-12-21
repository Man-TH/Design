using System;

namespace Design.Widgets
{
    // Lever et coucher du Soleil (méthode de la NOAA, à la minute près hors des cercles polaires) et phase de
    // la Lune, comptée en mois synodiques moyens depuis la nouvelle lune du 6 janvier 2000 à 18 h 14 UTC (à
    // quelques heures près).
    public static class Astronomie
    {
        const double MOIS_SYNODIQUE = 29.530588853, NOUVELLE_LUNE_2000 = 2451550.26;

        static double Rad(double d) { return d * Math.PI / 180; }
        static double Deg(double r) { return r * 180 / Math.PI; }

        public static double JourJulien(DateTime utc) { return utc.ToOADate() + 2415018.5; }

        // Lever et coucher en heure locale ; longitude positive à l'est. Faux si le Soleil ne se lève pas ou
        // ne se couche pas ce jour-là.
        public static bool LeverCoucher(DateTime date, double latitude, double longitude, TimeZoneInfo fuseau, out DateTime lever, out DateTime coucher)
        {
            var midi = new DateTime(date.Year, date.Month, date.Day, 12, 0, 0, DateTimeKind.Unspecified);
            double decalage = fuseau.GetUtcOffset(midi).TotalMinutes;
            double jc = (JourJulien(midi.AddMinutes(-decalage)) - 2451545) / 36525;
            double l0 = (280.46646 + jc * (36000.76983 + jc * .0003032)) % 360;
            double m = 357.52911 + jc * (35999.05029 - .0001537 * jc);
            double e = .016708634 - jc * (.000042037 + .0000001267 * jc);
            double c = Math.Sin(Rad(m)) * (1.914602 - jc * (.004817 + .000014 * jc)) + Math.Sin(Rad(2 * m)) * (.019993 - .000101 * jc) + Math.Sin(Rad(3 * m)) * .000289;
            double omega = 125.04 - 1934.136 * jc;
            double lambda = l0 + c - .00569 - .00478 * Math.Sin(Rad(omega));
            double eps0 = 23 + (26 + (21.448 - jc * (46.815 + jc * (.00059 - jc * .001813))) / 60) / 60;
            double eps = eps0 + .00256 * Math.Cos(Rad(omega));
            double decl = Math.Asin(Math.Sin(Rad(eps)) * Math.Sin(Rad(lambda)));
            double y = Math.Pow(Math.Tan(Rad(eps / 2)), 2);
            double eqTemps = 4 * Deg(y * Math.Sin(2 * Rad(l0)) - 2 * e * Math.Sin(Rad(m)) + 4 * e * y * Math.Sin(Rad(m)) * Math.Cos(2 * Rad(l0))
                - .5 * y * y * Math.Sin(4 * Rad(l0)) - 1.25 * e * e * Math.Sin(2 * Rad(m)));
            double cosH = Math.Cos(Rad(90.833)) / (Math.Cos(Rad(latitude)) * Math.Cos(decl)) - Math.Tan(Rad(latitude)) * Math.Tan(decl);
            lever = coucher = date.Date;
            if (cosH < -1 || cosH > 1) return false;
            double h = Deg(Math.Acos(cosH));
            double midiSolaire = 720 - 4 * longitude - eqTemps + decalage;   // minutes depuis minuit, heure locale
            lever = date.Date.AddMinutes(midiSolaire - 4 * h);
            coucher = date.Date.AddMinutes(midiSolaire + 4 * h);
            return true;
        }

        // Phase de 0 (nouvelle) à 1 (nouvelle suivante) ; 0,5 : pleine.
        public static double PhaseLune(DateTime utc)
        {
            double p = (JourJulien(utc) - NOUVELLE_LUNE_2000) / MOIS_SYNODIQUE;
            return p - Math.Floor(p);
        }

        // Part éclairée du disque, de 0 à 1.
        public static double Eclairement(double phase) { return (1 - Math.Cos(2 * Math.PI * phase)) / 2; }

        public static string NomPhase(double p)
        {
            if (p < .03 || p >= .97) return Langue.T("Nouvelle lune", "New moon");
            if (p < .22) return Langue.T("Premier croissant", "Waxing crescent");
            if (p < .28) return Langue.T("Premier quartier", "First quarter");
            if (p < .47) return Langue.T("Gibbeuse croissante", "Waxing gibbous");
            if (p < .53) return Langue.T("Pleine lune", "Full moon");
            if (p < .72) return Langue.T("Gibbeuse décroissante", "Waning gibbous");
            if (p < .78) return Langue.T("Dernier quartier", "Last quarter");
            return Langue.T("Dernier croissant", "Waning crescent");
        }
    }
}
