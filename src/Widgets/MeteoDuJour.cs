using System;
using System.Collections.Generic;
using Design.Interface;
using Design.Natif;

namespace Design.Widgets
{
    // Météo du lieu, par Open-Meteo. Le fond prend la couleur du ciel. Relue toutes les 30 minutes ; hors
    // ligne, la dernière prévision reste, avec son heure.
    public sealed class MeteoDuJour : Widget
    {
        Prevision p;
        DateTime lue = DateTime.MinValue;
        bool lieuConnu = true, essayee;

        public override string Cle { get { return "meteo"; } }
        public override string Nom { get { return Langue.T("Météo", "Weather"); } }
        public override Format[] Formats { get { return new[] { Format.Moyen, Format.Petit, Format.Grand }; } }
        public override bool Lent { get { return true; } }
        public override TimeSpan Rythme { get { return TimeSpan.FromMinutes(30); } }
        public override Action Ouvrir { get { return delegate { Applications.Lancer("msnweather:"); }; } }

        public override void Relire(DateTime t)
        {
            double la, lo;
            if (!Lieu.Lire(out la, out lo)) { lock (this) { lieuConnu = false; essayee = true; } return; }
            var n = Meteo.Lire(la, lo);
            lock (this) { lieuConnu = true; essayee = true; if (n != null) { p = n; lue = t; } }
        }

        static string Degres(double t) { return Math.Round(t).ToString("0", Langue.Culture) + "°"; }

        // Risque de pluie : une nappe au pied de la courbe. Des barres pleines cachaient la température dès qu'il pleuvait
        // toute la journée.
        static void Averse(Scene s, Prevision x, RectF c, int n)
        {
            var v = new float[n]; float max = 0;
            for (int i = 0; i < n; i++) { v[i] = i < x.PluiesHeures.Count ? Math.Max(0, x.PluiesHeures[i]) / 100f : 0; max = Math.Max(max, v[i]); }
            if (max < .1f) return;
            var z = new RectF(c.G, c.B - (c.B - c.H) * .42f, c.D, c.B);
            float[] xs, ys;
            Scene.Lisser(z, v, out xs, out ys);
            s.P.Aire(xs, ys, z.B, z.H, Theme.Cyan.Opacite(.62f), z.B, Theme.Cyan.Opacite(.16f));
        }

        // La question qu'on se pose devant la météo : quand la pluie commence, ou finit. Nul si aucune n'approche.
        const int PLUIE = 50, ECLAIRCIE = 30;
        public static string Annonce(bool pleut, IList<KeyValuePair<DateTime, double>> heures, IList<int> pluies, int voulues)
        {
            for (int i = 1; i < heures.Count && i < pluies.Count && i <= voulues; i++)
            {
                if (pleut ? pluies[i] >= ECLAIRCIE : pluies[i] < PLUIE) continue;
                string h = Langue.Heure(heures[i].Key.Hour);
                return pleut ? Langue.T("Pluie jusqu’à ", "Rain until ") + h : Langue.T("Pluie vers ", "Rain around ") + h;
            }
            return null;
        }

        static string Phrase(Prevision x)
        {
            int i = Meteo.Icone(x.Code, x.Jour);
            return (i == 7 ? null : Annonce(i == 6 || i == 8, x.Heures, x.PluiesHeures, 12)) ?? Meteo.Libelle(x.Code);
        }

        // Frise : une icône seulement quand le temps change, le risque de pluie en nappe, la
        // température en courbe avec ses deux extrêmes chiffrés, une heure sur trois.
        void Frise(Scene s, Prevision x, RectF z, int voulues)
        {
            int n = Math.Min(voulues, x.Heures.Count);
            if (n < 2) return;
            var t = new double[n]; var icones = new int[n];
            for (int i = 0; i < n; i++) { t[i] = x.Heures[i].Value; icones[i] = Meteo.Icone(x.CodesHeures[i], x.JoursHeures[i]); }
            double bas, haut; Echelle(t, out bas, out haut);
            const float tete = 20;
            var c = ZoneCourbe(z);
            float pas = (c.D - c.G) / (n - 1), hc = c.B - c.H;
            Averse(s, x, c, n);
            var v = new float[n];
            for (int i = 0; i < n; i++) v[i] = (float)((t[i] - bas) / (haut - bas));
            float[] xs, ys;
            Scene.Lisser(c, v, out xs, out ys);
            Couleur teinte = Teinte(x.Temperature);
            s.P.Aire(xs, ys, c.B, c.H, teinte.Opacite(.34f), c.B, teinte.Opacite(0));
            s.P.Trace(xs, ys, 1.6f, Theme.Texte.Opacite(.92f));
            s.P.Segment(c.G, c.B + .5f, c.D, c.B + .5f, 1, Theme.Texte.Opacite(.14f));
            int imax = 0, imin = 0;
            for (int i = 1; i < n; i++) { if (t[i] > t[imax]) imax = i; if (t[i] < t[imin]) imin = i; }
            Repere(s, c, pas, v, imax, Degres(t[imax]), true);
            if (Math.Round(t[imin]) != Math.Round(t[imax])) Repere(s, c, pas, v, imin, Degres(t[imin]), false);
            foreach (int i in Changements(icones)) Pictos.Meteo(s.P, icones[i], Math.Max(c.G + 8, Math.Min(c.D - 8, c.G + i * pas)), z.H + tete / 2 - 2, s.Grand ? 16 : 14);
            for (int i = 0; i < n; i++)
            {
                if (x.Heures[i].Key.Hour % 3 != 0) continue;
                float cx = c.G + i * pas;
                if (cx - c.G < 12 || c.D - cx < 12) continue;
                s.Ecrire(Langue.Heure(x.Heures[i].Key.Hour), ZoneHeure(z, cx), Theme.WidgetLegende, Theme.Texte2, DirectWrite.ALIGNE_CENTRE);
            }
        }

        // Place les chiffres à l'extérieur de la courbe, bords compris : icônes et maximum en haut, minimum
        // et heures en bas.
        internal static RectF ZoneCourbe(RectF z)
        {
            return new RectF(z.G + 2, z.H + 20 + 18, z.D - 2, z.B - 16 - 18);
        }

        internal static RectF ZoneHeure(RectF z, float x)
        {
            return new RectF(x - 20, z.B - 14, x + 20, z.B);
        }

        static void Repere(Scene s, RectF c, float pas, float[] v, int i, string texte, bool dessus)
        {
            float x = c.G + i * pas, y = c.B - (c.B - c.H) * v[i];
            s.P.Disque(x, y, 2.6f, Theme.Texte);
            float l = 34, g = Math.Max(c.G - 2, Math.Min(c.D + 2 - l, x - l / 2));
            var r = dessus ? new RectF(g, y - 18, g + l, y - 4) : new RectF(g, y + 3, g + l, y + 17);
            s.Ecrire(texte, r, Theme.WidgetLegendeGras, Theme.Texte, DirectWrite.ALIGNE_CENTRE);
        }

        // Indices où l'icône change ; le premier toujours.
        public static List<int> Changements(int[] icones)
        {
            var l = new List<int>();
            for (int i = 0; i < icones.Length; i++) if (i == 0 || icones[i] != icones[i - 1]) l.Add(i);
            return l;
        }

        // Au moins 4 degrés d'écart, centrés sur les valeurs, pour qu'un degré ne dessine pas une falaise.
        public static void Echelle(double[] t, out double bas, out double haut)
        {
            bas = double.MaxValue; haut = double.MinValue;
            foreach (var v in t) { bas = Math.Min(bas, v); haut = Math.Max(haut, v); }
            double manque = 4 - (haut - bas);
            if (manque > 0) { bas -= manque / 2; haut += manque / 2; }
        }

        // Teinte selon la température : bleu, menthe, orange.
        public static Couleur Teinte(double t)
        {
            if (t <= 5) return Theme.Cyan;
            if (t <= 15) return Couleur.Entre(Theme.Cyan, Theme.Menthe, (float)((t - 5) / 10));
            if (t <= 25) return Couleur.Entre(Theme.Menthe, Theme.Jaune, (float)((t - 15) / 10));
            return Couleur.Entre(Theme.Jaune, Theme.Orange, (float)Math.Min(1, (t - 25) / 8));
        }

        public override void Peindre(Scene s)
        {
            Prevision x; DateTime quand; bool connu, fait;
            lock (this) { x = p; quand = lue; connu = lieuConnu; fait = essayee; }
            if (x == null)
            {
                s.Fond(new Couleur(0x2D, 0x4F, 0x7C, .85f), new Couleur(0x4E, 0x6F, 0x98, .85f), 0);
                if (!fait) { s.Squelette(new RectF(s.G, s.H, s.G + 70, s.H + 14)); s.Squelette(new RectF(s.G, s.H + 26, s.G + 64, s.H + 66)); s.Squelette(new RectF(s.G, s.B - 14, s.G + 110, s.B)); return; }
                s.Texte(Langue.T("Météo", "Weather"), s.G, s.H, s.L, Theme.WidgetTitre, Theme.Texte);
                s.Texte(!connu ? Langue.T("Position de Windows coupée", "Windows location is off") : Langue.T("Service injoignable", "Service unreachable"), s.G, s.H + 22, s.L, Theme.WidgetLegende, Theme.Texte2);
                return;
            }
            int icone = Meteo.Icone(x.Code, x.Jour);
            Couleur haut, bas;
            Pictos.Ciel(icone, x.Jour, out haut, out bas);
            s.Fond(haut, bas, 0);
            if (!s.Animer(Pictos.Vie(icone, x.Jour), Pictos.TeinteVie(icone)) && !x.Jour && icone <= 3) Pictos.Etoiles(s.P, new RectF(s.Cadre.G, s.Cadre.H, s.Cadre.D, s.Cadre.H + 90), s.Petit ? 14 : 26, 7);
            if (x.Jour && icone <= 2) s.Halo(.92f, 0, .55f, .55f, Theme.Soleil.Opacite(.28f));

            // Lieu, source (exigée par la licence CC BY 4.0), température, temps et extrêmes. En petit, la
            // source seule tient à côté de l'icône.
            string lieu = Langue.T("Ma position", "My location");
            if ((DateTime.Now - quand).TotalHours >= 2) lieu += " · " + Langue.HeureMinute(quand);
            string extremes = Langue.T("Max. ", "High ") + Degres(x.Max) + Langue.T("  Min. ", "  Low ") + Degres(x.Min);
            if (s.Petit)
            {
                // Icône en haut à droite, le temps et les extrêmes en bas.
                s.Texte(Meteo.Source, s.G, s.H - 1, s.L - 30, Theme.WidgetLegendeGras, Theme.Texte2);
                s.Ecrire(Degres(x.Temperature), new RectF(s.G - 3, s.H + 10, s.G + 130, s.H + 70), Theme.WidgetHeros, Theme.Texte);
                Pictos.Meteo(s.P, icone, s.D - 12, s.H + 10, 24);
                s.Texte(Phrase(x), s.G, s.B - 33, s.L, Theme.WidgetLegendeGras, Theme.Texte);
                s.Texte(extremes, s.G, s.B - 16, s.L, Theme.WidgetLegende, Theme.Texte);
                return;
            }
            if (!s.Grand)
            {
                // Moyen : le temps présent à gauche, douze heures à droite.
                const float COL = 104;
                s.Texte(lieu, s.G, s.H - 2, COL, Theme.WidgetTitre, Theme.Texte);
                s.Ecrire(Degres(x.Temperature), new RectF(s.G - 3, s.H + 12, s.G + COL, s.H + 70), Theme.WidgetHeros, Theme.Texte);
                string phrase = Phrase(x);
                s.Texte(phrase, s.G, s.H + 70, COL + 6, Scene.Largeur(phrase, Theme.WidgetGras) <= COL + 6 ? Theme.WidgetGras : Theme.WidgetLegendeGras, Theme.Texte);
                if (Scene.Largeur(extremes, Theme.WidgetLegende) > COL) extremes = "\u2191 " + Degres(x.Max) + "  \u2193 " + Degres(x.Min);
                s.Texte(extremes, s.G, s.H + 87, COL, Theme.WidgetLegende, Theme.Texte);
                s.Texte(Meteo.Source, s.G, s.B - 14, COL, Theme.WidgetLegende, Theme.Texte3);
                Frise(s, x, new RectF(s.G + COL + 10, s.H - 2, s.D, s.B), 12);
                return;
            }
            s.Texte(lieu, s.G, s.H - 2, s.L / 2, Theme.WidgetTitre, Theme.Texte);
            float xs = s.G + Scene.Largeur(lieu, Theme.WidgetTitre) + 8;
            s.Texte(Meteo.Source, xs, s.H - 1, s.D - 40 - xs, Theme.WidgetLegende, Theme.Texte3);
            s.Ecrire(Degres(x.Temperature), new RectF(s.G - 3, s.H + 10, s.G + 130, s.H + 70), Theme.WidgetHeros, Theme.Texte);
            Pictos.Meteo(s.P, icone, s.D - 15, s.H + 12, 30);
            s.Texte(Phrase(x), s.G + 140, s.H + 34, s.L - 140, Theme.WidgetLegendeGras, Theme.Texte, DirectWrite.ALIGNE_FIN);
            s.Texte(extremes, s.G + 120, s.H + 50, s.L - 120, Theme.WidgetLegende, Theme.Texte, DirectWrite.ALIGNE_FIN);

            // Grand : vingt-quatre heures, puis cinq jours.
            float yh = s.H + 68, yf = yh + 102;
            Frise(s, x, new RectF(s.G, yh, s.D, yf), 24);

            // Cinq jours, sur l'échelle de températures de la semaine.
            float yj = yf + 8;
            s.P.Segment(s.G, yj, s.D, yj, 1, Theme.Texte.Opacite(.18f));
            double bas0 = double.MaxValue, haut0 = double.MinValue;
            foreach (var j in x.Jours) { bas0 = Math.Min(bas0, j.Min); haut0 = Math.Max(haut0, j.Max); }
            float ligne = (s.B - yj - 4) / 5f;
            for (int k = 1; k < x.Jours.Count && k <= 5; k++)
            {
                var j = x.Jours[k];
                float y = yj + 4 + (k - 1) * ligne, cy = y + ligne / 2;
                string nom = k == 1 ? Langue.T("Demain", "Tomorrow") : j.Date.ToString("dddd", Langue.Culture);
                s.Ecrire(char.ToUpper(nom[0]) + nom.Substring(1), new RectF(s.G, y, s.G + 84, y + ligne), Theme.WidgetGras, Theme.Texte);
                Pictos.Meteo(s.P, Meteo.Icone(j.Code, true), s.G + 100, cy, 20);
                s.Ecrire(Degres(j.Min), new RectF(s.G + 112, y, s.G + 150, y + ligne), Theme.WidgetGras, Theme.Texte2, DirectWrite.ALIGNE_FIN);
                s.Ecrire(Degres(j.Max), new RectF(s.D - 36, y, s.D, y + ligne), Theme.WidgetGras, Theme.Texte, DirectWrite.ALIGNE_FIN);
                var piste = new RectF(s.G + 160, cy - 2.5f, s.D - 44, cy + 2.5f);
                s.Capsule(piste, Theme.WidgetPisteSombre);
                float e = (float)Math.Max(1, haut0 - bas0), a = piste.G + (piste.D - piste.G) * (float)((j.Min - bas0) / e), b = piste.G + (piste.D - piste.G) * (float)((j.Max - bas0) / e);
                s.P.ArrondiDegrade(new RectF(a, piste.H, Math.Max(b, a + 5), piste.B), 2.5f, piste.G, 0, piste.D, 0,
                    new[] { Theme.Menthe, Theme.Jaune, Theme.Orange }, new[] { 0f, .55f, 1f });
            }
        }
    }
}
