using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Design.Natif
{
    // Dit si une carte se voit, d'après l'ordre des fenêtres lu une seule fois. Demander à Windows ce qu'il y a sous
    // chaque point prenait jusqu'à cent questions, et l'interface attendait à chaque changement d'application.
    public static class Couverture
    {
        // « Sure » faux : fenêtre en couche, peut-être vide à cet endroit. Seul Windows peut alors trancher.
        public struct Devant { public Win32.RECT Place; public bool Sure; }

        // Fenêtres qui couvrent quelque chose, de la plus haute jusqu'à la première du bloc des cartes.
        public static List<Devant> Lire(ICollection<IntPtr> bloc)
        {
            var l = new List<Devant>();
            int n = 0;
            for (IntPtr h = GetTopWindow(IntPtr.Zero); h != IntPtr.Zero && n++ < MAX && !bloc.Contains(h); h = Win32.GetWindow(h, GW_HWNDNEXT))
            {
                Win32.RECT r;
                if (!Win32.IsWindowVisible(h) || Win32.IsIconic(h)) continue;
                long style = (long)Win32.GetWindowLongPtr(h, Win32.GWL_EXSTYLE);
                if ((style & Win32.WS_EX_TRANSPARENT) != 0 || !Win32.GetWindowRect(h, out r) || r.Right <= r.Left || r.Bottom <= r.Top) continue;
                int cachee;
                if (Win32.DwmGetWindowAttribute(h, Win32.DWMWA_CLOAKED, out cachee, 4) == 0 && cachee != 0) continue;   // autre bureau virtuel, application suspendue
                l.Add(new Devant { Place = r, Sure = (style & Win32.WS_EX_LAYERED) == 0 });
            }
            return l;
        }

        // Vrai si l'un des points de la carte n'est couvert par rien.
        public static bool SeVoit(Win32.RECT carte, IList<Devant> devant, Func<Win32.POINT, bool> demander)
        {
            foreach (var p in Points(carte))
            {
                bool sure = false, doute = false;
                foreach (var d in devant)
                {
                    if (p.X < d.Place.Left || p.X >= d.Place.Right || p.Y < d.Place.Top || p.Y >= d.Place.Bottom) continue;
                    if (d.Sure) { sure = true; break; }
                    doute = true;
                }
                if (!sure && (!doute || demander(p))) return true;
            }
            return false;
        }

        static IEnumerable<Win32.POINT> Points(Win32.RECT o)
        {
            for (int y = o.Top + 24; y < o.Bottom; y += 60)
                foreach (int x in new[] { o.Left + 24, (o.Left + o.Right) / 2, o.Right - 24 }) yield return new Win32.POINT { X = x, Y = y };
        }

        const int MAX = 2000;
        const uint GW_HWNDNEXT = 2;
        [DllImport("user32.dll")] static extern IntPtr GetTopWindow(IntPtr h);
    }
}
