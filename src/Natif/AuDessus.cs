using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace Design.Natif
{
    // Ordre des fenêtres : l'application active passe devant les autres, et le dock reste
    // devant toutes. Une fenêtre laissée « toujours au-dessus » (WS_EX_TOPMOST) par un autre programme
    // casserait cet ordre : on lui retire la marque dès qu'une autre application devient active. Seules les
    // fenêtres présentes dans la barre des tâches sont touchées ; les voiles de capture, les fenêtres d'outil
    // et l'image dans l'image gardent la leur. Windows refuse le changement sur un programme lancé en
    // administrateur : c'est noté une fois, puis ignoré.
    public static class AuDessus
    {
        const long WS_EX_TOPMOST = 0x8;
        static readonly HashSet<IntPtr> refusees = new HashSet<IntPtr>();

        // Vrai pour une fenêtre marquée qui n'est ni l'active ni la nôtre.
        public static bool ACeder(bool deLaBarre, long styleEx, int pid, int pidActif, int moi)
        {
            return deLaBarre && (styleEx & WS_EX_TOPMOST) != 0 && pid != pidActif && pid != moi;
        }

        // Vrai si l'application active est elle-même marquée, hors plein écran : la barre, le dock et l'île
        // doivent repasser devant.
        public static bool DoitRelever(bool deLaBarre, long styleEx, bool pleinEcran)
        {
            return deLaBarre && (styleEx & WS_EX_TOPMOST) != 0 && !pleinEcran;
        }

        // À appeler à chaque changement d'application active. Rend vrai si la barre, le dock et l'île doivent
        // repasser devant. Sans effet si l'active n'est pas une application (menu Démarrer, dialogue,
        // Bureau).
        public static bool Suivre(IntPtr active, bool pleinEcran)
        {
            if (active == IntPtr.Zero || !Fenetres.DeLaBarre(active)) return false;
            Ceder(active, Process.GetCurrentProcess().Id);
            return DoitRelever(true, Style(active), pleinEcran);
        }

        // Retire la marque des autres applications et les range sous l'active. Rend leur nombre.
        public static int Ceder(IntPtr active, int moi) { return Ranger(Concernees(active, moi), active); }

        // Fenêtres marquées qui doivent passer derrière l'active. Ne change rien.
        public static List<IntPtr> Concernees(IntPtr active, int moi)
        {
            int pidActif; Win32.GetWindowThreadProcessId(active, out pidActif);
            var l = new List<IntPtr>();
            EnumWindows(delegate(IntPtr h, IntPtr x)
            {
                if (h == active || (Style(h) & WS_EX_TOPMOST) == 0) return true;
                int pid; Win32.GetWindowThreadProcessId(h, out pid);
                if (ACeder(Fenetres.DeLaBarre(h), Style(h), pid, pidActif, moi)) l.Add(h);
                return true;
            }, IntPtr.Zero);
            return l;
        }

        // Appelable depuis n'importe quel fil.
        public static int Ranger(List<IntPtr> fenetres, IntPtr active)
        {
            lock (refusees) return RangerSous(fenetres, active);
        }

        static int RangerSous(List<IntPtr> fenetres, IntPtr active)
        {
            int pidActif; Win32.GetWindowThreadProcessId(active, out pidActif);
            int n = 0;
            foreach (var h in fenetres)
            {
                if (refusees.Contains(h)) continue;
                Win32.SetWindowPos(h, Win32.HWND_NOTOPMOST, 0, 0, 0, 0, Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
                int pid; Win32.GetWindowThreadProcessId(h, out pid);
                string exe = Nom(pid);
                if ((Style(h) & WS_EX_TOPMOST) != 0)
                {
                    refusees.Add(h);
                    Journal.Info("Premier plan : « toujours au-dessus » gardé par " + exe + " (changement refusé par Windows)");
                    continue;
                }
                // Sans la marque, la fenêtre reste en tête des fenêtres ordinaires : il faut la ranger sous
                // l'active. Si l'active est marquée, elle est déjà devant, et se ranger sous elle rendrait la
                // marque (Windows place une fenêtre dans la bande de celle qui la précède).
                if ((Style(active) & WS_EX_TOPMOST) == 0)
                    Win32.SetWindowPos(h, active, 0, 0, 0, 0, Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
                Journal.Info("Premier plan : « toujours au-dessus » retiré de " + exe + ", rangée sous " + Nom(pidActif));
                n++;
            }
            return n;
        }

        static long Style(IntPtr h) { return (long)Win32.GetWindowLongPtr(h, Win32.GWL_EXSTYLE); }

        internal static string Nom(int pid)
        {
            string c = Win32.CheminProcessus(pid);
            return string.IsNullOrEmpty(c) ? "processus " + pid : Path.GetFileName(c);
        }

        delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
    }
}
