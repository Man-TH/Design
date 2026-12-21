using System;
using System.Collections.Generic;
using Design.Natif;

namespace Design.Interface
{
    // Ombre d'un volet, dans sa propre fenêtre, juste derrière lui.
    sealed class OmbreVolet : Surface
    {
        RectF forme;
        float rayon, decalage, flou;
        Couleur couleur;

        public OmbreVolet() : base("Design.Ombre", false, false, true) { }

        public void Poser(int x, int y, int l, int h, float rayon, int decalage, int flou, Couleur couleur)
        {
            int m = Marge(flou);
            // Même forme : on déplace l'ombre sans la recalculer.
            if (MemeForme(l, h, rayon, decalage, flou, couleur)) { Deplacer(x - m, y - m); return; }
            this.rayon = rayon; this.decalage = decalage; this.flou = flou; this.couleur = couleur;
            forme = new RectF(m, m, m + l, m + h);
            Placer(x - m, y - m, l + m * 2, h + m * 2 + decalage);
        }

        // Vrai si l'ombre visible a déjà cette forme.
        public bool MemeForme(int l, int h, float rayon, int decalage, int flou, Couleur couleur)
        {
            int m0 = Marge(flou);
            return Visible && rayon == this.rayon && decalage == this.decalage && flou == this.flou && couleur.Equals(this.couleur)
                && Largeur == l + m0 * 2 && Hauteur == h + m0 * 2 + decalage;
        }

        public static int Marge(int flou) { return flou * 3 / 2 + 2; }

        // Étirée par tranches : seule sa largeur change d'une image à l'autre.
        readonly Tranches tranches = new Tranches();
        protected override void Dessiner(Pinceau p)
        {
            var f = forme; float r = rayon, d = decalage, s = flou; var c = couleur; int marge = (int)f.G;
            string signature = r + "|" + d + "|" + s + "|" + c.R + "," + c.G + "," + c.B + "," + c.A;
            tranches.Composer(p, Tranches.Bord(marge, r, f.B - f.H), signature,
                              delegate(Pinceau q, int l) { q.Ombre(new RectF(marge, f.H, l - marge, f.B), r, d, s, c); });
        }

        public override void Dispose() { tranches.Dispose(); base.Dispose(); }
    }

    // Panneau de verre (menu, bulle, dock, lanceur) : flou, ombre et filets. Un volet activable se ferme
    // quand il perd le focus.
    public abstract class Volet : Surface
    {
        readonly OmbreVolet ombre = new OmbreVolet();
        Action fermeture;
        protected RectF Cadre { get; private set; }
        public bool Ouvert { get; private set; }

        protected Volet(string titre) : this(titre, true) { }
        protected Volet(string titre, bool activable) : base(titre, activable, true) { }
        protected Volet(string titre, bool activable, bool traversable) : base(titre, activable, true, traversable) { }

        protected virtual float Rayon { get { return Theme.MenuRayon; } }
        protected virtual Couleur Fond { get { return Theme.MenuFond; } }
        protected virtual Couleur Bord { get { return Theme.MenuBord; } }
        protected virtual Couleur? BordExterieur { get { return null; } }
        protected virtual Couleur CouleurOmbre { get { return Theme.Ombre; } }
        protected virtual int OmbreDecalage { get { return Theme.OmbreDecalage; } }
        protected virtual int OmbreFlou { get { return Theme.OmbreFlou; } }

        // Un volet rouvert ailleurs repasse devant tout. Le fond du dock, lui, garde sa place sous les
        // icônes.
        protected virtual bool ReleverEnRouvrant { get { return true; } }

        // Fenêtre sous laquelle paraître ; zéro : devant tout.
        public IntPtr SousFenetre;

        protected void OuvrirVolet(int x, int y, int l, int h, Action quandFerme)
        {
            fermeture = quandFerme;
            var ecran = Win32.EcranPrincipal();
            if (x + l > ecran.Right - 4) x = ecran.Right - 4 - l;
            if (x < ecran.Left + 4) x = ecran.Left + 4;
            Cadre = new RectF(0, 0, l, h);
            Ouvert = true;
            ombre.Poser(x, y, l, h, Rayon, OmbreDecalage, OmbreFlou, CouleurOmbre);
            Placer(x, y, l, h);
            // Le volet et sa plaque d'abord, puis l'ombre dessous, pour qu'elle ne passe jamais devant.
            bool montre = Visible;
            if (!montre) { if (SousFenetre != IntPtr.Zero) AfficherSous(SousFenetre); else Afficher(); }
            else if (ReleverEnRouvrant) RemettreDevant();
            if (!ombre.Visible) ombre.AfficherSous(Dessous);
            else if (!montre || ReleverEnRouvrant) ombre.PoserSous(Dessous);
        }

        // Diagnostic : peint le volet hors de l'écran, sans le montrer.
        protected void PreparerHorsEcran(int l, int h)
        {
            Cadre = new RectF(0, 0, l, h);
            Placer(-32000, -32000, l, h);
        }

        // Le verre suit la forme dessinée, au même rayon.
        protected override float RayonVerre { get { return Rayon; } }
        protected override void FormesVerre(List<RectF> formes) { formes.Add(Cadre); }

        // Place le volet juste sous « dessus », et son ombre sous lui.
        public void PoserVoletSous(IntPtr dessus)
        {
            PoserSous(dessus);
            ombre.PoserSous(Dessous);
        }

        // Même taille, même contenu : volet et ombre se déplacent ensemble, sans redessin.
        protected void DeplacerVolet(int x, int y)
        {
            var ecran = Win32.EcranPrincipal();
            if (x + Largeur > ecran.Right - 4) x = ecran.Right - 4 - Largeur;
            if (x < ecran.Left + 4) x = ecran.Left + 4;
            // Volet et ombre bougent dans la même transaction.
            if (ombre.MemeForme(Largeur, Hauteur, Rayon, OmbreDecalage, OmbreFlou, CouleurOmbre))
            {
                int m = OmbreVolet.Marge(OmbreFlou);
                DeplacerEnsemble(new Surface[] { ombre, this }, new[] { x - m, x }, new[] { y - m, y });
                return;
            }
            ombre.Poser(x, y, Largeur, Hauteur, Rayon, OmbreDecalage, OmbreFlou, CouleurOmbre);
            Deplacer(x, y);
        }

        public void Fermer()
        {
            if (!Ouvert) return;
            Ouvert = false;
            AvantFermeture();
            Masquer(); ombre.Masquer();
            if (RendreEnFermant) { RendreImage(); ombre.RendreImage(); }
            var f = fermeture; fermeture = null;
            if (f != null) f();
        }

        // Ferme aussi ce qui dépend du volet, comme un sous-menu.
        protected virtual void AvantFermeture() { }

        // Grand volet rarement ouvert (galerie) : son image et celle de l'ombre sont libérées à la fermeture.
        protected virtual bool RendreEnFermant { get { return false; } }

        protected override void Desactivee() { Fermer(); }

        // Volet dont rien ne s'étire hors des bords (fond du dock) : peint par tranches.
        protected virtual bool Etirable { get { return false; } }
        readonly Tranches tranches = new Tranches();

        protected sealed override void Dessiner(Pinceau p)
        {
            if (Etirable)
            {
                var c = Cadre; float r = Rayon; var fond = Fond; var bord = Bord; var dehors = BordExterieur;
                string signature = r + "|" + Signe(fond) + "|" + Signe(bord) + "|" + (dehors.HasValue ? Signe(dehors.Value) : "-");
                tranches.Composer(p, Tranches.Bord(c.G, r, c.B - c.H), signature,
                                  delegate(Pinceau q, int l) { PeindreVerre(q, new RectF(c.G, c.H, l - c.G, c.B), r, fond, bord, dehors); });
            }
            else PeindreVerre(p, Cadre, Rayon, Fond, Bord, BordExterieur);
            DessinerContenu(p);
        }

        static string Signe(Couleur c) { return c.R + "," + c.G + "," + c.B + "," + c.A; }

        // Verre d'un volet : fond, filet sombre éventuel, puis bord de verre liquide.
        public static void PeindreVerre(Pinceau p, RectF cadre, float rayon, Couleur fond, Couleur bord, Couleur? dehors)
        {
            p.RemplirArrondi(cadre, rayon, fond);
            var verre = cadre; float rayonVerre = rayon;
            if (dehors.HasValue)
            {
                p.ContourArrondi(cadre, rayon, dehors.Value, 1);
                verre = new RectF(cadre.G + 1, cadre.H + 1, cadre.D - 1, cadre.B - 1); rayonVerre = rayon - 1;
            }
            float bande = Math.Max(Theme.VerreBandeMin, Math.Min(Theme.VerreBandeMax, rayonVerre * Theme.VerreBandePart));
            p.VerreLiquide(verre, rayonVerre, bande, bord.A * Theme.VerreBase, Theme.VerreEclat, Theme.VerreLentille);
        }

        protected abstract void DessinerContenu(Pinceau p);

        public override void Dispose() { ombre.Dispose(); tranches.Dispose(); base.Dispose(); }
    }
}
