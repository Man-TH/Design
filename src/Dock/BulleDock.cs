using System;
using System.Collections.Generic;
using Design.Interface;
using Design.Natif;

namespace Design.Dock
{
    // Bulle au-dessus d'une icône : le nom de l'application, puis l'aperçu vivant de ses fenêtres. Un clic
    // sur une carte ramène la fenêtre, un clic sur sa croix la ferme.
    public sealed class BulleDock : Volet
    {
        string nom;
        readonly List<FenetreApp> fenetres = new List<FenetreApp>();
        readonly List<IntPtr> miniatures = new List<IntPtr>();
        ImagePixels icone;
        public bool Apercu { get; private set; }
        public string ApercuDe { get; private set; }   // application dont l'aperçu est montré
        public event Action Entree, Sortie;
        public Action<FenetreApp> Choisie, Fermee;

        public BulleDock() : base("Design.Bulle", false) { }

        internal override string NomLu { get { return Langue.T("Fenêtres ouvertes", "Open windows"); } }
        protected override string NomDeZone(string cle) { return cle == "fond" ? "" : cle[0] == 'x' ? Langue.T("Fermer la fenêtre", "Close window") : null; }

        // L'aperçu paraît d'un coup : ses miniatures, dessinées par Windows, ne suivraient ni l'échelle ni la sortie.
        protected override float EchelleDepart { get { return Apercu ? -1 : .88f; } }
        protected override float Rayon { get { return Apercu ? Theme.ApercuRayon : Theme.BulleRayon; } }
        protected override Couleur Fond { get { return Theme.BulleFond; } }
        protected override Couleur Bord { get { return Theme.BulleBord; } }
        protected override Couleur CouleurOmbre { get { return Theme.DockOmbre; } }
        protected override int OmbreDecalage { get { return 2; } }
        protected override int OmbreFlou { get { return 10; } }

        // Le nom qui passe d'une icône à l'autre est déjà devant : le redire à Windows prendrait plusieurs images.
        bool dejaDevant;
        protected override bool ReleverEnRouvrant { get { return !dejaDevant; } }

        // Le dock est au repos : le premier survol trouvera les fenêtres déjà montrées.
        public void Preparer(int centreX, int bas) { Preparer(centreX - 60, bas - 30, 120, 30); }
        protected override int MargeVerre { get { return 800; } }   // toute la largeur du dock

        // centreX : milieu de l'icône à l'écran ; bas : bord bas de la bulle (au-dessus du dock).
        public void MontrerNom(string texte, int centreX, int bas)
        {
            int l = (int)Math.Ceiling(Pinceau.Largeur(texte, Theme.Bulle)) + Theme.BulleMargeH * 2;
            int h = (int)Math.Ceiling(Pinceau.HauteurLigne(Theme.Bulle)) + Theme.BulleMargeV * 2;
            // D'une icône à l'autre, la bulle glisse au lieu de sauter.
            if (!Ouvert || Apercu) glisse.Arreter();
            else if (texte != nom) { if (Mouvement.Permis) glisse.Decaler(centreVise - centreX); }
            centreVise = centreX; basVise = bas;
            // Même nom : on déplace la bulle sans la redessiner.
            if (Ouvert && !Apercu && texte == nom && l == Largeur && h == Hauteur) { Suivre(); return; }
            Vider();
            dejaDevant = Ouvert && !Apercu;
            Apercu = false; nom = texte; ApercuDe = null;
            Ancre = new Win32.POINT { X = centreX, Y = bas };
            Immobiliser(256, 24);
            OuvrirVolet(centreX - l / 2 + (int)Math.Round(glisse.Ecart), bas - h, l, h, null);
        }

        const float RAIDEUR = 45f;
        Rattrapage glisse;
        int centreVise, basVise;

        void Suivre() { aPoser = false; DeplacerVolet(centreVise - Largeur / 2 + (int)Math.Round(glisse.Ecart), basVise - Hauteur); }

        // Le dock fait avancer la bulle avec ses propres images : une seule pose par image. Vrai tant qu'elle glisse.
        public bool Avancer(float ms)
        {
            if (glisse.AuRepos) return false;
            bool encore = glisse.Avancer(ms, RAIDEUR);
            if (Ouvert && !Apercu) aPoser = true;
            return encore;
        }
        bool aPoser;
        public void Reposer() { if (aPoser && Ouvert && !Apercu) Suivre(); aPoser = false; }

        public void MontrerApercu(string id, string texte, ImagePixels iconeApp, List<FenetreApp> liste, int centreX, int bas)
        {
            Vider();
            Immobiliser(0, 0);
            dejaDevant = false;
            Apercu = true; nom = texte; icone = iconeApp; ApercuDe = id;
            for (int i = 0; i < liste.Count && i < Theme.ApercuMax; i++) fenetres.Add(liste[i]);
            int n = fenetres.Count;
            int l = Theme.ApercuMarge * 2 + n * Theme.ApercuLargeur + (n - 1) * Theme.ApercuEcart;
            int h = Theme.ApercuMarge * 2 + Theme.ApercuHauteur + Theme.ApercuLegende;
            for (int i = 0; i < n; i++) miniatures.Add(Miniature.Creer(Hwnd, fenetres[i].Hwnd));
            OuvrirVolet(centreX - l / 2, bas - h, l, h, null);
            for (int i = 0; i < n; i++)
            {
                if (miniatures[i] == IntPtr.Zero) continue;
                var t = Miniature.TailleSource(miniatures[i]);
                Miniature.Placer(miniatures[i], Miniature.Ajuster(t.cx, t.cy, Boite(i)));
            }
        }

        // Vignette de la carte i, sous sa légende.
        public static Win32.RECT Boite(int i)
        {
            int x = Theme.ApercuMarge + i * (Theme.ApercuLargeur + Theme.ApercuEcart), y = Theme.ApercuMarge + Theme.ApercuLegende;
            return new Win32.RECT(x, y, x + Theme.ApercuLargeur, y + Theme.ApercuHauteur);
        }

        // Croix de la carte i, en haut à droite, centrée sur la ligne de légende.
        public static RectF Croix(int i)
        {
            var b = Boite(i);
            float t = Theme.ApercuFermer, y = Theme.ApercuMarge + (Theme.ApercuLegende - 8 - t) / 2f;
            return new RectF(b.Right - t, y, b.Right, y + t);
        }

        void Vider()
        {
            foreach (var m in miniatures) Miniature.Retirer(m);
            miniatures.Clear(); fenetres.Clear(); icone = null;
        }

        // La bulle peut disparaître sous la souris (clic sur une carte, aperçu refait) : on signale la sortie
        // nous-mêmes.
        public void Cacher()
        {
            Vider(); ApercuDe = null; Fermer();
            if (dedans) { dedans = false; if (Sortie != null) Sortie(); }
        }
        bool dedans;

        protected override void DessinerContenu(Pinceau p)
        {
            DeclarerZone("fond", Cadre, null, null);
            if (!Apercu)
            {
                p.Ecrire(nom, new RectF(Cadre.G + Theme.BulleMargeH, Cadre.H, Cadre.D - Theme.BulleMargeH, Cadre.B), Theme.Bulle, Theme.Texte);
                return;
            }
            for (int i = 0; i < fenetres.Count; i++)
            {
                var b = Boite(i);
                var boite = new RectF(b.Left, b.Top, b.Right, b.Bottom);
                if (miniatures[i] == IntPtr.Zero) p.RemplirArrondi(boite, Theme.ApercuVignetteRayon, Theme.Survol);
                var croix = Croix(i);
                float yl = Theme.ApercuMarge, hl = Theme.ApercuLegende - 8, xl = b.Left + 2;
                if (icone != null) { float yi = yl + (hl - 16) / 2f; p.Image(icone, new RectF(xl, yi, xl + 16, yi + 16), 1f); xl += 24; }
                string titre = Win32.Titre(fenetres[i].Hwnd);
                float fin = croix.G - 6;
                p.Ecrire(Pinceau.Tronquer(titre.Length == 0 ? nom : titre, Theme.Legende, fin - xl), new RectF(xl, yl, fin, yl + hl), Theme.Legende, Theme.Texte);
                var f = fenetres[i];
                string cleCroix = "x" + f.Hwnd;
                bool surCroix = EstSurvolee(cleCroix);
                if (surCroix) p.Disque((croix.G + croix.D) / 2f, (croix.H + croix.B) / 2f, Theme.ApercuFermer / 2f, Theme.ApercuFermerSurvol);
                p.Ecrire("\uE8BB", croix, Theme.ApercuGlyphe, surCroix ? Theme.Texte : Theme.Texte2, DirectWrite.ALIGNE_CENTRE, false);
                DeclarerZone("f" + f.Hwnd, new RectF(b.Left - 4, Theme.ApercuMarge - 4, b.Right + 4, b.Bottom + 4), delegate
                {
                    Cacher();
                    if (Choisie != null) Choisie(f);
                }, null);
                // Déclarée après la carte, pour passer devant.
                DeclarerZone(cleCroix, new RectF(croix.G - 3, croix.H - 3, croix.D + 3, croix.B + 3), delegate
                {
                    Journal.Info("Dock : fenêtre fermée depuis l'aperçu (" + ApercuDe + ")");
                    if (Fermee != null) Fermee(f);
                }, null);
            }
        }

        protected override void SurvolChange(string cle)
        {
            dedans = cle != null;
            if (cle != null) { if (Entree != null) Entree(); }
            else if (Sortie != null) Sortie();
        }

        public override void Dispose() { Vider(); base.Dispose(); }
    }
}
