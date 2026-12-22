using System;
using System.Collections.Generic;
using Design.Natif;
using Design.Interface;

namespace Design.Widgets
{
    // Corbeille : nombre d'éléments et place occupée. « Vider » passe par la confirmation de Windows. Relue à
    // la minute.
    public sealed class Corbeille : Widget
    {
        long nombre = -1, taille;

        public override string Cle { get { return "corbeille"; } }
        public override string Nom { get { return Langue.T("Corbeille", "Recycle Bin"); } }
        public override Format[] Formats { get { return new[] { Format.Petit }; } }
        public override bool ADroite { get { return true; } }
        public override bool Lent { get { return true; } }   // compter une corbeille bien remplie prend du temps
        public override TimeSpan Rythme { get { return TimeSpan.FromMinutes(1); } }
        public override Action Ouvrir { get { return OuvrirCorbeille; } }

        static void OuvrirCorbeille() { CorbeilleWindows.Ouvrir(); }

        void Vider() { CorbeilleWindows.Vider(); Change(); }

        public override void Relire(DateTime t) { CorbeilleWindows.Lire(out nombre, out taille); }

        public override void Peindre(Scene s)
        {
            s.Halo(.2f, .1f, .8f, .8f, Theme.Gris.Opacite(.16f));
            bool pleine = nombre > 0;
            // Corbeille dessinée ; pleine, des feuilles en dépassent.
            float cx = s.G + 20, y0 = s.H + 4;
            if (pleine) { s.P.RemplirArrondi(new RectF(cx - 9, y0 - 2, cx + 3, y0 + 10), 2, new Couleur(255, 255, 255, .55f)); s.P.RemplirArrondi(new RectF(cx - 2, y0 - 4, cx + 10, y0 + 9), 2, new Couleur(255, 255, 255, .75f)); }
            s.P.RemplirArrondi(new RectF(cx - 15, y0 + 7, cx + 15, y0 + 11), 2, Theme.Texte2);
            s.P.ArrondiDegrade(new RectF(cx - 12, y0 + 12, cx + 12, y0 + 40), 4, 0, y0 + 12, 0, y0 + 40, new[] { new Couleur(0xD8, 0xDC, 0xE2, .85f), new Couleur(0x8E, 0x94, 0x9E, .85f) }, new[] { 0f, 1f });
            for (int i = -1; i <= 1; i++) s.P.Segment(cx + i * 6, y0 + 17, cx + i * 6, y0 + 35, 1.6f, new Couleur(0, 0, 0, .25f));
            if (nombre < 0) { s.Texte(Langue.T("Lecture impossible", "Could not read"), s.G, s.B - 16, s.L, Theme.WidgetLegende, Theme.Texte2); return; }
            if (!pleine) { s.Texte(Langue.T("Vide", "Empty"), s.G, s.B - 34, s.L, Theme.WidgetGrand, Theme.Texte); return; }
            s.Ecrire(nombre.ToString(), new RectF(s.G + 44, s.H - 4, s.D, s.H + 34), Theme.WidgetGrand, Theme.Texte, DirectWrite.ALIGNE_FIN);
            s.Texte(nombre > 1 ? Langue.T("éléments", "items") : Langue.T("élément", "item"), s.G + 44, s.H + 32, s.L - 44, Theme.WidgetLegende, Theme.Texte2, DirectWrite.ALIGNE_FIN);
            s.Texte(EtatPoste.Octets((ulong)taille), s.G, s.H + 58, s.L, Theme.WidgetGras, Theme.Texte);
            s.Bouton("vider", new RectF(s.G, s.B - 26, s.D, s.B), Langue.T("Vider…", "Empty…"), Vider, Theme.Rouge.Opacite(.22f), Theme.Rouge.Opacite(.40f), Theme.Texte, Theme.WidgetLegendeGras);
        }

    }
}
