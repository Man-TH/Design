using System;
using System.Collections.Generic;
using Design.Interface;
using Design.Natif;

namespace Design.Widgets
{
    // Calendrier du mois, avec les jours fériés et le prochain annoncé. Le pays vient de Windows ou du
    // réglage « calendrier.pays ». La carte change de couleur les jours fériés. Relu à la minute pour passer
    // minuit.
    public sealed class CalendrierDuMois : Widget
    {
        DateTime jour = DateTime.Today;
        string pays;
        string[] propres = new string[0];
        static readonly string[] Initiales = Array.ConvertAll(Langue.Culture.DateTimeFormat.DayNames, j => j.Substring(0, 1).ToUpper());   // dimanche en tête

        public override string Cle { get { return "calendrier"; } }
        public override string Nom { get { return Langue.T("Calendrier", "Calendar"); } }
        public override Format[] Formats { get { return new[] { Format.Moyen, Format.Petit, Format.Grand }; } }
        public override TimeSpan Rythme { get { return TimeSpan.FromMinutes(1); } }
        public override Action Ouvrir { get { return delegate { Applications.Lancer("outlookcal:"); }; } }

        public override void Relire(DateTime t)
        {
            jour = t.Date;
            if (pays != null) return;
            pays = Reglages.Texte("calendrier.pays", null) ?? Calendrier.PaysDeWindows() ?? "";
            propres = Veille.Lignes(System.IO.Path.Combine(Journal.Dossier, "feries.txt")) ?? propres;
        }

        // Part écoulée de la journée, de 0 à 1.
        public static float PartDuJour(DateTime t) { return (float)(t.TimeOfDay.TotalMinutes / 1440.0); }

        static string Majuscule(string t) { return t.Length == 0 ? t : char.ToUpper(t[0]) + t.Substring(1); }

        public override void Peindre(Scene s)
        {
            var feries = Calendrier.Feries(pays ?? "", jour.Year, propres);
            var aujourdhui = feries.Find(f => f.Date == jour);
            if (aujourdhui.Nom != null)
            {
                s.Fond(Theme.Rouge.Opacite(.42f), new Couleur(40, 10, 14, .55f), 30);
                s.Halo(.85f, .1f, .7f, .8f, Theme.Orange.Opacite(.25f));
            }
            if (s.Grand) { Mois(s, s.Contenu, true, feries); return; }

            // Date : jour, chiffres, mois et semaine.
            float l = s.Petit ? s.L : 104;
            float y = s.Texte(jour.ToString("dddd", Langue.Culture).ToUpper(), s.G, s.H - 2, l, Theme.WidgetLegendeGras, Theme.Rouge);
            s.Ecrire(jour.Day.ToString(), new RectF(s.G - 2, y - 8, s.G + l, y + 44), Theme.WidgetChiffre, Theme.Texte);
            y += 44;
            y = s.Texte(Majuscule(jour.ToString("MMMM", Langue.Culture)) + Langue.T(" · S", " · W") + Calendrier.Semaine(jour), s.G, y, l, Theme.WidgetLegende, Theme.Texte2);

            // Prochain férié, au pied. En petit, il tient sur une ligne, sous la semaine en cours.
            var p = Calendrier.Prochain(pays ?? "", jour, propres);
            if (s.Petit)
            {
                float pied = p.Nom != null ? Scene.Ligne(Theme.WidgetLegende) + 4 : 0;
                Semaine(s, new RectF(s.G - 4, s.B - pied - 32, s.D + 4, s.B - pied), feries);
                if (p.Nom == null) return;
                float yp = s.B - Scene.Ligne(Theme.WidgetLegende) + 2;
                string dans = Calendrier.Dans(p.Date, jour);
                float ld = Scene.Largeur(dans, Theme.WidgetLegende);
                s.Texte(p.Nom, s.G, yp, l - ld - 6, Theme.WidgetLegendeGras, Theme.Rouge);
                s.Texte(dans, s.G, yp, l, Theme.WidgetLegende, Theme.Texte2, DirectWrite.ALIGNE_FIN);
                return;
            }
            if (p.Nom != null)
            {
                float yb = s.B - Scene.Ligne(Theme.WidgetLegende) * 2;
                s.P.Disque(s.G + 4, yb + Scene.Ligne(Theme.WidgetLegende) / 2, 3.5f, Theme.Rouge);
                s.Texte(p.Nom, s.G + 13, yb, l - 13, Theme.WidgetLegendeGras, Theme.Texte);
                s.Texte(Calendrier.Dans(p.Date, jour), s.G + 13, yb + Scene.Ligne(Theme.WidgetLegende), l - 13, Theme.WidgetLegende, Theme.Texte2);
            }
            Mois(s, new RectF(s.G + 118, s.H - 2, s.D, s.B + 2), false, feries);
        }

        // Semaine en cours : initiales, dates, aujourd'hui dans une pastille.
        void Semaine(Scene s, RectF z, List<Ferie> feries)
        {
            var jours = Calendrier.SemaineDe(jour, Langue.PremierJour);
            float pas = (z.D - z.G) / 7f, milieu = z.H + 14;
            for (int c = 0; c < 7; c++)
            {
                var d = jours[c];
                bool auj = d == jour, repos = d.DayOfWeek == DayOfWeek.Sunday || d.DayOfWeek == DayOfWeek.Saturday;
                float g = z.G + c * pas;
                if (auj) s.P.Disque(g + pas / 2, (milieu + z.B) / 2, 9, Theme.Rouge);
                s.Ecrire(Initiales[(int)d.DayOfWeek], new RectF(g, z.H, g + pas, milieu), Theme.WidgetLegendeGras, auj ? Theme.Rouge : Theme.Texte3, DirectWrite.ALIGNE_CENTRE);
                s.Ecrire(d.Day.ToString(), new RectF(g - 2, milieu, g + pas + 2, z.B), auj ? Theme.WidgetLegendeGras : Theme.WidgetLegende,
                         auj ? Theme.Texte : feries.Exists(f => f.Date == d) ? Theme.Rouge : repos || d < jour ? Theme.Texte3 : Theme.Texte, DirectWrite.ALIGNE_CENTRE);
            }
        }

        // Grille du mois. En grand, le nom du mois et les jours fériés s'y ajoutent.
        void Mois(Scene s, RectF z, bool grand, List<Ferie> feries)
        {
            float y = z.H;
            if (grand)
            {
                s.Texte(jour.ToString("MMMM", Langue.Culture).ToUpper(), z.G, y, z.D - z.G, Theme.WidgetLegendeGras, Theme.Rouge);
                s.Texte(jour.ToString("dddd d", Langue.Culture) + Langue.T(" · semaine ", " · week ") + Calendrier.Semaine(jour), z.G, y, z.D - z.G, Theme.WidgetLegende, Theme.Texte2, DirectWrite.ALIGNE_FIN);
                y += 26;
            }
            var grille = Calendrier.Grille(jour, Langue.PremierJour);
            Func<int, int> jourDe = c => ((int)Langue.PremierJour + c) % 7;   // jour de la colonne : 0 dimanche … 6 samedi
            Func<int, bool> repos = c => jourDe(c) == 0 || jourDe(c) == 6;
            float pas = (z.D - z.G) / 7f, hEntete = grand ? 22 : 16;
            float bas = grand ? z.B - 52 : z.B;
            float h = Math.Min(grand ? 34 : 19, (bas - y - hEntete) / grille.Count);
            var chiffres = grand ? Theme.WidgetGras : Theme.WidgetLegende;
            var marques = new List<int>();
            foreach (var f in feries) if (f.Date.Month == jour.Month) marques.Add(f.Date.Day);
            for (int c = 0; c < 7; c++)
                s.Ecrire(Initiales[jourDe(c)], new RectF(z.G + c * pas, y, z.G + (c + 1) * pas, y + hEntete), Theme.WidgetLegendeGras, repos(c) ? Theme.Texte3 : Theme.Texte2, DirectWrite.ALIGNE_CENTRE);
            y += hEntete;
            for (int r = 0; r < grille.Count; r++)
                for (int c = 0; c < 7; c++)
                {
                    int j = grille[r][c];
                    if (j == 0) continue;
                    var cas = new RectF(z.G + c * pas, y + r * h, z.G + (c + 1) * pas, y + (r + 1) * h);
                    float cx = (cas.G + cas.D) / 2, cy = (cas.H + cas.B) / 2;
                    bool auj = j == jour.Day, ferie = marques.Contains(j), passe = j < jour.Day;
                    if (auj)
                    {
                        // Aujourd'hui, dans un anneau qui se remplit au fil de la journée.
                        float rd = Math.Min(pas, h) / 2f - (grand ? 4 : 2.5f), ra = rd + (grand ? 3 : 2.2f);
                        s.P.Disque(cx, cy, rd, Theme.Rouge);
                        s.P.Arc(cx, cy, ra, grand ? 1.6f : 1.2f, 0, 1, Theme.Texte.Opacite(.12f), Theme.Texte.Opacite(.12f));
                        float part = PartDuJour(DateTime.Now);
                        if (part > 0) s.P.Arc(cx, cy, ra, grand ? 1.6f : 1.2f, 0, part, Theme.Orange, Theme.Rouge);
                    }
                    var couleur = auj ? Theme.Texte : ferie ? Theme.Rouge : repos(c) || passe ? Theme.Texte3 : Theme.Texte;
                    s.Ecrire(j.ToString(), cas, auj ? (grand ? Theme.WidgetGras : Theme.WidgetLegendeGras) : chiffres, couleur, DirectWrite.ALIGNE_CENTRE);
                    if (ferie && !auj && grand) s.P.Disque(cx, cas.B - 4, 2, Theme.Rouge);
                }
            if (!grand || Calendrier.Prochain(pays ?? "", jour, propres).Nom == null) return;
            // Fériés à venir, au pied de la grande taille.
            float yb = z.B - 44;
            s.P.Segment(z.G, yb - 6, z.D, yb - 6, 1, Theme.WidgetPiste);
            int n = 0;
            for (int an = jour.Year; an <= jour.Year + 1 && n < 2; an++)
                foreach (var f in Calendrier.Feries(pays ?? "", an, propres))
                {
                    if (f.Date < jour || n >= 2) continue;
                    float yl = yb + n * 22;
                    s.P.RemplirArrondi(new RectF(z.G, yl + 2, z.G + 3, yl + 18), 1.5f, Theme.Rouge);
                    s.Texte(f.Nom, z.G + 12, yl + 1, z.D - z.G - 120, Theme.WidgetGras, Theme.Texte);
                    s.Texte(f.Date.ToString("ddd d MMM", Langue.Culture) + " · " + Calendrier.Dans(f.Date, jour), z.G, yl + 1, z.D - z.G, Theme.WidgetLegende, Theme.Texte2, DirectWrite.ALIGNE_FIN);
                    n++;
                }
        }
    }
}
