using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace Design.Natif
{
    // Réserve une bande d'écran à une fenêtre (« appbar ») : les fenêtres agrandies s'arrêtent à son bord.
    // Windows prévient aussi quand une application passe en plein écran ou qu'une autre barre bouge.
    // Les demandes partent sur FilBarres ; leur résultat revient par le message de rappel, sur le fil de
    // l'interface, où tous les événements sont levés.
    public sealed class BarreReservee
    {
        public static readonly int MessageRappel = Win32.RegisterWindowMessage("Design.BarreReservee");
        const int REPONSE = 0x100;   // au-delà des avis de Windows (ABN_*)
        readonly IntPtr hwnd;
        readonly int bord;
        volatile int epaisseur;
        bool voulue;                 // fil de l'interface
        bool inscrite, posee;        // FilBarres
        Win32.RECT derniere;         // FilBarres ; lue par l'interface sous verrou
        readonly object verrou = new object();
        int demandee;                // 1 : une question de place attend déjà son tour
        public event Action<bool> PleinEcran;
        public event Action<Win32.RECT> Placee;
        public event Action Avis;   // une barre réservée (la nôtre ou celle d'un autre programme) a changé de place

        // Notre fausse barre des tâches relaie à l'Explorateur les demandes des autres programmes, mais
        // l'Explorateur ignore les nôtres si elles passent par là. Elle s'efface donc derrière celle de
        // l'Explorateur le temps de l'appel, puis revient en tête. Après un vrai changement, on redemande les
        // icônes (Annoncer). Pas après une simple question de place : la barre de Windows, recachée, renvoie
        // un avis, et on tournerait en boucle.
        public static Action Ecarter, Revenir, Annoncer;

        // Vrai si notre fausse barre a tout de même reçu, et refusé, la demande qu'on vient de faire : elle peut naître ou
        // repasser devant celle de l'Explorateur entre Ecarter et l'appel. La place serait alors perdue sans erreur.
        public static Func<bool> Interceptee;
        const int REPRISES = 5;

        public delegate IntPtr Appel(int message, ref Win32.APPBARDATA d);
        public static Appel Appeler = Win32.SHAppBarMessage;

        // Sur FilBarres seulement.
        static IntPtr Envoyer(int message, ref Win32.APPBARDATA d)
        {
            try
            {
                IntPtr r = IntPtr.Zero;
                for (int i = 0; i < REPRISES; i++)
                {
                    if (Ecarter != null) Ecarter();
                    r = Appeler(message, ref d);
                    if (Interceptee == null || !Interceptee()) return r;
                }
                Journal.Erreur("Demande " + message + " à l'Explorateur interceptée " + REPRISES + " fois");
                return r;
            }
            finally
            {
                if (Revenir != null) Revenir();
                if (message != Win32.ABM_QUERYPOS && Annoncer != null) Annoncer();
            }
        }

        // Demande sur la barre de Windows elle-même, avec sa réponse. Deux secondes au plus.
        public static IntPtr Demander(int message, Win32.APPBARDATA d)
        {
            IntPtr r = IntPtr.Zero;
            if (!FilBarres.Attendre(delegate { r = Envoyer(message, ref d); }, 2000)) Journal.Erreur("L'Explorateur ne répond pas (demande " + message + ")");
            return r;
        }

        // Attend que les places demandées soient prises, avant de lire la zone de travail.
        public static void Attendre() { FilBarres.Attendre(delegate { }, 2000); }

        public BarreReservee(IntPtr hwnd, int bord, int epaisseur)
        {
            this.hwnd = hwnd; this.bord = bord; this.epaisseur = epaisseur;
        }

        Win32.APPBARDATA Donnees()
        {
            return new Win32.APPBARDATA { cbSize = Marshal.SizeOf(typeof(Win32.APPBARDATA)), hWnd = hwnd, uCallbackMessage = MessageRappel, uEdge = bord };
        }

        public void Inscrire()
        {
            voulue = true;
            FilBarres.Poster(delegate
            {
                if (inscrite) return;
                var d = Donnees();
                inscrite = Envoyer(Win32.ABM_NEW, ref d) != IntPtr.Zero;
                posee = false;
                if (!inscrite) Journal.Erreur("Réservation d'espace refusée par Windows");
                Fixer();
            });
        }

        // Demande le rectangle voulu sur l'écran principal, laisse Windows l'ajuster aux autres barres, puis
        // le fixe. Une demande qui attend encore son tour lira la dernière épaisseur : inutile d'en ajouter une.
        public void Positionner()
        {
            if (Interlocked.Exchange(ref demandee, 1) == 1) return;
            FilBarres.Poster(delegate { Interlocked.Exchange(ref demandee, 0); Fixer(); });
        }

        void Fixer()
        {
            if (!inscrite) return;
            var ecran = Win32.EcranPrincipal();
            var d = Donnees();
            d.rc = Calculer(ecran, bord, epaisseur);
            Envoyer(Win32.ABM_QUERYPOS, ref d);
            d.rc = Ajuster(d.rc, bord, epaisseur);
            if (!DoitPoser(posee, derniere, d.rc)) return;
            Envoyer(Win32.ABM_SETPOS, ref d);
            posee = true;
            lock (verrou) derniere = d.rc;
            Win32.PostMessage(hwnd, MessageRappel, new IntPtr(REPONSE), IntPtr.Zero);
        }

        // Windows prévient toutes les barres dès que l'une se place. Reposer une place inchangée relancerait
        // l'échange entre la barre et le dock : on ne pose que si elle a changé.
        public static bool DoitPoser(bool posee, Win32.RECT derniere, Win32.RECT voulue)
        {
            return !posee || derniere.Left != voulue.Left || derniere.Top != voulue.Top
                || derniere.Right != voulue.Right || derniere.Bottom != voulue.Bottom;
        }

        public static Win32.RECT Calculer(Win32.RECT ecran, int bord, int epaisseur)
        {
            return bord == Win32.ABE_TOP
                ? new Win32.RECT(ecran.Left, ecran.Top, ecran.Right, ecran.Top + epaisseur)
                : new Win32.RECT(ecran.Left, ecran.Bottom - epaisseur, ecran.Right, ecran.Bottom);
        }

        // Windows a pu déplacer le bord : on rétablit l'épaisseur à partir de lui.
        public static Win32.RECT Ajuster(Win32.RECT propose, int bord, int epaisseur)
        {
            return bord == Win32.ABE_TOP
                ? new Win32.RECT(propose.Left, propose.Top, propose.Right, propose.Top + epaisseur)
                : new Win32.RECT(propose.Left, propose.Bottom - epaisseur, propose.Right, propose.Bottom);
        }

        // À appeler depuis la procédure de fenêtre, pour le message de rappel.
        public void Rappel(IntPtr w, IntPtr l)
        {
            switch ((int)(long)w)
            {
                case Win32.ABN_POSCHANGED: Positionner(); if (Avis != null) Avis(); break;
                case REPONSE:
                    Win32.RECT place;
                    lock (verrou) place = derniere;
                    if (Placee != null) Placee(place);
                    if (Avis != null) Avis();
                    break;
                case Win32.ABN_FULLSCREENAPP: if (PleinEcran != null) PleinEcran(l != IntPtr.Zero); break;
            }
        }

        // Nouvelle épaisseur, quand le dock est redimensionné.
        public void Changer(int nouvelle)
        {
            if (nouvelle == epaisseur) return;
            epaisseur = nouvelle;
            Positionner();
        }

        // L'Explorateur relancé a oublié les bandes réservées : on se réinscrit.
        public void Reinscrire()
        {
            if (!voulue) return;
            FilBarres.Poster(delegate { inscrite = false; });
            Inscrire();
        }

        public void Retirer()
        {
            voulue = false;
            FilBarres.Poster(delegate
            {
                if (!inscrite) return;
                var d = Donnees(); Envoyer(Win32.ABM_REMOVE, ref d);
                inscrite = false; posee = false;
            });
        }
    }
}
