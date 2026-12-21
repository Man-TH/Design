using System;
using System.Collections.Generic;
using System.IO;
using Design.Interface;
using Design.Natif;

namespace Design.Widgets
{
    // Une photo du dossier Images, la même toute la journée. Le dossier est parcouru une fois par jour (5 000
    // fichiers au plus, sans les captures). Un clic l'ouvre.
    public sealed class PhotoDuJour : Widget
    {
        const int SOURCE = 640, MAX_FICHIERS = 5000;
        static readonly string[] Extensions = { ".jpg", ".jpeg", ".png", ".heic", ".webp", ".bmp", ".gif" };
        internal DateTime jour = DateTime.MinValue;
        string chemin;
        internal ImagePixels image;
        internal DateTime date;
        readonly Dictionary<Format, ImagePixels> recadrees = new Dictionary<Format, ImagePixels>();

        public override string Cle { get { return "photo"; } }
        public override string Nom { get { return Langue.T("Photo du jour", "Photo of the day"); } }
        public override Format[] Formats { get { return new[] { Format.Moyen, Format.Petit, Format.Grand }; } }
        public override bool Lent { get { return true; } }
        public override TimeSpan Rythme { get { return TimeSpan.FromHours(1); } }
        public override Action Ouvrir { get { return delegate { if (chemin != null) Applications.Lancer(chemin); }; } }

        public override void Arreter() { image = null; jour = DateTime.MinValue; }

        public override void Relire(DateTime t)
        {
            if (t.Date == jour && image != null) return;
            string dossier = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            var photos = new List<string>();
            try
            {
                foreach (var f in Directory.EnumerateFiles(dossier, "*", SearchOption.AllDirectories))
                {
                    if (f.IndexOf("Screenshots", StringComparison.OrdinalIgnoreCase) >= 0 || f.IndexOf("Captures", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    if (Array.IndexOf(Extensions, Path.GetExtension(f).ToLowerInvariant()) < 0) continue;
                    photos.Add(f);
                    if (photos.Count >= MAX_FICHIERS) break;
                }
            }
            catch (Exception e) { Journal.Erreur("Photo du jour : " + e.Message); }
            photos.Sort(StringComparer.OrdinalIgnoreCase);
            string c = photos.Count == 0 ? null : photos[Choix(t.Date, photos.Count)];
            ImagePixels im = null;
            if (c != null)
            {
                im = Applications.Vignette(c, SOURCE);
            }
            lock (this) { chemin = c; image = im; jour = t.Date; date = c == null ? DateTime.MinValue : File.GetLastWriteTime(c); recadrees.Clear(); }
        }

        // La même toute la journée, une autre le lendemain.
        public static int Choix(DateTime jour, int n)
        {
            uint h = (uint)(jour.Year * 372 + jour.Month * 31 + jour.Day);
            h = h * 2654435761u; h ^= h >> 16;
            return (int)(h % (uint)n);
        }

        // Partie centrale de l'image aux proportions de la carte.
        public static ImagePixels Recadrer(ImagePixels v, int l, int h)
        {
            double k = Math.Max(l / (double)v.Largeur, h / (double)v.Hauteur);
            int sx = (int)Math.Round(l / k), sy = (int)Math.Round(h / k), x0 = (v.Largeur - sx) / 2, y0 = (v.Hauteur - sy) / 2;
            var p = new byte[l * h * 4];
            for (int y = 0; y < h; y++)
            {
                int yy = Math.Min(v.Hauteur - 1, y0 + (int)(y / k));
                for (int x = 0; x < l; x++)
                {
                    int xx = Math.Min(v.Largeur - 1, x0 + (int)(x / k));
                    Buffer.BlockCopy(v.Pixels, (yy * v.Largeur + xx) * 4, p, (y * l + x) * 4, 4);
                }
            }
            return new ImagePixels(l, h, p);
        }

        // Crête d'esquisse : ligne brisée en fractions de la carte.
        static void Crete(Scene s, float[] fx, float[] fy, Couleur c)
        {
            var r = s.Cadre;
            var xs = new float[fx.Length]; var ys = new float[fy.Length];
            for (int i = 0; i < fx.Length; i++) { xs[i] = r.G + (r.D - r.G) * fx[i]; ys[i] = r.H + (r.B - r.H) * fy[i]; }
            s.P.Aire(xs, ys, r.B, r.H, c, r.B, c);
        }

        public override void Peindre(Scene s)
        {
            ImagePixels im; DateTime d; bool lu;
            lock (this) { im = image; d = date; lu = jour != DateTime.MinValue; }
            if (im == null)
            {
                s.Fond(new Couleur(0x5A, 0xC8, 0xFA, .25f), new Couleur(0x10, 0x30, 0x4A, .5f), 30);
                if (!lu) { s.Squelette(s.Contenu); return; }
                // Sans photo : un paysage esquissé et une consigne.
                var c = s.Cadre;
                float lc = c.D - c.G, hc = c.B - c.H, sol = c.H + hc * .72f;
                s.P.Halo(c.G + lc * .72f, c.H + hc * .3f, lc * .16f, lc * .16f, Theme.Cyan.Opacite(.22f));
                s.P.Disque(c.G + lc * .72f, c.H + hc * .3f, Math.Min(lc, hc) * .07f, Theme.Cyan.Opacite(.45f));
                Crete(s, new[] { 0f, .22f, .38f, .55f, .7f, 1f }, new[] { .78f, .52f, .62f, .44f, .58f, .7f }, Theme.Cyan.Opacite(.16f));
                Crete(s, new[] { 0f, .3f, .5f, .8f, 1f }, new[] { .86f, .66f, .8f, .62f, .76f }, Theme.Cyan.Opacite(.26f));
                s.P.Degrade(new RectF(c.G, sol, c.D, c.B), 0, sol, 0, c.B, new[] { new Couleur(0, 0, 0, 0), new Couleur(0, 0, 0, .45f) }, new[] { 0f, 1f });
                s.Consigne(s.Contenu, Theme.Cyan, Langue.T("Aucune photo", "No photos"), Langue.T("Le dossier Images est vide", "The Pictures folder is empty"), s.Petit ? null : Langue.T("Ouvrir Images", "Open Pictures"),
                    delegate { Applications.Lancer(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)); });
                return;
            }
            ImagePixels r;
            lock (this)
                if (!recadrees.TryGetValue(s.Format, out r))
                {
                    r = Recadrer(im, (int)(s.Cadre.D - s.Cadre.G) * 2, (int)(s.Cadre.B - s.Cadre.H) * 2);
                    recadrees[s.Format] = r;
                }
            s.P.Image(r, s.Cadre, 1);
            // Voile en bas, puis la légende.
            float hv = s.Petit ? 56 : 70;
            s.P.Degrade(new RectF(s.Cadre.G, s.Cadre.B - hv, s.Cadre.D, s.Cadre.B), 0, s.Cadre.B - hv, 0, s.Cadre.B, new[] { new Couleur(0, 0, 0, 0), new Couleur(0, 0, 0, .62f) }, new[] { 0f, 1f });
            s.Texte(Langue.T("EN VEDETTE", "FEATURED"), s.G, s.B - 32, s.L, Theme.WidgetLegendeGras, Theme.Texte2);
            string m = d.ToString("MMMM yyyy", Langue.Culture);
            s.Texte(char.ToUpper(m[0]) + m.Substring(1), s.G, s.B - 17, s.L, Theme.WidgetGras, Theme.Texte);
        }
    }
}
