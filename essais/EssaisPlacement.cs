using System;
using System.Collections.Generic;
using Design.Natif;
using Design.Widgets;

namespace Design.Essais
{
    // Placement des cartes : place libre la plus proche (comparée à une recherche exhaustive au pixel),
    // aimant, réglage enregistré et retrouvé.
    public static partial class Lanceur
    {
        static void PlacementDesCartes()
        {
            var zone = new Win32.RECT(10, 20, 330, 240);
            const int m = 4, e = 6;
            // Place libre : gardée. Hors de la zone : ramenée contre la marge.
            var r = Placement.Resoudre(new[] { R(50, 60, 40, 30) }, new Win32.RECT[0], zone, m, e, null);
            Egal(R(50, 60, 40, 30), r[0], "place libre gardée");
            Egal(R(14, 24, 40, 30), Placement.Ramener(R(-90, -50, 40, 30), zone, m), "hors zone en haut à gauche : ramenée");
            Egal(R(286, 206, 40, 30), Placement.Ramener(R(900, 700, 40, 30), zone, m), "hors zone en bas à droite : ramenée");
            // Conflit : la seconde carte prend la place libre la plus proche, la première ne bouge pas.
            r = Placement.Resoudre(new[] { R(50, 60, 40, 30), R(62, 60, 40, 30) }, new Win32.RECT[0], zone, m, e, null);
            Egal(R(50, 60, 40, 30), r[0], "conflit : la carte déjà posée garde sa place");
            Egal(R(96, 60, 40, 30), r[1], "conflit : la seconde à droite, à l'écart exact");
            // Une carte peut toucher une icône, bord à bord.
            r = Placement.Resoudre(new[] { R(50, 60, 40, 30) }, new[] { R(80, 50, 20, 60) }, zone, m, e, null);
            Egal(R(40, 60, 40, 30), r[0], "icône : la carte se pose bord à bord, du côté le plus proche");
            // Zone pleine : la carte est ramenée dans la zone, et le résultat le signale.
            var libres = new bool[2];
            r = Placement.Resoudre(new[] { R(14, 24, 312, 212), R(100, 100, 40, 30) }, new Win32.RECT[0], zone, m, e, libres);
            Verifier(libres[0] && !libres[1], "zone pleine : la carte sans place le dit");
            Egal(R(100, 100, 40, 30), r[1], "zone pleine : place voulue gardée");

            // Tirages au hasard (graine fixe), comparés à toutes les positions possibles de la zone.
            var alea = new Random(1218);
            int cas = 0, justes = 0;
            for (int tour = 0; tour < 60; tour++)
            {
                var voulues = new List<Win32.RECT>(); var obstacles = new List<Win32.RECT>();
                int n = 2 + alea.Next(6), no = alea.Next(4);
                for (int i = 0; i < n; i++) voulues.Add(R(alea.Next(-40, 340), alea.Next(-20, 250), 20 + alea.Next(70), 15 + alea.Next(60)));
                for (int i = 0; i < no; i++) obstacles.Add(R(10 + alea.Next(300), 20 + alea.Next(200), 10 + alea.Next(30), 10 + alea.Next(30)));
                libres = new bool[n];
                r = Placement.Resoudre(voulues, obstacles, zone, m, e, libres);
                for (int i = 0; i < n; i++)
                {
                    cas++;
                    var v = Placement.Ramener(voulues[i], zone, m);
                    int l = v.Right - v.Left, h = v.Bottom - v.Top;
                    long meilleure = long.MaxValue;
                    for (int x = zone.Left + m; x + l <= zone.Right - m; x++)
                        for (int y = zone.Top + m; y + h <= zone.Bottom - m; y++)
                        {
                            long d = (long)(x - v.Left) * (x - v.Left) + (long)(y - v.Top) * (y - v.Top);
                            if (d < meilleure && LibreEssai(x, y, l, h, r, i, obstacles, e)) meilleure = d;
                        }
                    bool juste;
                    if (meilleure == long.MaxValue) juste = !libres[i] && r[i].Equals(v);
                    else
                    {
                        long d = (long)(r[i].Left - v.Left) * (r[i].Left - v.Left) + (long)(r[i].Top - v.Top) * (r[i].Top - v.Top);
                        juste = libres[i] && d == meilleure && r[i].Right - r[i].Left == l && r[i].Bottom - r[i].Top == h
                            && LibreEssai(r[i].Left, r[i].Top, l, h, r, i, obstacles, e)
                            && r[i].Left >= zone.Left + m && r[i].Right <= zone.Right - m && r[i].Top >= zone.Top + m && r[i].Bottom <= zone.Bottom - m;
                    }
                    if (juste) justes++;
                    else Console.WriteLine("  placement faux : tour " + tour + ", carte " + i + " → " + r[i].Left + "," + r[i].Top);
                }
            }
            Egal(cas, justes, "placement : chaque carte à la place libre la plus proche (recherche exhaustive), dans la zone, sans chevauchement");

            // Un bord proche s'aligne ; au-delà du seuil, rien ne bouge.
            var autre = R(100, 100, 50, 40);
            Egal(R(14, 61, 30, 20), Placement.Aimanter(R(20, 61, 30, 20), new[] { autre }, zone, m, e, 8), "aimant : contre la marge de la zone");
            Egal(R(100, 61, 30, 20), Placement.Aimanter(R(105, 61, 30, 20), new[] { autre }, zone, m, e, 8), "aimant : aligné au bord gauche d'une carte");
            Egal(R(40, 146, 30, 20), Placement.Aimanter(R(40, 150, 30, 20), new[] { autre }, zone, m, e, 8), "aimant : sous une carte, à l'écart exact");
            Egal(R(40, 61, 30, 20), Placement.Aimanter(R(40, 61, 30, 20), new[] { autre }, zone, m, e, 8), "aimant : loin de tout, rien ne bouge");

            // Une entrée mal formée ou hors bornes est ignorée.
            var p = Placement.Lire("meteo=0/100000, agenda=500/250 ,x=1,y=2/z,z=-1/5,w=5/100001");
            Verifier(p.Count == 2 && p["meteo"][0] == 0 && p["meteo"][1] == 100000 && p["agenda"][0] == 500 && p["agenda"][1] == 250, "places lues, mal formées ignorées");
            Egal("meteo=0/100000,agenda=500/250", Placement.Ecrire(p), "places écrites");
            Egal(0, Placement.Lire(null).Count, "sans réglage : aucune place");

            // Chaque position se retrouve au pixel près. Une carte contre le bord droit y reste quand la zone
            // change de largeur.
            int fausses = 0;
            for (int x = 20; x <= 2560 - 20 - 320; x++) if (Placement.Position(Placement.Fraction(x, 0, 2560, 320, 20), 0, 2560, 320, 20) != x) fausses++;
            Egal(0, fausses, "fraction : chaque position retrouvée au pixel près");
            int f = Placement.Fraction(2560 - 20 - 320, 0, 2560, 320, 20);
            Egal(1920 - 20 - 320, Placement.Position(f, 0, 1920, 320, 20), "fraction : contre le bord droit, y reste sur un écran plus petit");
            RangDuBloc();
        }

        // Bloc des cartes au-dessus du Bureau, sur un empilement simulé (1 = Bureau).
        static void RangDuBloc()
        {
            Func<int[], Func<IntPtr, IntPtr>> pile = ordre => h =>
            {
                int i = Array.IndexOf(ordre, (int)h);
                return i <= 0 ? IntPtr.Zero : new IntPtr(ordre[i - 1]);
            };
            var bloc = new HashSet<IntPtr> { new IntPtr(10), new IntPtr(11), new IntPtr(12), new IntPtr(20), new IntPtr(21), new IntPtr(22) };
            var bureau = new IntPtr(1);
            // Fenêtres étrangères : 99 et 98 sont visibles, 90 à 92 ne le sont pas.
            Func<IntPtr, bool> vue = h => (int)h >= 98;
            Verifier(Tableau.BlocIntact(bureau, bloc, pile(new[] { 99, 10, 11, 12, 20, 21, 22, 1 }), vue), "rang : bloc contigu au-dessus du bureau, rien à reposer");
            Verifier(Tableau.BlocIntact(bureau, bloc, pile(new[] { 20, 21, 22, 10, 11, 12, 1, 5 }), vue), "rang : l'ordre des cartes dans le bloc est libre");
            Verifier(!Tableau.BlocIntact(bureau, bloc, pile(new[] { 10, 11, 12, 99, 20, 21, 22, 1 }), vue), "rang : une fenêtre étrangère glissée dans le bloc le fait reposer");
            Verifier(!Tableau.BlocIntact(bureau, bloc, pile(new[] { 10, 11, 12, 20, 21, 22, 99, 1 }), vue), "rang : une fenêtre étrangère entre le bloc et le bureau le fait reposer");
            Verifier(!Tableau.BlocIntact(bureau, bloc, pile(new[] { 10, 11, 12, 20, 21, 1, 22 }), vue), "rang : une fenêtre du bloc passée sous le bureau le fait reposer");
            Verifier(!Tableau.BlocIntact(IntPtr.Zero, bloc, pile(new[] { 10, 11, 12, 20, 21, 22, 1 }), vue), "rang : bureau introuvable, bloc reposé");
            Func<IntPtr, IntPtr> boucle = h => h == bureau ? new IntPtr(10) : new IntPtr(10);
            Verifier(!Tableau.BlocIntact(bureau, bloc, boucle, vue), "rang : une même fenêtre relue ne compte qu'une fois");
            Verifier(Tableau.BlocIntact(bureau, bloc, pile(new[] { 99, 10, 11, 12, 20, 21, 22, 92, 91, 90, 1 }), vue), "rang : des fenêtres invisibles entre le bloc et le bureau ne le font pas reposer");
            Verifier(Tableau.BlocIntact(bureau, bloc, pile(new[] { 10, 11, 90, 12, 20, 21, 22, 1 }), vue), "rang : une fenêtre invisible dans le bloc ne le fait pas reposer");
            Verifier(!Tableau.BlocIntact(bureau, bloc, pile(new[] { 10, 11, 12, 20, 98, 21, 22, 91, 1 }), vue), "rang : une fenêtre vue reste une intruse, même après des invisibles");
            Func<IntPtr, IntPtr> boucleInvisible = h => new IntPtr(90);
            Verifier(!Tableau.BlocIntact(bureau, bloc, boucleInvisible, vue), "rang : une invisible relue sans fin arrête la remontée");
        }

        static Win32.RECT R(int x, int y, int l, int h) { return new Win32.RECT(x, y, x + l, y + h); }

        static bool LibreEssai(int x, int y, int l, int h, Win32.RECT[] poses, int avant, List<Win32.RECT> obstacles, int e)
        {
            for (int k = 0; k < avant; k++)
            {
                var o = poses[k];
                if (x < o.Right + e && x + l > o.Left - e && y < o.Bottom + e && y + h > o.Top - e) return false;
            }
            foreach (var o in obstacles) if (x < o.Right && x + l > o.Left && y < o.Bottom && y + h > o.Top) return false;
            return true;
        }
    }
}
