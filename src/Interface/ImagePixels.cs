using System;
using Design.Natif;

namespace Design.Interface
{
    // Image BGRA prémultipliée en mémoire.
    public sealed class ImagePixels
    {
        public readonly int Largeur, Hauteur;
        public readonly byte[] Pixels;

        public ImagePixels(int largeur, int hauteur, byte[] pixels) { Largeur = largeur; Hauteur = hauteur; Pixels = pixels; }

        // Réductions déjà calculées, par taille, gardées le temps d'une animation.
        System.Collections.Generic.Dictionary<int, ImagePixels> reductions;

        // Réductions calculées depuis le démarrage, pour les mesures de fluidité.
        public static int ReductionsCalculees;

        public ImagePixels Reduite(int taille)
        {
            if (taille == Largeur && taille == Hauteur) return this;
            if (reductions == null) reductions = new System.Collections.Generic.Dictionary<int, ImagePixels>();
            ImagePixels r;
            if (reductions.TryGetValue(taille, out r)) return r;
            var px = Design.Interface.Pinceau.Poids(Largeur, taille);
            var py = Design.Interface.Pinceau.Poids(Hauteur, taille);
            var sortie = new byte[taille * taille * 4];
            for (int y = 0; y < taille; y++)
                for (int x = 0; x < taille; x++)
                {
                    float sb = 0, sg = 0, sr = 0, sa = 0;
                    foreach (var wy in py[y])
                        foreach (var wx in px[x])
                        {
                            float w = wx.Value * wy.Value;
                            int o = (wy.Key * Largeur + wx.Key) * 4;
                            sb += Pixels[o] * w; sg += Pixels[o + 1] * w; sr += Pixels[o + 2] * w; sa += Pixels[o + 3] * w;
                        }
                    int d = (y * taille + x) * 4;
                    sortie[d] = Octet(sb); sortie[d + 1] = Octet(sg); sortie[d + 2] = Octet(sr); sortie[d + 3] = Octet(sa);
                }
            r = new ImagePixels(taille, taille, sortie);
            reductions[taille] = r;
            ReductionsCalculees++;
            return r;
        }

        // Réduction assez grande pour ce côté, par paliers de 4 px : entre deux paliers, le dessin au point près finit
        // l'ajustement sans perte visible, et quatre fois moins de réductions sont calculées.
        const int PALIER = 4;
        internal ImagePixels Palier(float cote) { return Reduite(Math.Min(Largeur, ((int)Math.Ceiling(cote) + PALIER - 1) / PALIER * PALIER)); }

        // Pixels entourés d'une ligne vide de chaque côté : le bord d'une icône posée entre deux pixels se fond.
        uint[] bordee;
        internal uint[] Bordee()
        {
            if (bordee != null) return bordee;
            var b = new uint[(Largeur + 2) * (Hauteur + 2)];
            for (int y = 0; y < Hauteur; y++) Buffer.BlockCopy(Pixels, y * Largeur * 4, b, ((y + 1) * (Largeur + 2) + 1) * 4, Largeur * 4);
            return bordee = b;
        }

        static byte Octet(float v) { return (byte)(v < 0 ? 0 : v > 255 ? 255 : v + .5f); }

        public void OublierReductions() { reductions = null; }

        // Copie aux coins arrondis.
        public ImagePixels Arrondie(float rayon)
        {
            var sortie = (byte[])Pixels.Clone();
            var r = new RectF(0, 0, Largeur, Hauteur);
            for (int y = 0; y < Hauteur; y++)
                for (int x = 0; x < Largeur; x++)
                {
                    float d = Toile.DistanceArrondi(x + .5f, y + .5f, r, rayon), k = d <= -.5f ? 1 : d >= .5f ? 0 : .5f - d;
                    if (k >= 1) continue;
                    int o = (y * Largeur + x) * 4;
                    for (int c = 0; c < 4; c++) sortie[o + c] = (byte)(sortie[o + c] * k + .5f);
                }
            return new ImagePixels(Largeur, Hauteur, sortie);
        }

        // Copie un HICON : couleurs 32 bits avec alpha, ou masque monochrome pour les anciennes icônes.
        public static ImagePixels DepuisIcone(IntPtr icone)
        {
            if (icone == IntPtr.Zero) return null;
            Win32.ICONINFO info;
            if (!Win32.GetIconInfo(icone, out info)) return null;
            try
            {
                Win32.BITMAP bm;
                IntPtr reference = info.hbmColor != IntPtr.Zero ? info.hbmColor : info.hbmMask;
                if (Win32.GetObject(reference, System.Runtime.InteropServices.Marshal.SizeOf(typeof(Win32.BITMAP)), out bm) == 0) return null;
                int l = bm.bmWidth, h = info.hbmColor != IntPtr.Zero ? bm.bmHeight : bm.bmHeight / 2;
                if (l <= 0 || h <= 0) return null;
                byte[] couleurs = Lire(info.hbmColor != IntPtr.Zero ? info.hbmColor : info.hbmMask, l, h);
                byte[] masque = Lire(info.hbmMask, l, info.hbmColor != IntPtr.Zero ? h : h * 2);
                if (couleurs == null) return null;
                return new ImagePixels(l, h, Composer(couleurs, masque, l, h, info.hbmColor != IntPtr.Zero));
            }
            finally
            {
                if (info.hbmColor != IntPtr.Zero) Win32.DeleteObject(info.hbmColor);
                if (info.hbmMask != IntPtr.Zero) Win32.DeleteObject(info.hbmMask);
            }
        }

        // Copie un HBITMAP 32 bits, à alpha simple ou prémultiplié.
        public static ImagePixels DepuisImage(IntPtr image)
        {
            Win32.BITMAP bm;
            if (image == IntPtr.Zero || Win32.GetObject(image, System.Runtime.InteropServices.Marshal.SizeOf(typeof(Win32.BITMAP)), out bm) == 0) return null;
            int l = bm.bmWidth, h = Math.Abs(bm.bmHeight);
            byte[] p = Lire(image, l, h);
            if (p == null) return null;
            if (!EstPremultiplie(p)) p = Composer(p, null, l, h, true);
            return new ImagePixels(l, h, p);
        }

        // Dans une image prémultipliée, aucune couleur ne dépasse son alpha.
        public static bool EstPremultiplie(byte[] p)
        {
            for (int i = 0; i < p.Length; i += 4)
                if (p[i] > p[i + 3] || p[i + 1] > p[i + 3] || p[i + 2] > p[i + 3]) return false;
            return true;
        }

        static byte[] Lire(IntPtr bmp, int l, int h)
        {
            if (bmp == IntPtr.Zero) return null;
            var bi = new Win32.BITMAPINFOHEADER();
            bi.biSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(Win32.BITMAPINFOHEADER));
            bi.biWidth = l; bi.biHeight = -h; bi.biPlanes = 1; bi.biBitCount = 32;
            var donnees = new byte[l * h * 4];
            IntPtr dc = Win32.GetDC(IntPtr.Zero);
            try { return Win32.GetDIBits(dc, bmp, 0, h, donnees, ref bi, 0) == 0 ? null : donnees; }
            finally { Win32.ReleaseDC(IntPtr.Zero, dc); }
        }

        // Prend l'alpha de l'image s'il existe, sinon celui du masque.
        public static byte[] Composer(byte[] couleurs, byte[] masque, int l, int h, bool aCouleurs)
        {
            var sortie = new byte[l * h * 4];
            bool alphaPresent = false;
            if (aCouleurs) for (int i = 3; i < couleurs.Length; i += 4) if (couleurs[i] != 0) { alphaPresent = true; break; }
            for (int i = 0; i < l * h; i++)
            {
                int o = i * 4;
                byte a;
                if (alphaPresent) a = couleurs[o + 3];
                else if (masque != null) a = masque[o] == 0 ? (byte)255 : (byte)0;   // masque : noir = opaque
                else a = 255;
                if (!aCouleurs && masque != null)
                {
                    // Icône monochrome : la moitié basse du masque porte l'image.
                    int bas = (l * h + i) * 4;
                    byte v = masque.Length > bas ? masque[bas] : (byte)0;
                    sortie[o] = sortie[o + 1] = sortie[o + 2] = (byte)(v * a / 255); sortie[o + 3] = a;
                    continue;
                }
                sortie[o] = (byte)(couleurs[o] * a / 255);
                sortie[o + 1] = (byte)(couleurs[o + 1] * a / 255);
                sortie[o + 2] = (byte)(couleurs[o + 2] * a / 255);
                sortie[o + 3] = a;
            }
            return sortie;
        }
    }
}
