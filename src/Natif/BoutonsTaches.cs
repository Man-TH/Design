using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Design.Interface;

namespace Design.Natif
{
    public sealed class EtatBouton
    {
        public int Etat;            // BoutonsTaches.SANS, INDETERMINEE, NORMALE, ERREUR ou PAUSE
        public int Valeur;          // progression, de 0 à BoutonsTaches.PLEIN
        public ImagePixels Pastille;
    }

    // Progressions et pastilles que les applications posent sur leur bouton de la barre des tâches
    // (ITaskbarList3). Windows les envoie à la fenêtre désignée par la propriété « TaskbandHWND » de la
    // première barre trouvée, qui est la nôtre. Chaque message est relayé à l'Explorateur, qui reste à jour
    // et reprend la main à l'arrêt.
    public sealed class BoutonsTaches : IDisposable
    {
        public const int SANS = 0, INDETERMINEE = 1, NORMALE = 2, ERREUR = 4, PAUSE = 8, PLEIN = 0xFFFE;
        public const int PROGRESSION = Win32.WM_USER + 64, ETAT = Win32.WM_USER + 65, PASTILLE = Win32.WM_USER + 79;
        const string PROPRIETE = "TaskbandHWND", CLASSE = "Design.Taches";

        public readonly Dictionary<IntPtr, EtatBouton> Etats = new Dictionary<IntPtr, EtatBouton>();
        public event Action Change;
        readonly Func<IntPtr, ImagePixels> convertir;
        Win32.WndProc procedure;
        IntPtr fenetre, barre;

        public BoutonsTaches(Func<IntPtr, ImagePixels> convertir) { this.convertir = convertir; }

        public void Demarrer(IntPtr notreBarre)
        {
            barre = notreBarre;
            procedure = Journal.Chronometrer("boutons de la barre", Procedure);
            IntPtr inst = Win32.GetModuleHandle(null);
            var wc = new Win32.WNDCLASSEX { cbSize = Marshal.SizeOf(typeof(Win32.WNDCLASSEX)), lpfnWndProc = procedure, hInstance = inst, lpszClassName = CLASSE };
            if (Win32.RegisterClassEx(ref wc) == 0) Journal.Erreur("Classe " + CLASSE + " refusée : " + Marshal.GetLastWin32Error());
            fenetre = Win32.CreateWindowEx(Win32.WS_EX_TOOLWINDOW, CLASSE, "", Win32.WS_POPUP, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, inst, IntPtr.Zero);
            Designer();
        }

        // Pose la propriété sur notre barre. À refaire si la barre est recréée.
        public void Designer()
        {
            if (barre != IntPtr.Zero && fenetre != IntPtr.Zero && !SetProp(barre, PROPRIETE, fenetre))
                Journal.Erreur("Propriété " + PROPRIETE + " refusée : " + Marshal.GetLastWin32Error());
        }

        IntPtr Procedure(IntPtr h, int msg, IntPtr w, IntPtr l)
        {
            if (msg < Win32.WM_USER) return Win32.DefWindowProc(h, msg, w, l);
            try
            {
                // Lire la pastille avant de relayer : l'application peut détruire son icône dès que l'appel
                // revient.
                ImagePixels image = msg == PASTILLE && l != IntPtr.Zero ? convertir(l) : null;
                if (Appliquer(Etats, msg, w, l, image))
                {
                    Journal.Info("Bouton " + w + " : " + Texte(Etats, w));
                    if (Change != null) Change();
                }
            }
            catch (Exception e) { Journal.Erreur("Boutons de la barre : " + e); }
            return Relayer(msg, w, l);
        }

        IntPtr Relayer(int msg, IntPtr w, IntPtr l)
        {
            IntPtr cible = IntPtr.Zero, h = IntPtr.Zero;
            while ((h = Win32.FindWindowEx(IntPtr.Zero, h, "Shell_TrayWnd", null)) != IntPtr.Zero)
                if (h != barre) { cible = Win32.GetProp(h, PROPRIETE); break; }
            if (cible == IntPtr.Zero || cible == fenetre) return IntPtr.Zero;
            IntPtr r;
            Win32.SendMessageTimeout(cible, msg, w, l, Win32.SMTO_ABORTIFHUNG, 2000, out r);
            return r;
        }

        // ---------- règle ----------

        // Applique un message de bouton ; « image » est la pastille déjà lue. Vrai si le dock doit se
        // redessiner.
        public static bool Appliquer(Dictionary<IntPtr, EtatBouton> etats, int msg, IntPtr hwnd, IntPtr l, ImagePixels image)
        {
            if (hwnd == IntPtr.Zero || (msg != PROGRESSION && msg != ETAT && msg != PASTILLE)) return false;
            EtatBouton e;
            if (!etats.TryGetValue(hwnd, out e)) e = new EtatBouton();
            int etat = e.Etat, valeur = e.Valeur; var pastille = e.Pastille;
            if (msg == PROGRESSION)
            {
                valeur = Math.Max(0, Math.Min(PLEIN, (int)(long)l));
                if (etat != ERREUR && etat != PAUSE) etat = NORMALE;   // une valeur sans état bloquant vaut « normale »
            }
            else if (msg == ETAT)
            {
                etat = (int)(long)l;
                if (etat == SANS) valeur = 0;
            }
            else pastille = image;
            bool change = etat != e.Etat || valeur != e.Valeur || pastille != e.Pastille;
            e.Etat = etat; e.Valeur = valeur; e.Pastille = pastille;
            if (e.Etat == SANS && e.Pastille == null) etats.Remove(hwnd); else etats[hwnd] = e;
            return change;
        }

        public static string Texte(Dictionary<IntPtr, EtatBouton> etats, IntPtr hwnd)
        {
            EtatBouton e;
            if (!etats.TryGetValue(hwnd, out e)) return "rien";
            return "état " + e.Etat + ", progression " + (int)Math.Round(e.Valeur * 100.0 / PLEIN) + " %, pastille " + (e.Pastille != null ? "oui" : "non");
        }

        // Oublie les fenêtres disparues.
        public void Nettoyer() { var morts = new List<IntPtr>(); foreach (var h in Etats.Keys) if (!Win32.IsWindow(h)) morts.Add(h); foreach (var h in morts) Etats.Remove(h); }

        public void Dispose()
        {
            if (barre != IntPtr.Zero) RemoveProp(barre, PROPRIETE);
            if (fenetre != IntPtr.Zero) { Win32.DestroyWindow(fenetre); fenetre = IntPtr.Zero; }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SetProp(IntPtr h, string nom, IntPtr valeur);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr RemoveProp(IntPtr h, string nom);
    }
}
