using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace Design.Natif
{
    // Amène devant la fenêtre d'une autre application : dock, aperçus, île, lanceur, menus. Windows ne l'accepte
    // que d'un programme qui vient de recevoir une entrée ; sinon il refuse sans erreur visible et fait clignoter
    // l'application. Une demande seule ne suffit donc pas : on regarde la fenêtre qui est vraiment devant, on
    // recommence en cas de refus, et le résultat va au journal.
    public static class PremierPlan
    {
        public const int ECHEC = -1, ABANDON = -2;
        static readonly int[] Attentes = { 150, 250, 400 };   // ms laissées à chaque demande
        const int PAS = 10, SUIVI_LANCEMENT_MS = 3000, LAISSER_FAIRE_MS = 400, JUSTE_VENUE_MS = 800, TOUS = -1;
        const uint GA_ROOTOWNER = 3;

        static int demande;                          // la plus récente annule les précédentes
        static readonly object verrou = new object();
        static int pidRamene, rameneA;               // dernière application ramenée, et quand

        // Rend à Design le droit de donner le premier plan : une touche sans nom, relâchée sans avoir été appuyée.
        // Le clavier plutôt qu'un mouvement de souris nul, qui peut bloquer son appelant pour toujours sous
        // Windows 11 quand un autre programme a été tué en pleine simulation de souris.
        public static void EntreeVide()
        {
            var e = new Win32.INPUT[1];
            e[0].type = 1; e[0].ki.wVk = 0xFF; e[0].ki.dwFlags = Win32.KEYEVENTF_KEYUP;
            Win32.SendInput(1, e, Marshal.SizeOf(typeof(Win32.INPUT)));
        }

        // Une seule fenêtre, tout de suite, pour qui a besoin de la réponse (clavier d'un volet, envoi de touches).
        public static bool Prendre(IntPtr h)
        {
            if (Win32.SetForegroundWindow(h) && Win32.GetForegroundWindow() == h) return true;
            EntreeVide();
            return Win32.SetForegroundWindow(h);
        }

        // Ramène ces fenêtres ; la dernière reçoit le clavier. La première demande part tout de suite, la
        // vérification et les reprises se font hors de l'interface.
        public static void Ramener(List<IntPtr> fenetres)
        {
            if (fenetres.Count == 0) return;
            int d = Interlocked.Increment(ref demande);
            int refus = 0;
            foreach (var f in fenetres) if (!Demander(f)) refus++;
            // Refus net : inutile d'attendre, on reprend le droit et on redemande.
            if (refus > 0) { EntreeVide(); foreach (var f in fenetres) Demander(f); }
            IntPtr h = fenetres[fenetres.Count - 1];
            Noter(h);
            ThreadPool.QueueUserWorkItem(delegate { Suivre(h, d, refus > 0); });
        }

        // Le geste suivant de l'utilisateur (réduire, fermer, ouvrir un menu) arrête les reprises en cours.
        public static void Annuler() { Interlocked.Increment(ref demande); }

        static bool Demander(IntPtr h)
        {
            if (Win32.IsIconic(h)) ShowWindowAsync(h, Win32.SW_RESTORE);
            return Win32.SetForegroundWindow(h);
        }

        static void Suivre(IntPtr h, int d, bool refuse)
        {
            int debut = Environment.TickCount, pid = Pid(h);
            int n = Insister(rang => EstDevant(h, rang > 0 ? pid : 0), delegate { Demander(h); }, EntreeVide, Thread.Sleep, () => d == Volatile.Read(ref demande) && Win32.IsWindow(h));
            string nom = AuDessus.Nom(pid);
            if (n == ABANDON) { Journal.Info("Premier plan : " + nom + ", demande remplacée par une autre"); return; }
            if (n == ECHEC) { Journal.Info("Premier plan : " + nom + " demandé, refusé ; " + AuDessus.Nom(Pid(Win32.GetForegroundWindow())) + " reste devant"); return; }
            Noter(h);
            Journal.Info("Premier plan : " + nom + " devant en " + (Environment.TickCount - debut) + " ms" + (n > 0 || refuse ? ", après " + (n + (refuse ? 1 : 0)) + " refus" : ""));
            // Une fenêtre « toujours au-dessus » la cacherait encore.
            AuDessus.Ceder(h, System.Diagnostics.Process.GetCurrentProcess().Id);
            Thread.Sleep(500);
            int devant = Pid(Win32.GetForegroundWindow());
            if (d == Volatile.Read(ref demande) && devant != 0 && devant != pid) Journal.Info("Premier plan : " + nom + " cède aussitôt la place à " + AuDessus.Nom(devant));
        }

        // Attend l'effet de la première demande puis, en cas de refus, reprend le droit et redemande. Rend le nombre
        // de refus, ECHEC, ou ABANDON si une autre demande est arrivée. « devant » reçoit le rang de la demande.
        public static int Insister(Func<int, bool> devant, Action demander, Action reprendreDroit, Action<int> attendre, Func<bool> valable)
        {
            for (int rang = 0; rang < Attentes.Length; rang++)
            {
                if (rang > 0) { reprendreDroit(); demander(); }
                for (int t = 0; t < Attentes[rang]; t += PAS)
                {
                    if (!valable()) return ABANDON;
                    if (devant(rang)) return rang;
                    attendre(PAS);
                }
            }
            return ECHEC;
        }

        // La fenêtre elle-même ou une boîte de dialogue à elle. « pid » non nul : n'importe quelle fenêtre de
        // l'application convient, car certaines renvoient le premier plan à une autre des leurs.
        static bool EstDevant(IntPtr h, int pid)
        {
            IntPtr devant = Win32.GetForegroundWindow();
            return devant != IntPtr.Zero && (devant == h || Win32.GetAncestor(devant, GA_ROOTOWNER) == h || (pid != 0 && Pid(devant) == pid));
        }

        static int Pid(IntPtr h) { int pid; Win32.GetWindowThreadProcessId(h, out pid); return h == IntPtr.Zero ? 0 : pid; }

        static void Noter(IntPtr h) { lock (verrou) { pidRamene = Pid(h); rameneA = Environment.TickCount; } }

        // ---------- lancements ----------

        // Transmet à l'application lancée le droit de passer devant, jusqu'à la prochaine entrée de l'utilisateur.
        public static void Transmettre()
        {
            if (Win32.AllowSetForegroundWindow(TOUS)) return;
            EntreeVide();
            Win32.AllowSetForegroundWindow(TOUS);
        }

        // Une application lancée, ou réveillée alors que sa fenêtre était cachée, peut paraître derrière. Si, trois
        // secondes au plus après le geste, la même fenêtre est toujours devant elle, on la ramène.
        public static void SuivreLancement(string id)
        {
            int d = Interlocked.Increment(ref demande), moi = System.Diagnostics.Process.GetCurrentProcess().Id;
            ThreadPool.QueueUserWorkItem(delegate
            {
                int debut = Environment.TickCount, vueA = 0;
                IntPtr avant = IntPtr.Zero;
                while (Environment.TickCount - debut < SUIVI_LANCEMENT_MS && d == Volatile.Read(ref demande))
                {
                    Thread.Sleep(100);
                    IntPtr devant = Win32.GetForegroundWindow();
                    if (devant == IntPtr.Zero || Pid(devant) == moi) continue;   // le lanceur se ferme
                    var fenetres = Fenetres.DeLApplication(id);
                    if (fenetres.Exists(f => f.Hwnd == devant)) return;
                    if (avant == IntPtr.Zero) avant = devant;
                    if (devant != avant) return;   // l'utilisateur est passé à autre chose
                    if (fenetres.Count == 0) continue;
                    if (vueA == 0) vueA = Environment.TickCount;
                    if (Environment.TickCount - vueA < LAISSER_FAIRE_MS) continue;
                    if (d == Volatile.Read(ref demande)) Suivre(fenetres[0].Hwnd, d, false);   // la plus récente
                    return;
                }
            });
        }

        // ---------- clic sur une application déjà ouverte ----------

        // Vrai si une fenêtre de l'application est réellement devant. Quand c'est l'une des nôtres (menu, aperçu),
        // on s'en tient à la dernière application active connue.
        public static bool Devant(List<FenetreApp> fenetres, IntPtr derniereActive)
        {
            IntPtr devant = Win32.GetForegroundWindow();
            if (devant == IntPtr.Zero || Pid(devant) == System.Diagnostics.Process.GetCurrentProcess().Id) devant = derniereActive;
            return fenetres.Exists(f => f.Hwnd == devant && !Win32.IsIconic(f.Hwnd));
        }

        // Temps écoulé depuis que l'application a été ramenée, ou le maximum.
        public static int DepuisRamenee(List<FenetreApp> fenetres)
        {
            lock (verrou) return pidRamene != 0 && fenetres.Exists(f => Pid(f.Hwnd) == pidRamene) ? Environment.TickCount - rameneA : int.MaxValue;
        }

        // Un clic sur l'application de devant la réduit, sauf si elle vient d'y passer : un double-clic, ou un second
        // clic pendant qu'elle se dessine, la cacherait aussitôt.
        public static bool DoitReduire(bool devant, int depuisRamenee) { return devant && depuisRamenee >= JUSTE_VENUE_MS; }

        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int cmd);
    }
}
