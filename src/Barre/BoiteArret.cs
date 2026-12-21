using System;
using Design.Interface;
using Design.Natif;

namespace Design.Barre
{
    // Boîte « Redémarrer ou arrêter » du menu système. Flèches, Entrée et Échap au clavier. Elle reste
    // ouverte si une autre fenêtre prend le focus.
    public sealed class BoiteArret : Volet
    {
        const int LARGEUR = 456, HAUTEUR = 300, MARGE = 24, TUILE_HAUT = 84, TUILE_H = 100, TUILE_ECART = 12, RAYON = 16;
        static readonly Police Titre = new Police(Theme.TEXTE, 15f, DirectWrite.GRAISSE_DEMI_GRAS);
        static readonly Police Texte = new Police(Theme.TEXTE, 12.5f, DirectWrite.GRAISSE_NORMALE);
        static readonly Police GlypheTuile = new Police(Theme.ICONES, 26f, DirectWrite.GRAISSE_NORMALE);
        static readonly Couleur Tuile = new Couleur(255, 255, 255, .06f), TuileSurvol = new Couleur(255, 255, 255, .12f);
        static readonly Couleur Bouton = new Couleur(255, 255, 255, .10f);

        public static readonly Arret[] Tuiles = { Arret.Veille, Arret.Redemarrer, Arret.Eteindre };
        int choisie = 2;                // « Éteindre » par défaut
        bool rouvrir = true;
        // Remplacée par les essais. Vrai si Windows accepte.
        public Func<Arret, bool, bool> Executer = Alimentation.Executer;

        public BoiteArret() : base("Design.Arret") { }

        protected override float Rayon { get { return RAYON; } }
        protected override Couleur Fond { get { return Theme.LanceurFond; } }
        protected override Couleur Bord { get { return Theme.LanceurBord; } }
        protected override Couleur CouleurOmbre { get { return Theme.LanceurOmbre; } }
        protected override int OmbreDecalage { get { return Theme.LanceurOmbreDecalage; } }
        protected override int OmbreFlou { get { return Theme.LanceurOmbreFlou; } }

        public static string Nom(Arret a)
        {
            switch (a)
            {
                case Arret.Veille: return Langue.T("Veille", "Sleep");
                case Arret.Redemarrer: return Langue.T("Redémarrer", "Restart");
                case Arret.Eteindre: return Langue.T("Éteindre", "Shut down");
                default: return Langue.T("Fermer la session", "Sign out");
            }
        }

        public static string Glyphe(Arret a)
        {
            switch (a)
            {
                case Arret.Veille: return "\uE708";
                case Arret.Redemarrer: return "\uE72C";
                case Arret.Eteindre: return "\uE7E8";
                default: return "\uE748";
            }
        }

        public void Ouvrir()
        {
            var e = Win32.EcranPrincipal();
            int x = e.Left + (e.Largeur - LARGEUR) / 2, y = e.Top + Math.Max(Theme.BarreHauteur + 40, (e.Hauteur - HAUTEUR) / 3);
            choisie = 2; rouvrir = true;
            OuvrirVolet(x, y, LARGEUR, HAUTEUR, null);
            Journal.Info("Arrêt : boîte ouverte" + (Win32.GetForegroundWindow() == Hwnd ? " au premier plan" : " SANS le premier plan"));
        }

        // Seule une réponse la ferme.
        protected override void Desactivee() { }

        void Choisir(Arret a)
        {
            Fermer();
            if (!Executer(a, rouvrir)) Journal.Erreur("Arrêt : « " + Nom(a) + " » non accepté par Windows");
        }

        internal override string NomLu { get { return Langue.T("Redémarrer ou arrêter", "Restart or shut down"); } }
        protected override string CleVisee { get { return "t" + choisie; } }
        protected override int EtatDeZone(string cle) { return cle == "rouvrir" && rouvrir ? SurfaceLue.COCHE : 0; }

        protected override void Touche(int vk)
        {
            if (!Ouvert) return;
            if (vk == 0x1B) Fermer();
            else if (vk == 0x25) { choisie = Math.Max(0, choisie - 1); Redessiner(); }
            else if (vk == 0x27 || vk == 0x09) { choisie = (choisie + 1) % Tuiles.Length; Redessiner(); }
            else if (vk == 0x0D) Choisir(Tuiles[choisie]);
            else if (vk == 0x20) { rouvrir = !rouvrir; Redessiner(); }
        }

        protected override void DessinerContenu(Pinceau p)
        {
            Peindre(p, Cadre, choisie, rouvrir, EstSurvolee, DeclarerZone, Choisir, delegate { rouvrir = !rouvrir; Redessiner(); }, Fermer);
        }

        public const int LargeurBoite = LARGEUR, HauteurBoite = HAUTEUR;

        // Utilisé par la boîte et par la planche des widgets.
        public static void Peindre(Pinceau p, RectF c, int choisie, bool rouvrir, Func<string, bool> survolee, Action<string, RectF, Action, Action> zone,
                                   Action<Arret> choisir, Action basculer, Action annuler)
        {
            p.Ecrire(Langue.T("Redémarrer ou arrêter", "Restart or shut down"), new RectF(c.G + MARGE, c.H + 20, c.D - MARGE, c.H + 44), Titre, Theme.Texte);
            p.Ecrire(Langue.T("Pensez à enregistrer vos documents avant de quitter.", "Remember to save your work before you leave."), new RectF(c.G + MARGE, c.H + 46, c.D - MARGE, c.H + 66), Texte, Theme.Texte2);

            float l = (LARGEUR - 2 * MARGE - (Tuiles.Length - 1) * TUILE_ECART) / (float)Tuiles.Length;
            for (int i = 0; i < Tuiles.Length; i++)
            {
                var a = Tuiles[i];
                float x = c.G + MARGE + i * (l + TUILE_ECART);
                var r = new RectF(x, c.H + TUILE_HAUT, x + l, c.H + TUILE_HAUT + TUILE_H);
                string cle = "t" + i;
                bool vise = i == choisie, survol = survolee(cle);
                if (vise) p.RemplirArrondiDegrade(r, 12, Theme.MenuSelectionHaut, Theme.Accent, .5f, Theme.Accent, Theme.MenuSelectionReflet);
                else p.RemplirArrondi(r, 12, survol ? TuileSurvol : Tuile);
                p.Ecrire(Glyphe(a), new RectF(r.G, r.H + 18, r.D, r.H + 52), GlypheTuile, Theme.Texte, DirectWrite.ALIGNE_CENTRE, false);
                p.Ecrire(Nom(a), new RectF(r.G, r.H + 62, r.D, r.H + 84), Theme.Menu, vise ? Theme.Texte : Theme.Texte2, DirectWrite.ALIGNE_CENTRE, false);
                var choix = a;
                zone(cle, r, delegate { choisir(choix); }, null);
            }

            // « Rouvrir les applications », pour le redémarrage et l'arrêt.
            float yc = c.H + TUILE_HAUT + TUILE_H + 18;
            var boite = new RectF(c.G + MARGE, yc, c.G + MARGE + 18, yc + 18);
            if (rouvrir) p.RemplirArrondi(boite, 5, Theme.Accent);
            else p.ContourArrondi(boite, 5, Theme.ToucheBordSelection, 1.2f);
            if (rouvrir) p.Ecrire("\uE73E", boite, Theme.MenuChevron, Theme.Texte, DirectWrite.ALIGNE_CENTRE, false);
            p.Ecrire(Langue.T("Rouvrir les applications à la prochaine ouverture de session", "Reopen apps the next time you sign in"), new RectF(boite.D + 10, yc - 1, c.D - MARGE, yc + 19), Texte, Theme.Texte);
            zone("rouvrir", new RectF(c.G + MARGE, yc - 4, c.D - MARGE, yc + 22), basculer, null);

            // Bas : « Fermer la session » à gauche, « Annuler » à droite.
            float yb = c.B - MARGE - 32;
            float ls = Pinceau.Largeur(Nom(Arret.FermerSession), Theme.Menu) + 46;
            var session = new RectF(c.G + MARGE, yb, c.G + MARGE + ls, yb + 32);
            p.RemplirArrondi(session, 8, survolee("session") ? TuileSurvol : Bouton);
            p.Ecrire(Glyphe(Arret.FermerSession), new RectF(session.G + 12, session.H, session.G + 30, session.B), Theme.MenuGlyphe, Theme.Texte, DirectWrite.ALIGNE_CENTRE, false);
            p.Ecrire(Nom(Arret.FermerSession), new RectF(session.G + 36, session.H, session.D, session.B), Theme.Menu, Theme.Texte);
            zone("session", session, delegate { choisir(Arret.FermerSession); }, null);
            float la = Pinceau.Largeur(Langue.T("Annuler", "Cancel"), Theme.Menu) + 36;
            var annuler_ = new RectF(c.D - MARGE - la, yb, c.D - MARGE, yb + 32);
            p.RemplirArrondi(annuler_, 8, survolee("annuler") ? TuileSurvol : Bouton);
            p.Ecrire(Langue.T("Annuler", "Cancel"), annuler_, Theme.Menu, Theme.Texte, DirectWrite.ALIGNE_CENTRE, false);
            zone("annuler", annuler_, annuler, null);
        }
    }
}
