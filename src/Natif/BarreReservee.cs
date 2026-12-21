using System;
using System.Runtime.InteropServices;

namespace Design.Natif
{
    // Réserve une bande d'écran à une fenêtre (« appbar ») : les fenêtres agrandies s'arrêtent à son bord.
    // Windows prévient aussi quand une application passe en plein écran ou qu'une autre barre bouge.
    public sealed class BarreReservee
    {
        public static readonly int MessageRappel = Win32.RegisterWindowMessage("Design.BarreReservee");
        readonly IntPtr hwnd;
        readonly int bord;
        int epaisseur;
        bool inscrite, voulue, enCours;
        public event Action<bool> PleinEcran;
        public event Action<Win32.RECT> Placee;
        public event Action Avis;   // une barre réservée (la nôtre ou celle d'un autre programme) a changé de place

        // Notre fausse barre des tâches relaie à l'Explorateur les demandes des autres programmes, mais
        // l'Explorateur ignore les nôtres si elles passent par là. Elle s'efface donc derrière celle de
        // l'Explorateur le temps de l'appel, puis revient en tête. Après un vrai changement, on redemande les
        // icônes (Annoncer). Pas après une simple question de place : la barre de Windows, recachée, renvoie
        // un avis, et on tournerait en boucle.
        public static Action Ecarter, Revenir, Annoncer;

        public static IntPtr Envoyer(int message, ref Win32.APPBARDATA d)
        {
            if (Ecarter != null) Ecarter();
            try { return Win32.SHAppBarMessage(message, ref d); }
            finally
            {
                if (Revenir != null) Revenir();
                if (message != Win32.ABM_QUERYPOS && Annoncer != null) Annoncer();
            }
        }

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
            if (inscrite) return;
            var d = Donnees();
            inscrite = Envoyer(Win32.ABM_NEW, ref d) != IntPtr.Zero;
            posee = false;
            if (!inscrite) Journal.Erreur("Réservation d'espace refusée par Windows");
            Positionner();
        }

        // Demande le rectangle voulu sur l'écran principal, laisse Windows l'ajuster aux autres barres, puis
        // le fixe.
        public void Positionner()
        {
            if (!inscrite || enCours) return;
            enCours = true;
            try { Fixer(); } finally { enCours = false; }
        }

        void Fixer()
        {
            var ecran = Win32.EcranPrincipal();
            var d = Donnees();
            d.rc = Calculer(ecran, bord, epaisseur);
            Envoyer(Win32.ABM_QUERYPOS, ref d);
            d.rc = Ajuster(d.rc, bord, epaisseur);
            if (!DoitPoser(posee, derniere, d.rc)) return;
            Envoyer(Win32.ABM_SETPOS, ref d);
            posee = true; derniere = d.rc;
            if (Placee != null) Placee(d.rc);
        }

        // Windows prévient toutes les barres dès que l'une se place. Reposer une place inchangée relancerait
        // l'échange entre la barre et le dock : on ne pose que si elle a changé.
        public static bool DoitPoser(bool posee, Win32.RECT derniere, Win32.RECT voulue)
        {
            return !posee || derniere.Left != voulue.Left || derniere.Top != voulue.Top
                || derniere.Right != voulue.Right || derniere.Bottom != voulue.Bottom;
        }
        bool posee;
        Win32.RECT derniere;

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
            inscrite = false;
            Inscrire();
        }

        public void Retirer()
        {
            voulue = false;
            if (!inscrite) return;
            var d = Donnees(); Envoyer(Win32.ABM_REMOVE, ref d);
            inscrite = false; posee = false;
        }
    }
}
