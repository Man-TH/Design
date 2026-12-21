using Design.Interface;
using Design.Natif;

namespace Design.Dock
{
    // Icône hors du dock : celle qu'on glisse, avec « Retirer » si la lâcher la retire, ou celle qui rebondit
    // au lancement.
    public sealed class IconeVolante : Surface
    {
        ImagePixels image;
        int cote;
        bool retirer;

        public IconeVolante() : base("Design.Icone", false, false) { }

        // x, y : coin haut gauche de l'icône à l'écran.
        public void Montrer(ImagePixels icone, int taille, int x, int y, bool afficherRetirer)
        {
            image = icone; cote = taille; retirer = afficherRetirer;
            int l = retirer ? System.Math.Max(taille, 90) : taille, h = taille + (retirer ? 30 : 0);
            Placer(x - (l - taille) / 2, y, l, h);
            if (!Visible) Afficher(); else RemettreDevant();
        }

        public void Cacher() { if (Visible) Masquer(); image = null; }

        protected override void Dessiner(Pinceau p)
        {
            float g = (Largeur - cote) / 2f;
            if (image != null) p.Image(image, new RectF(g, 0, g + cote, cote), retirer ? .6f : 1f);
            if (!retirer) return;
            var bulle = new RectF(0, cote + 6, Largeur, cote + 28);
            p.RemplirArrondi(bulle, Theme.BulleRayon, Theme.BulleFond);
            p.Ecrire(Langue.T("Retirer", "Remove"), bulle, Theme.Bulle, Theme.Texte, DirectWrite.ALIGNE_CENTRE, false);
        }
    }
}
