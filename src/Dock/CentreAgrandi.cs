using System;

namespace Design.Dock
{
    // Centre de l'agrandissement. En temps normal c'est le curseur. Mais quand la souris revient sur le dock
    // à un autre endroit, ou saute de plus d'une case, déplacer le centre d'un coup ferait sauter toutes les
    // icônes. L'écart se referme alors avec un ressort à amortissement critique : pas de dépassement, et stable
    // quel que soit l'intervalle entre deux images. Seul l'écart passe par le ressort : un mouvement de la souris
    // se transmet aussitôt, sinon le centre traînerait derrière elle tant qu'elle bouge.
    public struct CentreAgrandi
    {
        // Raideur en 1/s : moitié de l'écart en 76 ms environ, 95 % en 215 ms.
        public const float OMEGA = 22f;
        const float ARRIVEE = .5f, VITESSE_ARRIVEE = 30f;   // px, px/s

        public float X;          // centre, à l'écran
        public float Vitesse;    // px/s
        public bool Libre;       // vrai : il glisse vers le curseur ; faux : il est le curseur

        // rentree : premier mouvement depuis que la souris a quitté le dock. precedent : curseur au mouvement
        // d'avant. ampleur : agrandissement en cours ; à 0, le centre peut sauter sans que ça se voie.
        // portee : distance à partir de laquelle un mouvement est un saut.
        public void Suivre(float curseur, float precedent, bool rentree, float ampleur, float portee)
        {
            if (ampleur <= 0) { X = curseur; Vitesse = 0; Libre = false; return; }
            if (Libre && !rentree && Math.Abs(curseur - precedent) <= portee) { X += curseur - precedent; return; }
            if (Libre) return;
            bool saut = rentree ? Math.Abs(curseur - X) > 1f : Math.Abs(curseur - precedent) > portee;
            if (saut) Libre = true;
            else { X = curseur; Vitesse = 0; }
        }

        // Avance de « dt » ms ; vrai tant que le centre n'a pas rejoint le curseur.
        public bool Avancer(float curseur, float dt)
        {
            if (!Libre) { X = curseur; Vitesse = 0; return false; }
            float t = Math.Max(0, dt) / 1000f;
            float e = X - curseur, a = Vitesse + OMEGA * e, f = (float)Math.Exp(-OMEGA * t);
            // Solution exacte de e'' = -ω²e - 2ωe' : e(t) = (e0 + (v0 + ωe0)t)·exp(-ωt).
            X = curseur + (e + a * t) * f;
            Vitesse = (Vitesse - OMEGA * a * t) * f;
            if (Math.Abs(X - curseur) < ARRIVEE && Math.Abs(Vitesse) < VITESSE_ARRIVEE) { X = curseur; Vitesse = 0; Libre = false; }
            return Libre;
        }
    }
}
