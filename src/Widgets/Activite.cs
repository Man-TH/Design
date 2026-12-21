using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Design.Interface;
using Design.Natif;

namespace Design.Widgets
{
    // Activité : chaque cœur logique est une colonne qui se remplit et passe du bleu au blanc avec sa charge.
    // En grand, une courbe des deux dernières minutes.
    public sealed class Activite : Widget
    {
        const int POINTS = 60;
        long inactif0, total0;
        readonly Queue<float> processeur = new Queue<float>();
        Coeurs coeurs;

        public override string Cle { get { return "activite"; } }
        public override string Nom { get { return Langue.T("Activité", "Activity"); } }
        public override Format[] Formats { get { return new[] { Format.Moyen, Format.Grand }; } }
        public override bool ADroite { get { return true; } }
        public override TimeSpan Rythme { get { return TimeSpan.FromSeconds(2); } }
        public override Action Ouvrir { get { return delegate { Natif.Applications.Lancer("taskmgr.exe"); }; } }

        public override void Demarrer() { if (coeurs == null) coeurs = new Coeurs(); }
        public override void Arreter() { processeur.Clear(); total0 = 0; coeurs = null; }

        public override void Relire(DateTime t)
        {
            long i, n, u;
            if (Win32.GetSystemTimes(out i, out n, out u))
            {
                long total = n + u;   // le temps noyau compte l'inactivité
                if (total0 != 0 && total > total0) Ajouter(processeur, Math.Max(0, Math.Min(1, 1 - (i - inactif0) / (float)(total - total0))));
                inactif0 = i; total0 = total;
            }
            if (coeurs != null) coeurs.Relire();
        }

        static void Ajouter(Queue<float> q, float v) { q.Enqueue(v); while (q.Count > POINTS) q.Dequeue(); }

        static readonly Couleur Nuit = new Couleur(0x1C, 0x2A, 0x4A, 1f);

        // Couleur d'un cœur : bleu nuit au repos, cyan à mi-charge, presque blanc à pleine charge.
        public static Couleur Chaleur(float c)
        {
            return c < .5f ? Couleur.Entre(Nuit, Theme.Cyan, c * 2) : Couleur.Entre(Theme.Cyan, new Couleur(0xE8, 0xFB, 0xFF, 1f), (c - .5f) * 2);
        }

        // Colonnes et rangées pour n cœurs : le moins de rangées possible, sans case plus de 3,2 fois plus
        // haute que large.
        public static void Grille(int n, float largeur, float hauteur, float ecart, out int colonnes, out int rangees)
        {
            rangees = 1; colonnes = Math.Max(1, n);
            for (int r = 1; r <= Math.Max(1, n); r++)
            {
                int c = Math.Max(1, (n + r - 1) / r);
                float lc = (largeur - (c - 1) * ecart) / c, hc = (hauteur - (r - 1) * ecart) / r;
                rangees = r; colonnes = c;
                if (hc <= lc * 3.2f) break;
            }
        }

        public override void Peindre(Scene s)
        {
            float[] p = processeur.ToArray();
            float[] ch = coeurs == null ? new float[0] : coeurs.Charges;
            s.Fond(new Couleur(0x0E, 0x16, 0x2C, .70f), new Couleur(0x08, 0x0C, 0x18, .80f), 20);
            s.Halo(.15f, 1.05f, .9f, .6f, Theme.Cyan.Opacite(.10f));
            s.Texte(Langue.T("PROCESSEUR", "CPU"), s.G, s.H - 2, s.L / 2, Theme.WidgetLegendeGras, Theme.Cyan);
            s.Valeur(p.Length == 0 ? null : EtatPoste.Pourcent(p[p.Length - 1]), new RectF(s.G - 1, s.H + 12, s.G + 120, s.H + 46), Theme.WidgetGrand, Theme.Texte, DirectWrite.ALIGNE_DEBUT);
            if (ch.Length > 0)
            {
                int occupes = 0; foreach (var c in ch) if (c >= .5f) occupes++;
                s.Texte(ch.Length + Langue.T(" cœurs", " cores"), s.G + s.L / 2, s.H - 2, s.L / 2, Theme.WidgetLegende, Theme.Texte2, DirectWrite.ALIGNE_FIN);
                s.Texte(occupes == 0 ? Langue.T("tous au calme", "all idle") : occupes + Langue.T(" au travail", " busy"), s.G + s.L / 2, s.H + 14, s.L / 2, Theme.WidgetLegendeGras, occupes == 0 ? Theme.Texte3 : Theme.Cyan, DirectWrite.ALIGNE_FIN);
            }
            var zc = s.Grand ? new RectF(s.G, s.H + 58, s.D, s.H + 178) : new RectF(s.G, s.H + 52, s.D, s.B);
            if (ch.Length == 0) { s.Squelette(new RectF(zc.G, zc.B - 12, zc.D, zc.B)); }
            else Cellules(s, zc, ch);
            if (!s.Grand) return;
            var z = new RectF(s.G, s.H + 206, s.D, s.B);
            s.Texte(Langue.T("2 dernières minutes", "Last 2 minutes"), s.G, z.H - 20, s.L, Theme.WidgetLegende, Theme.Texte3);
            Lignes(s, z);
            s.Courbe(z, p, Theme.Cyan, 2, true);
        }

        static void Cellules(Scene s, RectF z, float[] ch)
        {
            const float E = 4;
            int col, rg;
            Grille(ch.Length, z.D - z.G, z.B - z.H, E, out col, out rg);
            float lc = (z.D - z.G - (col - 1) * E) / col, hc = (z.B - z.H - (rg - 1) * E) / rg, r = Math.Min(4, lc / 3);
            for (int i = 0; i < ch.Length; i++)
            {
                int cx = i % col, cy = i / col;
                var c = new RectF(z.G + cx * (lc + E), z.H + cy * (hc + E), z.G + cx * (lc + E) + lc, z.H + cy * (hc + E) + hc);
                s.P.RemplirArrondi(c, r, Theme.Texte.Opacite(.05f));
                float v = Scene.Borne(ch[i]), h = Math.Max(2, (c.B - c.H) * v);
                var plein = new RectF(c.G, c.B - h, c.D, c.B);
                s.P.ArrondiDegrade(plein, Math.Min(r, h / 2), 0, plein.H, 0, plein.B, new[] { Chaleur(v), Chaleur(v * .55f).Opacite(.85f) }, new[] { 0f, 1f });
                if (v >= .6f) s.P.Halo((c.G + c.D) / 2, plein.H, lc * .9f, 6, Chaleur(v).Opacite(.35f));
            }
        }

        public static void Lignes(Scene s, RectF z)
        {
            for (int i = 0; i <= 2; i++) s.P.Segment(z.G, z.H + (z.B - z.H) * i / 2f, z.D, z.H + (z.B - z.H) * i / 2f, 1, Theme.Texte.Opacite(i == 2 ? .16f : .07f));
        }

    }
}
