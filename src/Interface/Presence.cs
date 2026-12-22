using System;
using Design.Natif;

namespace Design.Interface
{
    // Copie de la dernière image d'un volet, qui s'efface à sa place. Le volet, lui, est déjà fermé : le clavier
    // et la souris reviennent aussitôt à l'application.
    sealed class FantomeVolet : Surface
    {
        Toile modele;
        public FantomeVolet() : base("Design.Fantome", false, false, true) { }

        // Se glisse juste sous le volet, avant qu'il ne disparaisse.
        public bool Prendre(Surface volet)
        {
            modele = volet.Dessin;
            if (modele == null) return false;
            Presenter(volet.OpaciteEntiere, volet.Echelle, volet.PivotX, volet.PivotY);
            Placer(volet.X, volet.Y, volet.Largeur, volet.Hauteur);
            AfficherSous(volet.Hwnd);
            modele = null;
            return true;
        }

        public void Rendre() { if (Visible) Masquer(); RendreImage(); }

        protected override void Dessiner(Pinceau p) { if (modele != null) p.Toile.Copier(modele); }
    }

    // Entrée et sortie d'un volet. Il paraît en grandissant depuis ce qui l'a ouvert, et s'efface plus vite qu'il
    // n'est venu.
    sealed class Presence : IAnimee, IDisposable
    {
        public const float ENTREE = 200f, SORTIE = 110f, OPACITE = 90f, ECHELLE_SORTIE = .985f;

        // Au-delà, réduire l'image prendrait plus que le temps d'une image à l'écran : le volet paraît en fondu.
        const int SURFACE_REDUITE = 200000;   // px
        bool Reductible { get { return volet.Largeur * volet.Hauteur <= SURFACE_REDUITE; } }

        readonly Volet volet;
        FantomeVolet fantome;
        float temps, departOpacite, departEchelle, echelle, px, py;
        float opacite, reprise;   // opacité posée ; celle d'une sortie interrompue
        bool entre, sort;

        public Presence(Volet volet) { this.volet = volet; }

        public bool Sort { get { return sort; } }

        // À appeler avant de montrer le volet : il naît transparent, à l'échelle donnée autour de (px, py).
        public void Entrer(int surface, float echelle, float px, float py)
        {
            Finir();
            // Rouvert avant d'avoir disparu, d'un titre de la barre au suivant : il reprend où il en était, sans
            // clignoter.
            this.echelle = reprise > 0 || surface > SURFACE_REDUITE ? 1 : echelle; this.px = px; this.py = py;
            temps = 0; entre = true;
            Poser(reprise, this.echelle);
        }

        // Une fois montré.
        public void Animer() { if (entre) Mouvement.Suivre(this); }

        // Rend faux si le volet doit disparaître d'un coup.
        public bool Sortir()
        {
            bool enCours = entre;
            entre = false; reprise = 0;
            if (!enCours) { px = volet.Largeur / 2f; py = volet.Hauteur / 2f; volet.Presenter(1, 1, px, py); }
            // Une surface gardée montrée s'efface elle-même ; les autres laissent un fantôme.
            if (!volet.GarderMontree)
            {
                if (fantome == null) fantome = new FantomeVolet();
                if (!fantome.Prendre(volet)) return false;
            }
            departOpacite = volet.OpaciteEntiere; departEchelle = volet.Echelle;
            temps = 0; sort = true; opacite = departOpacite;
            return true;
        }

        public void AnimerSortie() { if (sort) Mouvement.Suivre(this); }

        public bool Avancer(float ms)
        {
            temps += ms;
            if (entre)
            {
                float t = Math.Min(1, temps / ENTREE);
                Poser(Math.Min(1, reprise + temps / OPACITE), echelle + (1 - echelle) * Mouvement.Entree(t));
                if (t >= 1) { entre = false; reprise = 0; }
                return entre;
            }
            if (!sort) return false;
            float s = Math.Min(1, temps / SORTIE);
            if (s >= 1) { opacite = 0; Finir(); return false; }
            float o = opacite = departOpacite * (1 - s * s), e = departEchelle + ((Reductible ? Math.Min(departEchelle, ECHELLE_SORTIE) : departEchelle) - departEchelle) * s;
            if (volet.GarderMontree) volet.Presenter(o, e, px, py);
            else { fantome.Presenter(o, e, px, py); volet.PresenterVerre(o, e, px, py); }
            Ombrer(o * o);
            return true;
        }

        void Poser(float opacite, float e)
        {
            volet.Presenter(opacite, e, px, py);
            // L'ombre est percée à la taille finale : elle vient après, sinon son bord se verrait autour du volet.
            Ombrer(opacite * opacite * opacite);
        }

        // Composée par Windows, l'ombre suit le volet d'elle-même.
        void Ombrer(float opacite) { if (volet.Ombre != null) volet.Ombre.Presenter(opacite, 1, 0, 0); }

        // Termine tout de suite ce qui est en cours.
        public void Finir()
        {
            if (entre) { entre = false; reprise = 0; Mouvement.Oublier(this); Poser(1, 1); }
            if (!sort) return;
            sort = false; reprise = opacite;
            Mouvement.Oublier(this);
            if (volet.GarderMontree) { volet.Endormir(); volet.Presenter(1, 1, 0, 0); }
            else { fantome.Rendre(); volet.LacherVerre(); volet.PresenterVerre(1, 1, 0, 0); }
            if (volet.Ombre != null) { volet.Ombre.Masquer(); Ombrer(1); }
            volet.FinSortie();
        }

        public void Dispose() { Mouvement.Oublier(this); if (fantome != null) { fantome.Dispose(); fantome = null; } }
    }
}
