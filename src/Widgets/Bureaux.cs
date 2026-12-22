using System;
using System.Collections.Generic;
using Design.Interface;
using Design.Natif;

namespace Design.Widgets
{
    // Bureaux virtuels. Un clic change de bureau. Relu toutes les 10 s.
    public sealed class Bureaux : Widget
    {
        List<BureauxVirtuels.Espace> espaces = new List<BureauxVirtuels.Espace>();
        int courant = -1;

        public override string Cle { get { return "bureaux"; } }
        public override string Nom { get { return Langue.T("Bureaux", "Desktops"); } }
        public override Format[] Formats { get { return new[] { Format.Petit, Format.Moyen }; } }
        public override bool Lent { get { return true; } }   // une vingtaine de millisecondes dans le registre
        public override TimeSpan Rythme { get { return TimeSpan.FromSeconds(10); } }
        public override Action Ouvrir { get { return delegate { Win32.Touches(global::Design.Barre.Raccourci.Touches("Win+Tab")); }; } }

        public override void Relire(DateTime t) { int c; espaces = BureauxVirtuels.Lire(out c); courant = c; }

        const float ECART = 8, LEGENDE = 17;

        // La grille qui donne les plus grandes miniatures : un bureau seul occupe la carte, huit y tiennent encore.
        public static int Colonnes(int n, float l, float h, out float cote)
        {
            int mieux = 1; cote = 0;
            for (int c = 1; c <= n; c++)
            {
                int r = (n + c - 1) / c;
                float a = Math.Min((l - (c - 1) * ECART) / c, ((h - (r - 1) * ECART) / r - LEGENDE) * 16 / 9);
                if (a > cote + .5f) { cote = a; mieux = c; }
            }
            return mieux;
        }

        // Chaque bureau en miniature, l'actuel éclairé, et une case pour en ouvrir un autre.
        public override void Peindre(Scene s)
        {
            var tous = espaces;
            s.Halo(.5f, 1, .9f, .8f, Theme.Accent.Opacite(.16f));
            s.Texte(Langue.T("Bureaux", "Desktops"), s.G, s.H - 2, s.L - 30, Theme.WidgetTitre, Theme.Texte);
            if (tous.Count > 0) s.Texte(tous.Count.ToString(), s.G, s.H - 2, s.L, Theme.WidgetTitre, Theme.Texte3, DirectWrite.ALIGNE_FIN);
            if (tous.Count == 0) return;   // avant le premier relevé
            float y0 = s.H + 22, cote;
            int n = tous.Count + 1, colonnes = Colonnes(n, s.L, s.B - y0, out cote);
            float h = cote * 9 / 16, large = colonnes * cote + (colonnes - 1) * ECART, x0 = s.G + (s.L - large) / 2;
            int rangees = (n + colonnes - 1) / colonnes;
            y0 += Math.Max(0, (s.B - y0 - rangees * (h + LEGENDE) - (rangees - 1) * ECART) / 2);
            for (int i = 0; i < n; i++)
            {
                int vers = i;
                float x = x0 + (i % colonnes) * (cote + ECART), y = y0 + (i / colonnes) * (h + LEGENDE + ECART);
                var r = new RectF(x, y, x + cote, y + h);
                bool nouveau = i == tous.Count, actuel = i == courant, sur = s.Survol("b" + i);
                Miniature(s, r, actuel, sur, nouveau);
                s.Ecrire(nouveau ? Langue.T("Nouveau", "New") : tous[i].Nom, new RectF(x - 4, r.B + 2, x + cote + 4, r.B + LEGENDE), Theme.WidgetLegende, actuel || sur ? Theme.Texte : Theme.Texte2, DirectWrite.ALIGNE_CENTRE);
                var z = new RectF(x, y, x + cote, r.B + LEGENDE);
                if (nouveau) s.Zone("b" + i, z, delegate { Win32.Touches(global::Design.Barre.Raccourci.Touches("Win+Ctrl+D")); Change(); });
                else if (!actuel) s.Zone("b" + i, z, delegate { BureauxVirtuels.Aller(courant, vers); courant = vers; Change(); });
            }
        }

        // Un écran réduit : sa barre en haut, son dock en bas.
        static void Miniature(Scene s, RectF r, bool actuel, bool sur, bool nouveau)
        {
            float l = r.D - r.G, rayon = Math.Min(8, l * .08f);
            if (nouveau)
            {
                s.P.RemplirArrondi(r, rayon, Theme.Texte.Opacite(sur ? .14f : .04f));
                s.P.ContourArrondi(r, rayon, Theme.Texte.Opacite(sur ? .45f : .20f), 1);
                s.Glyphe("\uE710", (r.G + r.D) / 2, (r.H + r.B) / 2, Theme.WidgetGlyphe, Theme.Texte.Opacite(sur ? 1 : .6f));
                return;
            }
            if (actuel) s.P.ArrondiDegrade(r, rayon, r.G, r.H, r.D, r.B, new[] { Scene.Nuance(Theme.Accent, .25f), Theme.Accent, Scene.Nuance(Theme.Accent, -.45f) }, new[] { 0f, .45f, 1f });
            else s.P.RemplirArrondi(r, rayon, Theme.Texte.Opacite(sur ? .22f : .10f));
            float force = actuel ? .8f : .35f, e = Math.Max(2, l * .025f);
            s.P.RemplirArrondi(new RectF(r.G + e * 1.5f, r.H + e * 1.5f, r.D - e * 1.5f, r.H + e * 2.5f), e / 2, Theme.Texte.Opacite(force * .5f));
            s.P.RemplirArrondi(new RectF(r.G + l * .30f, r.B - e * 3.2f, r.D - l * .30f, r.B - e * 1.4f), e * .9f, Theme.Texte.Opacite(force));
        }
    }
}
