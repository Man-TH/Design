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
        public override TimeSpan Rythme { get { return TimeSpan.FromSeconds(10); } }
        public override Action Ouvrir { get { return delegate { Win32.Touches(global::Design.Barre.Raccourci.Touches("Win+Tab")); }; } }

        public override void Relire(DateTime t) { int c; espaces = BureauxVirtuels.Lire(out c); courant = c; }

        // Chaque bureau en miniature, l'actuel éclairé.
        public override void Peindre(Scene s)
        {
            s.Halo(.5f, 1, .9f, .8f, Theme.Bleu.Opacite(.16f));
            s.Texte(Langue.T("Bureaux", "Desktops"), s.G, s.H - 2, s.L - 30, Theme.WidgetTitre, Theme.Texte);
            if (espaces.Count > 0) s.Texte(espaces.Count.ToString(), s.G, s.H - 2, s.L, Theme.WidgetTitre, Theme.Texte3, DirectWrite.ALIGNE_FIN);
            if (espaces.Count == 0) return;   // n'arrive pas : même seul, un bureau est toujours lu (BureauxVirtuels.Analyser)
            int colonnes = s.Petit ? 2 : 4;
            const float E = 8;
            float l = (s.L - (colonnes - 1) * E) / colonnes, h = l * 9 / 16, y0 = s.H + 20;
            int max = colonnes * ((int)((s.B - y0 - h - 16) / (h + 18)) + 1);
            for (int i = 0; i < espaces.Count && i < max; i++)
            {
                int vers = i;
                float x = s.G + (i % colonnes) * (l + E), y = y0 + (i / colonnes) * (h + 18);
                var r = new RectF(x, y, x + l, y + h);
                bool actuel = i == courant, sur = s.Survol("b" + i);
                if (actuel) s.P.ArrondiDegrade(r, 6, 0, r.H, 0, r.B, new[] { Scene.Nuance(Theme.Bleu, .15f), Scene.Nuance(Theme.Bleu, -.3f) }, new[] { 0f, 1f });
                else s.P.RemplirArrondi(r, 6, sur ? new Couleur(255, 255, 255, .22f) : new Couleur(255, 255, 255, .10f));
                s.P.RemplirArrondi(new RectF(r.G + 4, r.H + 4, r.D - 4, r.H + 7), 1.5f, new Couleur(255, 255, 255, actuel ? .55f : .25f));
                s.Ecrire(espaces[i].Nom, new RectF(x - 2, r.B + 1, x + l + 2, r.B + 16), Theme.WidgetLegende, actuel ? Theme.Texte : Theme.Texte2, DirectWrite.ALIGNE_CENTRE);
                if (!actuel) s.Zone("b" + i, new RectF(x, y, x + l, r.B + 18), delegate { BureauxVirtuels.Aller(courant, vers); courant = vers; Change(); });
            }
            if (espaces.Count == 1 && !s.Petit) s.Texte(Langue.T("Win+Tab pour en créer", "Win+Tab to add one"), s.G + l + E, y0 + h / 2 - 8, s.L - l - E, Theme.WidgetLegende, Theme.Texte3);
        }
    }
}
