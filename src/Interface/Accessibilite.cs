using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Accessibility;
using Design.Natif;

namespace Design.Interface
{
    // Bouton d'une surface, tel qu'un lecteur d'écran l'annonce.
    public struct ElementLu
    {
        public string Cle, Nom; public RectF Rect; public int Etat; public Action Clic;
    }

    // Présente une surface aux lecteurs d'écran : ses boutons sont ses enfants, numérotés à partir de 1. Créée à la
    // première question de Windows, donc sans aucun coût quand personne ne lit l'écran. StandardOleMarshalObject
    // ramène les appels sur le fil de l'interface.
    [ComVisible(true)]
    public sealed class SurfaceLue : StandardOleMarshalObject, IAccessible
    {
        public const int BARRE = 22, MENU = 11, LIGNE_MENU = 12, DIALOGUE = 18, BOUTON = 43;
        public const int INDISPONIBLE = 0x1, CHOISI = 0x2, VISE = 0x4, COCHE = 0x10, VISABLE = 0x100000, CHOISISSABLE = 0x200000;
        const int OBJID_CLIENT = -4, EVENT_OBJECT_FOCUS = 0x8005, EVENT_OBJECT_REORDER = 0x8004, S_FALSE = 1;
        static Guid IID = new Guid("618736E0-3C3D-11CF-810C-00AA00389B71");

        readonly Surface surface;
        string vise;
        int nombre;

        internal SurfaceLue(Surface s) { surface = s; }

        internal static bool EstDemande(IntPtr objet) { return (int)(long)objet == OBJID_CLIENT; }

        internal IntPtr Repondre(IntPtr w)
        {
            IntPtr p = Marshal.GetIUnknownForObject(this);
            try { return LresultFromObject(ref IID, w, p); }
            finally { Marshal.Release(p); }
        }

        // Après chaque dessin, donc à chaque image d'une animation : les noms, longs à calculer, attendent qu'on les
        // demande. Annonce la ligne visée au clavier si elle a changé.
        internal void Relire(int zones, string cle)
        {
            if (zones != nombre) { nombre = zones; NotifyWinEvent(EVENT_OBJECT_REORDER, surface.Hwnd, OBJID_CLIENT, 0); }
            if (cle == vise) return;
            vise = cle;
            int i = cle == null ? -1 : Vise(surface.ElementsLus());
            if (i >= 0) NotifyWinEvent(EVENT_OBJECT_FOCUS, surface.Hwnd, OBJID_CLIENT, i + 1);
        }

        static int Vise(List<ElementLu> l) { return l.FindIndex(e => (e.Etat & VISE) != 0); }

        // Vrai pour un bouton existant ; faux pour la surface elle-même (0). Tout autre numéro est refusé.
        bool Bouton(object enfant, out ElementLu e)
        {
            e = new ElementLu();
            int n = enfant is int ? (int)enfant : -1;
            if (n == 0) return false;
            var l = surface.ElementsLus();
            if (n < 0 || n > l.Count) throw new ArgumentException();
            e = l[n - 1];
            return true;
        }

        public object accParent { get { return null; } }
        public int accChildCount { get { return surface.ElementsLus().Count; } }
        public object get_accChild(object enfant) { return null; }
        public string get_accName(object enfant) { ElementLu e; return Bouton(enfant, out e) ? e.Nom : surface.NomLu; }
        public void set_accName(object enfant, string nom) { }
        public string get_accValue(object enfant) { ElementLu e; return Bouton(enfant, out e) ? null : surface.ValeurLue; }
        public void set_accValue(object enfant, string valeur) { }
        public string get_accDescription(object enfant) { return null; }
        public object get_accRole(object enfant) { ElementLu e; return Bouton(enfant, out e) ? surface.RoleLu == MENU ? LIGNE_MENU : BOUTON : surface.RoleLu; }
        public object get_accState(object enfant) { ElementLu e; return Bouton(enfant, out e) ? e.Etat | VISABLE | CHOISISSABLE : VISABLE; }
        public string get_accHelp(object enfant) { return null; }
        public int get_accHelpTopic(out string fichier, object enfant) { fichier = null; return 0; }
        public string get_accKeyboardShortcut(object enfant) { return null; }
        public object accFocus { get { int i = Vise(surface.ElementsLus()); return i < 0 ? null : (object)(i + 1); } }
        public object accSelection { get { return accFocus; } }
        public string get_accDefaultAction(object enfant) { ElementLu e; return Bouton(enfant, out e) ? Langue.T("Appuyer", "Press") : null; }
        public void accSelect(int options, object enfant) { }

        public void accLocation(out int x, out int y, out int l, out int h, object enfant)
        {
            ElementLu e;
            if (!Bouton(enfant, out e)) { x = surface.X; y = surface.Y; l = surface.Largeur; h = surface.Hauteur; return; }
            x = surface.X + (int)e.Rect.G; y = surface.Y + (int)e.Rect.H; l = (int)(e.Rect.D - e.Rect.G); h = (int)(e.Rect.B - e.Rect.H);
        }

        public object accNavigate(int sens, object depart) { return null; }

        public object accHitTest(int x, int y)
        {
            float dx = x - surface.X, dy = y - surface.Y;
            if (dx < 0 || dy < 0 || dx >= surface.Largeur || dy >= surface.Hauteur) return null;
            // La zone déclarée en dernier est devant.
            return surface.ElementsLus().FindLastIndex(e => dx >= e.Rect.G && dx < e.Rect.D && dy >= e.Rect.H && dy < e.Rect.B) + 1;
        }

        // Rendu au lecteur d'écran avant d'agir : une action peut ouvrir une boîte qui attend l'utilisateur.
        public void accDoDefaultAction(object enfant)
        {
            ElementLu e;
            if (Bouton(enfant, out e) && e.Clic != null) surface.Appuyer(e);
        }

        [DllImport("oleacc.dll")] static extern IntPtr LresultFromObject(ref Guid iid, IntPtr w, IntPtr objet);
        [DllImport("user32.dll")] static extern void NotifyWinEvent(int evenement, IntPtr h, int objet, int enfant);
    }
}
