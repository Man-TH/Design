using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Design.Natif
{
    // Masque la barre des tâches de Windows et la rend telle quelle en partant. Elle passe en masquage
    // automatique, ce qui libère le bas de l'écran, puis on la cache. Son réglage d'origine est écrit sur le
    // disque avant tout changement, pour pouvoir réparer après un arrêt brutal (au lancement suivant ou avec
    // « Design.exe /restaurer »).
    public sealed class BarreWindows
    {
        readonly string fichierEtat;
        readonly Func<IntPtr> fausseBarre;
        IntPtr crochet;
        Win32.WinEventProc rappel;

        public BarreWindows(string dossier, Func<IntPtr> fausseBarre)
        {
            fichierEtat = Path.Combine(dossier, "barre_windows.txt");
            this.fausseBarre = fausseBarre;
        }

        // Barres de Windows (écran principal et secondaires), sans la nôtre.
        public IntPtr Principale()
        {
            IntPtr notre = fausseBarre == null ? IntPtr.Zero : fausseBarre();
            IntPtr h = IntPtr.Zero;
            while ((h = Win32.FindWindowEx(IntPtr.Zero, h, "Shell_TrayWnd", null)) != IntPtr.Zero)
                if (h != notre) return h;
            return IntPtr.Zero;
        }

        int LireEtat(IntPtr barre)
        {
            var d = new Win32.APPBARDATA { cbSize = Marshal.SizeOf(typeof(Win32.APPBARDATA)), hWnd = barre };
            return (int)(long)BarreReservee.Envoyer(Win32.ABM_GETSTATE, ref d);
        }

        void EcrireEtat(IntPtr barre, int etat)
        {
            var d = new Win32.APPBARDATA { cbSize = Marshal.SizeOf(typeof(Win32.APPBARDATA)), hWnd = barre, lParam = new IntPtr(etat) };
            BarreReservee.Envoyer(Win32.ABM_SETSTATE, ref d);
        }

        public void Masquer()
        {
            IntPtr barre = Principale();
            if (barre == IntPtr.Zero) { Journal.Erreur("Barre des tâches de Windows introuvable"); return; }
            if (!File.Exists(fichierEtat))
                Sauvegarde.Texte(fichierEtat, LireEtat(barre).ToString(), false, true);   // ne jamais écraser : c'est l'état d'origine
            EcrireEtat(barre, Win32.ABS_AUTOHIDE | (LireOrigine() & Win32.ABS_ALWAYSONTOP));
            Cacher();
            Surveiller(barre);
        }

        void Cacher()
        {
            foreach (IntPtr h in Fenetres())
                Win32.SetWindowPos(h, new IntPtr(1), 0, 0, 0, 0,
                    0x80 /* SWP_HIDEWINDOW */ | Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
        }

        System.Collections.Generic.List<IntPtr> Fenetres()
        {
            var l = new System.Collections.Generic.List<IntPtr>();
            IntPtr p = Principale(); if (p != IntPtr.Zero) l.Add(p);
            IntPtr h = IntPtr.Zero;
            while ((h = Win32.FindWindowEx(IntPtr.Zero, h, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero) l.Add(h);
            return l;
        }

        // L'Explorateur peut la remontrer (touche Windows, redémarrage) : on la recache dès l'événement.
        void Surveiller(IntPtr barre)
        {
            if (crochet != IntPtr.Zero) return;
            int pid; Win32.GetWindowThreadProcessId(barre, out pid);
            rappel = delegate(IntPtr hk, uint evt, IntPtr h, int obj, int enfant, uint fil, uint t)
            {
                if (obj != 0 || h == IntPtr.Zero) return;
                string c = Win32.Classe(h);
                if ((c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd") && h != (fausseBarre == null ? IntPtr.Zero : fausseBarre()))
                    Cacher();
            };
            crochet = Win32.SetWinEventHook(Win32.EVENT_OBJECT_SHOW, Win32.EVENT_OBJECT_SHOW, IntPtr.Zero, rappel, pid, 0, Win32.WINEVENT_OUTOFCONTEXT);
        }

        // Explorateur relancé : sa nouvelle barre est cachée et surveillée à son tour.
        public void Relancer()
        {
            if (crochet != IntPtr.Zero) { Win32.UnhookWinEvent(crochet); crochet = IntPtr.Zero; }
            Masquer();
        }

        int LireOrigine()
        {
            int v;
            return File.Exists(fichierEtat) && int.TryParse(File.ReadAllText(fichierEtat).Trim(), out v) ? v : Win32.ABS_ALWAYSONTOP;
        }

        public void Rendre()
        {
            if (crochet != IntPtr.Zero) { Win32.UnhookWinEvent(crochet); crochet = IntPtr.Zero; }
            IntPtr barre = Principale();
            if (barre != IntPtr.Zero && File.Exists(fichierEtat)) EcrireEtat(barre, LireOrigine());
            foreach (IntPtr h in Fenetres())
                Win32.SetWindowPos(h, Win32.HWND_TOPMOST, 0, 0, 0, 0,
                    Win32.SWP_SHOWWINDOW | Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
            if (File.Exists(fichierEtat)) File.Delete(fichierEtat);
        }
    }
}
