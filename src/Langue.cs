using System;
using System.Globalization;

namespace Design
{
    // Langue de l'interface : français si Windows est en français, anglais sinon, sauf réglage « langue=fr »
    // ou « langue=en ». Choisie au démarrage. Chaque texte s'écrit sur place : Langue.T("français",
    // "anglais"). Le journal reste en français.
    public static class Langue
    {
        static bool? anglais;

        public static bool Anglais { get { if (!anglais.HasValue) anglais = Choisir(Reglages.Texte("langue", ""), CultureInfo.CurrentUICulture.TwoLetterISOLanguageName); return anglais.Value; } }

        // Le réglage s'il est connu, sinon la langue de Windows (code ISO à deux lettres).
        public static bool Choisir(string reglage, string windows)
        {
            string r = (reglage ?? "").Trim().ToLowerInvariant();
            if (r == "en") return true;
            if (r == "fr") return false;
            return windows != "fr";
        }

        // Pour les essais : fixe la langue avant le premier texte, car certaines tables ne se remplissent
        // qu'une fois.
        public static void Forcer(string code) { anglais = code == "en"; Region(false, DayOfWeek.Monday); }
        public static void Region(bool surDouze, DayOfWeek premier) { douzeHeures = surDouze; premierJour = premier; }

        public static string T(string francais, string enAnglais) { return Anglais ? enAnglais : francais; }

        // Noms des jours et des mois, séparateurs des nombres.
        public static CultureInfo Culture { get { return Anglais ? Anglaise : Francaise; } }
        static readonly CultureInfo Francaise = CultureInfo.GetCultureInfo("fr-FR"), Anglaise = CultureInfo.GetCultureInfo("en-US");

        // « 45 % » et « 45% ».
        public static string PourCent { get { return T("\u202F%", "%"); } }

        // « 14/07 » en français, « 14 Jul » en anglais, où l'ordre des chiffres varie selon le pays.
        public static string JourMois { get { return T("dd/MM", "d MMM"); } }

        // ---------- heure et semaine, selon les paramètres régionaux de Windows ----------

        static bool? douzeHeures;
        static DayOfWeek? premierJour;

        public static bool DouzeHeures { get { if (!douzeHeures.HasValue) douzeHeures = SurDouze(CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern); return douzeHeures.Value; } }
        public static DayOfWeek PremierJour { get { if (!premierJour.HasValue) premierJour = CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek; return premierJour.Value; } }

        // Les réglages régionaux ont changé dans Windows : on les relira.
        public static void RelireRegion() { CultureInfo.CurrentCulture.ClearCachedData(); douzeHeures = null; premierJour = null; }

        // Vrai si le motif d'heure de Windows compte sur douze heures. Le texte entre apostrophes ne compte
        // pas : le Québec écrit « HH 'h' mm ».
        public static bool SurDouze(string motif)
        {
            bool texte = false;
            foreach (char c in motif ?? "")
            {
                if (c == '\'') texte = !texte;
                else if (c == 'h' && !texte) return true;
            }
            return false;
        }

        // « 14:32 », ou « 2:32 PM ».
        public static string HeureMinute(DateTime t) { return t.ToString(DouzeHeures ? "h:mm tt" : "HH:mm", CultureInfo.InvariantCulture); }

        // Sans « AM » ni « PM », pour les grands chiffres.
        public static string HeureSeule(DateTime t) { return t.ToString(DouzeHeures ? "h:mm" : "HH:mm", CultureInfo.InvariantCulture); }

        // Heure ronde : « 6 h », « 06:00 », « 6 AM ».
        public static string Heure(int h)
        {
            if (DouzeHeures) return (h % 12 == 0 ? 12 : h % 12) + (h < 12 ? " AM" : " PM");
            return T(h + " h", h.ToString("00") + ":00");
        }

        // Raccourci traduit : « Ctrl+Maj+N » devient « Ctrl+Shift+N ».
        public static string Touches(string raccourci)
        {
            if (!Anglais) return raccourci;
            var parties = raccourci.Split('+');
            for (int i = 0; i < parties.Length; i++)
            {
                int k = Array.IndexOf(TouchesFrancaises, parties[i]);
                if (k >= 0) parties[i] = TouchesAnglaises[k];
            }
            return string.Join("+", parties);
        }
        static readonly string[] TouchesFrancaises = { "Maj", "Entrée", "Échap", "Suppr", "Gauche", "Haut", "Droite", "Bas", "Espace" };
        static readonly string[] TouchesAnglaises = { "Shift", "Enter", "Esc", "Del", "Left", "Up", "Right", "Down", "Space" };
    }
}
