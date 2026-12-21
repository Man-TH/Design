using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Design.Natif
{
    public sealed class FenetreApp
    {
        public IntPtr Hwnd;
        public string Id;      // identifiant d'application déclaré par la fenêtre, ou null
        public string Exe;     // chemin de l'exécutable du processus
        public long Ordre;     // rang de la dernière activation : la plus récente a le plus grand
        public long Arrivee;   // rang d'apparition de la fenêtre
        public long RangApp;   // rang d'apparition de son application, gardé tant qu'une de ses fenêtres reste ouverte
    }

    // Fenêtres qui auraient un bouton dans la barre des tâches, tenues à jour par les événements de Windows.
    public sealed class Fenetres
    {
        const int OBJID_WINDOW = 0; const uint GW_OWNER = 4; const int WS_EX_APPWINDOW = 0x40000;
        const uint EVENT_OBJECT_DESTROY = 0x8001, EVENT_OBJECT_HIDE = 0x8003, EVENT_OBJECT_CLOAKED = 0x8017, EVENT_OBJECT_UNCLOAKED = 0x8018;

        readonly Dictionary<IntPtr, FenetreApp> liste = new Dictionary<IntPtr, FenetreApp>();
        readonly List<IntPtr> crochets = new List<IntPtr>();
        Win32.WinEventProc rappel;
        long compteur, arrivees;
        readonly int moi = Process.GetCurrentProcess().Id;

        public IntPtr Active { get; private set; }
        public event Action Change;

        public IEnumerable<FenetreApp> Toutes { get { return liste.Values; } }

        public void Demarrer()
        {
            EnumWindows(delegate(IntPtr h, IntPtr l) { Evaluer(h, false); return true; }, IntPtr.Zero);
            rappel = Evenement;
            foreach (var e in new[] { Win32.EVENT_OBJECT_SHOW, EVENT_OBJECT_HIDE, EVENT_OBJECT_DESTROY, EVENT_OBJECT_CLOAKED, EVENT_OBJECT_UNCLOAKED, Win32.EVENT_SYSTEM_FOREGROUND })
                crochets.Add(Win32.SetWinEventHook(e, e, IntPtr.Zero, rappel, 0, 0, Win32.WINEVENT_OUTOFCONTEXT | Win32.WINEVENT_SKIPOWNPROCESS));
            Premier(Win32.GetForegroundWindow());
        }

        public void Arreter()
        {
            foreach (var c in crochets) if (c != IntPtr.Zero) Win32.UnhookWinEvent(c);
            crochets.Clear();
        }

        void Evenement(IntPtr hook, uint evt, IntPtr h, int obj, int enfant, uint fil, uint temps)
        {
            if (obj != OBJID_WINDOW || enfant != 0 || h == IntPtr.Zero) return;
            if (evt == Win32.EVENT_SYSTEM_FOREGROUND) { Premier(h); return; }
            if (evt == EVENT_OBJECT_DESTROY) { if (liste.Remove(h)) Signaler(); return; }
            if (Evaluer(h, true)) Signaler();
        }

        void Premier(IntPtr h)
        {
            Evaluer(h, false);
            FenetreApp f;
            if (liste.TryGetValue(h, out f)) f.Ordre = ++compteur;
            if (h != Active) { Active = h; Signaler(); }
        }

        void Signaler() { if (Change != null) Change(); }

        // Ajoute ou retire la fenêtre ; vrai si la liste a changé.
        bool Evaluer(IntPtr h, bool signaler)
        {
            if (Win32.GetAncestor(h, Win32.GA_ROOT) != h) return false;
            int pid; Win32.GetWindowThreadProcessId(h, out pid);
            bool dedans = pid != moi && DeLaBarre(h);
            bool connue = liste.ContainsKey(h);
            if (dedans == connue) return false;
            if (!dedans) { liste.Remove(h); return true; }
            string exe = Win32.CheminProcessus(pid);
            var f = new FenetreApp { Hwnd = h, Exe = exe, Ordre = ++compteur, Arrivee = ++arrivees,
                                     Id = Applications.IdentifiantDeFenetre(h) ?? Applications.IdentifiantDeProcessus(pid, exe) };
            f.RangApp = RangDeLApplication(liste.Values, f);
            if (f.Id == null && f.Exe == null) Journal.Info("Fenêtres : application illisible (classe " + Win32.Classe(h) + "), fenêtre absente du dock");
            liste[h] = f;
            return true;
        }

        // Une nouvelle fenêtre prend le rang de son application si elle est déjà ouverte : seule une nouvelle
        // application va au bout du dock.
        public static long RangDeLApplication(IEnumerable<FenetreApp> connues, FenetreApp neuve)
        {
            string cle = neuve.Id ?? neuve.Exe;
            long rang = neuve.Arrivee;
            if (cle == null) return rang;
            foreach (var f in connues)
                if (f != neuve && string.Equals(f.Id ?? f.Exe, cle, StringComparison.OrdinalIgnoreCase)) rang = Math.Min(rang, f.RangApp);
            return rang;
        }

        // Vrai si la barre des tâches montrerait cette fenêtre. L'énumération coûte cher : on ne la fait que
        // si la règle de base passe.
        public static bool DeLaBarre(IntPtr h) { return RegleDeBase(h) && DApplicationDeBureau(h); }

        static bool RegleDeBase(IntPtr h)
        {
            int masquee; Win32.DwmGetWindowAttribute(h, Win32.DWMWA_CLOAKED, out masquee, 4);
            long styleEx = (long)Win32.GetWindowLongPtr(h, Win32.GWL_EXSTYLE);
            return EstDeLaBarre(Win32.IsWindowVisible(h), masquee != 0, styleEx, Win32.GetWindow(h, GW_OWNER) != IntPtr.Zero);
        }

        // Depuis Windows 8, EnumWindows ne rend que les fenêtres des applications de bureau. Ça écarte les
        // surfaces du système comme « Nouvelle notification », que la barre des tâches ne montre pas non
        // plus.
        public static bool DApplicationDeBureau(IntPtr h)
        {
            bool trouvee = false;
            EnumWindows(delegate(IntPtr x, IntPtr l) { if (x != h) return true; trouvee = true; return false; }, IntPtr.Zero);
            return trouvee;
        }

        // Règle documentée de la barre des tâches : fenêtre visible et non masquée par le système.
        // WS_EX_APPWINDOW la force ; sinon, ni fenêtre d'outil ni fenêtre possédée.
        public static bool EstDeLaBarre(bool visible, bool masquee, long styleEx, bool possedee)
        {
            if (!visible || masquee) return false;
            if ((styleEx & WS_EX_APPWINDOW) != 0) return true;
            return (styleEx & Win32.WS_EX_TOOLWINDOW) == 0 && (styleEx & Win32.WS_EX_NOACTIVATE) == 0 && !possedee;
        }

        // ---------- gestes sur les fenêtres ----------

        // Fenêtres de cette application, avec la même règle.
        public static List<FenetreApp> DeLApplication(string id)
        {
            var l = new List<FenetreApp>();
            if (string.IsNullOrEmpty(id)) return l;
            int moi = Process.GetCurrentProcess().Id;
            EnumWindows(delegate(IntPtr h, IntPtr x)
            {
                int pid; Win32.GetWindowThreadProcessId(h, out pid);
                if (pid == moi || !DeLaBarre(h)) return true;
                string exe = Win32.CheminProcessus(pid);
                string sien = Applications.IdentifiantDeFenetre(h) ?? Applications.IdentifiantDeProcessus(pid, exe);
                if (string.Equals(sien, id, StringComparison.OrdinalIgnoreCase)) l.Add(new FenetreApp { Hwnd = h, Exe = exe, Id = sien });
                return true;
            }, IntPtr.Zero);
            return l;
        }

        // Toutes les fenêtres de la barre des tâches, la plus récente d'abord : l'ordre d'EnumWindows.
        public static List<FenetreApp> Ouvertes()
        {
            var l = new List<FenetreApp>();
            int moi = Process.GetCurrentProcess().Id;
            EnumWindows(delegate(IntPtr h, IntPtr x)
            {
                int pid; Win32.GetWindowThreadProcessId(h, out pid);
                if (pid == moi || !RegleDeBase(h)) return true;
                string exe = Win32.CheminProcessus(pid);
                l.Add(new FenetreApp { Hwnd = h, Exe = exe, Id = Applications.IdentifiantDeFenetre(h) ?? Applications.IdentifiantDeProcessus(pid, exe) });
                return true;
            }, IntPtr.Zero);
            return l;
        }

        // Ramène les fenêtres de l'application, ou la lance si elle n'en a pas.
        public static void MontrerOuLancer(string id)
        {
            var l = DeLApplication(id);
            if (l.Count > 0) Montrer(l); else Applications.Lancer(id);
        }

        // Ramène les fenêtres devant. La plus récente passe en dernier, pour avoir le focus.
        public static void Montrer(List<FenetreApp> fenetres)
        {
            var triees = new List<FenetreApp>(fenetres);
            triees.Sort((a, b) => a.Ordre.CompareTo(b.Ordre));
            foreach (var f in triees)
            {
                if (Win32.IsIconic(f.Hwnd)) ShowWindowAsync(f.Hwnd, Win32.SW_RESTORE);
                Win32.SetForegroundWindow(f.Hwnd);
            }
        }

        public static void Reduire(List<FenetreApp> fenetres)
        {
            foreach (var f in fenetres) ShowWindowAsync(f.Hwnd, Win32.SW_MINIMIZE);
        }

        public static void Fermer(List<FenetreApp> fenetres)
        {
            foreach (var f in fenetres) Win32.PostMessage(f.Hwnd, Win32.WM_SYSCOMMAND, new IntPtr(Win32.SC_CLOSE), IntPtr.Zero);
        }

        delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int cmd);
    }
}
