using System;

namespace Design.Dock
{
    // Agrandissement des icônes sous la souris. Un bord à la distance d du curseur se déplace de S·sin(π/2 · d/W), avec d borné à ±W. La case
    // sous le curseur atteint la taille voulue, les autres rétrécissent jusqu'à W, puis sont seulement
    // poussées de S. Le point sous le curseur ne bouge pas.
    public struct Agrandissement
    {
        public readonly float S, W;

        // h : case au repos ; hauteur : taille de la case sous le curseur ; w : portée de chaque côté.
        public Agrandissement(float h, float hauteur, float w)
        {
            W = w;
            S = hauteur <= h || w <= 0 ? 0 : (hauteur - h) / 2f / (float)Math.Sin(Math.PI * (h / 2f) / (w * 2f));
        }

        public bool Nul { get { return S <= 0; } }

        // Déplacement d'un point à la distance d du curseur, signée et mesurée au repos.
        public float Decalage(float d)
        {
            if (Nul) return 0;
            float b = Math.Max(-W, Math.Min(W, d));
            return S * (float)Math.Sin(Math.PI / 2 * b / W);
        }

        // Position agrandie d'un point au repos x, le curseur étant en c (même repère).
        public float Position(float x, float c) { return x + Decalage(x - c); }

        // Rapport de taille d'une case [g, d] au repos.
        public float Echelle(float g, float d, float c)
        {
            if (d <= g) return 1;
            return (Position(d, c) - Position(g, c)) / (d - g);
        }

        // Taille de la case visée pour un agrandissement en pour cent, entre la case et 128 px.
        public static float Hauteur(int caseRepos, int pourcent)
        {
            float voulu = caseRepos * pourcent / 100f;
            return Math.Max(caseRepos, Math.Min(voulu, Math.Max(caseRepos, 128)));
        }

        // Courbe cubique : l'effet monte vite puis se pose.
        public static float Sortante(float t) { t = Math.Max(0, Math.Min(1, t)); float u = 1 - t; return 1 - u * u * u; }

        // Rebond (lancement ou alerte) : n bonds amortis sur la durée, hauteur 0 au début et à la fin.
        public static float Rebond(float t, int n)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Math.Abs((float)Math.Sin(n * Math.PI * t) * Math.Min(1f, (1 - t) * (2f * n) / (2f * n - 1)));
        }
    }
}
