using System;
using Design.Natif;

namespace Design.Interface
{
    // Étiquette d'un outil sous la souris : son nom, son état, son raccourci. Elle attend que la souris se pose ; une
    // fois montrée, elle glisse d'un outil à l'autre sans attendre.
    public sealed class Etiquette : Volet, IAnimee
    {
        public sealed class Contenu { public string Titre, Detail, Touches; }

        public const int DELAI = 500, SUITE = 300;   // ms
        const int MINUTERIE = 1, ECART_TOUCHES = 14;
        const float RAIDEUR = 45f;

        Contenu contenu, attendu;
        int centreAttendu, hautAttendu, centre, haut;
        int cacheeA; bool dejaVue;
        Rattrapage glisse;

        public Etiquette() : base("Design.Etiquette", false, true) { }

        protected override float EchelleDepart { get { return .9f; } }
        protected override float Rayon { get { return Theme.EtiquetteRayon; } }
        protected override Couleur Fond { get { return Theme.BulleFond; } }
        protected override Couleur Bord { get { return Theme.BulleBord; } }
        protected override Couleur CouleurOmbre { get { return Theme.DockOmbre; } }
        protected override int OmbreDecalage { get { return 2; } }
        protected override int OmbreFlou { get { return 10; } }

        // Délai avant de paraître : nul si une étiquette est montrée ou vient de partir.
        public static int Attente(bool montree, bool dejaVue, int depuis) { return montree || (dejaVue && depuis < SUITE) ? 0 : DELAI; }

        // « centreX » : milieu de l'outil ; « y » : haut de l'étiquette, à l'écran.
        public void Demander(Contenu c, int centreX, int y)
        {
            attendu = c; centreAttendu = centreX; hautAttendu = y;
            int ms = Attente(Ouvert, dejaVue, Environment.TickCount - cacheeA);
            if (ms == 0) Montrer(); else Win32.SetTimer(Hwnd, new IntPtr(MINUTERIE), (uint)ms, IntPtr.Zero);
        }

        public void Retirer()
        {
            Win32.KillTimer(Hwnd, new IntPtr(MINUTERIE));
            attendu = null;
            if (!Ouvert) return;
            dejaVue = true; cacheeA = Environment.TickCount;
            Mouvement.Oublier(this); glisse.Arreter();
            Fermer();
        }

        // L'outil a été actionné : la suivante attendra de nouveau.
        public void Oublier() { Retirer(); dejaVue = false; }

        void Montrer()
        {
            Win32.KillTimer(Hwnd, new IntPtr(MINUTERIE));
            if (attendu == null) return;
            if (Ouvert) { glisse.Decaler(centre - centreAttendu); Mouvement.Suivre(this); } else glisse.Arreter();
            contenu = attendu; centre = centreAttendu; haut = hautAttendu;
            int l = LargeurDe(contenu), h = HauteurDe(contenu);
            Ancre = new Win32.POINT { X = centre, Y = haut };
            OuvrirVolet(centre - l / 2 + (int)Math.Round(glisse.Ecart), haut, l, h, null);
        }

        public bool Avancer(float ms)
        {
            bool encore = glisse.Avancer(ms, RAIDEUR);
            if (Ouvert) DeplacerVolet(centre - Largeur / 2 + (int)Math.Round(glisse.Ecart), haut);
            return encore;
        }

        static int LargeurDe(Contenu c)
        {
            float titre = Pinceau.Largeur(c.Titre, Theme.Bulle) + (c.Touches == null ? 0 : ECART_TOUCHES + LignesMenu.LargeurRaccourci(c.Touches));
            float detail = string.IsNullOrEmpty(c.Detail) ? 0 : Pinceau.Largeur(c.Detail, Theme.Raccourci);
            return (int)Math.Ceiling(Math.Max(titre, detail)) + Theme.BulleMargeH * 2;
        }

        static float HauteurTitre(Contenu c) { return Math.Max(Pinceau.HauteurLigne(Theme.Bulle), c.Touches == null ? 0 : Theme.ToucheH); }

        static int HauteurDe(Contenu c)
        {
            float h = HauteurTitre(c) + (string.IsNullOrEmpty(c.Detail) ? 0 : Pinceau.HauteurLigne(Theme.Raccourci) + 1);
            return (int)Math.Ceiling(h) + Theme.BulleMargeV * 2;
        }

        protected override void DessinerContenu(Pinceau p)
        {
            if (contenu == null) return;
            float g = Cadre.G + Theme.BulleMargeH, d = Cadre.D - Theme.BulleMargeH, y = Cadre.H + Theme.BulleMargeV, ht = HauteurTitre(contenu), hl = Pinceau.HauteurLigne(Theme.Bulle);
            p.Ecrire(contenu.Titre, new RectF(g, y + (ht - hl) / 2, d, y + (ht + hl) / 2), Theme.Bulle, Theme.Texte);
            if (contenu.Touches != null) LignesMenu.PeindreTouches(p, contenu.Touches, d, y + ht / 2, false);
            if (!string.IsNullOrEmpty(contenu.Detail)) p.Ecrire(contenu.Detail, new RectF(g, y + ht + 1, d, Cadre.B - Theme.BulleMargeV), Theme.Raccourci, Theme.Texte2);
        }

        protected override IntPtr Message(int msg, IntPtr w, IntPtr l, ref bool traite)
        {
            if (msg == Win32.WM_TIMER && (int)w == MINUTERIE) { traite = true; Montrer(); }
            return IntPtr.Zero;
        }

        public override void Dispose() { Mouvement.Oublier(this); base.Dispose(); }
    }

    // Pastille sous l'élément visé (outil de la barre, résultat du lanceur) : elle paraît en fondu, glisse de l'un à
    // l'autre, puis s'efface.
    public sealed class Pastille : IAnimee
    {
        const float RAIDEUR = 40f, FONDU = 110f;   // 1/s, ms
        readonly Action redessiner;
        RectF cible; bool visee;
        Rattrapage gauche, droite, haut, bas;
        float opacite;

        public Pastille(Action redessiner) { this.redessiner = redessiner; }

        public float Opacite { get { return opacite; } }
        public RectF Place { get { return new RectF(cible.G + gauche.Ecart, cible.H + haut.Ecart, cible.D + droite.Ecart, cible.B + bas.Ecart); } }

        public void Viser(RectF? r)
        {
            visee = r.HasValue;
            if (visee)
            {
                if (opacite > 0)
                {
                    gauche.Decaler(cible.G - r.Value.G); droite.Decaler(cible.D - r.Value.D);
                    haut.Decaler(cible.H - r.Value.H); bas.Decaler(cible.B - r.Value.B);
                }
                else Arreter();
                cible = r.Value;
            }
            Mouvement.Suivre(this);
        }

        void Arreter() { gauche.Arreter(); droite.Arreter(); haut.Arreter(); bas.Arreter(); }

        // Posée ou retirée d'un coup, sans mouvement ni nouvelle image.
        public void Poser(RectF? r)
        {
            Arreter();
            visee = r.HasValue; opacite = visee ? 1 : 0;
            if (visee) cible = r.Value;
        }

        public bool Vise(RectF r) { return visee && cible.Equals(r); }

        // L'outil a changé de place ou de largeur : la pastille le suit sans glisser.
        public void Recaler(RectF r) { if (visee) cible = r; }

        public bool Avancer(float ms)
        {
            bool encore = gauche.Avancer(ms, RAIDEUR) | droite.Avancer(ms, RAIDEUR) | haut.Avancer(ms, RAIDEUR) | bas.Avancer(ms, RAIDEUR);
            opacite = visee ? Math.Min(1, opacite + ms / FONDU) : Math.Max(0, opacite - ms / FONDU);
            redessiner();
            return encore || (visee ? opacite < 1 : opacite > 0);
        }
    }
}
