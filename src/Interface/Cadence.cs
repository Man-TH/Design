using System;
using System.Runtime.InteropServices;
using System.Threading;
using Design.Natif;

namespace Design.Interface
{
    // Cadence d'images d'une animation. Un fil attend une minuterie haute résolution, sans toucher à celle du
    // système, et poste un message toutes les 7 ms, soit 144 Hz. Il dort en dehors des mouvements. Si la
    // fenêtre n'a pas encore traité le message précédent, on saute l'image au lieu de les empiler.
    public sealed class Cadence : IDisposable
    {
        public const int PERIODE_MS = 7;

        // Préférence d'animation de Windows, relue sur avis plutôt qu'à chaque image.
        const int SPI_GETCLIENTAREAANIMATION = 0x1042;
        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
        static extern bool Preference(int action, int param, out int active, int options);

        internal static bool AnimationsPermises()
        {
            int permis;
            return !Preference(SPI_GETCLIENTAREAANIMATION, 0, out permis, 0) || permis != 0;
        }
        const uint CREATE_WAITABLE_TIMER_HIGH_RESOLUTION = 2, TIMER_ALL_ACCESS = 0x1F0003, INFINI = 0xFFFFFFFF;

        readonly IntPtr fenetre;
        readonly int message;
        readonly IntPtr minuterie;
        readonly AutoResetEvent reveil = new AutoResetEvent(false);
        readonly Thread fil;
        volatile bool active, fin;
        int enAttente;

        public Cadence(IntPtr fenetre, int message)
        {
            this.fenetre = fenetre; this.message = message;
            minuterie = CreateWaitableTimerExW(IntPtr.Zero, null, CREATE_WAITABLE_TIMER_HIGH_RESOLUTION, TIMER_ALL_ACCESS);
            if (minuterie == IntPtr.Zero) minuterie = CreateWaitableTimerExW(IntPtr.Zero, null, 0, TIMER_ALL_ACCESS);
            fil = new Thread(Boucle) { IsBackground = true, Name = "Cadence", Priority = ThreadPriority.AboveNormal };
            fil.Start();
        }

        public bool Active { get { return active; } }

        // À l'arrêt, Windows annonce encore des changements qui replacent les surfaces : une cadence libérée
        // ignore ces demandes.
        public void Demarrer() { if (active || fin) return; active = true; reveil.Set(); }
        public void Arreter() { active = false; }

        // À appeler en recevant le message : le suivant peut partir.
        public void Recu() { Interlocked.Exchange(ref enAttente, 0); }

        void Boucle()
        {
            long echeance = -PERIODE_MS * 10000L;
            while (!fin)
            {
                if (!active) { reveil.WaitOne(); continue; }
                bool armee = minuterie != IntPtr.Zero &&
                    SetWaitableTimerEx(minuterie, ref echeance, PERIODE_MS, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0);
                while (active && !fin)
                {
                    if (armee && WaitForSingleObject(minuterie, INFINI) != 0) armee = false;
                    if (!armee) Thread.Sleep(PERIODE_MS);
                    if (!active || fin) break;
                    if (Interlocked.CompareExchange(ref enAttente, 1, 0) == 0 && !Win32.PostMessage(fenetre, message, IntPtr.Zero, IntPtr.Zero)) Recu();
                }
                if (armee) CancelWaitableTimer(minuterie);
            }
        }

        // Les appels après le premier sont ignorés : le dock s'arrête, puis se libère.
        public void Dispose()
        {
            if (fin) return;
            fin = true; active = false; reveil.Set();
            SetWaitableTimerEx(minuterie, new long[] { -10000L }, 0, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0);
            if (fil.Join(500))
            {
                if (minuterie != IntPtr.Zero) Win32.CloseHandle(minuterie);
                reveil.Dispose();
            }
            else Journal.Erreur("Cadence non arrêtée dans le délai prévu");
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateWaitableTimerExW(IntPtr attributs, string nom, uint drapeaux, uint acces);
        [DllImport("kernel32.dll")] static extern bool SetWaitableTimerEx(IntPtr t, ref long echeance, int periode, IntPtr rappel, IntPtr arg, IntPtr reveil, uint delai);
        [DllImport("kernel32.dll")] static extern bool SetWaitableTimerEx(IntPtr t, long[] echeance, int periode, IntPtr rappel, IntPtr arg, IntPtr reveil, uint delai);
        [DllImport("kernel32.dll")] static extern bool CancelWaitableTimer(IntPtr t);
        [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms);
    }
}
