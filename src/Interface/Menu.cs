using System;
using System.Collections.Generic;
using Design.Natif;

namespace Design.Interface
{
    public sealed class ElementMenu
    {
        public string Libelle, Raccourci; public Action Action; public bool Trait, Titre, Inactif, Coche;
        public string Glyphe;                    // pictogramme de Segoe Fluent Icons, dans la colonne d'icônes
        public ImagePixels Image;                // ou image (icône d'un dossier, d'une application)
        public List<ElementMenu> SousMenu;       // sous-menu, ouvert au survol (un seul niveau)
        public bool ACocher;                     // coche à gauche

        public static ElementMenu Ligne(string libelle, string raccourci, Action action)
        {
            return new ElementMenu { Libelle = libelle, Raccourci = raccourci, Action = action };
        }
        public static ElementMenu Ligne(string libelle, string raccourci, string glyphe, Action action)
        {
            return new ElementMenu { Libelle = libelle, Raccourci = raccourci, Glyphe = glyphe, Action = action };
        }
        public static ElementMenu Case(string libelle, bool coche, Action action)
        {
            return new ElementMenu { Libelle = libelle, Coche = coche, ACocher = true, Action = action };
        }
        public static ElementMenu Sous(string libelle, string glyphe, List<ElementMenu> elements)
        {
            return new ElementMenu { Libelle = libelle, Glyphe = glyphe, SousMenu = elements, Inactif = elements == null || elements.Count == 0 };
        }
        public string ADroite { get { return !string.IsNullOrEmpty(Raccourci) ? Langue.Touches(Raccourci) : null; } }
        public bool AIcone { get { return Glyphe != null || Image != null || ACocher; } }
        public static ElementMenu Separation() { return new ElementMenu { Trait = true }; }
        public static ElementMenu Entete(string libelle) { return new ElementMenu { Libelle = libelle, Titre = true }; }
    }

    // Menu déroulant de la barre, du dock, des widgets et de l'île. Les lignes vont par groupes ; si une
    // ligne du groupe a une icône, tout le groupe réserve la colonne. Un seul niveau de sous-menu, ouvert au
    // survol.
    public class Menu : Volet
    {
        const int MINUTERIE_BASCULE = 7;
        // Délai avant de changer de sous-menu. La souris peut ainsi le rejoindre en diagonale, en passant sur
        // d'autres lignes.
        public const int DELAI_BASCULE = 260;
        const string CHEVRON = "", COCHE = "";
        List<ElementMenu> elements = new List<ElementMenu>();
        int selection = -1;
        readonly bool sous;
        Menu enfant, parent;
        int enfantDe = -1;                       // ligne dont le sous-menu est ouvert
        bool clavierDansEnfant;
        List<RectF> lignes = new List<RectF>();

        public Menu() : this(false) { }
        Menu(bool sous) : base(sous ? "Design.SousMenu" : "Design.Menu", !sous) { this.sous = sous; }

        // ---------- mesures ----------

        static float HauteurItem { get { return Theme.ItemMargeV * 2 + Pinceau.HauteurLigne(Theme.Menu); } }
        static float HauteurTrait { get { return 1 + Theme.TraitMargeV * 2; } }
        static float HauteurTitre { get { return 8 + Pinceau.HauteurLigne(Theme.TitreMenu); } }
        public static float HauteurElement(ElementMenu e) { return e.Trait ? HauteurTrait : e.Titre ? HauteurTitre : HauteurItem; }

        // Touches d'un raccourci : « Ctrl+Maj+N » → Ctrl, Maj, N (« + » seul reste une touche).
        public static List<string> Touches(string raccourci)
        {
            var l = new List<string>();
            if (string.IsNullOrEmpty(raccourci)) return l;
            foreach (var t in raccourci.Split('+')) if (t.Length > 0) l.Add(t);
            if (raccourci.EndsWith("++", StringComparison.Ordinal)) l.Add("+");
            return l;
        }

        // Texte d'une touche : un symbole pour les flèches, le nom pour les autres.
        public static string Etiquette(string touche)
        {
            switch (touche)
            {
                case "Gauche": return "\u2190";
                case "Haut": return "\u2191";
                case "Droite": return "\u2192";
                case "Bas": return "\u2193";
                default: return touche;
            }
        }

        static float LargeurTouche(string t) { return Math.Max(Theme.ToucheH, Pinceau.Largeur(Etiquette(t), Theme.ToucheTexte) + Theme.ToucheMargeH * 2); }

        public static float LargeurRaccourci(string raccourci)
        {
            var t = Touches(raccourci);
            float l = 0;
            for (int i = 0; i < t.Count; i++) l += LargeurTouche(t[i]) + (i > 0 ? Theme.ToucheEcart : 0);
            return l;
        }

        // Pour chaque ligne, vrai si sa colonne d'icônes est réservée. Un groupe va d'un trait ou d'un titre
        // au suivant.
        public static bool[] Colonnes(List<ElementMenu> l)
        {
            var r = new bool[l.Count];
            int debut = 0;
            for (int i = 0; i <= l.Count; i++)
            {
                if (i < l.Count && !l[i].Trait && !l[i].Titre) continue;
                bool icone = false;
                for (int k = debut; k < i; k++) if (l[k].AIcone) icone = true;
                for (int k = debut; k < i; k++) r[k] = icone;
                debut = i + 1;
            }
            return r;
        }

        public static float LargeurListe(List<ElementMenu> l, float minimum)
        {
            var col = Colonnes(l);
            float largeur = minimum;
            for (int i = 0; i < l.Count; i++)
            {
                var e = l[i];
                if (e.Trait) continue;
                float w = Pinceau.Largeur(e.Libelle, e.Titre ? Theme.TitreMenu : Theme.Menu) + Theme.ItemMargeH * 2 + Theme.MenuMarge * 2;
                if (col[i]) w += Theme.MenuIcone + Theme.MenuIconeEcart;
                if (e.ADroite != null) w += Theme.ItemEcart + LargeurRaccourci(e.ADroite);
                if (e.SousMenu != null) w += Theme.ItemEcart + 10;
                if (w > largeur) largeur = w;
            }
            return largeur;
        }

        public static float HauteurListe(List<ElementMenu> l)
        {
            float h = Theme.MenuMarge * 2;
            foreach (var e in l) h += HauteurElement(e);
            return h;
        }

        // ---------- dessin ----------

        // Peint les lignes ; rend leurs rectangles, vides pour un trait ou un titre.
        public static List<RectF> Peindre(Pinceau p, RectF cadre, List<ElementMenu> l, int selection, int sousOuvert)
        {
            var zones = new List<RectF>();
            var col = Colonnes(l);
            float y = cadre.H + Theme.MenuMarge, g = cadre.G + Theme.MenuMarge, d = cadre.D - Theme.MenuMarge;
            for (int i = 0; i < l.Count; i++)
            {
                var e = l[i];
                float h = HauteurElement(e);
                var r = new RectF(g, y, d, y + h);
                zones.Add(e.Trait || e.Titre ? new RectF() : r);
                if (e.Trait)
                    p.Remplir(new RectF(g + Theme.TraitMargeH, (float)Math.Round(y + Theme.TraitMargeV), d - Theme.TraitMargeH, (float)Math.Round(y + Theme.TraitMargeV) + 1), Theme.MenuTrait);
                else if (e.Titre)
                    // En-tête de section.
                    p.Ecrire(e.Libelle, new RectF(g + Theme.ItemMargeH, y + 6, d - Theme.ItemMargeH, y + h - 2), Theme.TitreMenu, Theme.Texte2);
                else
                {
                    bool sel = (i == selection || i == sousOuvert) && !e.Inactif;
                    if (sel)
                    {
                        // Ligne choisie : dégradé d'accent, avec un reflet d'un pixel en haut.
                        p.ArrondiDegrade(r, Theme.ItemRayon, 0, r.H, 0, r.B, new[] { Theme.MenuSelectionHaut, Theme.Accent }, new[] { 0f, 1f });
                        p.ContourDegrade(r, Theme.ItemRayon, 1, Theme.MenuSelectionReflet, Theme.Accent.Opacite(0));
                    }
                    var encre = e.Inactif ? Theme.Texte3 : Theme.Texte;
                    float x = r.G + Theme.ItemMargeH, cy = (r.H + r.B) / 2;
                    if (col[i])
                    {
                        var icone = new RectF(x, cy - Theme.MenuIcone / 2f, x + Theme.MenuIcone, cy + Theme.MenuIcone / 2f);
                        if (e.Image != null) p.Image(e.Image, icone, e.Inactif ? .45f : 1f);
                        else if (e.ACocher) { if (e.Coche) p.Ecrire(COCHE, icone, Theme.MenuGlyphe, sel ? Theme.Texte : Theme.Accent, DirectWrite.ALIGNE_CENTRE, false); }
                        else if (e.Glyphe != null) p.Ecrire(e.Glyphe, icone, Theme.MenuGlyphe, sel ? Theme.Texte : e.Inactif ? Theme.Texte3 : Theme.Texte2, DirectWrite.ALIGNE_CENTRE, false);
                        x += Theme.MenuIcone + Theme.MenuIconeEcart;
                    }
                    float droite = r.D - Theme.ItemMargeH;
                    if (e.SousMenu != null)
                    {
                        p.Ecrire(CHEVRON, new RectF(droite - 12, r.H, droite + 2, r.B), Theme.MenuChevron, sel ? Theme.Texte : Theme.Texte3, DirectWrite.ALIGNE_CENTRE, false);
                        droite -= 18;
                    }
                    else if (e.ADroite != null) droite = PeindreTouches(p, e.ADroite, droite, cy, sel) - Theme.ItemEcart;
                    p.Ecrire(Pinceau.Tronquer(e.Libelle, Theme.Menu, droite - x), new RectF(x, r.H + Theme.ItemMargeV, droite, r.B - Theme.ItemMargeV), Theme.Menu, encre);
                }
                y += h;
            }
            return zones;
        }

        // Dessine le raccourci en touches, à gauche de « droite ». Rend le bord gauche de la première.
        static float PeindreTouches(Pinceau p, string raccourci, float droite, float cy, bool sel)
        {
            var t = Touches(raccourci);
            float x = droite;
            for (int i = t.Count - 1; i >= 0; i--)
            {
                float l = LargeurTouche(t[i]);
                var b = new RectF(x - l, cy - Theme.ToucheH / 2f, x, cy + Theme.ToucheH / 2f);
                p.RemplirArrondi(b, Theme.ToucheRayon, sel ? Theme.ToucheFondSelection : Theme.ToucheFond);
                p.ContourDegrade(b, Theme.ToucheRayon, 1, sel ? Theme.ToucheBordSelection : Theme.ToucheBord, Theme.ToucheBord.Opacite(0));
                p.Ecrire(Etiquette(t[i]), b, Theme.ToucheTexte, sel ? Theme.Texte : Theme.Texte2, DirectWrite.ALIGNE_CENTRE, false);
                x = b.G - (i > 0 ? Theme.ToucheEcart : 0);
            }
            return x;
        }

        // ---------- ouverture ----------

        // x, y : coin haut gauche du menu à l'écran.
        public void Ouvrir(List<ElementMenu> liste, int x, int y, int largeurMinimale, Action quandFerme)
        {
            Ouvrir(liste, x, y, largeurMinimale, quandFerme, false);
        }

        // auDessus : y est le bas du menu (menu ouvert depuis le dock).
        public void Ouvrir(List<ElementMenu> liste, int x, int y, int largeurMinimale, Action quandFerme, bool auDessus)
        {
            FermerEnfant();
            elements = liste; selection = -1;
            int l = (int)Math.Ceiling(LargeurListe(elements, largeurMinimale)), hauteur = (int)Math.Ceiling(HauteurListe(elements));
            if (auDessus) y -= hauteur;
            var ecran = Win32.EcranPrincipal();
            if (y + hauteur > ecran.Bottom - 4) y = Math.Max(ecran.Top + 4, ecran.Bottom - 4 - hauteur);
            OuvrirVolet(x, y, l, hauteur, quandFerme);
        }

        protected override void DessinerContenu(Pinceau p)
        {
            lignes = Peindre(p, Cadre, elements, selection, enfant != null && enfant.Ouvert ? enfantDe : -1);
            for (int i = 0; i < elements.Count; i++)
            {
                var e = elements[i];
                if (e.Trait || e.Titre || e.Inactif) continue;
                int index = i;
                DeclarerZone("m" + i, lignes[i], delegate { Choisir(index); }, null);
            }
        }

        protected override void SurvolChange(string cle)
        {
            selection = cle != null && cle.StartsWith("m") ? int.Parse(cle.Substring(1)) : -1;
            if (parent != null && selection >= 0) parent.EnfantSurvole();
            if (sous) return;
            clavierDansEnfant = false;
            if (selection >= 0 && elements[selection].SousMenu != null) { Desarmer(); OuvrirEnfant(selection); }
            else if (enfant != null && enfant.Ouvert && selection != enfantDe && selection >= 0) Armer();
        }

        // Le sous-menu ne se referme qu'après le délai, et seulement si la souris ne l'a pas rejoint.
        internal override string NomLu { get { return "Menu"; } }
        internal override int RoleLu { get { return SurfaceLue.MENU; } }
        protected override string CleVisee { get { return selection < 0 ? null : "m" + selection; } }
        protected override int EtatDeZone(string cle) { int i; return int.TryParse(cle.Substring(1), out i) && i < elements.Count && elements[i].ACocher && elements[i].Coche ? SurfaceLue.COCHE : 0; }

        void Armer() { Win32.SetTimer(Hwnd, new IntPtr(MINUTERIE_BASCULE), DELAI_BASCULE, IntPtr.Zero); }
        void Desarmer() { Win32.KillTimer(Hwnd, new IntPtr(MINUTERIE_BASCULE)); }
        void EnfantSurvole() { Desarmer(); if (selection != enfantDe) { selection = enfantDe; Redessiner(); } }

        protected override IntPtr Message(int msg, IntPtr w, IntPtr l, ref bool traite)
        {
            if (msg == Win32.WM_TIMER && (int)w == MINUTERIE_BASCULE)
            {
                Desarmer(); traite = true;
                if (selection >= 0 && selection != enfantDe) { FermerEnfant(); Redessiner(); }
                return IntPtr.Zero;
            }
            return IntPtr.Zero;
        }

        void OuvrirEnfant(int i)
        {
            if (enfant != null && enfant.Ouvert && enfantDe == i) return;
            var e = elements[i];
            if (e.SousMenu == null || e.Inactif || i >= lignes.Count) return;
            if (enfant == null) enfant = new Menu(true) { parent = this };
            enfantDe = i;
            var ligne = lignes[i];
            int l = (int)Math.Ceiling(LargeurListe(e.SousMenu, Theme.SousMenuLargeurMin));
            int x = X + Largeur - Theme.SousMenuChevauchement;
            if (x + l > Win32.EcranPrincipal().Right - 4) x = X - l + Theme.SousMenuChevauchement;
            enfant.Ouvrir(e.SousMenu, x, Y + (int)Math.Round(ligne.H) - Theme.MenuMarge, l, null);
            Redessiner();
        }

        void FermerEnfant()
        {
            Desarmer();
            if (enfant != null && enfant.Ouvert) enfant.Fermer();
            enfantDe = -1; clavierDansEnfant = false;
        }

        protected override void AvantFermeture() { FermerEnfant(); }

        void Choisir(int i)
        {
            if (i < 0 || i >= elements.Count || elements[i].Inactif) return;
            if (elements[i].SousMenu != null) { OuvrirEnfant(i); return; }
            if (elements[i].Action == null) return;
            var a = elements[i].Action;
            var racine = parent ?? this;
            racine.Fermer();
            a();
        }

        protected override void Touche(int vk)
        {
            const int ECHAP = 0x1B, ENTREE = 0x0D, HAUT = 0x26, BAS = 0x28, GAUCHE = 0x25, DROITE = 0x27;
            if (!Ouvert) return;    // menu déjà refermé : il n'agit plus
            if (clavierDansEnfant && enfant != null && enfant.Ouvert)
            {
                if (vk == GAUCHE || vk == ECHAP) { FermerEnfant(); Redessiner(); return; }
                enfant.Touche(vk);
                return;
            }
            if (vk == ECHAP) { Fermer(); return; }
            bool valider = vk == ENTREE || vk == 0x20;
            if ((vk == DROITE || valider) && selection >= 0 && elements[selection].SousMenu != null)
            {
                OuvrirEnfant(selection);
                if (enfant != null && enfant.Ouvert) { clavierDansEnfant = true; enfant.selection = Suivant(enfant.elements, -1, 1); enfant.Redessiner(); }
                return;
            }
            if (valider) { Choisir(selection); return; }
            bool debut = vk == 0x24, fin = vk == 0x23;
            if (vk != HAUT && vk != BAS && !debut && !fin) return;
            int i = Suivant(elements, debut || fin ? -1 : selection, vk == BAS || debut ? 1 : -1);
            if (i >= 0) { selection = i; if (enfant != null && enfant.Ouvert && i != enfantDe) FermerEnfant(); Redessiner(); }
        }

        // Ligne suivante (pas = 1) ou précédente (pas = -1), en boucle ; -1 si aucune ne se choisit.
        public static int Suivant(List<ElementMenu> elements, int selection, int pas)
        {
            int n = elements.Count;
            int i = selection < 0 ? (pas > 0 ? -1 : n) : selection;
            for (int k = 0; k < n; k++)
            {
                i = ((i + pas) % n + n) % n;
                var e = elements[i];
                if (!e.Trait && !e.Titre && !e.Inactif) return i;
            }
            return -1;
        }

        public override void Dispose() { if (enfant != null) enfant.Dispose(); base.Dispose(); }
    }
}
