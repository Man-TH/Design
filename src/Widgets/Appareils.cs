using System;
using System.Collections.Generic;
using Design.Interface;
using Design.Natif;

namespace Design.Widgets
{
    // Appareils reliés au PC et leur charge, la plus basse en premier. Le relevé est partagé avec l'île
    // (SuiviAppareils).
    public sealed class Appareils : Widget
    {
        internal List<Peripherique> charges;

        public override string Cle { get { return "batteries"; } }   // ancienne clé, gardée pour ne pas perdre la place et la taille choisies
        public override string Nom { get { return Langue.T("Appareils", "Devices"); } }
        public override Format[] Formats { get { return new[] { Format.Moyen, Format.Petit, Format.Grand }; } }
        public override bool ADroite { get { return true; } }
        public override Action Ouvrir { get { return delegate { Natif.Applications.Lancer("ms-settings:devices"); }; } }

        public override void Demarrer() { SuiviAppareils.Commun.Change += Change; SuiviAppareils.Commun.Demarrer(); }
        public override void Arreter() { SuiviAppareils.Commun.Change -= Change; SuiviAppareils.Commun.Arreter(); }

        // Dernier relevé. Avant le premier, on garde les données en place (galerie, essais).
        public override void Relire(DateTime t)
        {
            var c = SuiviAppareils.Commun.Liste;
            if (c != null) lock (this) charges = c;
        }

        static readonly string[] Silhouettes = { "\uE962", "\uE765", "\uE7F6", "\uE7FC" };   // souris, clavier, casque, manette

        public static string GlypheDe(GenreAppareil g)
        {
            switch (g)
            {
                case GenreAppareil.Souris: return "\uE962";
                case GenreAppareil.Clavier: return "\uE765";
                case GenreAppareil.Casque: return "\uE7F6";
                case GenreAppareil.Enceinte: return "\uE7F5";
                case GenreAppareil.Micro: return "\uE720";
                case GenreAppareil.Manette: return "\uE7FC";
                case GenreAppareil.Ecran: return "\uE7F4";
                case GenreAppareil.Poste: return "\uE83F";
                default: return "\uE772";
            }
        }

        // Icône de la liaison, pour un appareil sans charge connue.
        public static string GlypheLiaison(string liaison)
        {
            if (liaison == "Bluetooth") return "\uE702";
            if (liaison == Langue.T("Récepteur", "Receiver") || liaison == Langue.T("Sans fil", "Wireless")) return "\uE701";
            if (liaison == "USB") return "\uECF0";
            return "\uE71B";   // câble, écran
        }

        public static Couleur CouleurDe(int pourcent) { return pourcent < 10 ? Theme.Rouge : pourcent < 20 ? Theme.Jaune : Theme.Vert; }

        public override void Peindre(Scene s)
        {
            List<Peripherique> c;
            lock (this) c = charges;
            if (s.Format == Format.Grand) { PeindreListe(s, c); return; }
            int colonnes = s.Petit ? 2 : 4;
            float pl = s.L / colonnes, ph = s.B - s.H;
            if (c == null) { for (int i = 0; i < colonnes; i++) Case(s, s.G + pl * i, s.H, pl, ph, null); return; }
            if (c.Count == 0) { Vide(s); return; }
            for (int i = 0; i < c.Count && i < colonnes; i++) Case(s, s.G + pl * i, s.H, pl, ph, c[i]);
        }

        void Vide(Scene s)
        {
            s.Texte(Langue.T("Appareils", "Devices"), s.G, s.H - 2, s.L, Theme.WidgetTitre, Theme.Texte);
            float hs = s.Petit ? 40 : 56;
            for (int i = 0; i < (s.Petit ? 2 : 4); i++)
            {
                float cx = s.G + (s.Petit ? s.L / 2 : s.L / 4) * (i + .5f), cy = s.H + 22 + hs / 2;
                s.Glyphe(Silhouettes[i], cx, cy - 6, Theme.WidgetGlypheGrand, Theme.Texte.Opacite(.20f));
                s.Squelette(new RectF(cx - 14, cy + 16, cx + 14, cy + 20), Theme.Vert, .18f);
            }
            s.Consigne(new RectF(s.G, s.H + 26 + hs, s.D, s.B), Theme.Vert, Langue.T("Aucun appareil", "No devices"), s.Petit ? null : Langue.T("Souris, claviers, casques et micros reliés s’affichent ici", "Connected mice, keyboards, headphones and microphones appear here"), s.Petit ? null : Langue.T("Appareils", "Devices"),
                delegate { Natif.Applications.Lancer("ms-settings:devices"); });
        }

        // Une case par appareil : son icône, une pile remplie selon la charge (jaune sous 20 %, rouge sous 10
        // %, éclair en charge), puis le nom. Sans charge connue, sa liaison remplace la pile. null : pas
        // encore de relevé.
        static void Case(Scene s, float x, float y, float l, float h, Peripherique a)
        {
            float lp = 22, hp = Math.Min(48, h - 46), cx = x + l / 2;
            float haut = y + 26, bas = haut + hp;
            if (a == null)
            {
                s.Glyphe(Silhouettes[(int)(x / Math.Max(1, l)) % 4], cx, y + 9, Theme.WidgetGlyphe, Theme.Texte.Opacite(.25f));
                s.P.RemplirArrondi(new RectF(cx - lp / 2, haut, cx + lp / 2, bas), 6, Theme.Texte.Opacite(.08f));
                s.Squelette(new RectF(cx - 16, bas + 6, cx + 16, bas + 14));
                return;
            }
            s.Glyphe(GlypheDe(a.Genre), cx, y + 9, Theme.WidgetGlyphe, Theme.Texte2);
            var corps = new RectF(cx - lp / 2, haut, cx + lp / 2, bas);
            if (a.Pourcent >= 0)
            {
                var coul = CouleurDe(a.Pourcent);
                s.P.RemplirArrondi(new RectF(cx - 4, haut - 3, cx + 4, haut + 1), 1.5f, Theme.Texte.Opacite(.35f));
                s.P.RemplirArrondi(corps, 6, Theme.Texte.Opacite(.10f));
                s.P.ContourArrondi(corps, 6, Theme.Texte.Opacite(.30f), 1);
                if (a.Pourcent > 0)
                {
                    float hr = Math.Max(4, (hp - 4) * a.Pourcent / 100f);
                    var r = new RectF(corps.G + 2, corps.B - 2 - hr, corps.D - 2, corps.B - 2);
                    s.P.ArrondiDegrade(r, 4, 0, r.H, 0, r.B, new[] { Scene.Nuance(coul, .2f), coul }, new[] { 0f, 1f });
                }
                if (a.EnCharge) s.Glyphe("\uE945", cx, (haut + bas) / 2, Theme.WidgetGlyphePetit, Theme.Texte);
                s.Ecrire(a.Pourcent + Langue.PourCent, new RectF(x, bas + 3, x + l, bas + 19), Theme.WidgetLegendeGras, Theme.Texte, DirectWrite.ALIGNE_CENTRE);
            }
            else
            {
                // Pastille de la liaison, à la place de la pile.
                float r = 15, cy = (haut + bas) / 2;
                s.P.Disque(cx, cy, r, Theme.Texte.Opacite(.08f));
                s.P.ContourArrondi(new RectF(cx - r, cy - r, cx + r, cy + r), r, Theme.Texte.Opacite(.22f), 1);
                s.Glyphe(GlypheLiaison(a.Liaison), cx, cy, Theme.WidgetGlyphe, Theme.Texte2);
                s.Ecrire(a.Liaison, new RectF(x, bas + 3, x + l, bas + 19), Theme.WidgetLegendeGras, Theme.Texte2, DirectWrite.ALIGNE_CENTRE);
            }
            s.Ecrire(Pinceau.Tronquer(a.Nom, Theme.WidgetLegende, l - 6), new RectF(x + 2, bas + 17, x + l - 2, bas + 32), Theme.WidgetLegende, Theme.Texte2, DirectWrite.ALIGNE_CENTRE);
        }

        // Grand : une ligne par appareil, autant que la hauteur le permet.
        void PeindreListe(Scene s, List<Peripherique> c)
        {
            s.Texte(Langue.T("Appareils", "Devices"), s.G, s.H - 2, s.L, Theme.WidgetTitre, Theme.Texte);
            if (c != null && c.Count == 0) { s.Consigne(new RectF(s.G, s.H + 30, s.D, s.B), Theme.Vert, Langue.T("Aucun appareil", "No devices"), Langue.T("Souris, claviers, casques et micros reliés s’affichent ici", "Connected mice, keyboards, headphones and microphones appear here"), Langue.T("Appareils", "Devices"), delegate { Natif.Applications.Lancer("ms-settings:devices"); }); return; }
            const float LIGNE = 38;
            float y = s.H + 26;
            int n = (int)((s.B - y) / LIGNE);
            for (int i = 0; i < n; i++, y += LIGNE)
            {
                var a = c == null ? null : i < c.Count ? c[i] : null;
                if (c != null && a == null) break;
                float cy = y + LIGNE / 2;
                s.P.Disque(s.G + 15, cy, 15, Theme.Texte.Opacite(.08f));
                if (a == null) { s.Squelette(new RectF(s.G + 40, cy - 5, s.G + 160, cy + 5)); continue; }
                s.Glyphe(GlypheDe(a.Genre), s.G + 15, cy, Theme.WidgetGlyphe, Theme.Texte);
                float droite = s.D;
                if (a.Pourcent >= 0)
                {
                    string pc = a.Pourcent + Langue.PourCent;
                    float lt = Scene.Largeur(pc, Theme.WidgetLegendeGras);
                    s.Ecrire(pc, new RectF(droite - lt, cy - 8, droite, cy + 8), Theme.WidgetLegendeGras, Theme.Texte, DirectWrite.ALIGNE_FIN);
                    var jauge = new RectF(droite - lt - 72, cy - 3, droite - lt - 10, cy + 3);
                    var coul = CouleurDe(a.Pourcent);
                    s.Barre(jauge, a.Pourcent / 100f, Theme.Texte.Opacite(.12f), Scene.Nuance(coul, .2f), coul);
                    if (a.EnCharge) s.Glyphe("\uE945", jauge.G - 10, cy, Theme.WidgetGlyphePetit, Theme.Texte);
                    droite = jauge.G - (a.EnCharge ? 20 : 10);
                }
                else
                {
                    s.Glyphe(GlypheLiaison(a.Liaison), droite - 8, cy, Theme.WidgetGlyphePetit, Theme.Texte2);
                    droite -= 24;
                }
                float x0 = s.G + 40;
                s.Ecrire(Pinceau.Tronquer(a.Nom, Theme.WidgetTexte, droite - x0), new RectF(x0, cy - 15, droite, cy + 2), Theme.WidgetTexte, Theme.Texte);
                s.Ecrire(a.Liaison, new RectF(x0, cy + 1, droite, cy + 15), Theme.WidgetLegende, Theme.Texte2);
            }
        }
    }
}
