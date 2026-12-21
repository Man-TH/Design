using System;
using System.Runtime.InteropServices;

namespace Design.Natif
{
    // Charge de chaque cœur logique entre deux relevés. Attention : le temps noyau de Windows inclut le temps
    // d'inactivité.
    public sealed class Coeurs
    {
        long[] inactif0, total0;
        public float[] Charges { get; private set; }   // de 0 à 1 par cœur ; vide avant le second relevé

        public Coeurs() { Charges = new float[0]; }

        public void Relire()
        {
            long[] inactif, total;
            if (!Lire(out inactif, out total)) return;
            if (inactif0 != null && inactif0.Length == inactif.Length) Charges = Calculer(inactif0, total0, inactif, total);
            inactif0 = inactif; total0 = total;
        }

        // Part occupée de chaque cœur ; 0 si le temps total n'a pas avancé.
        public static float[] Calculer(long[] inactif0, long[] total0, long[] inactif1, long[] total1)
        {
            var c = new float[inactif1.Length];
            for (int i = 0; i < c.Length; i++)
            {
                long dt = total1[i] - total0[i], di = inactif1[i] - inactif0[i];
                c[i] = dt <= 0 ? 0 : Math.Max(0, Math.Min(1, 1 - di / (float)dt));
            }
            return c;
        }

        const int PERFORMANCES_PROCESSEURS = 8;
        [StructLayout(LayoutKind.Sequential)]
        struct PERF { public long Inactif, Noyau, Utilisateur, Dpc, Interruptions; public uint NombreInterruptions; }

        static bool Lire(out long[] inactif, out long[] total)
        {
            inactif = total = null;
            int n = Environment.ProcessorCount, t = Marshal.SizeOf(typeof(PERF));
            IntPtr tampon = Marshal.AllocHGlobal(n * t);
            try
            {
                int rendu;
                if (Win32.NtQuerySystemInformation(PERFORMANCES_PROCESSEURS, tampon, n * t, out rendu) != 0) return false;
                int k = rendu / t;
                inactif = new long[k]; total = new long[k];
                for (int i = 0; i < k; i++)
                {
                    var p = (PERF)Marshal.PtrToStructure(new IntPtr(tampon.ToInt64() + i * t), typeof(PERF));
                    inactif[i] = p.Inactif; total[i] = p.Noyau + p.Utilisateur;
                }
                return k > 0;
            }
            finally { Marshal.FreeHGlobal(tampon); }
        }

    }
}
