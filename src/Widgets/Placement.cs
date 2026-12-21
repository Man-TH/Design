using System;
using System.Collections.Generic;
using System.Globalization;
using Design.Natif;

namespace Design.Widgets
{
    // Place des cartes posées à la main.
    // Resoudre donne à chaque carte la position libre la plus proche de celle voulue. Il suffit d'essayer les
    // coordonnées voulues et celles qui s'appuient sur un bord (zone, carte ou icône) : la meilleure en fait
    // toujours partie.
    // Aimanter aligne une carte sur un bord proche au moment du lâcher.
    // « widgets.places » garde des fractions de la course libre, sur 100 000 : une carte collée à un bord y
    // reste quand l'écran change.
    public static class Placement
    {
        public const int Echelle = 100000;

        public static Win32.RECT[] Resoudre(IList<Win32.RECT> voulues, IList<Win32.RECT> obstacles, Win32.RECT zone, int marge, int ecart, bool[] libres)
        {
            var poses = new List<Win32.RECT>();
            var r = new Win32.RECT[voulues.Count];
            for (int i = 0; i < voulues.Count; i++)
            {
                var v = Ramener(voulues[i], zone, marge);
                int l = v.Right - v.Left, h = v.Bottom - v.Top;
                bool libre = Libre(v.Left, v.Top, l, h, poses, obstacles, ecart);
                r[i] = v;
                if (!libre)
                {
                    var xs = new List<int> { v.Left, zone.Left + marge, zone.Right - marge - l };
                    var ys = new List<int> { v.Top, zone.Top + marge, zone.Bottom - marge - h };
                    foreach (var o in poses) { xs.Add(o.Right + ecart); xs.Add(o.Left - ecart - l); ys.Add(o.Bottom + ecart); ys.Add(o.Top - ecart - h); }
                    foreach (var o in obstacles) { xs.Add(o.Right); xs.Add(o.Left - l); ys.Add(o.Bottom); ys.Add(o.Top - h); }
                    long meilleure = long.MaxValue;
                    foreach (int x in xs)
                    {
                        if (x < zone.Left + marge || x + l > zone.Right - marge) continue;
                        foreach (int y in ys)
                        {
                            if (y < zone.Top + marge || y + h > zone.Bottom - marge) continue;
                            long d = (long)(x - v.Left) * (x - v.Left) + (long)(y - v.Top) * (y - v.Top);
                            if (d >= meilleure || !Libre(x, y, l, h, poses, obstacles, ecart)) continue;
                            meilleure = d;
                            r[i] = new Win32.RECT(x, y, x + l, y + h);
                            libre = true;
                        }
                    }
                }
                if (libres != null) libres[i] = libre;
                poses.Add(r[i]);
            }
            return r;
        }

        static bool Libre(int x, int y, int l, int h, List<Win32.RECT> poses, IList<Win32.RECT> obstacles, int e)
        {
            foreach (var o in poses) if (Touche(x, y, l, h, o, e)) return false;
            foreach (var o in obstacles) if (Touche(x, y, l, h, o, 0)) return false;
            return true;
        }

        static bool Touche(int x, int y, int l, int h, Win32.RECT o, int e)
        {
            return x < o.Right + e && x + l > o.Left - e && y < o.Bottom + e && y + h > o.Top - e;
        }

        // Ramène la carte dans la zone, marge comprise. Trop grande, elle s'aligne en haut à gauche.
        public static Win32.RECT Ramener(Win32.RECT r, Win32.RECT zone, int marge)
        {
            int l = r.Right - r.Left, h = r.Bottom - r.Top;
            int x = Math.Max(zone.Left + marge, Math.Min(r.Left, zone.Right - marge - l));
            int y = Math.Max(zone.Top + marge, Math.Min(r.Top, zone.Bottom - marge - h));
            return new Win32.RECT(x, y, x + l, y + h);
        }

        public static Win32.RECT Aimanter(Win32.RECT r, IList<Win32.RECT> autres, Win32.RECT zone, int marge, int ecart, int seuil)
        {
            int l = r.Right - r.Left, h = r.Bottom - r.Top;
            var xs = new List<int> { zone.Left + marge, zone.Right - marge - l };
            var ys = new List<int> { zone.Top + marge, zone.Bottom - marge - h };
            foreach (var o in autres)
            {
                xs.Add(o.Left); xs.Add(o.Right - l); xs.Add(o.Right + ecart); xs.Add(o.Left - ecart - l);
                ys.Add(o.Top); ys.Add(o.Bottom - h); ys.Add(o.Bottom + ecart); ys.Add(o.Top - ecart - h);
            }
            int x = Proche(r.Left, xs, seuil), y = Proche(r.Top, ys, seuil);
            return new Win32.RECT(x, y, x + l, y + h);
        }

        static int Proche(int v, List<int> candidats, int seuil)
        {
            int meilleur = v, ecart = seuil + 1;
            foreach (int c in candidats) if (Math.Abs(c - v) < ecart) { ecart = Math.Abs(c - v); meilleur = c; }
            return meilleur;
        }

        // ---------- réglage ----------

        // Une entrée mal formée ou hors de 0 à 1 est ignorée : la carte reprend sa place par défaut.
        public static Dictionary<string, int[]> Lire(string reglage)
        {
            var d = new Dictionary<string, int[]>();
            foreach (var p in (reglage ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = p.Split('='); if (kv.Length != 2) continue;
                var f = kv[1].Split('/'); int fx, fy;
                if (f.Length != 2 || !int.TryParse(f[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out fx)
                    || !int.TryParse(f[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out fy)) continue;
                if (fx < 0 || fx > Echelle || fy < 0 || fy > Echelle) continue;
                d[kv[0].Trim()] = new[] { fx, fy };
            }
            return d;
        }

        public static string Ecrire(Dictionary<string, int[]> places)
        {
            var l = new List<string>();
            foreach (var p in places) l.Add(p.Key + "=" + p.Value[0].ToString(CultureInfo.InvariantCulture) + "/" + p.Value[1].ToString(CultureInfo.InvariantCulture));
            return string.Join(",", l);
        }

        // Convertit une position en fraction de la course libre, et inversement.
        public static int Fraction(int position, int debut, int fin, int taille, int marge)
        {
            int course = fin - debut - 2 * marge - taille;
            if (course <= 0) return 0;
            return (int)Math.Max(0, Math.Min(Echelle, Math.Round((position - debut - marge) * (double)Echelle / course)));
        }

        public static int Position(int fraction, int debut, int fin, int taille, int marge)
        {
            int course = Math.Max(0, fin - debut - 2 * marge - taille);
            return debut + marge + (int)Math.Round(fraction * (double)course / Echelle);
        }
    }
}
