using System;
using Design.Interface;
using Design.Natif;

namespace Design.Widgets
{
    // L'année en points, un par jour. En moyen, une colonne par semaine, avec la progression du mois et du
    // jour.
    public sealed class Progression : Widget
    {
        DateTime maintenant = DateTime.Now;
        // Dégradé de janvier à décembre.
        static readonly Couleur[] Saisons = { new Couleur(0x5E, 0x5C, 0xE6, 1f), new Couleur(0xBF, 0x5A, 0xF2, 1f), new Couleur(0xFF, 0x37, 0x5F, 1f), new Couleur(0xFF, 0x9F, 0x0A, 1f) };
        static readonly float[] Arrets = { 0f, .35f, .7f, 1f };
        static readonly string[] Initiales = { "J", "F", "M", "A", "M", "J", "J", "A", "S", "O", "N", "D" };

        public override string Cle { get { return "progression"; } }
        public override string Nom { get { return Langue.T("Progression", "Year progress"); } }
        public override Format[] Formats { get { return new[] { Format.Petit, Format.Moyen }; } }
        public override TimeSpan Rythme { get { return TimeSpan.FromMinutes(5); } }

        public override void Relire(DateTime t) { maintenant = t; }

        // Part écoulée du jour, du mois et de l'année.
        public static float[] Parts(DateTime t)
        {
            var mois = new DateTime(t.Year, t.Month, 1);
            var an = new DateTime(t.Year, 1, 1);
            return new[]
            {
                (float)(t.TimeOfDay.TotalHours / 24),
                (float)((t - mois).TotalDays / DateTime.DaysInMonth(t.Year, t.Month)),
                (float)((t - an).TotalDays / (DateTime.IsLeapYear(t.Year) ? 366 : 365)),
            };
        }

        // Case d'un jour : colonne de sa semaine (0 pour celle du 1er janvier), ligne de son jour (0 pour
        // lundi).
        public static void Case(DateTime jour, out int colonne, out int ligne)
        {
            int decalage = ((int)new DateTime(jour.Year, 1, 1).DayOfWeek + 6) % 7;
            ligne = ((int)jour.DayOfWeek + 6) % 7;
            colonne = (jour.DayOfYear - 1 + decalage) / 7;
        }

        static Couleur Teinte(int jourDeLAnnee, int jours) { return Toile.Arret(Saisons, Arrets, (jourDeLAnnee - 1) / (float)Math.Max(1, jours - 1)); }

        // Passé en couleur, aujourd'hui en blanc, à venir éteint.
        static void Point(Scene s, float x, float y, float r, int jour, int aujourdHui, int jours)
        {
            if (jour < aujourdHui) s.P.Disque(x, y, r, Teinte(jour, jours));
            else if (jour == aujourdHui) { s.P.Halo(x, y, r * 4, r * 4, Theme.Texte.Opacite(.45f)); s.P.Disque(x, y, r + .4f, Theme.Texte); }
            else s.P.Disque(x, y, r, Theme.Texte.Opacite(.13f));
        }

        public override void Peindre(Scene s)
        {
            var t = DateTime.Now;
            var p = Parts(t);
            int jours = DateTime.IsLeapYear(t.Year) ? 366 : 365, aujourdHui = t.DayOfYear;
            s.Fond(new Couleur(0x12, 0x11, 0x1C, .86f), new Couleur(0x06, 0x06, 0x0B, .92f), 0);
            s.Halo(1, 1, .7f, .6f, Teinte(aujourdHui, jours).Opacite(.14f));
            var accent = Teinte(aujourdHui, jours);
            s.Texte(t.Year.ToString(), s.G, s.H - 2, s.L / 2, Theme.WidgetLegendeGras, accent);
            s.Texte(jours - aujourdHui == 0 ? Langue.T("dernier jour", "last day") : (jours - aujourdHui) + Langue.T(" j restants", " days left"), s.G, s.H - 2, s.L, Theme.WidgetLegende, Theme.Texte3, DirectWrite.ALIGNE_FIN);
            string pc = Math.Floor(p[2] * 100) + Langue.PourCent;

            if (s.Petit)
            {
                s.Ecrire(pc, new RectF(s.G - 1, s.H + 12, s.D, s.H + 46), Theme.WidgetGrand, Theme.Texte);
                // Les jours en 25 colonnes.
                const int COL = 25;
                float pas = s.L / COL, r = pas * .32f, y0 = s.B - (float)Math.Ceiling(jours / (float)COL) * pas + pas / 2;
                for (int j = 1; j <= jours; j++)
                    Point(s, s.G + ((j - 1) % COL) * pas + pas / 2, y0 + ((j - 1) / COL) * pas, r, j, aujourdHui, jours);
                return;
            }

            // Moyen : chiffre et barres à gauche, grille des semaines à droite.
            s.Ecrire(pc, new RectF(s.G - 1, s.H + 12, s.G + 110, s.H + 46), Theme.WidgetGrand, Theme.Texte);
            float g = s.G + 118, lb = s.D - g;
            string mois = t.ToString("MMMM", Langue.Culture);
            Barre(s, g, s.H + 15, lb, char.ToUpper(mois[0]) + mois.Substring(1), p[1], accent);
            Barre(s, g, s.H + 35, lb, Langue.T("Aujourd’hui", "Today"), p[0], accent);
            int colonnes; int ligneFin; Case(new DateTime(t.Year, 12, 31), out colonnes, out ligneFin); colonnes++;
            float pasG = s.L / colonnes, rg = Math.Min(2.1f, pasG * .36f), yg = s.B - 14 - 7 * pasG;
            for (var d = new DateTime(t.Year, 1, 1); d.Year == t.Year; d = d.AddDays(1))
            {
                int c, l; Case(d, out c, out l);
                Point(s, s.G + c * pasG + pasG / 2, yg + l * pasG + pasG / 2, rg, d.DayOfYear, aujourdHui, jours);
                if (d.Day == 1) s.Ecrire(Initiales[d.Month - 1], new RectF(s.G + c * pasG - 2, s.B - 13, s.G + c * pasG + 14, s.B + 1), Theme.WidgetLegende, d.Month == t.Month ? accent : Theme.Texte3);
            }
        }

        // Barre avec son nom à gauche et sa part à droite.
        static void Barre(Scene s, float x, float y, float l, string nom, float part, Couleur c)
        {
            s.Texte(nom, x, y - 1, l - 40, Theme.WidgetLegende, Theme.Texte2);
            s.Texte(Math.Floor(part * 100) + Langue.PourCent, x, y - 1, l, Theme.WidgetLegendeGras, Theme.Texte, DirectWrite.ALIGNE_FIN);
            s.Barre(new RectF(x, y + 14, x + l, y + 17), part, Theme.WidgetPiste, c.Opacite(.6f), c);
        }
    }
}
