using System;
using System.Collections.Generic;
using Design.Interface;
using Design.Natif;

namespace Design.Widgets
{
    // Rendez-vous du jour, lus dans Outlook classique quand il est ouvert. Relus toutes les 5 minutes.
    public sealed class Agenda : Widget
    {
        const int MAX = 7;
        internal List<Outlook.RendezVous> rdv;
        internal bool lu;

        public override string Cle { get { return "agenda"; } }
        public override string Nom { get { return Langue.T("Agenda", "Schedule"); } }
        public override Format[] Formats { get { return new[] { Format.Moyen, Format.Grand }; } }
        public override bool Lent { get { return true; } }
        public override bool SuitLHeure { get { return true; } }
        public override TimeSpan Rythme { get { return TimeSpan.FromMinutes(5); } }
        public override Action Ouvrir { get { return delegate { Applications.Lancer("outlook.exe"); }; } }

        public override void Relire(DateTime t) { var r = Outlook.Jour(t, MAX); lock (this) { rdv = r; lu = true; } }

        public override void Peindre(Scene s)
        {
            List<Outlook.RendezVous> r; bool l0;
            lock (this) { r = rdv; l0 = lu; }
            var maintenant = DateTime.Now;
            s.Halo(0, 0, .6f, .9f, Theme.Rouge.Opacite(.10f));

            // La journée et ce qu'il en reste. La date est déjà dans le Calendrier.
            int restants = r == null ? 0 : r.FindAll(x => x.Fin >= maintenant).Count;
            string etat = r == null ? null : restants == 0 ? Langue.T("Rien à venir", "Nothing left") : restants + Langue.T(" à venir", " left");   // fermé : signalé plus bas
            s.Texte(Langue.T("AUJOURD’HUI", "TODAY"), s.G, s.H - 2, s.L / 2, Theme.WidgetLegendeGras, Theme.Rouge);
            if (etat != null) s.Texte(etat, s.G, s.H - 2, s.L, Theme.WidgetLegende, Theme.Texte2, DirectWrite.ALIGNE_FIN);

            if (s.Grand)
            {
                // Le prochain rendez-vous sert de titre.
                var p = r == null ? null : r.Find(x => !x.JourneeEntiere && x.Fin >= maintenant);
                string titre = p != null ? (p.Sujet.Length > 0 ? p.Sujet : Langue.T("Sans objet", "No subject")) : r == null ? Langue.T("Votre journée", "Your day") : Langue.T("Journée libre", "Free day");
                s.Texte(titre, s.G, s.H + 14, s.L, Theme.WidgetMoyen, Theme.Texte);
                if (p != null)
                    s.Texte(p.Debut <= maintenant ? Langue.T("En cours · jusqu’à ", "Now · until ") + Langue.HeureMinute(p.Fin) : Langue.HeureMinute(p.Debut) + Langue.T(" · dans ", " · in ") + Veille.Duree(p.Debut - maintenant),
                        s.G, s.H + 40, s.L, Theme.WidgetLegende, Theme.Texte2);
                Journee(s, new RectF(s.G, s.H + 66, s.D, s.B), r, l0);
                return;
            }
            Rail(s, new RectF(s.G, s.H + 16, s.D, s.B + 2), r, l0);
        }

        // Heures montrées : de 7 h à 21 h, élargies si un rendez-vous dépasse, sans sortir de la journée.
        public static void Fenetre(List<Outlook.RendezVous> r, DateTime jour, out int debut, out int fin)
        {
            debut = 7; fin = 21;
            if (r == null) return;
            foreach (var e in r)
            {
                if (e.JourneeEntiere) continue;
                double d = (e.Debut - jour).TotalHours, f = (e.Fin - jour).TotalHours;
                debut = Math.Min(debut, (int)Math.Floor(Math.Max(0, d)));
                fin = Math.Max(fin, (int)Math.Ceiling(Math.Min(24, f)));
            }
        }

        // Moyen : la frise de la journée avec ses rendez-vous, puis les deux prochains. Si Outlook est fermé,
        // la frise reste et une ligne invite à l'ouvrir.
        void Rail(Scene s, RectF z, List<Outlook.RendezVous> r, bool lu)
        {
            var maintenant = DateTime.Now;
            int debut, fin;
            Fenetre(r, DateTime.Today, out debut, out fin);
            float g = z.G, d = z.D, yr = z.H + 22, hr = 12;
            Func<DateTime, float> X = delegate(DateTime t)
            {
                double h = (t - DateTime.Today).TotalHours;
                return g + (d - g) * (float)Scene.Borne((float)((h - debut) / (fin - debut)));
            };
            float marge = Langue.Anglais ? 46 : 26;   // « 20:00 » est plus large que « 20 h »
            for (int h = debut; h <= fin; h++)
            {
                if (h % 4 != 0 && h != debut && h != fin) continue;
                float x = X(DateTime.Today.AddHours(h));
                int al = h == debut ? DirectWrite.ALIGNE_DEBUT : h == fin ? DirectWrite.ALIGNE_FIN : DirectWrite.ALIGNE_CENTRE;
                var boite = h == debut ? new RectF(x, z.H + 2, x + 40, z.H + 16) : h == fin ? new RectF(x - 40, z.H + 2, x, z.H + 16) : new RectF(x - 20, z.H + 2, x + 20, z.H + 16);
                if (h != debut && h != fin && (x - g < marge || d - x < marge)) continue;
                s.Ecrire(Langue.Heure(h % 24), boite, Theme.WidgetLegende, Theme.Texte3, al);
            }
            var rail = new RectF(g, yr, d, yr + hr);
            s.Capsule(rail, Theme.Texte.Opacite(.08f));
            float xn = X(maintenant);
            if (xn > g) s.P.ArrondiDegrade(new RectF(g, yr, Math.Max(g + hr, xn), yr + hr), hr / 2, g, 0, xn, 0, new[] { Theme.Rouge.Opacite(.10f), Theme.Rouge.Opacite(.32f) }, new[] { 0f, 1f });
            if (r != null)
                foreach (var e in r)
                {
                    if (e.JourneeEntiere) continue;
                    float x0 = X(e.Debut), x1 = Math.Max(X(e.Fin), x0 + 4);
                    var c = Scene.CouleurDe(e.Sujet);
                    s.P.RemplirArrondi(new RectF(x0, yr + 2, x1, yr + hr - 2), 3, e.Fin < maintenant ? c.Opacite(.45f) : c);
                }
            if (xn >= g && xn <= d)
            {
                s.P.Remplir(new RectF(xn - .75f, yr - 4, xn + .75f, yr + hr + 4), Theme.Rouge);
                s.P.Disque(xn, yr - 4, 3, Theme.Rouge);
            }

            var liste = new RectF(g, yr + hr + 12, d, z.B);
            if (!lu) { s.Squelette(new RectF(liste.G, liste.H + 4, liste.D - 30, liste.H + 16)); s.Squelette(new RectF(liste.G, liste.H + 30, liste.D - 60, liste.H + 42)); return; }
            if (r == null)
            {
                s.Texte(Langue.T("Outlook est fermé", "Outlook is closed"), liste.G, liste.H + 4, liste.D - liste.G, Theme.WidgetGras, Theme.Texte);
                s.Texte(Langue.T("Les rendez-vous du jour s'y lisent", "Today's appointments come from it"), liste.G, liste.H + 21, liste.D - liste.G, Theme.WidgetLegende, Theme.Texte2);
                float lb = Scene.LargeurBouton(Langue.T("Ouvrir Outlook", "Open Outlook"), Theme.WidgetLegendeGras);
                s.Bouton("vide", new RectF(liste.G, liste.B - 26, liste.G + lb, liste.B), Langue.T("Ouvrir Outlook", "Open Outlook"), Ouvrir, Theme.Rouge.Opacite(.24f), Theme.Rouge.Opacite(.38f), Theme.Texte, Theme.WidgetLegendeGras);
                return;
            }
            var avenir = r.FindAll(x => !x.JourneeEntiere && x.Fin >= maintenant);
            if (avenir.Count == 0)
            {
                s.Texte(r.Count == 0 ? Langue.T("Journée libre", "Free day") : Langue.T("Plus rien aujourd'hui", "Nothing more today"), liste.G, liste.H + 4, liste.D - liste.G, Theme.WidgetGras, Theme.Texte);
                s.Texte(Langue.T("Aucun rendez-vous à venir", "No upcoming appointments"), liste.G, liste.H + 21, liste.D - liste.G, Theme.WidgetLegende, Theme.Texte2);
                return;
            }
            float y = liste.H + 2;
            for (int i = 0; i < avenir.Count && y + 34 <= liste.B + 4; i++, y += 38)
            {
                var e = avenir[i];
                var c = Scene.CouleurDe(e.Sujet);
                bool encours = e.Debut <= maintenant;
                s.P.RemplirArrondi(new RectF(g, y + 2, g + 3.5f, y + 32), 1.75f, c);
                s.Texte(e.Sujet.Length > 0 ? e.Sujet : Langue.T("Sans objet", "No subject"), g + 11, y, d - g - 11, Theme.WidgetGras, Theme.Texte);
                string quand = encours ? Langue.T("En cours · jusqu'à ", "Now · until ") + Langue.HeureMinute(e.Fin) : Langue.HeureMinute(e.Debut) + " – " + Langue.HeureMinute(e.Fin);
                if (e.Lieu.Length > 0) quand += " · " + e.Lieu;
                s.Texte(quand, g + 11, y + 17, d - g - 11, Theme.WidgetLegende, encours ? Theme.Rouge : Theme.Texte2);
            }
        }

        const int HEURES = 7;

        // Grand : le mois et ce qui reste à venir, les rendez-vous d'une journée entière, puis sept heures à
        // partir de l'heure passée, avec une ligne rouge sur l'instant présent.
        void Journee(Scene s, RectF z, List<Outlook.RendezVous> r, bool lu)
        {
            var maintenant = DateTime.Now;
            float y0 = z.H, bas = z.B - (r == null && lu ? 34 : 0);
            if (r != null)
            {
                float x = z.G;
                foreach (var e in r)
                {
                    if (!e.JourneeEntiere) continue;
                    var c = Scene.CouleurDe(e.Sujet);
                    float l = Math.Min(z.D - x, Scene.Largeur(e.Sujet, Theme.WidgetLegendeGras) + 22);
                    if (l < 40) break;
                    s.P.RemplirArrondi(new RectF(x, y0, x + l, y0 + 20), 6, c.Opacite(.28f));
                    s.P.Disque(x + 8, y0 + 10, 3, c);
                    s.Ecrire(e.Sujet, new RectF(x + 15, y0, x + l - 6, y0 + 20), Theme.WidgetLegendeGras, Theme.Texte);
                    x += l + 6;
                }
                if (x > z.G) y0 += 26;
            }
            int debut = Math.Max(0, Math.Min(maintenant.Hour - 1, 24 - HEURES));
            float pas = (bas - y0 - 6) / HEURES, gx = z.G + 36;
            Func<DateTime, float> Y = delegate(DateTime t) { return y0 + 6 + (float)((t - DateTime.Today.AddHours(debut)).TotalHours) * pas; };
            for (int h = 0; h <= HEURES; h++)
            {
                float y = y0 + 6 + h * pas;
                s.Ecrire(Langue.Heure((debut + h) % 24), new RectF(z.G, y - 8, gx - 6, y + 8), Theme.WidgetLegende, Theme.Texte3, DirectWrite.ALIGNE_FIN);
                s.P.Remplir(new RectF(gx, (float)Math.Round(y), z.D, (float)Math.Round(y) + 1), Theme.Texte.Opacite(.08f));
            }
            // L'heure passe sous les rendez-vous : elle ne raye pas leur titre.
            float yn = Y(maintenant);
            bool heureVisible = yn >= y0 && yn <= bas;
            if (heureVisible) s.P.Remplir(new RectF(gx, yn - .75f, z.D, yn + .75f), Theme.Rouge);
            if (!lu) { s.Squelette(new RectF(gx + 6, Y(DateTime.Today.AddHours(debut + 1.2)), z.D - 40, Y(DateTime.Today.AddHours(debut + 2.1)))); s.Squelette(new RectF(gx + 6, Y(DateTime.Today.AddHours(debut + 3.5)), z.D - 80, Y(DateTime.Today.AddHours(debut + 4.2)))); }
            if (r != null)
            {
                var fin = DateTime.Today.AddHours(debut + HEURES);
                foreach (var e in r)
                {
                    if (e.JourneeEntiere || e.Fin <= DateTime.Today.AddHours(debut) || e.Debut >= fin) continue;
                    var c = Scene.CouleurDe(e.Sujet);
                    bool passe = e.Fin < maintenant;
                    float h0 = Math.Max(y0 + 6, Y(e.Debut)), h1 = Math.Min(bas, Math.Max(Y(e.Fin), h0 + 18));
                    var bloc = new RectF(gx + 4, h0 + 1, z.D, h1 - 1);
                    s.P.RemplirArrondi(bloc, 6, c.Opacite(passe ? .14f : .30f));
                    s.P.RemplirArrondi(new RectF(bloc.G, bloc.H, bloc.G + 3, bloc.B), 1.5f, passe ? c.Opacite(.5f) : c);
                    var texte = passe ? Theme.Texte3 : Theme.Texte;
                    s.Ecrire(e.Sujet.Length > 0 ? e.Sujet : Langue.T("Sans objet", "No subject"), new RectF(bloc.G + 9, bloc.H + 1, bloc.D - 6, bloc.H + 17), Theme.WidgetLegendeGras, texte);
                    if (bloc.B - bloc.H >= 32) s.Ecrire(Langue.HeureMinute(e.Debut) + " – " + Langue.HeureMinute(e.Fin) + (e.Lieu.Length > 0 ? " · " + e.Lieu : ""), new RectF(bloc.G + 9, bloc.H + 16, bloc.D - 6, bloc.H + 31), Theme.WidgetLegende, passe ? Theme.Texte3 : Theme.Texte2);
                }
                if (r.Count == 0) s.Ecrire(Langue.T("Journée libre", "Free day"), new RectF(gx, Y(DateTime.Today.AddHours(debut + HEURES / 2)) - 8, z.D, Y(DateTime.Today.AddHours(debut + HEURES / 2)) + 8), Theme.WidgetLegende, Theme.Texte3, DirectWrite.ALIGNE_CENTRE);
            }
            if (heureVisible) s.P.Disque(gx, yn, 4, Theme.Rouge);
            if (r == null && lu) s.Invitation(z, "\uE787", Theme.Rouge, Langue.T("Outlook est fermé", "Outlook is closed"), Langue.T("Ouvrir Outlook", "Open Outlook"), Ouvrir);
        }
    }
}
