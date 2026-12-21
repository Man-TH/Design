using System;
using System.Runtime.InteropServices;

namespace Design.Natif
{
    public enum Arret { Veille, Redemarrer, Eteindre, FermerSession }

    // Veille, redémarrage, arrêt, fermeture de session et verrouillage, avec les mêmes appels que le menu
    // Démarrer. L'arrêt reste « hybride » (démarrage rapide) quand Windows le permet. « Rouvrir les
    // applications » relance à la session suivante celles qui se sont inscrites pour ça, comme « shutdown
    // /g ».
    public static class Alimentation
    {
        public const uint SHUTDOWN_RESTART = 0x4, SHUTDOWN_POWEROFF = 0x8, SHUTDOWN_RESTARTAPPS = 0x80, SHUTDOWN_HYBRID = 0x200;
        const uint RAISON_PREVUE = 0x80000000;   // « autre (prévu) », la raison du menu Démarrer
        const uint EWX_LOGOFF = 0;

        // Drapeaux d'arrêt pour un choix ; 0 pour la veille et la session, qui ne passent pas par cet appel.
        public static uint Drapeaux(Arret choix, bool rouvrir, bool hybride)
        {
            uint d;
            if (choix == Arret.Redemarrer) d = SHUTDOWN_RESTART;
            else if (choix == Arret.Eteindre) d = SHUTDOWN_POWEROFF | (hybride ? SHUTDOWN_HYBRID : 0);
            else return 0;
            return d | (rouvrir ? SHUTDOWN_RESTARTAPPS : 0);
        }

        // Vrai si Windows a accepté. Un refus est montré à l'utilisateur (Journal.Echouer).
        public static bool Executer(Arret choix, bool rouvrir)
        {
            Journal.Info("Alimentation : " + choix + (rouvrir ? " (applications rouvertes ensuite)" : ""));
            if (choix == Arret.Veille) return Verifier(SetSuspendState(false, false, false), Langue.T("Mise en veille refusée par Windows", "Windows refused to sleep"));
            if (choix == Arret.FermerSession) return Verifier(ExitWindowsEx(EWX_LOGOFF, RAISON_PREVUE), Langue.T("Fermeture de session refusée par Windows", "Windows refused to sign out"));
            string refus = choix == Arret.Redemarrer ? Langue.T("Redémarrage refusé par Windows", "Windows refused to restart") : Langue.T("Arrêt refusé par Windows", "Windows refused to shut down");
            if (!DroitArreter()) return Verifier(false, refus);
            int r = InitiateShutdownW(null, null, 0, Drapeaux(choix, rouvrir, true), RAISON_PREVUE);
            // Windows refuse l'arrêt hybride quand la veille prolongée est désactivée : on retombe sur un
            // arrêt complet.
            if (r != 0 && choix == Arret.Eteindre) r = InitiateShutdownW(null, null, 0, Drapeaux(choix, rouvrir, false), RAISON_PREVUE);
            if (r != 0) Journal.Echouer(refus, new System.ComponentModel.Win32Exception(r).Message + Langue.T(" (erreur ", " (error ") + r + ")");
            return r == 0;
        }

        public static void Verrouiller() { Verifier(LockWorkStation(), Langue.T("Verrouillage de l'écran refusé par Windows", "Windows refused to lock the screen")); }

        static bool Verifier(bool ok, string titre)
        {
            if (!ok)
            {
                int r = Marshal.GetLastWin32Error();
                Journal.Echouer(titre, new System.ComponentModel.Win32Exception(r).Message + Langue.T(" (erreur ", " (error ") + r + ")");
            }
            return ok;
        }

        // Active le privilège d'arrêt dans notre jeton. Tout utilisateur le possède, mais il est désactivé
        // par défaut. En cas d'échec, l'erreur se lit avec GetLastWin32Error.
        public static bool DroitArreter()
        {
            IntPtr jeton;
            if (!OpenProcessToken(GetCurrentProcess(), 0x28, out jeton)) return false;   // TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY
            try
            {
                var p = new PRIVILEGES { Nombre = 1, Attributs = 2 };   // SE_PRIVILEGE_ENABLED
                if (!LookupPrivilegeValueW(null, "SeShutdownPrivilege", out p.Luid)) return false;
                // AdjustTokenPrivileges peut réussir sans rien activer : il faut aussi vérifier
                // ERROR_NOT_ALL_ASSIGNED (1300).
                return AdjustTokenPrivileges(jeton, false, ref p, 0, IntPtr.Zero, IntPtr.Zero) && Marshal.GetLastWin32Error() == 0;
            }
            finally { Win32.CloseHandle(jeton); }
        }

        // TOKEN_PRIVILEGES à un seul privilège : 16 octets, avec un LUID aligné sur 4. L'alignement par
        // défaut (8) en donne 24 ; Windows lit alors un autre privilège et refuse l'arrêt (erreur 1300).
        [StructLayout(LayoutKind.Sequential, Pack = 4)] public struct PRIVILEGES { public int Nombre; public long Luid; public int Attributs; }
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(IntPtr processus, uint acces, out IntPtr jeton);
        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool LookupPrivilegeValueW(string systeme, string nom, out long luid);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool AdjustTokenPrivileges(IntPtr jeton, bool toutRetirer, ref PRIVILEGES nouveaux, int taille, IntPtr anciens, IntPtr tailleAnciens);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern int InitiateShutdownW(string machine, string message, uint delai, uint drapeaux, uint raison);
        [DllImport("user32.dll", SetLastError = true)] static extern bool ExitWindowsEx(uint drapeaux, uint raison);
        [DllImport("user32.dll", SetLastError = true)] static extern bool LockWorkStation();
        [DllImport("powrprof.dll", SetLastError = true)] static extern bool SetSuspendState(bool hiberner, bool forcer, bool sansReveil);
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
    }
}
