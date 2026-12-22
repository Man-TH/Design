using System;
using System.Collections.Generic;
using System.Globalization;
using Design.Natif;

namespace Design.Interface
{
    // Parcours d'une barre au clavier : flèches, Début, Fin, première lettre du nom, Entrée ou Espace, menu
    // contextuel, Tab vers l'autre barre, Échap pour rendre la main à l'application.
    public static class VisiteClavier
    {
        public const int VK_TAB = 0x09, VK_RETURN = 0x0D, VK_ESCAPE = 0x1B, VK_SPACE = 0x20, VK_FIN = 0x23, VK_DEBUT = 0x24;
        public const int VK_GAUCHE = 0x25, VK_HAUT = 0x26, VK_DROITE = 0x27, VK_BAS = 0x28;

        // Rang atteint depuis « rang » parmi n éléments, en boucle ; -1 si la touche ne déplace pas.
        public static int Atteint(int rang, int n, int vk)
        {
            if (n <= 0) return -1;
            switch (vk)
            {
                case VK_GAUCHE: return (rang + n - 1) % n;
                case VK_DROITE: return (rang + 1) % n;
                case VK_DEBUT: return 0;
                case VK_FIN: return n - 1;
                default: return -1;
            }
        }

        // Prochain nom qui commence par cette lettre, sans tenir compte de la casse ni des accents ; -1 sinon.
        public static int ParLettre(List<string> noms, int rang, char c)
        {
            for (int i = 1; i <= noms.Count; i++)
            {
                int j = (rang + i) % noms.Count;
                if (!string.IsNullOrEmpty(noms[j]) && CultureInfo.InvariantCulture.CompareInfo.IsPrefix(noms[j], c.ToString(), CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace)) return j;
            }
            return -1;
        }

        public enum Barre { Aucune, Haut, Dock }

        // Win+T vise le dock, Win+B la barre du haut. États rendus par GetAsyncKeyState : bit haut, touche tenue ; bit
        // bas, touche frappée depuis la dernière lecture. Sans la touche Windows, l'Explorateur a reçu le premier
        // plan pour une autre raison, par exemple la fermeture de la dernière fenêtre.
        public static Barre Demandee(int windows, int t, int b)
        {
            if ((windows & 0x8000) == 0) return Barre.Aucune;
            if (((t | b) & 0x8000) != 0) return (t & 0x8000) != 0 ? Barre.Dock : Barre.Haut;
            if (((t | b) & 1) == 0) return Barre.Aucune;
            return (t & 1) != 0 ? Barre.Dock : Barre.Haut;
        }
    }

    public abstract partial class Surface
    {
        const int WM_CONTEXTMENU = 0x7B, REPRISE_MS = 400;

        string visee;            // zone visée ; null hors visite
        string derniereVisee; int quitteeA;
        IntPtr retourVisite;     // application à qui rendre le clavier
        Surface voisine;

        protected bool EnVisite { get { return visee != null; } }

        // Vrai pendant qu'une zone est actionnée au clavier.
        protected bool ParClavier { get; private set; }

        // Tab passe de l'une à l'autre.
        public static void Relier(Surface a, Surface b) { a.voisine = b; b.voisine = a; }

        // Zone visée en premier ; à défaut, celle de gauche.
        protected virtual string PremiereVisee { get { return null; } }
        // La visée change ; null à la fin de la visite.
        protected virtual void ViseeChange(string cle) { }
        // Une zone vient d'être actionnée au clavier.
        protected virtual void ActionneeAuClavier() { }
        // Vrai pour la barre du haut, dont les menus s'ouvrent vers le bas.
        protected virtual bool OuvreVersLeBas { get { return false; } }

        // Prend le clavier et vise une zone. « retour » : l'application active avant la visite.
        public virtual void Visiter(IntPtr retour)
        {
            if (!Visible) return;
            PrendreClavier();
            CommencerVisite(retour);
        }

        internal void CommencerVisite(IntPtr retour)
        {
            var l = Etapes();
            if (l.Count == 0) return;
            retourVisite = retour;
            // Le même raccourci frappé de nouveau avance d'un cran : l'Explorateur vient de reprendre le premier plan.
            int rang = derniereVisee != null && Environment.TickCount - quitteeA < REPRISE_MS ? l.FindIndex(z => z.Cle == derniereVisee) : -1;
            rang = rang >= 0 ? (rang + 1) % l.Count : Math.Max(0, l.FindIndex(z => z.Cle == PremiereVisee));
            Viser(l[rang].Cle);
            Journal.Info(GetType().Name + " : parcours au clavier");
        }

        // Zones actionnables, de gauche à droite.
        List<Zone> Etapes()
        {
            var l = zones.FindAll(z => z.Clic != null && NomDeZone(z.Cle) != "");
            l.Sort((a, b) => a.Rect.G.CompareTo(b.Rect.G));
            return l;
        }

        void Viser(string cle)
        {
            if (cle == visee) return;
            visee = cle;
            ViseeChange(cle);
            if (Visible) Redessiner();
        }

        void FinirVisite(bool interrompue)
        {
            if (visee == null) return;
            derniereVisee = interrompue ? visee : null; quitteeA = Environment.TickCount;
            Viser(null);
        }

        internal bool ToucheVisite(int vk)
        {
            if (visee == null) return false;
            var l = Etapes();
            if (l.Count == 0) { FinirVisite(false); return true; }
            int rang = Math.Max(0, l.FindIndex(z => z.Cle == visee));
            int suivant = VisiteClavier.Atteint(rang, l.Count, vk);
            if (suivant < 0 && vk >= 'A' && vk <= 'Z') suivant = VisiteClavier.ParLettre(l.ConvertAll(z => NomDeZone(z.Cle)), rang, (char)vk);
            if (suivant >= 0) { Viser(l[suivant].Cle); return true; }
            switch (vk)
            {
                case VisiteClavier.VK_RETURN: case VisiteClavier.VK_SPACE: Actionner(l[rang], l[rang].Clic); break;
                case VisiteClavier.VK_BAS: if (OuvreVersLeBas) Actionner(l[rang], l[rang].Clic); break;
                case VisiteClavier.VK_HAUT: if (!OuvreVersLeBas) Actionner(l[rang], l[rang].ClicDroit); break;
                case VisiteClavier.VK_ESCAPE: FinirVisite(false); Rendre(); break;
                case VisiteClavier.VK_TAB:
                    if (voisine == null || !voisine.Visible) break;
                    IntPtr retour = retourVisite;
                    FinirVisite(false);
                    voisine.Visiter(retour);
                    break;
            }
            return true;
        }

        // L'application reprend le clavier avant l'action : un menu le lui rendra en se fermant, et une touche envoyée
        // lui parviendra.
        void Actionner(Zone z, Action a)
        {
            if (a == null) return;
            ClicX = (z.Rect.G + z.Rect.D) / 2; ClicY = (z.Rect.H + z.Rect.B) / 2;
            FinirVisite(false);
            Rendre();
            ParClavier = true;
            try { a(); ActionneeAuClavier(); }
            finally { ParClavier = false; }
        }

        void Rendre()
        {
            if (retourVisite != IntPtr.Zero && Win32.IsWindow(retourVisite) && !Win32.IsIconic(retourVisite)) PremierPlan.Prendre(retourVisite);
        }

        internal bool MenuVisite()
        {
            var z = visee == null ? null : zones.Find(x => x.Cle == visee);
            if (z == null) return false;
            Actionner(z, z.ClicDroit);
            return true;
        }
    }
}
