using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Accessibility;

namespace Design.Natif
{
    // Position des icônes du bureau, lue par l'accessibilité de la liste de l'Explorateur. Vide si les icônes
    // sont masquées.
    public static class IconesBureau
    {
        [DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(IntPtr h, uint objet, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object acc);
        [DllImport("oleacc.dll")] static extern int AccessibleChildren(IAccessible parent, int debut, int nombre, [Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 2)] object[] enfants, out int obtenus);

        const uint OBJID_CLIENT = 0xFFFFFFFC;
        static Guid IID_IAccessible = new Guid("618736E0-3C3D-11CF-810C-00AA00389B71");

        // Fenêtre qui porte les icônes : « Progman » en général, et toujours depuis Windows 11 24H2. Avant,
        // un fond d'écran animé les déplaçait dans un « WorkerW » placé au-dessus.
        public static IntPtr Hote()
        {
            return Hote(Win32.FindWindow("Progman", null), VueSous, Travailleurs());
        }

        public static IntPtr Hote(IntPtr progman, Func<IntPtr, IntPtr> vueSous, IEnumerable<IntPtr> travailleurs)
        {
            if (progman != IntPtr.Zero && vueSous(progman) != IntPtr.Zero) return progman;
            foreach (var w in travailleurs) if (vueSous(w) != IntPtr.Zero) return w;
            return progman;
        }

        static IntPtr VueSous(IntPtr h) { return Win32.FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null); }

        static IEnumerable<IntPtr> Travailleurs()
        {
            for (IntPtr w = Win32.FindWindowEx(IntPtr.Zero, IntPtr.Zero, "WorkerW", null); w != IntPtr.Zero; w = Win32.FindWindowEx(IntPtr.Zero, w, "WorkerW", null))
                yield return w;
        }

        static IntPtr Liste()
        {
            IntPtr hote = Hote(), vue = hote == IntPtr.Zero ? IntPtr.Zero : VueSous(hote);
            return vue == IntPtr.Zero ? IntPtr.Zero : Win32.FindWindowEx(vue, IntPtr.Zero, "SysListView32", null);
        }

        // Rectangles des icônes à l'écran. L'en-tête de la liste est aussi un enfant, mais il n'a pas de
        // surface.
        public static List<Win32.RECT> Lire()
        {
            var r = new List<Win32.RECT>();
            IntPtr liste = Liste();
            if (liste == IntPtr.Zero || !Win32.IsWindowVisible(liste)) return r;
            try
            {
                object o;
                if (AccessibleObjectFromWindow(liste, OBJID_CLIENT, ref IID_IAccessible, out o) != 0) return r;
                var acc = (IAccessible)o;
                int n = acc.accChildCount, obtenus;
                if (n <= 0) return r;
                var enfants = new object[n];
                if (AccessibleChildren(acc, 0, n, enfants, out obtenus) != 0) return r;
                for (int i = 0; i < obtenus; i++)
                {
                    if (!(enfants[i] is int)) continue;
                    int g, h, l, ht;
                    acc.accLocation(out g, out h, out l, out ht, enfants[i]);
                    if (l > 0 && ht > 0) r.Add(new Win32.RECT(g, h, g + l, h + ht));
                }
            }
            catch (Exception e) { Journal.Erreur("Icônes du bureau : " + e.Message); }
            return r;
        }
    }
}
