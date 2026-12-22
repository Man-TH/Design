using System;
using Design.Interface;

namespace Design.Dock
{
    // Dimensions du dock, toutes proportionnelles à la case.
    public struct MesuresDock
    {
        public int Case, Marge, Separateur, Largeur, Hauteur, Icone;
        public float Rayon, Point;

        public static MesuresDock Pour(int taille, int cases, int separateurs)
        {
            float e = taille / (float)Theme.DockCaseBase;
            var m = new MesuresDock();
            m.Case = taille;
            m.Marge = (int)Math.Round(Theme.DockMargeBase * e);
            m.Separateur = (int)Math.Round(Theme.DockSepBase * e);
            m.Hauteur = taille + m.Marge * 2;
            m.Largeur = m.Marge * 2 + cases * taille + separateurs * m.Separateur;
            m.Icone = (int)Math.Round(taille * Theme.DockIconeRapport);
            m.Rayon = Theme.DockRayonBase * e;
            m.Point = Math.Max(3f, Theme.DockPointBase * e);
            return m;
        }

        const int CASE_PLANCHER = 16;

        // Mesures à la taille choisie, ou à la plus grande qui tient dans « place » quand les icônes sont trop
        // nombreuses pour l'écran.
        public static MesuresDock QuiTient(int taille, int cases, int separateurs, int place)
        {
            var m = Pour(taille, cases, separateurs);
            while (m.Largeur > place && m.Case > CASE_PLANCHER) m = Pour(m.Case - 1, cases, separateurs);
            return m;
        }

        // Taille de case dont la largeur de dock approche le mieux celle demandée à la souris.
        public static int TailleDepuisLargeur(int largeurVoulue, int cases, int separateurs)
        {
            int meilleure = Theme.DockCaseMin, ecart = int.MaxValue;
            for (int t = Theme.DockCaseMin; t <= Theme.DockCaseMax; t++)
            {
                int d = Math.Abs(Pour(t, cases, separateurs).Largeur - largeurVoulue);
                if (d < ecart) { ecart = d; meilleure = t; }
            }
            return meilleure;
        }

        // Bande réservée en bas de l'écran : le dock et son écart au bord, dessous et dessus.
        public int Reserve { get { return Hauteur + Theme.DockEcartEcran * 2; } }
    }
}
