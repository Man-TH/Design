using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using Design.Interface;
using Design.Natif;

namespace Design.Widgets
{
    // Les cinq couleurs dominantes du fond d'écran (k-moyennes sur une vignette de 64 px). Un clic copie le
    // code de la couleur. Relue toutes les heures.
    public sealed class Palette : Widget
    {
        public const int N = 5;
        string fond;
        List<Couleur> couleurs;
        List<float> parts;

        public override string Cle { get { return "palette"; } }
        public override string Nom { get { return Langue.T("Palette du fond d’écran", "Wallpaper palette"); } }
        public override Format[] Formats { get { return new[] { Format.Moyen, Format.Petit }; } }
        public override bool Lent { get { return true; } }
        public override TimeSpan Rythme { get { return TimeSpan.FromHours(1); } }
        public override Action Ouvrir { get { return delegate { Applications.Lancer("ms-settings:personalization-background"); }; } }

        public override void Relire(DateTime t)
        {
            var sb = new StringBuilder(260);
            if (!SystemParametersInfo(0x73, sb.Capacity, sb, 0)) return;   // SPI_GETDESKWALLPAPER
            string f = sb.ToString();
            if (f == fond && couleurs != null) return;
            List<Couleur> c = null; var pa = new List<float>();
            if (f.Length > 0)
            {
                var v = Applications.Vignette(f, 64);
                if (v != null) c = Dominantes(v.Pixels, N, pa);
            }
            lock (this) { fond = f; couleurs = c; parts = pa; }
        }

        // Couleurs dominantes, de la plus fréquente à la moins fréquente. Les pixels transparents sont
        // ignorés.
        public static List<Couleur> Dominantes(byte[] bgra, int n) { return Dominantes(bgra, n, null); }

        // Idem, avec la part de l'image couverte par chaque couleur dans « parts ».
        public static List<Couleur> Dominantes(byte[] bgra, int n, List<float> parts)
        {
            if (parts != null) parts.Clear();
            var px = new List<float[]>();
            for (int i = 0; i + 3 < bgra.Length; i += 4) if (bgra[i + 3] > 200) px.Add(new float[] { bgra[i + 2], bgra[i + 1], bgra[i] });
            var r = new List<Couleur>();
            if (px.Count == 0) return r;
            // Départ déterministe : des pixels pris à intervalles réguliers, par ordre de clarté.
            px.Sort((a, b) => (a[0] + a[1] + a[2]).CompareTo(b[0] + b[1] + b[2]));
            n = Math.Min(n, px.Count);
            var centres = new float[n][];
            for (int k = 0; k < n; k++) centres[k] = (float[])px[(int)((k + .5) * px.Count / n)].Clone();
            var compte = new int[n];
            for (int iter = 0; iter < 10; iter++)
            {
                var somme = new double[n, 3]; Array.Clear(compte, 0, n);
                foreach (var p in px)
                {
                    int best = 0; float bd = float.MaxValue;
                    for (int k = 0; k < n; k++)
                    {
                        float d = (p[0] - centres[k][0]) * (p[0] - centres[k][0]) + (p[1] - centres[k][1]) * (p[1] - centres[k][1]) + (p[2] - centres[k][2]) * (p[2] - centres[k][2]);
                        if (d < bd) { bd = d; best = k; }
                    }
                    compte[best]++; for (int j = 0; j < 3; j++) somme[best, j] += p[j];
                }
                for (int k = 0; k < n; k++) if (compte[k] > 0) for (int j = 0; j < 3; j++) centres[k][j] = (float)(somme[k, j] / compte[k]);
            }
            var ordre = new List<int>(); for (int k = 0; k < n; k++) if (compte[k] > 0) ordre.Add(k);
            ordre.Sort((a, b) => compte[b].CompareTo(compte[a]));
            foreach (var k in ordre)
            {
                r.Add(new Couleur((int)Math.Round(centres[k][0]), (int)Math.Round(centres[k][1]), (int)Math.Round(centres[k][2]), 1f));
                if (parts != null) parts.Add(compte[k] / (float)px.Count);
            }
            return r;
        }

        public static string Code(Couleur c)
        {
            return "#" + ((int)Math.Round(c.R * 255)).ToString("X2") + ((int)Math.Round(c.G * 255)).ToString("X2") + ((int)Math.Round(c.B * 255)).ToString("X2");
        }

        // Largeur des bandes : la part de chaque couleur, avec un minimum pour rester cliquable. La somme
        // fait 1.
        public static float[] Largeurs(IList<float> parts, float minimum)
        {
            int n = parts.Count;
            var l = new float[n];
            if (n == 0) return l;
            float reste = 1 - n * minimum, somme = 0;
            foreach (var p in parts) somme += Math.Max(0, p);
            for (int i = 0; i < n; i++) l[i] = minimum + (somme > 0 ? Math.Max(0, parts[i]) / somme : 1f / n) * Math.Max(0, reste);
            return l;
        }

        // Une bande par couleur, à sa part dans l'image, avec son code en noir ou en blanc selon la clarté.
        public override void Peindre(Scene s)
        {
            List<Couleur> c; List<float> pa; lock (this) { c = couleurs; pa = parts; }
            if (c == null || c.Count == 0)
            {
                if (fond == null) { s.Squelette(s.Contenu); return; }
                s.Texte("Palette", s.G, s.H - 2, s.L, Theme.WidgetTitre, Theme.Texte);
                float lp = (s.L - 4 * 6) / 5;
                for (int i = 0; i < 5; i++) s.Squelette(new RectF(s.G + i * (lp + 6), s.H + 22, s.G + i * (lp + 6) + lp, s.H + 58), Theme.Texte, .07f + .03f * i);
                s.Consigne(new RectF(s.G, s.H + 64, s.D, s.B), Theme.Gris, Langue.T("Fond sans image", "No wallpaper image"), Langue.T("Couleur unie ou diaporama", "Solid color or slideshow"), null, null);
                return;
            }
            int n = c.Count;
            var larg = Largeurs(pa != null && pa.Count == n ? pa : new List<float>(new float[n]), s.Petit ? .12f : .1f);
            float depart = 0;
            for (int i = 0; i < n; i++)
            {
                float a = depart, z = depart + larg[i]; depart = z;
                RectF b = s.Petit
                    ? new RectF(s.Cadre.G, s.Cadre.H + (s.Cadre.B - s.Cadre.H) * a, s.Cadre.D, s.Cadre.H + (s.Cadre.B - s.Cadre.H) * z)
                    : new RectF(s.Cadre.G + (s.Cadre.D - s.Cadre.G) * a, s.Cadre.H, s.Cadre.G + (s.Cadre.D - s.Cadre.G) * z, s.Cadre.B);
                s.P.Remplir(b, c[i]);
                string code = Code(c[i]), sous = "c:" + code;
                bool clair = .299f * c[i].R + .587f * c[i].G + .114f * c[i].B > .6f;
                var encre = clair ? new Couleur(0, 0, 0, .78f) : new Couleur(255, 255, 255, .92f);
                string partTexte = pa != null && pa.Count == n ? Math.Round(pa[i] * 100) + Langue.PourCent : null;
                if (s.Petit)
                {
                    s.Ecrire(s.Survol(sous) ? Langue.T("Copier ", "Copy ") + code : code, new RectF(b.G + 14, b.H, b.D - 14, b.B), Theme.WidgetLegendeGras, encre);
                    if (partTexte != null) s.Ecrire(partTexte, new RectF(b.G + 14, b.H, b.D - 14, b.B), Theme.WidgetLegende, encre.Opacite(.7f), DirectWrite.ALIGNE_FIN);
                }
                else
                {
                    // Une bande trop étroite n'affiche pas son code ; un clic le copie quand même.
                    if (Scene.Largeur(code, Theme.WidgetLegendeGras) + 8 <= b.D - b.G) s.Ecrire(code, new RectF(b.G, b.B - 30, b.D, b.B - 12), Theme.WidgetLegendeGras, encre, DirectWrite.ALIGNE_CENTRE);
                    if (partTexte != null) s.Ecrire(s.Survol(sous) ? Langue.T("Copier", "Copy") : partTexte, new RectF(b.G, b.B - 46, b.D, b.B - 30), Theme.WidgetLegende, encre.Opacite(.7f), DirectWrite.ALIGNE_CENTRE);
                }
                s.Zone(sous, b, delegate { PressePapiers.Ecrire(s.Fenetre, code); });
            }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SystemParametersInfo(int action, int param, StringBuilder valeur, int ini);
    }
}
