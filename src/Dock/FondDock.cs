using Design.Interface;

namespace Design.Dock
{
    // Fond du dock : verre, filets et ombre, sous la fenêtre des icônes. Il s'élargit avec l'agrandissement
    // mais ne grandit pas en hauteur ; les icônes dépassent. Il laisse passer la souris.
    sealed class FondDock : Volet
    {
        float rayon;
        public FondDock() : base("Design.DockFond", false, true) { }

        protected override float Rayon { get { return rayon; } }
        protected override float EchelleDepart { get { return -1; } }   // le dock règle lui-même son mouvement
        protected override Couleur Fond { get { return Theme.DockFond; } }
        protected override Couleur Bord { get { return Theme.DockBord; } }
        protected override Couleur? BordExterieur { get { return Theme.DockBordExterieur; } }
        protected override Couleur CouleurOmbre { get { return Theme.DockOmbre; } }
        protected override int OmbreDecalage { get { return Theme.DockOmbreDecalage; } }
        protected override int OmbreFlou { get { return Theme.DockOmbreFlou; } }
        protected override bool ReleverEnRouvrant { get { return false; } }
        protected override bool Etirable { get { return true; } }

        // Vrai s'il vient de paraître : il est alors devant, et la fenêtre des icônes doit repasser
        // au-dessus.
        public bool Poser(int x, int y, int l, int h, float rayon)
        {
            if (Ouvert && x == X && y == Y && l == Largeur && h == Hauteur && rayon == this.rayon) return false;
            if (Ouvert && l == Largeur && h == Hauteur && rayon == this.rayon) { DeplacerVolet(x, y); return false; }
            bool paru = !Ouvert;
            this.rayon = rayon;
            OuvrirVolet(x, y, l, h, null);
            return paru;
        }

        protected override void DessinerContenu(Pinceau p) { }
    }
}
