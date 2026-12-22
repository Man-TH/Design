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
            // Peu d'appareils : ils se partagent toute la largeur.
            int n = Math.Min(c.Count, colonnes);
            pl = s.L / n;
            for (int i = 0; i < n; i++) Case(s, s.G + pl * i, s.H, pl, ph, c[i]);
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

        // Ce qu'il faut savoir d'un appareil en un mot : à recharger d'abord, puis la charge en cours, puis l'heure d'un relevé
        // ancien. Une mesure de la veille ne se donne pas pour celle du moment.
        public static string Etat(Peripherique a)
        {
            if (a.Pourcent < 0) return a.Liaison;
            if (a.EnCharge) return Langue.T("En charge", "Charging");
            if (a.Pourcent < FAIBLE) return Langue.T("À recharger", "Charge soon");
            if (a.Releve.HasValue) return Langue.T("à ", "at ") + Langue.HeureMinute(a.Releve.Value);
            return a.Pourcent == 100 ? Langue.T("Pleine", "Full") : a.Liaison;
        }
        public const int FAIBLE = 20;

        // Une case par appareil : une pile assez grande pour porter son icône, remplie selon la charge, puis la charge, le nom
        // et l'état. Sans batterie, la même silhouette vide. null : pas encore de relevé.
        static void Case(Scene s, float x, float y, float l, float h, Peripherique a)
        {
            const float TEXTES = 45, LP = 42, R = 11;
            float cx = x + l / 2, haut = y + 3, bas = y + h - TEXTES;
            var corps = new RectF(cx - LP / 2, haut, cx + LP / 2, bas);
            if (a == null)
            {
                s.P.RemplirArrondi(corps, R, Theme.Texte.Opacite(.06f));
                s.Glyphe(Silhouettes[(int)(x / Math.Max(1, l)) % 4], cx, (haut + bas) / 2, Theme.WidgetGlypheGrand, Theme.Texte.Opacite(.20f));
                s.Squelette(new RectF(cx - 18, bas + 8, cx + 18, bas + 16));
                return;
            }
            bool pile = a.Pourcent >= 0, faible = pile && a.Pourcent < FAIBLE && !a.EnCharge;
            var coul = pile ? CouleurDe(a.Pourcent) : Theme.Gris;
            if (pile) s.P.RemplirArrondi(new RectF(cx - 7, haut - 4, cx + 7, haut + 2), 2, Theme.Texte.Opacite(.30f));
            s.P.RemplirArrondi(corps, R, Theme.Texte.Opacite(pile ? .09f : .05f));
            if (a.Pourcent > 0)
            {
                float hr = Math.Max(7, (corps.B - corps.H - 5) * a.Pourcent / 100f);
                var r = new RectF(corps.G + 2.5f, corps.B - 2.5f - hr, corps.D - 2.5f, corps.B - 2.5f);
                float k = a.Releve.HasValue ? .55f : 1;   // un relevé ancien s'estompe
                s.P.ArrondiDegrade(r, Math.Min(R - 2.5f, hr / 2), 0, r.H, 0, r.B, new[] { Scene.Nuance(coul, .22f).Opacite(k), Scene.Nuance(coul, -.18f).Opacite(k) }, new[] { 0f, 1f });
            }
            s.P.ContourArrondi(corps, R, Theme.Texte.Opacite(pile ? .28f : .14f), 1);
            float cy = (haut + bas) / 2;
            s.Glyphe(GlypheDe(a.Genre), cx, a.EnCharge ? cy - 8 : cy, Theme.WidgetGlypheGrand, Theme.Texte.Opacite(pile ? .95f : .55f));
            if (a.EnCharge) s.Glyphe("\uE945", cx, cy + 13, Theme.WidgetGlyphePetit, Theme.Texte);
            float yt = bas + 3;
            if (pile) s.Ecrire(a.Pourcent + Langue.PourCent, new RectF(x, yt, x + l, yt + 15), Theme.WidgetGras, Theme.Texte, DirectWrite.ALIGNE_CENTRE);
            s.Ecrire(a.Nom, new RectF(x + 2, yt + 14, x + l - 2, yt + 28), Theme.WidgetLegende, Theme.Texte2, DirectWrite.ALIGNE_CENTRE);
            s.Ecrire(Etat(a), new RectF(x + 2, yt + 27, x + l - 2, yt + 41), Theme.WidgetLegende, faible ? coul : Theme.Texte3, DirectWrite.ALIGNE_CENTRE);
        }

        // Grand : une ligne par appareil, autant que la hauteur le permet.
        void PeindreListe(Scene s, List<Peripherique> c)
        {
            s.Texte(Langue.T("Appareils", "Devices"), s.G, s.H - 2, s.L, Theme.WidgetTitre, Theme.Texte);
            if (c != null && c.Count == 0) { s.Consigne(new RectF(s.G, s.H + 30, s.D, s.B), Theme.Vert, Langue.T("Aucun appareil", "No devices"), Langue.T("Souris, claviers, casques et micros reliés s’affichent ici", "Connected mice, keyboards, headphones and microphones appear here"), Langue.T("Appareils", "Devices"), delegate { Natif.Applications.Lancer("ms-settings:devices"); }); return; }
            float y = s.H + 26;
            // Peu d'appareils : les lignes s'espacent pour occuper la carte.
            float LIGNE = c == null ? 38 : Math.Max(38, Math.Min(56, (s.B - y) / c.Count));
            int n = (int)((s.B - y + .5f) / LIGNE);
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
                    float lt = Scene.Largeur(pc, Theme.WidgetLegendeGras) + 1;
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
                s.Ecrire(Etat(a), new RectF(x0, cy + 1, droite, cy + 15), Theme.WidgetLegende, Theme.Texte2);
            }
        }
    }
}
