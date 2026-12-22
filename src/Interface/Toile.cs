using System;
using Design.Natif;

namespace Design.Interface
{
    // Image de travail d'une fenêtre (BGRA prémultiplié) et ses formes lissées. Chaque forme calcule sa
    // couverture par pixel, puis compose sa couleur par-dessus. Le centre d'un pixel est en (x + 0,5 ; y +
    // 0,5).
    public sealed unsafe class Toile
    {
        public readonly int Largeur, Hauteur;
        readonly int pas;   // pixels par ligne en mémoire, au moins la largeur
        readonly byte* pixels;

        public Toile(IntPtr pixels, int largeur, int hauteur) : this(pixels, largeur, hauteur, largeur) { }
        public Toile(IntPtr pixels, int largeur, int hauteur, int pas) { this.pixels = (byte*)pixels; Largeur = largeur; Hauteur = hauteur; this.pas = pas; }

        // Vue sur un rectangle de la toile, mêmes pixels : le dessin n'en déborde pas (zone qui défile).
        // Nulle si le rectangle est en dehors.
        public Toile Fenetre(int x, int y, int l, int h)
        {
            if (x < 0) { l += x; x = 0; }
            if (y < 0) { h += y; y = 0; }
            l = Math.Min(l, Largeur - x); h = Math.Min(h, Hauteur - y);
            if (l <= 0 || h <= 0) return null;
            return new Toile((IntPtr)(pixels + ((long)y * pas + x) * 4), l, h, pas);
        }

        // Ligne par ligne : la toile peut n'être qu'une vue décalée dans une image plus grande, dont la fin serait
        // dépassée en effaçant d'un seul bloc.
        public void Effacer()
        {
            for (int y = 0; y < Hauteur; y++)
            {
                uint* p = (uint*)(pixels + (long)y * pas * 4);
                int x = 0;
                for (; x + 1 < Largeur; x += 2) *(ulong*)(p + x) = 0;
                if (x < Largeur) p[x] = 0;
            }
        }

        // Recopie « source », large de 2 × bord + 1, à la largeur de cette toile : les bords tels quels, la
        // colonne du milieu répétée. Exact quand chaque ligne est uniforme entre les deux bords.
        public void Etirer(Toile source, int bord)
        {
            int h = Math.Min(Hauteur, source.Hauteur), droite = Largeur - bord;
            for (int y = 0; y < h; y++)
            {
                uint* d = (uint*)(pixels + (long)y * pas * 4), s = (uint*)(source.pixels + (long)y * source.pas * 4);
                for (int x = 0; x < bord && x < Largeur; x++) d[x] = s[x];
                uint m = s[bord];
                for (int x = bord; x < droite; x++) d[x] = m;
                for (int x = Math.Max(bord, droite); x < Largeur; x++) d[x] = s[x - droite + bord + 1];
            }
        }

        // Recopie une toile de même taille.
        public void Copier(Toile source)
        {
            int l = Math.Min(Largeur, source.Largeur) * 4, h = Math.Min(Hauteur, source.Hauteur);
            for (int y = 0; y < h; y++) Buffer.MemoryCopy(source.pixels + (long)y * source.pas * 4, pixels + (long)y * pas * 4, l, l);
        }

        // Image de « source » à l'échelle e (moins de 1) autour du point (px, py), lissée. Ce qui reste autour est
        // vide. Sur un seul fil : à chaque image, réveiller les autres coûte plus que le calcul.
        public void Reduire(Toile source, float e, float px, float py)
        {
            int l = Largeur, sl = source.Largeur, sh = source.Hauteur;
            var colonnes = new int[l]; var parts = new uint[l];
            int debut = l, fin = 0;   // colonnes dont les deux voisins sont dans la source
            for (int x = 0; x < l; x++)
            {
                float s = px + (x + .5f - px) / e - .5f;
                int c = (int)Math.Floor(s);
                if (c < 0 || c + 1 >= sl) continue;
                colonnes[x] = c; parts[x] = (uint)((s - c) * 256);
                debut = Math.Min(debut, x); fin = x + 1;
            }
            fixed (int* col = colonnes) fixed (uint* part = parts)
                for (int y = 0; y < Hauteur; y++)
                {
                    uint* d = (uint*)(pixels + (long)y * pas * 4);
                    float s = py + (y + .5f - py) / e - .5f;
                    int y0 = (int)Math.Floor(s);
                    if (y0 < 0 || y0 + 1 >= sh || debut >= fin) { for (int x = 0; x < l; x++) d[x] = 0; continue; }
                    uint ty = (uint)((s - y0) * 256);
                    uint* a = (uint*)(source.pixels + (long)y0 * source.pas * 4), b = (uint*)(source.pixels + (long)(y0 + 1) * source.pas * 4);
                    for (int x = 0; x < debut; x++) d[x] = 0;
                    for (int x = debut; x < fin; x++)
                    {
                        int c = col[x];
                        uint p = a[c];
                        // Aplat, le cas de presque tout un volet : rien à mélanger.
                        d[x] = p == a[c + 1] && p == b[c] && p == b[c + 1] ? p : Meler(Meler(p, a[c + 1], part[x]), Meler(b[c], b[c + 1], part[x]), ty);
                    }
                    for (int x = fin; x < l; x++) d[x] = 0;
                }
        }

        // Pose une image carrée au point près : ni sa place ni sa taille ne sont arrondies au pixel, donc une icône qui
        // grandit ou glisse n'avance pas par à-coups. « bordee » : ses pixels, entourés d'une ligne vide de chaque côté.
        // « clair » : part de la couleur gardée, de 0 à 256.
        public void PoserAuPoint(uint[] bordee, int cote, RectF r, uint clair)
        {
            float l = r.D - r.G, h = r.B - r.H;
            if (l <= 0 || h <= 0) return;
            int x0 = Math.Max(0, (int)Math.Floor(r.G)), x1 = Math.Min(Largeur, (int)Math.Ceiling(r.D)), y0 = Math.Max(0, (int)Math.Floor(r.H)), y1 = Math.Min(Hauteur, (int)Math.Ceiling(r.B));
            if (x0 >= x1) return;
            int ligne = cote + 2, n = x1 - x0;
            int* col = stackalloc int[n]; uint* part = stackalloc uint[n];
            for (int i = 0; i < n; i++) part[i] = Repere(x0 + i, r.G, l, cote, out col[i]);
            fixed (uint* source = bordee)
                for (int y = y0; y < y1; y++)
                {
                    int rang; uint ty = Repere(y, r.H, h, cote, out rang);
                    uint* a = source + rang * ligne, b = a + ligne, d = (uint*)(pixels + (long)y * pas * 4) + x0;
                    for (int i = 0; i < n; i++)
                    {
                        int c = col[i];
                        uint p = a[c], v = p == a[c + 1] && p == b[c] && p == b[c + 1] ? p : Meler(Meler(p, a[c + 1], part[i]), Meler(b[c], b[c + 1], part[i]), ty);
                        if (v < 0x01000000) continue;
                        if (clair < 256) v = (v & 0xFF000000) | (Meler(0, v, clair) & 0x00FFFFFF);
                        d[i] = v + Attenuer(d[i], 255 - (v >> 24));
                    }
                }
        }

        // Premier des deux voisins, dans l'image bordée, du centre du pixel p, et part du second.
        static uint Repere(int p, float debut, float etendue, int cote, out int voisin)
        {
            float s = Math.Max(0, Math.Min(cote + .998f, (p + .5f - debut) * cote / etendue + .5f));
            voisin = (int)s;
            return (uint)((s - voisin) * 256);
        }

        // Mélange deux pixels prémultipliés, t de 0 à 256.
        static uint Meler(uint a, uint b, uint t)
        {
            const uint M = 0x00FF00FF;
            return (((a & M) * (256 - t) + (b & M) * t) >> 8 & M) | (((a >> 8 & M) * (256 - t) + (b >> 8 & M) * t) & ~M);
        }

        // Pose par-dessus les lignes [y0, y1[ d'une toile transparente, décalées de (dx, dy) pixels.
        public void Superposer(Toile source, int y0, int y1, int dx, float opacite, int dy = 0)
        {
            if (opacite <= 0) return;
            y0 = Math.Max(Math.Max(0, -dy), y0); y1 = Math.Min(Math.Min(Hauteur - dy, source.Hauteur), y1);
            int debut = Math.Max(0, dx), fin = Math.Min(Largeur, source.Largeur + dx);
            uint k = (uint)(Math.Min(1, opacite) * 256);
            for (int y = y0; y < y1; y++)
            {
                uint* d = (uint*)(pixels + (long)(y + dy) * pas * 4), s = (uint*)(source.pixels + (long)y * source.pas * 4) - dx;
                for (int x = debut; x < fin; x++)
                {
                    uint v = s[x];
                    if (v == 0) continue;
                    if (k < 256) v = Meler(0, v, k);
                    uint reste = 255 - (v >> 24);
                    d[x] = v + Attenuer(d[x], reste);
                }
            }
        }

        // Pixel multiplié par k / 255, arrondi par canal.
        static uint Attenuer(uint p, uint k)
        {
            const uint M = 0x00FF00FF, D = 0x00800080;
            uint rb = (p & M) * k + D, ag = (p >> 8 & M) * k + D;
            return ((rb + (rb >> 8 & M)) >> 8 & M) | ((ag + (ag >> 8 & M)) & ~M);
        }

        // Découpe : rectangle arrondi hors duquel rien n'est posé.
        RectF decoupe; float decoupeRayon; bool decoupee;
        public void Decouper(RectF r, float rayon) { decoupe = r; decoupeRayon = rayon; decoupee = true; }
        public void LibererDecoupe() { decoupee = false; }

        float Garde(int x, int y)
        {
            float px = x + .5f, py = y + .5f, k = decoupeRayon;
            var r = decoupe;
            if (px < r.G - 1 || px > r.D + 1 || py < r.H - 1 || py > r.B + 1) return 0;
            if ((px > r.G + k && px < r.D - k && py > r.H + .5f && py < r.B - .5f) || (py > r.H + k && py < r.B - k && px > r.G + .5f && px < r.D - .5f)) return 1;
            return Borne(.5f - DistanceArrondi(px, py, r, k));
        }

        // Compose une couleur non prémultipliée d'opacité a sur le pixel.
        public void Poser(int x, int y, Couleur c, float a)
        {
            if (a <= 0 || x < 0 || y < 0 || x >= Largeur || y >= Hauteur) return;
            if (decoupee) { a *= Garde(x, y); if (a <= 0) return; }
            if (a > 1) a = 1;
            byte* p = pixels + ((long)y * pas + x) * 4;
            float sa = c.A * a, reste = 1 - sa;
            p[0] = (byte)(c.B * 255 * sa + p[0] * reste + .5f);
            p[1] = (byte)(c.G * 255 * sa + p[1] * reste + .5f);
            p[2] = (byte)(c.R * 255 * sa + p[2] * reste + .5f);
            p[3] = (byte)(255 * sa + p[3] * reste + .5f);
        }

        // Pose un pixel prémultiplié avec une opacité d'ensemble.
        public void PoserPremultiplie(int x, int y, byte b, byte g, byte r, byte a, float opacite)
        {
            if (a == 0 || x < 0 || y < 0 || x >= Largeur || y >= Hauteur) return;
            if (decoupee) { opacite *= Garde(x, y); if (opacite <= 0) return; }
            byte* p = pixels + ((long)y * pas + x) * 4;
            float reste = 1 - a / 255f * opacite;
            p[0] = (byte)(b * opacite + p[0] * reste + .5f);
            p[1] = (byte)(g * opacite + p[1] * reste + .5f);
            p[2] = (byte)(r * opacite + p[2] * reste + .5f);
            p[3] = (byte)(a * opacite + p[3] * reste + .5f);
        }

        public byte Lire(int x, int y, int canal) { return pixels[((long)y * pas + x) * 4 + canal]; }

        // Distance signée au rectangle arrondi, négative à l'intérieur.
        public static float DistanceArrondi(float px, float py, RectF r, float rayon)
        {
            float cx = (r.G + r.D) / 2, cy = (r.H + r.B) / 2;
            float qx = Math.Abs(px - cx) - ((r.D - r.G) / 2 - rayon), qy = Math.Abs(py - cy) - ((r.B - r.H) / 2 - rayon);
            float ex = Math.Max(qx, 0), ey = Math.Max(qy, 0);
            return (float)Math.Sqrt(ex * ex + ey * ey) + Math.Min(Math.Max(qx, qy), 0) - rayon;
        }

        static float Borne(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }

        // Part du pixel [p, p+1] couverte par l'intervalle [a, b].
        static float Recouvrement(int p, float a, float b) { return Borne(Math.Min(p + 1, b) - Math.Max(p, a)); }

        public void Rectangle(RectF r, Couleur c)
        {
            int x0 = Math.Max(0, (int)Math.Floor(r.G)), x1 = Math.Min(Largeur, (int)Math.Ceiling(r.D));
            int y0 = Math.Max(0, (int)Math.Floor(r.H)), y1 = Math.Min(Hauteur, (int)Math.Ceiling(r.B));
            for (int y = y0; y < y1; y++)
            {
                float cy = Recouvrement(y, r.H, r.B);
                for (int x = x0; x < x1; x++) Poser(x, y, c, cy * Recouvrement(x, r.G, r.D));
            }
        }

        delegate float Couverture(float px, float py, float distance);

        // Parcourt les pixels de la zone avec leur distance à la forme. Entre les deux arrondis, la
        // couverture ne dépend que de la ligne : on la calcule une fois et on la recopie.
        void Parcourir(RectF forme, float rayon, RectF zone, Couverture f, Couleur c) { Parcourir(forme, rayon, zone, f, c, float.NaN); }

        void Parcourir(RectF forme, float rayon, RectF zone, Couverture f, Couleur c, float marge)
        {
            int x0 = Math.Max(0, (int)Math.Floor(zone.G)), x1 = Math.Min(Largeur, (int)Math.Ceiling(zone.D));
            int y0 = Math.Max(0, (int)Math.Floor(zone.H)), y1 = Math.Min(Hauteur, (int)Math.Ceiling(zone.B));
            int m0 = int.MaxValue, m1 = int.MinValue;
            if (!float.IsNaN(marge))
            {
                m0 = Math.Max(x0, (int)Math.Ceiling(forme.G + rayon + marge));
                m1 = Math.Min(x1, (int)Math.Floor(forme.D - rayon - marge) - 1);
            }
            float milieu = (forme.G + forme.D) / 2;
            for (int y = y0; y < y1; y++)
            {
                float py = y + .5f;
                float v = m0 <= m1 ? f(milieu, py, DistanceArrondi(milieu, py, forme, rayon)) : 0;
                for (int x = x0; x < x1; x++)
                {
                    if (x >= m0 && x <= m1) { Poser(x, y, c, v); continue; }
                    float px = x + .5f;
                    Poser(x, y, c, f(px, py, DistanceArrondi(px, py, forme, rayon)));
                }
            }
        }

        static RectF Elargir(RectF r, float m) { return new RectF(r.G - m, r.H - m, r.D + m, r.B + m); }

        public void RectangleArrondi(RectF r, float rayon, Couleur c)
        {
            if (rayon <= 0) { Rectangle(r, c); return; }
            // Seuls les coins demandent un calcul de distance ; le reste est un rectangle.
            float k = (float)Math.Ceiling(rayon) + 1;
            if (r.D - r.G <= 2 * k + 2 || r.B - r.H <= 2 * k + 2)
            {
                Parcourir(r, rayon, Elargir(r, 1), delegate(float x, float y, float d) { return Borne(.5f - d); }, c);
                return;
            }
            Couverture f = delegate(float x, float y, float d) { return Borne(.5f - d); };
            float gi = (float)Math.Floor(r.G) + k, di = (float)Math.Ceiling(r.D) - k;
            float hi = (float)Math.Floor(r.H) + k, bi = (float)Math.Ceiling(r.B) - k;
            Parcourir(r, rayon, new RectF(r.G - 1, r.H - 1, gi, hi), f, c);                  // quatre coins
            Parcourir(r, rayon, new RectF(di, r.H - 1, r.D + 1, hi), f, c);
            Parcourir(r, rayon, new RectF(r.G - 1, bi, gi, r.B + 1), f, c);
            Parcourir(r, rayon, new RectF(di, bi, r.D + 1, r.B + 1), f, c);
            Rectangle(new RectF(gi, r.H, di, hi), c);                                        // bords droits
            Rectangle(new RectF(gi, bi, di, r.B), c);
            Rectangle(new RectF(r.G, hi, gi, bi), c);
            Rectangle(new RectF(di, hi, r.D, bi), c);
            Rectangle(new RectF(gi, hi, di, bi), c);                                         // intérieur
        }

        // Rectangle arrondi en dégradé vertical à trois arrêts, avec un reflet d'un pixel en haut (« inset 0
        // 1px 0 » en CSS).
        public void RectangleArrondiDegrade(RectF r, float rayon, Couleur haut, Couleur milieu, float part, Couleur bas, Couleur reflet)
        {
            int x0 = Math.Max(0, (int)Math.Floor(r.G)), x1 = Math.Min(Largeur, (int)Math.Ceiling(r.D));
            int y0 = Math.Max(0, (int)Math.Floor(r.H)), y1 = Math.Min(Hauteur, (int)Math.Ceiling(r.B));
            float h = Math.Max(1e-3f, r.B - r.H);
            var bas1 = new RectF(r.G, r.H + 1, r.D, r.B + 1);
            for (int y = y0; y < y1; y++)
            {
                float py = y + .5f, t = (py - r.H) / h;
                var c = t < part ? Couleur.Entre(haut, milieu, t / part) : Couleur.Entre(milieu, bas, (t - part) / (1 - part));
                bool bordLigne = py < r.H + rayon + 1.5f || py > r.B - rayon - 1.5f;
                bool refletLigne = reflet.A > 0 && py < r.H + rayon + 1.5f;
                for (int x = x0; x < x1; x++)
                {
                    float px = x + .5f;
                    if (!bordLigne && px > r.G + 1 && px < r.D - 1) { Poser(x, y, c, 1); continue; }
                    float d = DistanceArrondi(px, py, r, rayon), couv = Borne(.5f - d);
                    if (couv <= 0) continue;
                    Poser(x, y, c, couv);
                    if (refletLigne) Poser(x, y, reflet, couv - Math.Min(couv, Borne(.5f - DistanceArrondi(px, py, bas1, rayon))));
                }
            }
        }

        // Rectangle aux seuls coins du bas arrondis, et trait intérieur d'épaisseur e.
        public void Contour(RectF r, float rayon, float e, Couleur c)
        {
            Parcourir(r, rayon, Elargir(r, 1), delegate(float x, float y, float d) { return Borne(.5f - d) - Borne(.5f - (d + e)); }, c, e + 1);
        }

        public void Disque(float cx, float cy, float rayon, Couleur c)
        {
            var r = new RectF(cx - rayon, cy - rayon, cx + rayon, cy + rayon);
            Parcourir(r, rayon, Elargir(r, 1), delegate(float x, float y, float d) { return Borne(.5f - d); }, c);
        }

        // Arc d'anneau, du haut dans le sens horaire, sur la part « part » du tour (0 à 1), à bouts ronds.
        public void Anneau(float cx, float cy, float rayon, float trait, float part, Couleur c)
        {
            if (part <= 0) return;
            part = Math.Min(1, part);
            float demi = trait / 2, fin = (float)(part * 2 * Math.PI);
            // Bouts de l'arc : en haut, et à l'angle « fin ».
            float bx = cx + rayon * (float)Math.Sin(fin), by = cy - rayon * (float)Math.Cos(fin);
            var zone = new RectF(cx - rayon - trait, cy - rayon - trait, cx + rayon + trait, cy + rayon + trait);
            Parcourir(zone, 0, zone, delegate(float x, float y, float d)
            {
                float dx = x - cx, dy = y - cy;
                float a = (float)Math.Atan2(dx, -dy);
                if (a < 0) a += (float)(2 * Math.PI);
                float e;
                if (part >= 1 || a <= fin) e = Math.Abs((float)Math.Sqrt(dx * dx + dy * dy) - rayon) - demi;
                else
                {
                    // Hors de l'arc : distance au bout le plus proche.
                    float d0 = (float)Math.Sqrt((x - cx) * (x - cx) + (y - (cy - rayon)) * (y - (cy - rayon)));
                    float d1 = (float)Math.Sqrt((x - bx) * (x - bx) + (y - by) * (y - by));
                    e = Math.Min(d0, d1) - demi;
                }
                return Borne(.5f - e);
            }, c);
        }

        // Segment d'épaisseur e à bouts ronds.
        public void Segment(float x0, float y0, float x1, float y1, float e, Couleur c)
        {
            float demi = e / 2, dx = x1 - x0, dy = y1 - y0, l2 = dx * dx + dy * dy;
            var zone = new RectF(Math.Min(x0, x1) - demi - 1, Math.Min(y0, y1) - demi - 1, Math.Max(x0, x1) + demi + 1, Math.Max(y0, y1) + demi + 1);
            Parcourir(zone, 0, zone, delegate(float x, float y, float d)
            {
                float t = l2 <= 0 ? 0 : Borne(((x - x0) * dx + (y - y0) * dy) / l2);
                float ex = x - (x0 + t * dx), ey = y - (y0 + t * dy);
                return Borne(.5f - ((float)Math.Sqrt(ex * ex + ey * ey) - demi));
            }, c);
        }

        // Couleur du dégradé au point t ; positions croissantes de 0 à 1.
        public static Couleur Arret(Couleur[] c, float[] pos, float t)
        {
            if (t <= pos[0]) return c[0];
            for (int i = 1; i < c.Length; i++)
                if (t <= pos[i]) return Couleur.Entre(c[i - 1], c[i], (t - pos[i - 1]) / Math.Max(1e-6f, pos[i] - pos[i - 1]));
            return c[c.Length - 1];
        }

        static int Bas(float v) { return (int)Math.Floor(v); }
        static int Haut(float v) { return (int)Math.Ceiling(v); }

        // Dégradé linéaire de (x0, y0) à (x1, y1) sur la zone.
        public void Degrade(RectF zone, float x0, float y0, float x1, float y1, Couleur[] c, float[] pos)
        {
            float dx = x1 - x0, dy = y1 - y0, l2 = Math.Max(1e-6f, dx * dx + dy * dy);
            int gx = Math.Max(0, Bas(zone.G)), dxm = Math.Min(Largeur, Haut(zone.D)), hy = Math.Max(0, Bas(zone.H)), by = Math.Min(Hauteur, Haut(zone.B));
            for (int y = hy; y < by; y++)
            {
                float cy = Recouvrement(y, zone.H, zone.B), py = y + .5f;
                for (int x = gx; x < dxm; x++)
                {
                    float t = ((x + .5f - x0) * dx + (py - y0) * dy) / l2;
                    Poser(x, y, Arret(c, pos, t), cy * Recouvrement(x, zone.G, zone.D));
                }
            }
        }

        // Rectangle arrondi en dégradé linéaire de (x0, y0) à (x1, y1).
        public void ArrondiDegrade(RectF r, float rayon, float x0, float y0, float x1, float y1, Couleur[] c, float[] pos)
        {
            float dx = x1 - x0, dy = y1 - y0, l2 = Math.Max(1e-6f, dx * dx + dy * dy);
            rayon = Math.Min(rayon, Math.Min(r.D - r.G, r.B - r.H) / 2);
            int gx = Math.Max(0, Bas(r.G) - 1), dxm = Math.Min(Largeur, Haut(r.D) + 1), hy = Math.Max(0, Bas(r.H) - 1), by = Math.Min(Hauteur, Haut(r.B) + 1);
            for (int y = hy; y < by; y++)
            {
                float py = y + .5f;
                bool bordLigne = py < r.H + rayon + 1.5f || py > r.B - rayon - 1.5f;
                for (int x = gx; x < dxm; x++)
                {
                    float px = x + .5f, couv;
                    if (!bordLigne && px > r.G + 1 && px < r.D - 1) couv = 1;
                    else couv = Borne(.5f - DistanceArrondi(px, py, r, rayon));
                    if (couv <= 0) continue;
                    Poser(x, y, Arret(c, pos, ((px - x0) * dx + (py - y0) * dy) / l2), couv);
                }
            }
        }

        // Halo elliptique, éteint en douceur (Hermite) aux rayons rx et ry.
        public void Halo(float cx, float cy, float rx, float ry, Couleur c)
        {
            int gx = Math.Max(0, Bas(cx - rx)), dxm = Math.Min(Largeur, Haut(cx + rx)), hy = Math.Max(0, Bas(cy - ry)), by = Math.Min(Hauteur, Haut(cy + ry));
            for (int y = hy; y < by; y++)
                for (int x = gx; x < dxm; x++)
                {
                    float u = (x + .5f - cx) / rx, v = (y + .5f - cy) / ry, d = (float)Math.Sqrt(u * u + v * v);
                    if (d >= 1) continue;
                    float f = 1 - d;
                    Poser(x, y, c, f * f * (3 - 2 * f));
                }
        }

        // Arc à bouts ronds : départ en fraction de tour depuis le haut, couleur de c0 à c1.
        public void Arc(float cx, float cy, float rayon, float trait, float depart, float part, Couleur c0, Couleur c1)
        {
            if (part <= 0) return;
            part = Math.Min(1, part);
            const double TOUR = 2 * Math.PI;
            float demi = trait / 2, a0 = (float)(depart * TOUR), etendue = (float)(part * TOUR);
            float bx0 = cx + rayon * (float)Math.Sin(a0), by0 = cy - rayon * (float)Math.Cos(a0);
            float bx1 = cx + rayon * (float)Math.Sin(a0 + etendue), by1 = cy - rayon * (float)Math.Cos(a0 + etendue);
            float m = rayon + demi + 1;
            int gx = Math.Max(0, Bas(cx - m)), dxm = Math.Min(Largeur, Haut(cx + m)), hy = Math.Max(0, Bas(cy - m)), by = Math.Min(Hauteur, Haut(cy + m));
            for (int y = hy; y < by; y++)
                for (int x = gx; x < dxm; x++)
                {
                    float px = x + .5f, py = y + .5f, dx = px - cx, dy = py - cy, dist = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (Math.Abs(dist - rayon) > demi + 1) continue;
                    float rel = (float)Math.Atan2(dx, -dy) - a0;
                    while (rel < 0) rel += (float)TOUR;
                    while (rel >= TOUR) rel -= (float)TOUR;
                    float e, t;
                    if (part >= 1 || rel <= etendue) { e = Math.Abs(dist - rayon) - demi; t = rel / (part >= 1 ? (float)TOUR : etendue); }
                    else
                    {
                        float d0 = (float)Math.Sqrt((px - bx0) * (px - bx0) + (py - by0) * (py - by0)), d1 = (float)Math.Sqrt((px - bx1) * (px - bx1) + (py - by1) * (py - by1));
                        e = Math.Min(d0, d1) - demi; t = d0 < d1 ? 0 : 1;
                    }
                    float couv = Borne(.5f - e);
                    if (couv > 0) Poser(x, y, Couleur.Entre(c0, c1, t), couv);
                }
        }

        // Liseré intérieur d'épaisseur e, de « haut » à « bas ».
        public void ContourDegrade(RectF r, float rayon, float e, Couleur haut, Couleur bas)
        {
            int gx = Math.Max(0, Bas(r.G) - 1), dxm = Math.Min(Largeur, Haut(r.D) + 1), hy = Math.Max(0, Bas(r.H) - 1), by = Math.Min(Hauteur, Haut(r.B) + 1);
            float h = Math.Max(1, r.B - r.H), interieur = rayon + e + 2;
            for (int y = hy; y < by; y++)
            {
                float py = y + .5f;
                var c = Couleur.Entre(haut, bas, (float)Math.Sqrt(Borne((py - r.H) / h)));
                bool bordLigne = py < r.H + interieur || py > r.B - interieur;
                for (int x = gx; x < dxm; x++)
                {
                    float px = x + .5f;
                    if (!bordLigne && px > r.G + e + 1 && px < r.D - e - 1) { x = Math.Max(x, (int)Math.Floor(r.D - e - 2)); continue; }
                    float d = DistanceArrondi(px, py, r, rayon);
                    Poser(x, y, c, Borne(.5f - d) - Borne(.5f - (d + e)));
                }
            }
        }

        // Bord de verre liquide. Une lumière venue d'en haut à gauche éclaire le bord, le côté opposé renvoie
        // un reflet plus faible, et une bande plus claire court sous le bord. « base » : opacité du liseré
        // hors lumière ; « eclat » : ce qu'ajoute la lumière ; « bande » et « lentille » : largeur et opacité
        // de la bande.
        public void VerreLiquide(RectF r, float rayon, float bande, Couleur lumiere, float baseA, float eclat, float lentille)
        {
            const float LX = -.5f, LY = -.866f;   // vers la lumière, unitaire : 30° à gauche de la verticale
            rayon = Math.Min(rayon, Math.Min(r.D - r.G, r.B - r.H) / 2);
            int gx = Math.Max(0, Bas(r.G) - 1), dxm = Math.Min(Largeur, Haut(r.D) + 1), hy = Math.Max(0, Bas(r.H) - 1), by = Math.Min(Hauteur, Haut(r.B) + 1);
            float interieur = Math.Max(rayon, bande + 1) + 2;
            for (int y = hy; y < by; y++)
            {
                float py = y + .5f;
                bool bordLigne = py < r.H + interieur || py > r.B - interieur;
                for (int x = gx; x < dxm; x++)
                {
                    float px = x + .5f;
                    if (!bordLigne && px > r.G + bande + 2 && px < r.D - bande - 2) { x = Math.Max(x, (int)Math.Floor(r.D - bande - 3)); continue; }
                    float d = DistanceArrondi(px, py, r, rayon);
                    if (d > .5f || d < -bande - 1.5f) continue;
                    float nx = DistanceArrondi(px + .5f, py, r, rayon) - DistanceArrondi(px - .5f, py, r, rayon);
                    float ny = DistanceArrondi(px, py + .5f, r, rayon) - DistanceArrondi(px, py - .5f, r, rayon);
                    float n = (float)Math.Sqrt(nx * nx + ny * ny);
                    if (n < 1e-4f) continue;
                    float f = (nx * LX + ny * LY) / n;
                    float spec = f > 0 ? f * f * f : -.45f * f * f * f;
                    float a = (Borne(.5f - d) - Borne(.5f - (d + 1))) * Math.Min(1, baseA + eclat * spec);
                    float t = -d - 1;
                    if (t > 0 && t < bande) { float u = 1 - t / bande; a += lentille * u * u * (.3f + .7f * spec); }
                    Poser(x, y, lumiere, a);
                }
            }
        }

        // Ligne brisée d'épaisseur e (abscisses croissantes). Chaque pixel prend la distance au segment le
        // plus proche, pour ne pas poser deux fois les jointures.
        public void Trace(float[] xs, float[] ys, float e, Couleur c)
        {
            int n = Math.Min(xs.Length, ys.Length);
            if (n < 2) return;
            float demi = e / 2, m = demi + 1;
            int i0 = 0;
            for (int x = Math.Max(0, Bas(xs[0] - m)); x < Math.Min(Largeur, Haut(xs[n - 1] + m)); x++)
            {
                float px = x + .5f;
                while (i0 < n - 2 && xs[i0 + 1] < px - m) i0++;
                int i1 = i0;
                while (i1 < n - 2 && xs[i1 + 1] <= px + m) i1++;
                float ymin = float.MaxValue, ymax = float.MinValue;
                for (int i = i0; i <= i1 + 1 && i < n; i++) { ymin = Math.Min(ymin, ys[i]); ymax = Math.Max(ymax, ys[i]); }
                for (int y = Math.Max(0, Bas(ymin - m)); y < Math.Min(Hauteur, Haut(ymax + m)); y++)
                {
                    float py = y + .5f, best = float.MaxValue;
                    for (int i = i0; i <= i1 && i < n - 1; i++)
                    {
                        float sx = xs[i + 1] - xs[i], sy = ys[i + 1] - ys[i], l2 = sx * sx + sy * sy;
                        float t = l2 <= 0 ? 0 : Borne(((px - xs[i]) * sx + (py - ys[i]) * sy) / l2);
                        float ex = px - (xs[i] + t * sx), ey = py - (ys[i] + t * sy), d = ex * ex + ey * ey;
                        if (d < best) best = d;
                    }
                    Poser(x, y, c, Borne(.5f - ((float)Math.Sqrt(best) - demi)));
                }
            }
        }

        // Aire entre une ligne brisée et l'horizontale « reference », en dégradé de c0 (en g0) à c1 (en g1).
        public void Aire(float[] xs, float[] ys, float reference, float g0, Couleur c0, float g1, Couleur c1)
        {
            int n = Math.Min(xs.Length, ys.Length);
            if (n < 2) return;
            int i = 0;
            for (int x = Math.Max(0, Bas(xs[0])); x < Math.Min(Largeur, Haut(xs[n - 1])); x++)
            {
                float px = x + .5f;
                while (i < n - 2 && xs[i + 1] < px) i++;
                float u = Borne((px - xs[i]) / Math.Max(1e-6f, xs[i + 1] - xs[i])), yl = ys[i] + (ys[i + 1] - ys[i]) * u;
                float a = Math.Min(yl, reference), b = Math.Max(yl, reference), cx = Recouvrement(x, xs[0], xs[n - 1]);
                for (int y = Math.Max(0, Bas(a)); y < Math.Min(Hauteur, Haut(b)); y++)
                    Poser(x, y, Couleur.Entre(c0, c1, (y + .5f - g0) / (g1 - g0)), cx * Recouvrement(y, a, b));
            }
        }

        // Lune à sa phase (0 et 1 : nouvelle, 0,5 : pleine), éclairée à droite quand elle croît. Le
        // terminateur est une demi-ellipse de demi-largeur r·cos(2π·phase).
        public void Lune(float cx, float cy, float rayon, float phase, Couleur clair, Couleur sombre)
        {
            Disque(cx, cy, rayon, sombre);
            float k = (float)Math.Cos(2 * Math.PI * phase);   // 1 : nouvelle, -1 : pleine
            bool croissante = phase < .5f;
            var zone = new RectF(cx - rayon - 1, cy - rayon - 1, cx + rayon + 1, cy + rayon + 1);
            Parcourir(zone, 0, zone, delegate(float x, float y, float d)
            {
                float dx = x - cx, dy = y - cy;
                float bord = Borne(.5f - ((float)Math.Sqrt(dx * dx + dy * dy) - rayon));
                if (bord <= 0) return 0;
                float demi = (float)Math.Sqrt(Math.Max(0, rayon * rayon - dy * dy));
                float s = croissante ? dx : -dx;            // côté éclairé positif
                float terminateur = k * demi;               // limite : de -demi (pleine) à +demi (nouvelle)
                return bord * Borne(s - terminateur + .5f) * Borne(demi - s + .5f);
            }, clair);
        }

        // Ombre d'un rectangle arrondi, flou gaussien d'écart-type sigma (la moitié du flou de CSS). Exacte
        // sur les bords droits, approchée aux coins. Rien n'est posé sous la forme elle-même (« dessous »).
        public void Ombre(RectF r, float rayon, float decalageY, float sigma, Couleur c, RectF dessous, float rayonDessous)
        {
            var o = new RectF(r.G, r.H + decalageY, r.D, r.B + decalageY);
            float k = 1f / (sigma * 1.41421356f);
            Parcourir(o, rayon, Elargir(o, sigma * 3), delegate(float x, float y, float d)
            {
                if (DistanceArrondi(x, y, dessous, rayonDessous) < -.5f) return 0;
                return .5f * Erfc(d * k);
            }, c, 1);
        }

        // erfc, approximation d'Abramowitz et Stegun 7.1.26 (erreur inférieure à 1,5e-7).
        public static float Erfc(float x)
        {
            float z = Math.Abs(x), t = 1f / (1f + .3275911f * z);
            float y = t * (.254829592f + t * (-.284496736f + t * (1.421413741f + t * (-1.453152027f + t * 1.061405429f))));
            float r = y * (float)Math.Exp(-z * z);
            return x >= 0 ? r : 2 - r;
        }

        // Compose dans la couleur un masque de couverture, lu dans le canal vert.
        public void Masque(byte* source, int pasSource, int largeur, int hauteur, int dx, int dy, Couleur c)
        {
            for (int y = 0; y < hauteur; y++)
            {
                byte* ligne = source + (long)y * pasSource;
                for (int x = 0; x < largeur; x++)
                {
                    byte v = ligne[x * 4 + 1];
                    if (v != 0) Poser(dx + x, dy + y, c, v / 255f);
                }
            }
        }
    }
}
