using System;
using System.Collections.Generic;
using Design.Natif;

namespace Design.Interface
{
    // Ombre d'un volet, dans sa propre fenêtre, juste derrière lui, quand Windows ne peut pas la composer sous le verre.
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
        OmbreVolet ombre;   // nulle quand Windows la compose
        internal OmbreVolet Ombre { get { return ombre; } }
        Decor decor;
        Action fermeture;
        protected RectF Cadre { get; private set; }
        public bool Ouvert { get; private set; }
        readonly Presence presence;

        protected Volet(string titre) : this(titre, true) { }
        protected Volet(string titre, bool activable) : this(titre, activable, false) { }
        protected Volet(string titre, bool activable, bool traversable) : base(titre, activable, true, traversable) { presence = new Presence(this); }

        // Ombre du volet à sa place : composée avec le verre, sinon dans sa fenêtre.
        void PlacerOmbre(int x, int y, int l, int h)
        {
            if (decor == null && ombre == null)
            {
                decor = Decor;
                if (decor == null) ombre = new OmbreVolet { GarderMontree = GarderMontree }; else decor.Lisere = false;
            }
            if (decor != null) decor.Tailler(l, h, Rayon, CouleurOmbre, OmbreFlou, OmbreDecalage);
            else ombre.Poser(x, y, l, h, Rayon, OmbreDecalage, OmbreFlou, CouleurOmbre);
        }
        protected override int MargeVerreHaut { get { return Math.Max(base.MargeVerreHaut, OmbreVolet.Marge(OmbreFlou) + OmbreDecalage); } }

        // Une lumière suit la souris sous le verre, sans que rien ne soit repeint.
        bool eclaire;
        protected override void SourisSur(int x, int y)
        {
            if (decor == null) return;
            decor.Eclairer(x, y);
            if (!eclaire) { eclaire = true; decor.Attention(true, false); }
        }
        protected override void SourisPartie() { if (eclaire) { eclaire = false; decor.Attention(false, false); } }

        // Point de l'écran d'où le volet grandit : ce qui l'a ouvert. Sans lui, son centre.
        protected Win32.POINT? Ancre;
        // Taille de départ. 1 : il paraît en fondu seulement ; négatif : d'un coup.
        protected virtual float EchelleDepart { get { return .92f; } }

        void PreparerEntree(int x, int y, int l, int h)
        {
            if (EchelleDepart < 0) return;
            float px = l / 2f, py = h / 2f;
            if (Ancre.HasValue) { px = Math.Max(0, Math.Min(l, Ancre.Value.X - x)); py = Math.Max(0, Math.Min(h, Ancre.Value.Y - y)); }
            presence.Entrer(l * h, EchelleDepart, px, py);
        }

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
            if (presence.Sort || EchelleDepart < 0) presence.Finir();
            Cadre = new RectF(0, 0, l, h);
            Ouvert = true;
            if (!Visible) PreparerEntree(x, y, l, h);
            PlacerOmbre(x, y, l, h);
            Placer(x, y, l, h);
            // Le volet et sa plaque d'abord, puis l'ombre dessous, pour qu'elle ne passe jamais devant.
            bool montre = Visible;
            if (!montre) { if (SousFenetre != IntPtr.Zero) AfficherSous(SousFenetre); else Afficher(); }
            else if (ReleverEnRouvrant) RemettreDevant();
            if (ombre == null) { }
            else if (!ombre.Visible) ombre.AfficherSous(Dessous);
            else if (!montre || ReleverEnRouvrant) ombre.PoserSous(Dessous);
            presence.Animer();
        }

        // Montre d'avance les trois fenêtres du volet, sans rien peindre.
        protected void Preparer(int x, int y, int l, int h)
        {
            GarderMontree = true;
            if (ombre != null) ombre.GarderMontree = true;
            if (Ouvert || Endormie || presence.Sort) return;
            Cadre = new RectF(0, 0, l, h);
            PlacerOmbre(x, y, l, h);
            Presenter(0, 1, 0, 0); if (ombre != null) ombre.Presenter(0, 1, 0, 0);
            Placer(x, y, l, h);
            Afficher(); if (ombre != null) ombre.AfficherSous(Dessous);
            Masquer(); if (ombre != null) ombre.Masquer();
            Presenter(1, 1, 0, 0); if (ombre != null) ombre.Presenter(1, 1, 0, 0);
        }

        internal override void QuitterEcran() { if (presence.Sort) presence.Finir(); base.QuitterEcran(); if (ombre != null) ombre.QuitterEcran(); }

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
            PoserOmbre();
        }

        internal void PoserOmbre() { if (ombre != null) ombre.PoserSous(Dessous); }

        // L'ombre suit : elle bouge avec le volet.
        internal override void Immobiliser(int margeX, int margeY) { base.Immobiliser(margeX, margeY); if (ombre != null) ombre.Immobiliser(margeX, margeY); }

        // Même taille, même contenu : volet et ombre se déplacent ensemble, sans redessin.
        protected void DeplacerVolet(int x, int y)
        {
            var ecran = Win32.EcranPrincipal();
            if (x + Largeur > ecran.Right - 4) x = ecran.Right - 4 - Largeur;
            if (x < ecran.Left + 4) x = ecran.Left + 4;
            if (ombre == null) { PlacerOmbre(x, y, Largeur, Hauteur); Deplacer(x, y); return; }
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
            Ouvert = false; SourisPartie();
            AvantFermeture();
            bool sort = EchelleDepart >= 0 && Visible && Mouvement.Permis && presence.Sortir();
            Masquer(sort);
            if (sort) presence.AnimerSortie(); else { presence.Finir(); if (ombre != null) ombre.Masquer(); }
            Calque.Liberer(ref fondPeint);
            if (RendreEnFermant) { RendreImage(); if (!sort && ombre != null) ombre.RendreImage(); }
            var f = fermeture; fermeture = null;
            if (f != null) f();
        }

        internal void FinSortie() { if (RendreEnFermant && ombre != null) ombre.RendreImage(); }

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
            else PeindreFond(p);
            DessinerContenu(p);
        }

        // Le verre ne dépend que de la forme et des couleurs : peint une fois par ouverture, puis recopié.
        Calque fondPeint;
        string fondSigne;
        void PeindreFond(Pinceau p)
        {
            var dehors = BordExterieur;
            string signe = Rayon + "|" + Signe(Fond) + "|" + Signe(Bord) + "|" + (dehors.HasValue ? Signe(dehors.Value) : "-") + "|" + Cadre.G + "," + Cadre.H + "," + Cadre.D + "," + Cadre.B;
            int l = p.Toile.Largeur, h = p.Toile.Hauteur;
            if (fondPeint == null || fondSigne != signe || fondPeint.Toile.Largeur != l || fondPeint.Toile.Hauteur != h)
            {
                Calque.Ajuster(ref fondPeint, l, h);
                if (fondPeint == null) { PeindreVerre(p, Cadre, Rayon, Fond, Bord, dehors); return; }
                fondPeint.Toile.Effacer();
                PeindreVerre(new Pinceau(fondPeint.Toile), Cadre, Rayon, Fond, Bord, dehors);
                fondSigne = signe;
            }
            p.Toile.Copier(fondPeint.Toile);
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

        public override void Dispose() { presence.Dispose(); Calque.Liberer(ref fondPeint); if (ombre != null) ombre.Dispose(); tranches.Dispose(); base.Dispose(); }
    }
}
