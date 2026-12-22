using System;
using System.Runtime.InteropServices;
using Design.Natif;

namespace Design.Barre
{
    // Raccourci qui ouvre le lanceur depuis n'importe quelle application. Windows ne nous transmet que cette
    // combinaison (RegisterHotKey) : aucune autre touche n'est lue. Réglage « lanceur.raccourci », vide pour
    // s'en passer.
    public sealed class RaccourciLanceur : IDisposable
    {
        public const string CLE = "lanceur.raccourci", CLE_GARDE = "lanceur.raccourci.garde", DEFAUT = "Alt+Espace";
        public const int WM_HOTKEY = 0x0312;
        public const uint ALT = 1, CTRL = 2, MAJ = 4, WIN = 8;
        const uint SANS_REPETITION = 0x4000;
        const int ID = 1, DEJA_PRIS = 1409;

        readonly IntPtr fenetre;
        public bool Actif { get; private set; }

        public RaccourciLanceur(IntPtr fenetre)
        {
            this.fenetre = fenetre;
            string r = Reglages.Texte(CLE, DEFAUT);
            Choisi = r.Length > 0 ? r : Reglages.Texte(CLE_GARDE, DEFAUT);
        }

        // Le raccourci réglé, même coupé, ou celui par défaut.
        public string Choisi { get; private set; }

        // Au démarrage, un refus reste au journal : l'utilisateur n'a encore rien demandé.
        public void Demarrer()
        {
            if (Reglages.Texte(CLE, DEFAUT).Length > 0) Prendre(Choisi, false);
        }

        // Choix de l'utilisateur, gardé seulement si Windows l'accepte.
        public void Activer(bool oui)
        {
            Rendre();
            if (!oui) { Reglages.Ecrire(CLE_GARDE, Choisi); Reglages.Ecrire(CLE, ""); Journal.Info("Raccourci du lanceur : coupé"); return; }
            if (Prendre(Choisi, true)) Reglages.Ecrire(CLE, Choisi);
        }

        bool Prendre(string texte, bool montrer)
        {
            uint modificateurs, touche;
            string raison;
            if (!Lire(texte, out modificateurs, out touche)) raison = Langue.T("Combinaison non reconnue.", "Unknown key combination.");
            else if (RegisterHotKey(fenetre, ID, modificateurs | SANS_REPETITION, touche)) { Actif = true; Journal.Info("Raccourci du lanceur : " + texte); return true; }
            else
            {
                int e = Marshal.GetLastWin32Error();
                raison = e == DEJA_PRIS ? Langue.T("Une autre application l’utilise déjà.", "Another app already uses it.") : new System.ComponentModel.Win32Exception(e).Message;
            }
            string titre = Langue.Touches(texte) + Langue.T(" indisponible", " unavailable");
            if (montrer) Journal.Echouer(titre, raison); else Journal.Info("Raccourci du lanceur : " + titre + " (" + raison + ")");
            return false;
        }

        void Rendre() { if (Actif) { UnregisterHotKey(fenetre, ID); Actif = false; } }

        // Une seule touche, avec Alt, Ctrl ou Win. Maj seule prendrait une lettre à toutes les applications.
        public static bool Lire(string texte, out uint modificateurs, out uint touche)
        {
            modificateurs = 0; touche = 0;
            var vk = Raccourci.Touches(texte);
            if (vk == null) return false;
            foreach (ushort v in vk)
            {
                uint m = v == 0x12 ? ALT : v == 0x11 ? CTRL : v == 0x10 ? MAJ : v == 0x5B ? WIN : 0;
                if (m != 0) modificateurs |= m;
                else if (touche != 0) return false;
                else touche = v;
            }
            return touche != 0 && (modificateurs & (ALT | CTRL | WIN)) != 0;
        }

        public void Dispose() { Rendre(); }

        [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterHotKey(IntPtr h, int id, uint modificateurs, uint touche);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    }
}
