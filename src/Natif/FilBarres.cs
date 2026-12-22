using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace Design.Natif
{
    // Fait les demandes à l'Explorateur sur les barres (place, masquage) une par une, dans l'ordre, sur un fil à
    // part. L'Explorateur met jusqu'à 160 ms à répondre pendant qu'il replace les fenêtres : l'attendre sur le fil
    // de l'interface figerait la barre et le dock au même moment.
    public static class FilBarres
    {
        const uint QS_SENDMESSAGE = 0x40, PM_SANS_RETIRER = 0;
        static readonly Queue<Action> file = new Queue<Action>();
        static Thread fil;

        public static void Poster(Action demande)
        {
            lock (file)
            {
                file.Enqueue(demande);
                if (fil == null) { fil = new Thread(Boucle) { IsBackground = true, Name = "Demandes à l'Explorateur" }; fil.Start(); }
                Monitor.Pulse(file);
            }
        }

        static void Boucle()
        {
            for (;;)
            {
                Action demande;
                lock (file) { while (file.Count == 0) Monitor.Wait(file); demande = file.Dequeue(); }
                try { demande(); }
                catch (Exception e) { Journal.Erreur("Demande à l'Explorateur : " + e.Message); }
            }
        }

        // Fait la demande après toutes celles déjà en file, et attend qu'elle soit finie. Seulement au démarrage, à
        // l'arrêt et quand l'Explorateur redémarre. Faux si le délai passe.
        // Déplacer une fenêtre de l'interface depuis ce fil lui envoie un message : on les laisse passer pendant
        // l'attente, sinon chacun attendrait l'autre.
        public static bool Attendre(Action demande, int delaiMs)
        {
            if (Thread.CurrentThread == fil) { demande(); return true; }
            var fini = new ManualResetEvent(false);
            Poster(delegate { try { demande(); } finally { fini.Set(); } });
            var poignees = new[] { fini.SafeWaitHandle.DangerousGetHandle() };
            int debut = Environment.TickCount;
            for (;;)
            {
                int reste = delaiMs - (Environment.TickCount - debut);
                if (reste <= 0) return fini.WaitOne(0);
                uint r = MsgWaitForMultipleObjects(1, poignees, false, (uint)reste, QS_SENDMESSAGE);
                if (r == 0) { GC.KeepAlive(fini); return true; }
                Win32.MSG m;
                PeekMessage(out m, IntPtr.Zero, 0, 0, PM_SANS_RETIRER | (QS_SENDMESSAGE << 16));   // délivre les messages envoyés
            }
        }

        [DllImport("user32.dll")] static extern uint MsgWaitForMultipleObjects(int n, IntPtr[] poignees, bool toutes, uint ms, uint masque);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool PeekMessage(out Win32.MSG m, IntPtr h, int min, int max, uint options);
    }
}
