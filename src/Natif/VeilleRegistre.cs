using System;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;

namespace Design.Natif
{
    // Prévient à chaque changement sous une clé du registre. RegNotifyChangeKeyValue ne sert qu'une fois : on
    // le réarme avant de lever le signal, sur un fil du pool. Un changement pendant un signal en lève un
    // autre, donc l'appelant doit protéger son état.
    public sealed class VeilleRegistre : IDisposable
    {
        readonly Action signaler;
        readonly string nom;
        readonly int filtre;
        IntPtr cle;
        AutoResetEvent avis;
        RegisteredWaitHandle attente;

        // Clé de l'utilisateur, valeurs et sous-clés.
        public VeilleRegistre(string sousCle, Action signaler) : this(RegistryHive.CurrentUser, sousCle, true, signaler) { }

        // valeurs = false : seulement les ajouts et retraits de clés, pour une clé que Windows réécrit sans
        // cesse.
        public VeilleRegistre(RegistryHive racine, string sousCle, bool valeurs, Action signaler)
        {
            this.signaler = signaler;
            nom = sousCle;
            filtre = REG_NOTIFY_CHANGE_NAME | (valeurs ? REG_NOTIFY_CHANGE_LAST_SET : 0) | REG_NOTIFY_THREAD_AGNOSTIC;
            if (RegOpenKeyEx(new IntPtr(unchecked((int)racine)), sousCle, 0, KEY_READ, out cle) != 0) { cle = IntPtr.Zero; return; }
            avis = new AutoResetEvent(false);
            if (!Armer()) { Fermer(); return; }
            attente = ThreadPool.RegisterWaitForSingleObject(avis, delegate { if (Armer()) signaler(); }, null, -1, false);
        }

        public bool Active { get { return cle != IntPtr.Zero; } }

        bool Armer()
        {
            int r = RegNotifyChangeKeyValue(cle, true, filtre, avis.SafeWaitHandle.DangerousGetHandle(), true);
            if (r != 0) Journal.Erreur("Veille du registre refusée (" + r + ") : " + nom);
            return r == 0;
        }

        // Attend la fin d'un signal en cours avant de fermer la clé et l'événement qu'il réarme.
        public void Dispose()
        {
            if (attente != null)
            {
                using (var fin = new ManualResetEvent(false))
                    if (attente.Unregister(fin)) fin.WaitOne(2000);
                attente = null;
            }
            Fermer();
        }

        void Fermer()
        {
            if (cle != IntPtr.Zero) { RegCloseKey(cle); cle = IntPtr.Zero; }
            if (avis != null) { avis.Dispose(); avis = null; }
        }

        const int KEY_READ = 0x20019;
        const int REG_NOTIFY_CHANGE_NAME = 1, REG_NOTIFY_CHANGE_LAST_SET = 4, REG_NOTIFY_THREAD_AGNOSTIC = 0x10000000;
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern int RegOpenKeyEx(IntPtr racine, string sousCle, int options, int acces, out IntPtr cle);
        [DllImport("advapi32.dll")] static extern int RegNotifyChangeKeyValue(IntPtr cle, bool sousArbre, int filtre, IntPtr evenement, bool asynchrone);
        [DllImport("advapi32.dll")] static extern int RegCloseKey(IntPtr cle);
    }
}
