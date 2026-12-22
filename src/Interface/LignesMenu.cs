using System;
using System.Collections.Generic;
using Design.Natif;

namespace Design.Interface
{
    // Mesures et dessin des lignes d'un menu. Les lignes vont par groupes ; si une ligne du groupe a une icône,
    // tout le groupe réserve la colonne.
    public static class LignesMenu
    {
        const string CHEVRON = "\uE76C", COCHE = "\uE73E";

        // ---------- mesures ----------

        internal static float HauteurItem { get { return Theme.ItemMargeV * 2 + Pinceau.HauteurLigne(Theme.Menu); } }
        static float HauteurTrait { get { return 1 + Theme.TraitMargeV * 2; } }
        static float HauteurTitre { get { return 8 + Pinceau.HauteurLigne(Theme.TitreMenu); } }
        public static float HauteurElement(ElementMenu e) { return e.Trait ? HauteurTrait : e.Titre ? HauteurTitre : e.Reglette != null ? Theme.RegletteHauteur : HauteurItem; }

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
                float w = Pinceau.Largeur(e.Libelle ?? "", e.Titre ? Theme.TitreMenu : Theme.Menu) + Theme.ItemMargeH * 2 + Theme.MenuMarge * 2;
                if (e.Reglette != null) w += Theme.RegletteLargeurMin;
                if (col[i]) w += Theme.MenuIcone + Theme.MenuIconeEcart;
                if (e.ADroite != null) w += Theme.ItemEcart + LargeurRaccourci(e.ADroite);
                if (e.Detail != null) w += Theme.ItemEcart + Pinceau.Largeur(e.Detail, Theme.Raccourci);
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

        // Place de chaque ligne, vide pour un trait ou un titre. « entieres » reçoit aussi ces deux-là.
        public static List<RectF> Lignes(RectF cadre, List<ElementMenu> l, List<RectF> entieres = null)
        {
            var zones = new List<RectF>();
            float y = cadre.H + Theme.MenuMarge, g = cadre.G + Theme.MenuMarge, d = cadre.D - Theme.MenuMarge;
            foreach (var e in l)
            {
                var r = new RectF(g, y, d, y + HauteurElement(e));
                zones.Add(e.Trait || e.Titre ? new RectF() : r);
                if (entieres != null) entieres.Add(r);
                y = r.B;
            }
            return zones;
        }

        // ---------- dessin ----------

        // Menu immobile ; rend la place des lignes.
        public static List<RectF> Peindre(Pinceau p, RectF cadre, List<ElementMenu> l, int selection, int sousOuvert)
        {
            var entieres = new List<RectF>();
            var zones = Lignes(cadre, l, entieres);
            var col = Colonnes(l);
            for (int i = 0; i < l.Count; i++)
            {
                bool sel = (i == selection || i == sousOuvert) && l[i].Choisissable;
                if (sel) PeindreChoix(p, entieres[i], l[i].Danger, 1, 1);
                PeindreLigne(p, entieres[i], l[i], col[i], sel);
                if (l[i].Reglette != null) PeindreReglette(p, entieres[i], l[i], col[i], 1);
            }
            return zones;
        }

        // Fond de la ligne choisie : dégradé d'accent avec un reflet d'un pixel en haut. « chaleur » à 0 : gris, pour
        // la ligne dont le sous-menu a pris la main.
        public static void PeindreChoix(Pinceau p, RectF r, bool danger, float force, float chaleur)
        {
            if (force <= 0) return;
            if (chaleur < 1) p.RemplirArrondi(r, Theme.ItemRayon, Theme.Ouvert.Opacite(force * (1 - chaleur)));
            if (chaleur <= 0) return;
            float a = force * chaleur;
            var haut = danger ? Theme.DangerHaut : Theme.MenuSelectionHaut; var bas = danger ? Theme.Danger : Theme.Accent;
            p.ArrondiDegrade(r, Theme.ItemRayon, 0, r.H, 0, r.B, new[] { haut.Opacite(a), bas.Opacite(a) }, new[] { 0f, 1f });
            p.ContourDegrade(r, Theme.ItemRayon, 1, Theme.MenuSelectionReflet.Opacite(a), bas.Opacite(0));
        }

        // Une ligne sans son fond. « sel » : encre pour un fond de couleur.
        public static void PeindreLigne(Pinceau p, RectF r, ElementMenu e, bool colonne, bool sel)
        {
            if (e.Trait)
            {
                float yt = (float)Math.Round(r.H + Theme.TraitMargeV);
                p.Remplir(new RectF(r.G + Theme.TraitMargeH, yt, r.D - Theme.TraitMargeH, yt + 1), Theme.MenuTrait);
                return;
            }
            if (e.Titre)
            {
                p.Ecrire(e.Libelle, new RectF(r.G + Theme.ItemMargeH, r.H + 6, r.D - Theme.ItemMargeH, r.B - 2), Theme.TitreMenu, Theme.Texte2);
                return;
            }
            if (e.Reglette != null) return;   // peinte à part, car sa valeur change
            sel &= !e.Inactif;
            var encre = e.Inactif ? Theme.Texte3 : Theme.Texte;
            float x = r.G + Theme.ItemMargeH, cy = (r.H + r.B) / 2;
            if (colonne)
            {
                var icone = Icone(x, cy);
                if (e.Image != null) p.Image(e.Image, icone, e.Inactif ? .45f : 1f);
                else if (e.ACocher) { if (e.Coche) p.Ecrire(COCHE, icone, Theme.MenuGlyphe, sel ? Theme.Texte : Theme.Accent, DirectWrite.ALIGNE_CENTRE, false); }
                else if (e.Glyphe != null) p.Ecrire(e.Glyphe, icone, Theme.MenuGlyphe, sel ? Theme.Texte : e.Inactif ? Theme.Texte3 : e.Danger ? Theme.Rouge : Theme.Texte2, DirectWrite.ALIGNE_CENTRE, false);
                x += Theme.MenuIcone + Theme.MenuIconeEcart;
            }
            float droite = r.D - Theme.ItemMargeH;
            if (e.SousMenu != null)
            {
                p.Ecrire(CHEVRON, new RectF(droite - 12, r.H, droite + 2, r.B), Theme.MenuChevron, sel ? Theme.Texte : Theme.Texte3, DirectWrite.ALIGNE_CENTRE, false);
                droite -= 18;
            }
            else if (e.ADroite != null) droite = PeindreTouches(p, e.ADroite, droite, cy, sel) - Theme.ItemEcart;
            if (e.Detail != null)
            {
                float l = Pinceau.Largeur(e.Detail, Theme.Raccourci) + 1;
                p.Ecrire(e.Detail, new RectF(droite - l, r.H, droite, r.B), Theme.Raccourci, sel ? Theme.Texte : Theme.Texte3);
                droite -= l + Theme.ItemEcart / 2f;
            }
            p.Ecrire(Pinceau.Tronquer(e.Libelle, Theme.Menu, droite - x), new RectF(x, r.H + Theme.ItemMargeV, droite, r.B - Theme.ItemMargeV), Theme.Menu, encre);
        }

        static RectF Icone(float x, float cy) { return new RectF(x, cy - Theme.MenuIcone / 2f, x + Theme.MenuIcone, cy + Theme.MenuIcone / 2f); }

        // Dessine le raccourci en touches, à gauche de « droite ». Rend le bord gauche de la première.
        public static float PeindreTouches(Pinceau p, string raccourci, float droite, float cy, bool sel)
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

        // ---------- curseur ----------

        // Piste du curseur dans sa ligne.
        public static RectF Piste(RectF r, ElementMenu e, bool colonne)
        {
            float g = r.G + Theme.ItemMargeH + (colonne || e.Reglette.Glyphe != null ? Theme.MenuIcone + Theme.MenuIconeEcart : 0);
            if (!string.IsNullOrEmpty(e.Libelle)) g += Pinceau.Largeur(e.Libelle, Theme.Menu) + 12;
            float cy = (r.H + r.B) / 2, d = r.D - Theme.ItemMargeH - (e.Reglette.Dire == null ? 0 : Theme.RegletteValeur);
            return new RectF(g, cy - Theme.ReglettePiste / 2f, d, cy + Theme.ReglettePiste / 2f);
        }

        public static float ValeurEn(RectF piste, float x) { return Math.Max(0, Math.Min(1, (x - piste.G) / Math.Max(1, piste.D - piste.G))); }

        public static void PeindreReglette(Pinceau p, RectF r, ElementMenu e, bool colonne, float opacite)
        {
            float v = Math.Max(0, Math.Min(1, e.Reglette.Lire())), cy = (r.H + r.B) / 2, x = r.G + Theme.ItemMargeH;
            var piste = Piste(r, e, colonne);
            if (e.Reglette.Glyphe != null) p.Ecrire(e.Reglette.Glyphe(v), Icone(x, cy), Theme.MenuGlyphe, Theme.Texte2.Opacite(opacite), DirectWrite.ALIGNE_CENTRE, false);
            if (!string.IsNullOrEmpty(e.Libelle))
                p.Ecrire(e.Libelle, new RectF(e.Reglette.Glyphe != null || colonne ? x + Theme.MenuIcone + Theme.MenuIconeEcart : x, r.H, piste.G, r.B), Theme.Menu, Theme.Texte.Opacite(opacite));
            float rayon = Theme.ReglettePiste / 2f, xv = piste.G + (piste.D - piste.G) * v;
            p.RemplirArrondi(piste, rayon, Theme.WidgetPiste.Opacite(opacite));
            if (v > 0) p.ArrondiDegrade(new RectF(piste.G, piste.H, Math.Max(piste.G + Theme.ReglettePiste, xv), piste.B), rayon, piste.G, 0, piste.D, 0, new[] { Theme.Accent.Opacite(opacite), Theme.MenuSelectionHaut.Opacite(opacite) }, new[] { 0f, 1f });
            p.Disque(xv, cy + 1, Theme.RegletteBouton / 2f + 1, Theme.DockOmbre.Opacite(opacite));
            p.Disque(xv, cy, Theme.RegletteBouton / 2f, Theme.Texte.Opacite(opacite));
            if (e.Reglette.Dire != null)
                p.Ecrire(e.Reglette.Dire(v), new RectF(piste.D + 8, r.H, r.D - Theme.ItemMargeH + 2, r.B), Theme.Raccourci, Theme.Texte2.Opacite(opacite), DirectWrite.ALIGNE_FIN, true);
        }
    }
}
