using System;
using System.Collections.Generic;
using Design.Capsule;
using Design.Interface;
using Design.Natif;

namespace Design.Widgets
{
    // Lecture en cours : pochette, titre, artiste et commandes, pour la session que suit l'île.
    public sealed class LectureEnCours : Widget
    {
        readonly Ile ile;
        internal EtatMedia m = EtatMedia.Aucun;

        public LectureEnCours(Ile ile) { this.ile = ile; }

        public override string Cle { get { return "lecture"; } }
        public override string Nom { get { return Langue.T("Lecture en cours", "Now playing"); } }
        public override Format[] Formats { get { return new[] { Format.Moyen, Format.Petit }; } }
        // L'avancée affichée compte les secondes.
        public override TimeSpan Rythme { get { return m.Present && m.EnLecture && m.Duree > TimeSpan.Zero ? TimeSpan.FromSeconds(1) : TimeSpan.Zero; } }
        public override Action Ouvrir { get { return delegate { if (m.Present && !string.IsNullOrEmpty(m.Source)) Fenetres.MontrerOuLancer(m.Source); }; } }

        // Sans île, dans la planche des widgets : rien en lecture.
        public override void Demarrer() { if (ile != null) ile.MediaVue += Change; }
        public override void Arreter() { if (ile != null) ile.MediaVue -= Change; }
        public override void Relire(DateTime t) { m = ile == null ? EtatMedia.Aucun : ile.MediaEtat ?? EtatMedia.Aucun; }

        // Pochette arrondie et couleur dominante, gardées tant que la pochette ne change pas.
        ImagePixels pochette, arrondie; int taille; Couleur dominante;

        ImagePixels Arrondie(ImagePixels p, int t)
        {
            if (p != pochette || t != taille)
            {
                pochette = p; taille = t;
                var r = p.Largeur == p.Hauteur ? p.Reduite(t) : p;
                arrondie = r.Arrondie(10);
                var d = Palette.Dominantes(p.Reduite(Math.Min(32, p.Largeur)).Pixels, 3);
                dominante = d.Count > 0 ? d[0] : Theme.Gris;
            }
            return arrondie;
        }

        // Le fond prend la couleur de la pochette, assombrie.
        public override void Peindre(Scene s)
        {
            var e = m;
            if (!e.Present)
            {
                // Au repos : un disque à la place de la pochette, et une consigne.
                s.Fond(new Couleur(0xFF, 0x2D, 0x55, .26f), new Couleur(0x30, 0x0A, 0x18, .55f), 30);
                float cote0 = s.Petit ? 58 : s.B - s.H, rd = cote0 / 2;
                float dx = s.G + rd, dy = s.H + rd;
                s.P.Halo(dx, dy + 5, rd * 1.15f, rd * 1.15f, new Couleur(0, 0, 0, .30f));
                s.P.Disque(dx, dy, rd, new Couleur(0x0C, 0x0A, 0x0E, .92f));
                for (float k = .42f; k < .96f; k += .09f) s.P.Arc(dx, dy, rd * k, 1, 0, 1, Theme.Texte.Opacite(.05f), Theme.Texte.Opacite(.05f));
                s.P.Arc(dx, dy, rd * .78f, 2, .08f, .16f, Theme.Texte.Opacite(.16f), Theme.Texte.Opacite(0));   // reflet
                s.P.Disque(dx, dy, rd * .3f, Theme.Rose.Opacite(.75f));
                s.P.Disque(dx, dy, Math.Max(1.5f, rd * .045f), Theme.Texte.Opacite(.8f));
                float g0 = s.Petit ? s.G : s.G + cote0 + 14;
                if (!s.Petit)
                {
                    s.Squelette(new RectF(g0, s.H + 4, g0 + (s.D - g0) * .7f, s.H + 14), Theme.Rose, .22f);
                    s.Squelette(new RectF(g0, s.H + 22, g0 + (s.D - g0) * .45f, s.H + 30), Theme.Rose, .14f);
                }
                s.Consigne(new RectF(g0, s.Petit ? s.H + cote0 + 6 : s.H + 40, s.D, s.B), Theme.Rose, Langue.T("Rien en lecture", "Nothing playing"), Langue.T("Musique et vidéos", "Music and videos"), null, null);
                return;
            }
            int cote = s.Petit ? 58 : (int)(s.B - s.H);
            ImagePixels im = e.Pochette == null ? null : Arrondie(e.Pochette, cote);
            var c = e.Pochette == null ? Theme.Rose : dominante;
            s.Fond(Scene.Nuance(c, -.35f).Opacite(.94f), Scene.Nuance(c, -.75f).Opacite(.94f), 20);
            s.Halo(.2f, .2f, .7f, .8f, c.Opacite(.30f));
            if (e.EnLecture) s.Animer(Ambiance.Ecoute, Scene.Nuance(c, .25f));
            var rp = new RectF(s.G, s.H, s.G + cote, s.H + cote);
            if (im != null) { s.P.Halo(rp.G + cote / 2f, rp.H + cote / 2f + 6, cote * .62f, cote * .62f, new Couleur(0, 0, 0, .35f)); s.P.Image(im, rp, 1); }
            else { s.P.RemplirArrondi(rp, 10, new Couleur(255, 255, 255, .12f)); s.Glyphe("\uEC4F", (rp.G + rp.D) / 2, (rp.H + rp.B) / 2, Theme.WidgetGlypheGrand, Theme.Texte2); }

            float g = s.Petit ? s.G : rp.D + 14, y = s.Petit ? rp.B + 6 : s.H;
            if (!s.Petit && !string.IsNullOrEmpty(e.Source)) y = s.Texte(Applications.Nom(e.Source).ToUpper(), g, y - 2, s.D - g, Theme.WidgetLegendeGras, Theme.Texte2) + 2;
            y = s.Texte(e.Titre.Length > 0 ? e.Titre : Langue.T("Sans titre", "Untitled"), g, y, s.D - g, Theme.WidgetGras, Theme.Texte);
            if (e.Artiste.Length > 0) s.Texte(e.Artiste, g, y, s.D - g, Theme.WidgetTexte, Theme.Texte2);

            // Avancée.
            if (!s.Petit && e.Duree.TotalSeconds > 0)
            {
                var pos = e.PositionA(DateTime.Now);
                float part = (float)(pos.TotalSeconds / e.Duree.TotalSeconds);
                var piste = new RectF(g, s.B - 46, s.D, s.B - 42);
                s.Barre(piste, part, new Couleur(255, 255, 255, .22f), Theme.Texte, Theme.Texte);
                s.Texte(Temps(pos), g, s.B - 40, 60, Theme.WidgetLegende, Theme.Texte3);
                s.Texte("-" + Temps(e.Duree - pos), s.D - 60, s.B - 40, 60, Theme.WidgetLegende, Theme.Texte3, DirectWrite.ALIGNE_FIN);
            }

            // Précédent, lecture ou pause, suivant. Sans île, dessinés mais inactifs.
            Action basculer = ile == null ? null : (Action)ile.MediaBasculer, precedent = ile == null ? null : (Action)ile.MediaPrecedent, suivant = ile == null ? null : (Action)ile.MediaSuivant;
            var fond = new Couleur(255, 255, 255, 0); var survol = new Couleur(255, 255, 255, .14f);
            float cy = s.B - 12, cx = s.Petit ? s.D - 14 : (g + s.D) / 2;
            if (s.Petit)
            {
                if (e.PeutBasculer) s.BoutonRond("lire", s.D - 16, s.H + 16, 16, e.EnLecture ? "\uE769" : "\uE768", basculer, new Couleur(255, 255, 255, .9f), Theme.Texte, Theme.CapsuleSombre, Theme.WidgetGlyphe);
                return;
            }
            if (e.PeutPrecedent) s.BoutonRond("prec", cx - 44, cy, 14, "\uE892", precedent, fond, survol, Theme.Texte, Theme.WidgetGlyphe);
            if (e.PeutBasculer) s.BoutonRond("lire", cx, cy, 16, e.EnLecture ? "\uE769" : "\uE768", basculer, new Couleur(255, 255, 255, .92f), Theme.Texte, Theme.CapsuleSombre, Theme.WidgetGlyphe);
            if (e.PeutSuivant) s.BoutonRond("suiv", cx + 44, cy, 14, "\uE893", suivant, fond, survol, Theme.Texte, Theme.WidgetGlyphe);
        }

        static string Temps(TimeSpan t)
        {
            if (t < TimeSpan.Zero) t = TimeSpan.Zero;
            return t.TotalHours >= 1 ? ((int)t.TotalHours) + ":" + t.Minutes.ToString("00") + ":" + t.Seconds.ToString("00") : ((int)t.TotalMinutes) + ":" + t.Seconds.ToString("00");
        }
    }
}
