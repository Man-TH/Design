using System;
using Design.Interface;
using Design.Natif;

namespace Design.Widgets
{
    // Dessins partagés par plusieurs widgets : icônes météo, ciel, cadran d'horloge. Les polices d'icônes de
    // Windows ne les ont pas.
    public static class Pictos
    {
        // Icône météo de côté « t » centrée sur (cx, cy). Mêmes numéros que Meteo : 0 soleil, 1 lune, 2
        // soleil voilé, 3 lune voilée, 4 nuages, 5 brouillard, 6 pluie, 7 neige, 8 orage.
        public static void Meteo(Pinceau p, int icone, float cx, float cy, float t)
        {
            float u = t / 24f;
            bool voile = icone == 2 || icone == 3;
            if (icone == 0) Soleil(p, cx, cy, 5.6f * u);
            if (icone == 2) Soleil(p, cx - 3.6f * u, cy - 3.6f * u, 4.4f * u);
            if (icone == 1 || icone == 3) p.Lune(voile ? cx - 3.5f * u : cx, voile ? cy - 3.5f * u : cy, (voile ? 5.6f : 7.2f) * u, .82f, Theme.LuneClaire, new Couleur(0, 0, 0, 0));
            if (icone >= 2 && icone != 5) Nuage(p, cx + (voile ? 2 * u : 0), cy + (icone <= 4 ? 2 * u : -1.5f * u), u * (voile ? .9f : 1));
            if (icone == 5)
            {
                Nuage(p, cx, cy - 2.5f * u, u * .85f);
                for (int i = 0; i < 2; i++) p.Segment(cx - 8 * u + i * 3 * u, cy + 5 * u + i * 3.2f * u, cx + 6 * u + i * 2 * u, cy + 5 * u + i * 3.2f * u, 1.7f * u, Theme.NuageOmbre);
            }
            if (icone == 6) for (int i = -1; i <= 1; i++) p.Segment(cx + i * 4.2f * u + 1.2f * u, cy + 6 * u, cx + i * 4.2f * u - .4f * u, cy + 10 * u, 1.8f * u, Theme.Pluie);
            if (icone == 7) for (int i = -1; i <= 1; i++) { p.Disque(cx + i * 4.2f * u, cy + 7.5f * u, 1.4f * u, Theme.Texte); p.Disque(cx + i * 4.2f * u + 2.1f * u, cy + 10.5f * u, 1.1f * u, Theme.Texte); }
            if (icone == 8)
            {
                var j = Theme.Soleil;
                p.Segment(cx + 1.5f * u, cy + 3.5f * u, cx - 2 * u, cy + 7.5f * u, 2 * u, j);
                p.Segment(cx - 2 * u, cy + 7.5f * u, cx + 2 * u, cy + 7.5f * u, 2 * u, j);
                p.Segment(cx + 2 * u, cy + 7.5f * u, cx - 1 * u, cy + 11.5f * u, 2 * u, j);
            }
        }

        static void Soleil(Pinceau p, float cx, float cy, float r)
        {
            p.Halo(cx, cy, r * 2.6f, r * 2.6f, Theme.Soleil.Opacite(.30f));
            for (int i = 0; i < 8; i++)
            {
                double a = i * Math.PI / 4;
                float s = (float)Math.Sin(a), c = (float)Math.Cos(a);
                p.Segment(cx + s * r * 1.45f, cy - c * r * 1.45f, cx + s * r * 1.9f, cy - c * r * 1.9f, r * .3f, Theme.Soleil);
            }
            p.Disque(cx, cy, r, Theme.Soleil);
            p.Disque(cx - r * .25f, cy - r * .25f, r * .45f, Theme.SoleilCoeur.Opacite(.55f));
        }

        // Nuage : une ombre décalée, puis le corps clair.
        static void Nuage(Pinceau p, float cx, float cy, float u)
        {
            Corps(p, cx + .6f * u, cy + 1.1f * u, u, Theme.NuageOmbre);
            Corps(p, cx, cy, u, Theme.NuageCouleur);
        }

        static void Corps(Pinceau p, float cx, float cy, float u, Couleur c)
        {
            p.Disque(cx - 4.2f * u, cy + 1 * u, 3.6f * u, c);
            p.Disque(cx + .8f * u, cy - 1.8f * u, 5.2f * u, c);
            p.Disque(cx + 5.6f * u, cy + 1.2f * u, 3.3f * u, c);
            p.RemplirArrondi(new RectF(cx - 7.8f * u, cy + 1 * u, cx + 8.9f * u, cy + 4.6f * u), 1.8f * u, c);
        }

        // Couleurs du ciel, en haut et en bas, pour ce temps, de jour ou de nuit.
        public static void Ciel(int icone, bool jour, out Couleur haut, out Couleur bas)
        {
            if (!jour && icone <= 3) { haut = new Couleur(0x0B, 0x12, 0x2E, .96f); bas = new Couleur(0x24, 0x2F, 0x5C, .96f); return; }
            switch (icone)
            {
                case 0: haut = new Couleur(0x1C, 0x6E, 0xD8, .95f); bas = new Couleur(0x5F, 0xAE, 0xF2, .95f); return;
                case 2: haut = new Couleur(0x2D, 0x6B, 0xB8, .95f); bas = new Couleur(0x7C, 0xA8, 0xD6, .95f); return;
                case 4: haut = new Couleur(0x47, 0x55, 0x69, .95f); bas = new Couleur(0x7D, 0x8B, 0x9E, .95f); return;
                case 5: haut = new Couleur(0x5C, 0x66, 0x70, .95f); bas = new Couleur(0x95, 0x9E, 0xA6, .95f); return;
                case 6: haut = new Couleur(0x26, 0x36, 0x4C, .95f); bas = new Couleur(0x4E, 0x63, 0x7C, .95f); return;
                case 7: haut = new Couleur(0x5D, 0x74, 0x94, .95f); bas = new Couleur(0x9F, 0xB3, 0xCC, .95f); return;
                default: haut = new Couleur(0x26, 0x20, 0x3E, .96f); bas = new Couleur(0x4E, 0x43, 0x70, .96f); return;
            }
        }

        // Atmosphère qui vit derrière la météo.
        public static Ambiance Vie(int icone, bool jour)
        {
            switch (icone)
            {
                case 0: case 1: return jour ? Ambiance.Soleil : Ambiance.Etoiles;
                case 2: case 3: return jour ? Ambiance.Nuages : Ambiance.Etoiles;
                case 4: case 5: return Ambiance.Nuages;
                case 6: return Ambiance.Pluie;
                case 7: return Ambiance.Neige;
                default: return Ambiance.Orage;
            }
        }

        public static Couleur TeinteVie(int icone)
        {
            if (icone <= 1) return new Couleur(255, 232, 178, .46f);
            return icone <= 5 ? new Couleur(255, 255, 255, .20f) : new Couleur(210, 228, 250, 1f);
        }

        // Étoiles à places fixes (graine).
        public static void Etoiles(Pinceau p, RectF z, int n, int graine)
        {
            uint h = (uint)graine * 2654435761u + 1;
            for (int i = 0; i < n; i++)
            {
                h ^= h << 13; h ^= h >> 17; h ^= h << 5; float a = (h % 10000) / 10000f;
                h ^= h << 13; h ^= h >> 17; h ^= h << 5; float b = (h % 10000) / 10000f;
                h ^= h << 13; h ^= h >> 17; h ^= h << 5; float c = (h % 10000) / 10000f;
                p.Disque(z.G + a * (z.D - z.G), z.H + b * (z.B - z.H), .6f + .8f * c, Theme.Texte.Opacite(.25f + .6f * c));
            }
        }

        // Cadran clair le jour, sombre la nuit. Pas de trotteuse : le widget se redessine à la minute.
        public static void Cadran(Pinceau p, DateTime t, float cx, float cy, float r) { Cadran(p, t, cx, cy, r, t.Hour >= 6 && t.Hour < 18); }

        // Idem, avec le jour ou la nuit imposés.
        public static void Cadran(Pinceau p, DateTime t, float cx, float cy, float r, bool jour)
        {
            var fond = jour ? new Couleur(0xF5, 0xF5, 0xF7, 1f) : new Couleur(0x1C, 0x1C, 0x1E, 1f);
            var encre = jour ? new Couleur(0x1C, 0x1C, 0x1E, 1f) : new Couleur(0xF5, 0xF5, 0xF7, 1f);
            var fin = encre.Opacite(.35f);
            p.Disque(cx, cy, r, fond);
            for (int i = 0; i < 60; i++)
            {
                if (i % 5 == 0) continue;
                double a = i * Math.PI / 30;
                float s = (float)Math.Sin(a), c = (float)Math.Cos(a);
                p.Segment(cx + s * (r - 3), cy - c * (r - 3), cx + s * (r - 6), cy - c * (r - 6), 1, fin);
            }
            // Chiffres à 21 % du rayon, posés à 77 %, pour que « 11 » et « 12 » restent séparés.
            var police = new Police(Theme.TITRE, r * .21f, Design.Natif.DirectWrite.GRAISSE_DEMI_GRAS);
            for (int h = 1; h <= 12; h++)
            {
                double a = h * Math.PI / 6;
                float x = cx + (float)Math.Sin(a) * r * .77f, y = cy - (float)Math.Cos(a) * r * .77f, l = r * .3f;
                p.Ecrire(h.ToString(), new RectF(x - l, y - l, x + l, y + l), police, encre, Design.Natif.DirectWrite.ALIGNE_CENTRE, true);
            }
            double m = (t.Minute + t.Second / 60.0) * Math.PI / 30, hh = ((t.Hour % 12) + t.Minute / 60.0) * Math.PI / 6;
            // Ombre des aiguilles, puis les aiguilles : tige fine, puis lame plus épaisse.
            var ombre = new Couleur(0, 0, 0, jour ? .16f : .45f);
            Aiguille(p, cx, cy + r * .03f, hh, r * .5f, r * .085f, r * .03f, r, ombre);
            Aiguille(p, cx, cy + r * .03f, m, r * .82f, r * .06f, r * .03f, r, ombre);
            Aiguille(p, cx, cy, hh, r * .5f, r * .085f, r * .03f, r, encre);
            Aiguille(p, cx, cy, m, r * .82f, r * .06f, r * .03f, r, encre);
            p.Disque(cx, cy, r * .07f, Theme.Orange);
            p.Disque(cx, cy, r * .028f, fond);
        }

        // Aiguille d'angle a, en radians depuis midi. La tige s'arrête à 14 % du rayon.
        static void Aiguille(Pinceau p, float cx, float cy, double a, float longueur, float lame, float tige, float r, Couleur c)
        {
            float s = (float)Math.Sin(a), k = (float)Math.Cos(a), coude = r * .14f;
            p.Segment(cx, cy, cx + s * coude, cy - k * coude, tige, c);
            p.Segment(cx + s * coude, cy - k * coude, cx + s * longueur, cy - k * longueur, lame, c);
        }
    }
}
