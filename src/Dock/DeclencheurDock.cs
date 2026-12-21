using System;
using Design.Interface;
using Design.Natif;

namespace Design.Dock
{
    // Bande d'un pixel en bas de l'écran, présente quand le dock se masque automatiquement : la toucher, à la
    // souris ou en glissant un fichier, fait revenir le dock. Elle est presque transparente, car une fenêtre
    // tout à fait transparente ne reçoit pas la souris.
    sealed class DeclencheurDock : Surface
    {
        static readonly Couleur PresqueRien = new Couleur(0, 0, 0, 2 / 255f);
        readonly Depot depot = new Depot();
        bool inscrit;
        public Action Toucher;

        public DeclencheurDock() : base("Design.DockBord", false, false)
        {
            depot.Survol = delegate { if (Toucher != null) Toucher(); return Depot.AUCUN; };
        }

        public void Poser()
        {
            var ecran = Win32.EcranPrincipal();
            Placer(ecran.Left, ecran.Bottom - 1, ecran.Largeur, 1);
            if (!inscrit) inscrit = Depot.Inscrire(Hwnd, depot);
            Afficher();
        }

        protected override void Dessiner(Pinceau p) { p.Remplir(new RectF(0, 0, Largeur, Hauteur), PresqueRien); }

        protected override IntPtr Message(int msg, IntPtr w, IntPtr l, ref bool traite)
        {
            if (msg == Win32.WM_MOUSEMOVE && Toucher != null) { Toucher(); traite = true; }
            return IntPtr.Zero;
        }

        public override void Dispose()
        {
            if (inscrit) { Depot.Retirer(Hwnd); inscrit = false; }
            base.Dispose();
        }
    }
}
