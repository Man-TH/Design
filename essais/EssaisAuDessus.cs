using System;
using System.Collections.Generic;
using Design.Natif;

namespace Design.Essais
{
    // Ordre des fenêtres (AuDessus), sur les règles puis sur de vraies fenêtres posées hors de l'écran.
    // Seules les fenêtres de l'essai sont déplacées.
    public static partial class Lanceur
    {
        static void AuDessusDesFenetres()
        {
            const long TOP = 0x8;
            // Une fenêtre marquée d'une autre application cède ; chaque condition manquante la garde.
            Verifier(AuDessus.ACeder(true, TOP, 10, 20, 30), "au-dessus : fenêtre marquée d'une autre application, elle cède");
            Verifier(!AuDessus.ACeder(false, TOP, 10, 20, 30), "au-dessus : hors barre des tâches (voile de capture, outil), gardée");
            Verifier(!AuDessus.ACeder(true, 0, 10, 20, 30), "au-dessus : fenêtre sans marque, laissée");
            Verifier(!AuDessus.ACeder(true, TOP, 20, 20, 30), "au-dessus : fenêtre de l'application active, gardée");
            Verifier(!AuDessus.ACeder(true, TOP, 30, 20, 30), "au-dessus : fenêtre de Design, gardée");
            Verifier(AuDessus.DoitRelever(true, TOP, false), "au-dessus : application active marquée, barre et dock devant elle");
            Verifier(!AuDessus.DoitRelever(true, TOP, true), "au-dessus : plein écran, rien ne se relève");
            Verifier(!AuDessus.DoitRelever(true, 0, false), "au-dessus : application active sans marque, rien à relever");
            Verifier(!AuDessus.DoitRelever(false, TOP, false), "au-dessus : active hors barre des tâches, rien à relever");

            // B : fenêtre d'application marquée ; T : fenêtre d'outil marquée ; A : fenêtre ordinaire.
            // L'essai se donne un faux numéro de processus pour ne pas être pris pour Design. On range sous A
            // et non sous le Bureau, qui est tout en bas de l'empilement.
            const uint WS_POPUP_VISIBLE = 0x90000000; const int WS_EX_APPWINDOW = 0x40000;
            IntPtr active = Win32.FindWindow("Progman", null);
            IntPtr b = Win32.CreateWindowEx((int)TOP | WS_EX_APPWINDOW, "STATIC", "Essai au-dessus B", WS_POPUP_VISIBLE, -3000, -3000, 80, 80, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            IntPtr a = Win32.CreateWindowEx(WS_EX_APPWINDOW, "STATIC", "Essai au-dessus A", WS_POPUP_VISIBLE, -3000, -2600, 80, 80, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            IntPtr m = Win32.CreateWindowEx((int)TOP | WS_EX_APPWINDOW, "STATIC", "Essai au-dessus M", WS_POPUP_VISIBLE, -3000, -2400, 80, 80, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            IntPtr c = Win32.CreateWindowEx((int)TOP | WS_EX_APPWINDOW, "STATIC", "Essai au-dessus C", WS_POPUP_VISIBLE, -3000, -2200, 80, 80, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            IntPtr t = Win32.CreateWindowEx((int)TOP | Win32.WS_EX_TOOLWINDOW, "STATIC", "Essai au-dessus T", WS_POPUP_VISIBLE, -3000, -2800, 80, 80, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            try
            {
                Verifier(active != IntPtr.Zero && a != IntPtr.Zero && b != IntPtr.Zero && t != IntPtr.Zero, "au-dessus : fenêtres d'essai créées (condition)");
                Verifier(Marquee(b) && Marquee(t) && !Marquee(a), "au-dessus : B et T marquées, A non, au départ (condition)");
                var l = AuDessus.Concernees(active, -1);
                Verifier(l.Contains(b), "au-dessus : B, fenêtre d'application marquée, relevée");
                Verifier(!l.Contains(t), "au-dessus : T, fenêtre d'outil marquée, laissée");
                Verifier(!AuDessus.Concernees(b, -1).Contains(b), "au-dessus : l'active n'est jamais relevée");
                Egal(1, AuDessus.Ranger(new List<IntPtr> { b }, a), "au-dessus : une fenêtre rangée");
                Verifier(!Marquee(b), "au-dessus : B a perdu sa marque");
                Verifier(Marquee(t), "au-dessus : T garde la sienne");
                Verifier(Sous(a, b), "au-dessus : B rangée sous l'active, pas en tête des fenêtres ordinaires");
                // L'active (M) est elle-même marquée : C perd sa marque sans la reprendre en passant sous M.
                Verifier(m != IntPtr.Zero && c != IntPtr.Zero && Marquee(m) && Marquee(c), "au-dessus : M et C marquées (condition)");
                Egal(1, AuDessus.Ranger(new List<IntPtr> { c }, m), "au-dessus : active marquée, une fenêtre rangée");
                Verifier(!Marquee(c), "au-dessus : active marquée, C ne reprend pas la marque");
                Verifier(Marquee(m), "au-dessus : l'active garde la sienne");
                Verifier(Sous(m, c), "au-dessus : active marquée, C reste sous elle");
            }
            finally { Win32.DestroyWindow(m); Win32.DestroyWindow(c); Win32.DestroyWindow(a); Win32.DestroyWindow(b); Win32.DestroyWindow(t); }
        }

        // Demande du premier plan : refus repris, bornes, abandon ; et le clic qui réduit ou non.
        static void PremierPlanTenace()
        {
            foreach (int refus in new[] { 0, 1, 2 })
            {
                int demandes = 1, droits = 0;   // la première demande précède l'attente
                bool droitAvant = true;
                int n = PremierPlan.Insister(r => demandes > refus, delegate { droitAvant &= droits == demandes; demandes++; }, delegate { droits++; }, ms => { }, () => true);
                Verifier(n == refus && droits == refus && droitAvant, "premier plan : obtenu après " + refus + " refus, droit repris avant chaque nouvelle demande (" + n + ", " + droits + ")");
            }
            int essais = 0, attendu = 0;
            Egal(PremierPlan.ECHEC, PremierPlan.Insister(r => false, delegate { essais++; }, delegate { }, ms => attendu += ms, () => true), "premier plan : toujours refusé, dit");
            Verifier(essais == 2 && attendu > 500 && attendu < 1200, "premier plan : reprises bornées (" + essais + " en " + attendu + " ms)");
            int tours = 0; bool redemande = false;
            Egal(PremierPlan.ABANDON, PremierPlan.Insister(r => false, delegate { redemande = true; }, delegate { }, ms => tours++, () => tours < 3), "premier plan : un autre geste arrête les reprises");
            Verifier(!redemande, "premier plan : rien n'est redemandé après un autre geste");
            Verifier(PremierPlan.DoitReduire(true, int.MaxValue), "clic au dock : application devant, réduite");
            Verifier(PremierPlan.DoitReduire(true, 5000), "clic au dock : devant depuis cinq secondes, réduite");
            Verifier(!PremierPlan.DoitReduire(true, 300), "clic au dock : second clic aussitôt, pas réduite");
            Verifier(!PremierPlan.DoitReduire(false, int.MaxValue), "clic au dock : application derrière, jamais réduite");
        }

        static bool Marquee(IntPtr h) { return ((long)Win32.GetWindowLongPtr(h, Win32.GWL_EXSTYLE) & 0x8) != 0; }

        // B vient après « dessus » dans l'empilement.
        static bool Sous(IntPtr dessus, IntPtr b)
        {
            for (IntPtr h = Win32.GetWindow(dessus, Win32.GW_HWNDNEXT); h != IntPtr.Zero; h = Win32.GetWindow(h, Win32.GW_HWNDNEXT))
                if (h == b) return true;
            return false;
        }
    }
}
