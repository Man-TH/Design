using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Design.Natif;

namespace Design.Interface
{
    // Dessine sur une toile : formes lissées et texte DirectWrite. Le texte est rendu en niveaux de gris dans
    // une image GDI partagée, puis composé dans la couleur voulue.
    public sealed unsafe class Pinceau : IDisposable
    {
        static IDWriteFactory texte;
        static readonly Dictionary<string, IDWriteTextFormat> formats = new Dictionary<string, IDWriteTextFormat>();
        static IDWriteTypography chiffresTabulaires;
        static Recepteur recepteur;

        readonly Toile toile;

        public Pinceau(Toile toile) { this.toile = toile; }

        // Pour une partie de la surface, posée en (x, y) : ce qu'il écrit se note dans le repère du pinceau entier.
        public Pinceau(Toile toile, Pinceau entier, float x, float y) : this(toile) { this.entier = entier; dx = x; dy = y; }
        readonly Pinceau entier;
        readonly float dx, dy;

        void NoterTexte(RectF r, string t)
        {
            if (entier != null) entier.NoterTexte(new RectF(r.G + dx, r.H + dy, r.D + dx, r.B + dy), t);
            else if (Textes != null) Textes.Add(new KeyValuePair<RectF, string>(r, t));
        }
        public Toile Toile { get { return toile; } }

        public static IDWriteFactory Texte
        {
            get { if (texte == null) texte = DirectWrite.CreerFabrique(); return texte; }
        }

        public void Remplir(RectF r, Couleur c) { toile.Rectangle(r, c); }
        public void RemplirArrondi(RectF r, float rayon, Couleur c) { toile.RectangleArrondi(r, rayon, c); }
        public void RemplirArrondiDegrade(RectF r, float rayon, Couleur haut, Couleur milieu, float part, Couleur bas, Couleur reflet)
        { toile.RectangleArrondiDegrade(r, rayon, haut, milieu, part, bas, reflet); }
        public void ContourArrondi(RectF r, float rayon, Couleur c, float epaisseur) { toile.Contour(r, rayon, epaisseur, c); }
        public void Disque(float cx, float cy, float rayon, Couleur c) { toile.Disque(cx, cy, rayon, c); }
        public void Segment(float x0, float y0, float x1, float y1, float epaisseur, Couleur c) { toile.Segment(x0, y0, x1, y1, epaisseur, c); }
        public void Aire(float[] xs, float[] ys, float reference, float g0, Couleur c0, float g1, Couleur c1) { toile.Aire(xs, ys, reference, g0, c0, g1, c1); }
        public void Trace(float[] xs, float[] ys, float epaisseur, Couleur c) { toile.Trace(xs, ys, epaisseur, c); }
        public void Degrade(RectF zone, float x0, float y0, float x1, float y1, Couleur[] c, float[] pos) { toile.Degrade(zone, x0, y0, x1, y1, c, pos); }
        public void Halo(float cx, float cy, float rx, float ry, Couleur c) { toile.Halo(cx, cy, rx, ry, c); }
        public void Arc(float cx, float cy, float rayon, float trait, float depart, float part, Couleur c0, Couleur c1) { toile.Arc(cx, cy, rayon, trait, depart, part, c0, c1); }
        public void ContourDegrade(RectF r, float rayon, float epaisseur, Couleur haut, Couleur bas) { toile.ContourDegrade(r, rayon, epaisseur, haut, bas); }
        public void VerreLiquide(RectF r, float rayon, float bande, float baseA, float eclat, float lentille) { toile.VerreLiquide(r, rayon, bande, Theme.VerreLumiere, baseA, eclat, lentille); }
        public void ArrondiDegrade(RectF r, float rayon, float x0, float y0, float x1, float y1, Couleur[] c, float[] pos) { toile.ArrondiDegrade(r, rayon, x0, y0, x1, y1, c, pos); }
        public void Decouper(RectF r, float rayon) { toile.Decouper(r, rayon); }
        public void LibererDecoupe() { toile.LibererDecoupe(); }
        public void Lune(float cx, float cy, float rayon, float phase, Couleur clair, Couleur sombre) { toile.Lune(cx, cy, rayon, phase, clair, sombre); }
        public void Anneau(float cx, float cy, float rayon, float trait, float part, Couleur c) { toile.Anneau(cx, cy, rayon, trait, part, c); }

        // Ombre au sens de CSS (« 0 décalage flou couleur ») sous un rectangle arrondi.
        public void Ombre(RectF r, float rayon, float decalage, float flou, Couleur c) { toile.Ombre(r, rayon, decalage, flou / 2, c, r, rayon); }

        static IDWriteTextFormat Format(Police p)
        {
            string cle = p.Famille + "|" + p.Taille + "|" + p.Graisse;
            IDWriteTextFormat f;
            if (!formats.TryGetValue(cle, out f))
            {
                Texte.CreateTextFormat(p.Famille, IntPtr.Zero, p.Graisse, 0, 5, p.Taille, Langue.Culture.Name, out f);
                f.SetWordWrapping(DirectWrite.SANS_RETOUR);
                formats[cle] = f;
            }
            return f;
        }

        static IDWriteTextLayout Mise(string t, Police p, float l, float h, bool tabulaires)
        {
            IDWriteTextLayout m;
            Texte.CreateTextLayout(t, t.Length, Format(p), l, h, out m);
            if (tabulaires)
            {
                if (chiffresTabulaires == null)
                {
                    Texte.CreateTypography(out chiffresTabulaires);
                    chiffresTabulaires.AddFontFeature(new FonctionPolice { Etiquette = DirectWrite.Etiquette("tnum"), Parametre = 1 });
                }
                m.SetTypography(chiffresTabulaires, new PlageTexte { Debut = 0, Longueur = (uint)t.Length });
            }
            return m;
        }

        static MesuresTexte Mesurer(string t, Police p, bool tabulaires)
        {
            var m = Mise(t, p, 4096f, 256f, tabulaires);
            try { MesuresTexte me; m.GetMetrics(out me); return me; }
            finally { Marshal.ReleaseComObject(m); }
        }

        public static float Largeur(string t, Police p) { return Largeur(t, p, false); }
        public static float Largeur(string t, Police p, bool tabulaires) { return Mesurer(t, p, tabulaires).LargeurAvecEspaces; }

        // Raccourcit le texte avec « … » pour tenir dans la largeur.
        public static string Tronquer(string t, Police p, float largeur, bool garderFin = false)
        {
            if (string.IsNullOrEmpty(t) || Largeur(t, p) <= largeur) return t;
            if (largeur <= 0 || Largeur("…", p) > largeur) return "";
            var d = Interface.Texte.Debuts(t);
            // Pendant la frappe, garde le texte autour du curseur.
            if (garderFin) return FinDeSaisie(t, p, largeur, d);
            int bas = 0, haut = d.Length - 1;
            while (bas < haut)
            {
                int m = (bas + haut + 1) / 2;
                if (Largeur(t.Substring(0, d[m]).TrimEnd() + "…", p) <= largeur) bas = m; else haut = m - 1;
            }
            return t.Substring(0, d[bas]).TrimEnd() + "…";
        }

        static string FinDeSaisie(string t, Police p, float largeur, int[] d)
        {
            int bas = 1, haut = d.Length;
            while (bas < haut)
            {
                int m = (bas + haut) / 2;
                if (Largeur("…" + t.Substring(d[m]), p) <= largeur) haut = m; else bas = m + 1;
            }
            return bas == d.Length ? "…" : "…" + t.Substring(d[bas]);
        }

        // Hauteur de ligne donnée par la police, le « normal » de CSS.
        public static float HauteurLigne(Police p) { return Mesurer("Ag", p, false).Hauteur; }

        // Textes du dernier dessin, gardés seulement quand un lecteur d'écran est à l'écoute.
        internal List<KeyValuePair<RectF, string>> Textes;

        // Écrit le texte dans la boîte, centré verticalement comme une ligne CSS.
        public void Ecrire(string t, RectF boite, Police p, Couleur c, int alignement, bool tabulaires)
        {
            if (p.Famille == Theme.ICONES && !string.IsNullOrEmpty(t)) t = DirectWrite.SansIconesAbsentes(t, IconePresente);
            if (string.IsNullOrEmpty(t)) return;
            if (p.Famille != Theme.ICONES) NoterTexte(boite, t);
            var m = Mise(t, p, boite.D - boite.G, boite.B - boite.H, tabulaires);
            try
            {
                m.SetTextAlignment(alignement);
                m.SetParagraphAlignment(DirectWrite.ALIGNE_CENTRE);
                if (recepteur == null) recepteur = new Recepteur();
                recepteur.Rendre(m, boite, toile, c);
            }
            finally { Marshal.ReleaseComObject(m); }
        }

        public void Ecrire(string t, RectF boite, Police p, Couleur c) { Ecrire(t, boite, p, c, DirectWrite.ALIGNE_DEBUT, false); }

        // Icônes présentes dans la police de ce Windows, lues une fois. Une absence va au journal.
        static readonly Dictionary<int, bool> icones = new Dictionary<int, bool>();
        static bool IconePresente(int code)
        {
            lock (icones)
            {
                bool present;
                if (icones.TryGetValue(code, out present)) return present;
                present = DirectWrite.CaracterePresent(Theme.ICONES, code);
                icones[code] = present;
                if (!present) Journal.Info("Icône U+" + code.ToString("X4") + " absente de " + Theme.ICONES + " : libellé seul");
                return present;
            }
        }

        // Pose une image à sa taille ou réduite par moyenne de surface : chaque pixel source compte pour la
        // part qui tombe dans le pixel de destination.
        public void Image(ImagePixels img, RectF r, float opacite) { Image(img, r, opacite, 0f); }

        // Icône carrée en mouvement : place et taille exactes, sans arrondi au pixel.
        public void ImageAuPoint(ImagePixels img, RectF r, float assombri)
        {
            if (img == null) return;
            if (img.Largeur != img.Hauteur) { Image(img, r, 1f, assombri); return; }
            var palier = img.Palier(Math.Max(r.D - r.G, r.B - r.H));
            toile.PoserAuPoint(palier.Bordee(), palier.Largeur, r, (uint)Math.Round(256 * (1f - Math.Max(0f, Math.Min(1f, assombri)))));
        }

        // assombri : part de noir, de 0 à 1. 0,5 donne l'icône pressée du Dock.
        public void Image(ImagePixels img, RectF r, float opacite, float assombri)
        {
            if (img == null) return;
            float clair = 1f - Math.Max(0f, Math.Min(1f, assombri));
            int l = (int)Math.Round(r.D - r.G), h = (int)Math.Round(r.B - r.H), x0 = (int)Math.Round(r.G), y0 = (int)Math.Round(r.H);
            if (l <= 0 || h <= 0) return;
            // Une icône carrée n'est réduite qu'une fois par taille ; l'agrandissement du dock redemande
            // toujours les mêmes.
            if (l == h && img.Largeur == img.Hauteur && l < img.Largeur) img = img.Reduite(l);
            if (img.Largeur == l && img.Hauteur == h)
            {
                var px0 = img.Pixels;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < l; x++)
                    {
                        int o = (y * l + x) * 4;
                        if (px0[o + 3] == 0) continue;
                        toile.PoserPremultiplie(x0 + x, y0 + y, Octet(px0[o] * clair), Octet(px0[o + 1] * clair), Octet(px0[o + 2] * clair), px0[o + 3], opacite);
                    }
                return;
            }
            var px = Poids(img.Largeur, l);
            var py = Poids(img.Hauteur, h);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < l; x++)
                {
                    float sb = 0, sg = 0, sr = 0, sa = 0;
                    foreach (var wy in py[y])
                        foreach (var wx in px[x])
                        {
                            float w = wx.Value * wy.Value;
                            int o = (wy.Key * img.Largeur + wx.Key) * 4;
                            sb += img.Pixels[o] * w; sg += img.Pixels[o + 1] * w; sr += img.Pixels[o + 2] * w; sa += img.Pixels[o + 3] * w;
                        }
                    toile.PoserPremultiplie(x0 + x, y0 + y, Octet(sb * clair), Octet(sg * clair), Octet(sr * clair), Octet(sa), opacite);
                }
        }

        static byte Octet(float v) { return (byte)(v < 0 ? 0 : v > 255 ? 255 : v + .5f); }

        // Pixels source couverts par chaque pixel de destination, avec leur poids (somme 1). Sans réduction,
        // le plus proche.
        static readonly Dictionary<long, List<KeyValuePair<int, float>>[]> poidsCalcules = new Dictionary<long, List<KeyValuePair<int, float>>[]>();

        public static List<KeyValuePair<int, float>>[] Poids(int source, int destination)
        {
            // Gardés par couple de tailles, pour les animations.
            long cle = (long)source << 32 | (uint)destination;
            List<KeyValuePair<int, float>>[] deja;
            if (poidsCalcules.TryGetValue(cle, out deja)) return deja;
            if (poidsCalcules.Count > 512) poidsCalcules.Clear();
            var calcules = CalculerPoids(source, destination);
            poidsCalcules[cle] = calcules;
            return calcules;
        }

        static List<KeyValuePair<int, float>>[] CalculerPoids(int source, int destination)
        {
            var p = new List<KeyValuePair<int, float>>[destination];
            float e = source / (float)destination;
            for (int d = 0; d < destination; d++)
            {
                p[d] = new List<KeyValuePair<int, float>>();
                if (e <= 1) { p[d].Add(new KeyValuePair<int, float>(Math.Min(source - 1, (int)((d + .5f) * e)), 1f)); continue; }
                float a = d * e, b = (d + 1) * e;
                for (int s = (int)a; s < b && s < source; s++)
                {
                    float w = (Math.Min(s + 1, b) - Math.Max(s, a)) / e;
                    if (w > 0) p[d].Add(new KeyValuePair<int, float>(s, w));
                }
            }
            return p;
        }

        public void Dispose() { }

        // Reçoit les glyphes de DirectWrite et les rend en blanc sur noir ; cette couverture est ensuite
        // composée sur la toile.
        sealed class Recepteur : IDWriteTextRenderer
        {
            const int MARGE = 4;
            IDWriteBitmapRenderTarget cible;
            IntPtr parametres, dc;
            int largeur, hauteur;
            int decalageX, decalageY;

            void Preparer(int l, int h)
            {
                if (cible == null)
                {
                    IDWriteGdiInterop gdi; Texte.GetGdiInterop(out gdi);
                    gdi.CreateBitmapRenderTarget(IntPtr.Zero, (uint)l, (uint)h, out cible);
                    cible.SetPixelsPerDip(1f);
                    Texte.CreateCustomRenderingParams(1.8f, .5f, 0f, DirectWrite.GEOMETRIE_RVB, DirectWrite.RENDU_NATUREL_SYMETRIQUE, out parametres);
                    largeur = l; hauteur = h;
                }
                else if (l > largeur || h > hauteur)
                {
                    largeur = Math.Max(l, largeur); hauteur = Math.Max(h, hauteur);
                    cible.Resize((uint)largeur, (uint)hauteur);
                }
                dc = cible.GetMemoryDC();
            }

            public void Rendre(IDWriteTextLayout m, RectF boite, Toile toile, Couleur c)
            {
                int x0 = (int)Math.Floor(boite.G) - MARGE, y0 = (int)Math.Floor(boite.H) - MARGE;
                int l = (int)Math.Ceiling(boite.D) - x0 + MARGE, h = (int)Math.Ceiling(boite.B) - y0 + MARGE;
                Preparer(l, h);
                Win32.BITMAP bm;
                IntPtr image = Win32.GetCurrentObject(dc, 7);
                Win32.GetObject(image, Marshal.SizeOf(typeof(Win32.BITMAP)), out bm);
                byte* bits = (byte*)bm.bmBits;
                for (int y = 0; y < h; y++) { byte* ligne = bits + (long)y * bm.bmWidthBytes; for (int i = 0; i < l * 4; i++) ligne[i] = 0; }
                decalageX = -x0; decalageY = -y0;
                m.Draw(IntPtr.Zero, this, boite.G, boite.H);
                toile.Masque(bits, bm.bmWidthBytes, l, h, x0, y0, c);
            }

            public int IsPixelSnappingDisabled(IntPtr contexte, out int desactive) { desactive = 0; return 0; }
            public int GetCurrentTransform(IntPtr contexte, out MatriceDW m) { m = new MatriceDW { M11 = 1, M22 = 1 }; return 0; }
            public int GetPixelsPerDip(IntPtr contexte, out float p) { p = 1f; return 0; }
            public int DrawGlyphRun(IntPtr contexte, float x, float y, int mesure, IntPtr glyphes, IntPtr description, IntPtr effet)
            {
                Win32.RECT encre;
                cible.DrawGlyphRun(x + decalageX, y + decalageY, mesure, glyphes, parametres, 0x00FFFFFF, out encre);
                return 0;
            }
            public int DrawUnderline(IntPtr contexte, float x, float y, IntPtr souligne, IntPtr effet) { return 0; }
            public int DrawStrikethrough(IntPtr contexte, float x, float y, IntPtr barre, IntPtr effet) { return 0; }
            public int DrawInlineObject(IntPtr contexte, float x, float y, IntPtr objet, int lateral, int droiteAGauche, IntPtr effet) { return 0; }
        }
    }
}
