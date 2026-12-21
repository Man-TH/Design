using System;
using System.Runtime.InteropServices;
using Design.Interface;
using Design.Natif;

namespace Design.Essais
{
    // Ombre et verre étirés par tranches : identiques au dessin direct, à une unité près par canal, pour
    // plusieurs largeurs, hauteurs et rayons.
    public static partial class Lanceur
    {
        static void TranchesEtirees()
        {
            // Un cache par usage, comme dans le programme.
            var t = new Tranches(); var tv = new Tranches();
            try
            {
                foreach (var cas in new[] { new[] { 64, 18, 40 }, new[] { 48, 18, 30 }, new[] { 40, 8, 24 }, new[] { 64, 32, 60 }, new[] { 30, 15, 20 }, new[] { 24, 15, 20 } })
                {
                    int h = cas[0]; float rayon = cas[1]; int flou = cas[2];
                    int marge = flou * 3 / 2 + 2, hOmbre = h + 2 * marge + 4;
                    int bordOmbre = Tranches.Bord(marge, rayon, h), bordVerre = Tranches.Bord(0, rayon, h);
                    foreach (int l in new[] { 2 * bordOmbre + 2, 2 * bordOmbre + 37, 700, 1900 })
                    {
                        // Ombre, comme celle d'un volet : forme à « marge » des bords, décalée de 4 vers le bas.
                        int lo = l;
                        Action<Pinceau, int> ombre = (q, w) => q.Ombre(new RectF(marge, marge, w - marge, marge + h), rayon, 4, flou, Theme.DockOmbre);
                        int e = Ecart(lo, hOmbre, p => ombre(p, lo), p => t.Composer(p, bordOmbre, "ombre" + h + "|" + rayon + "|" + flou, ombre));
                        Verifier(e <= 1, "tranches : ombre " + lo + " × " + hOmbre + ", rayon " + rayon + ", flou " + flou + " identique au dessin direct (écart " + e + ")");
                        // Verre d'un volet (fond, filet dehors, bord de verre liquide).
                        int lv = l - 2 * marge;
                        if (lv <= 2 * bordVerre + 1) continue;
                        Action<Pinceau, int> verre = (q, w) => Volet.PeindreVerre(q, new RectF(0, 0, w, h), rayon, Theme.DockFond, Theme.DockBord, Theme.DockBordExterieur);
                        e = Ecart(lv, h, p => verre(p, lv), p => tv.Composer(p, bordVerre, "verre" + rayon, verre));
                        Verifier(e <= 1, "tranches : verre " + lv + " × " + h + ", rayon " + rayon + " identique au dessin direct (écart " + e + ")");
                    }
                }
                // Trop étroit pour être étiré : dessin direct.
                Action<Pinceau, int> etroit = (q, w) => Volet.PeindreVerre(q, new RectF(0, 0, w, 64), 18, Theme.DockFond, Theme.DockBord, Theme.DockBordExterieur);
                int b = Tranches.Bord(0, 18, 64);
                Verifier(Ecart(2 * b, 64, p => etroit(p, 2 * b), p => t.Composer(p, b, "etroit", etroit)) == 0, "tranches : plus étroit que la référence, dessin direct");
            }
            finally { t.Dispose(); tv.Dispose(); }
        }

        // Plus grand écart d'un canal entre deux dessins.
        static unsafe int Ecart(int l, int h, Action<Pinceau> a, Action<Pinceau> b)
        {
            IntPtr ma = Marshal.AllocHGlobal(l * h * 4), mb = Marshal.AllocHGlobal(l * h * 4);
            try
            {
                var ta = new Toile(ma, l, h); ta.Effacer(); a(new Pinceau(ta));
                var tb = new Toile(mb, l, h); tb.Effacer(); b(new Pinceau(tb));
                byte* pa = (byte*)ma, pb = (byte*)mb;
                int e = 0;
                for (int i = 0; i < l * h * 4; i++) e = Math.Max(e, Math.Abs(pa[i] - pb[i]));
                return e;
            }
            finally { Marshal.FreeHGlobal(ma); Marshal.FreeHGlobal(mb); }
        }
    }
}
