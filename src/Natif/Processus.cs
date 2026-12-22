using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Design.Natif
{
    // Relevé de tous les processus en un appel (NtQuerySystemInformation, classe 5), sans en ouvrir aucun.
    // Les processus de même nom sont regroupés, ce qui réunit ceux d'un navigateur.
    public sealed class Processus
    {
        public sealed class Groupe { public string Nom; public int Pid; public double Processeur; public ulong Memoire; }

        IntPtr tampon = IntPtr.Zero;
        int taille;
        Dictionary<string, long> temps0 = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        long horloge0;

        // Processeur : part de la machine depuis le relevé précédent, 0 au premier.
        public List<Groupe> Relever()
        {
            var groupes = new Dictionary<string, Groupe>(StringComparer.OrdinalIgnoreCase);
            var temps = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            // SYSTEM_PROCESS_INFORMATION en 64 bits.
            if (IntPtr.Size != 8 || !Lire()) return new List<Groupe>();
            long horloge = DateTime.UtcNow.Ticks;
            int o = 0;
            for (;;)
            {
                IntPtr e = tampon + o;
                int suivant = Marshal.ReadInt32(e);
                long pid = Marshal.ReadIntPtr(e + 80).ToInt64();
                if (pid > 4)
                {
                    int lg = Marshal.ReadInt16(e + 56);
                    IntPtr nom = Marshal.ReadIntPtr(e + 64);
                    string n = nom == IntPtr.Zero ? "" : Marshal.PtrToStringUni(nom, lg / 2);
                    if (n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) n = n.Substring(0, n.Length - 4);
                    long t = Marshal.ReadInt64(e + 40) + Marshal.ReadInt64(e + 48);   // utilisateur + noyau, en 100 ns
                    ulong prive = (ulong)Marshal.ReadInt64(e + 8);
                    Groupe g;
                    if (!groupes.TryGetValue(n, out g)) { g = new Groupe { Nom = n, Pid = (int)pid }; groupes[n] = g; }
                    g.Memoire += prive;
                    long s; temps.TryGetValue(n, out s); temps[n] = s + t;
                }
                if (suivant == 0) break;
                o += suivant;
            }
            long dt = horloge - horloge0;
            if (horloge0 != 0 && dt > 0)
                foreach (var g in groupes.Values)
                {
                    long avant;
                    if (temps0.TryGetValue(g.Nom, out avant)) g.Processeur = Math.Max(0, (temps[g.Nom] - avant) / (double)dt / Environment.ProcessorCount);
                }
            temps0 = temps; horloge0 = horloge;
            return new List<Groupe>(groupes.Values);
        }

        bool Lire()
        {
            for (int essai = 0; essai < 4; essai++)
            {
                if (tampon == IntPtr.Zero) { taille = Math.Max(taille, 1 << 20); tampon = Marshal.AllocHGlobal(taille); }
                int requis;
                int r = Win32.NtQuerySystemInformation(5, tampon, taille, out requis);
                if (r == 0) return true;
                if (r != unchecked((int)0xC0000004)) return false;   // autre chose que « tampon trop petit »
                Marshal.FreeHGlobal(tampon); tampon = IntPtr.Zero; taille = Math.Max(requis, taille) + (1 << 16);
            }
            return false;
        }

        public void Liberer() { if (tampon != IntPtr.Zero) { Marshal.FreeHGlobal(tampon); tampon = IntPtr.Zero; } temps0.Clear(); horloge0 = 0; }

    }
}
