using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Design.Natif
{
    // Cible de glisser-déposer OLE pour ce qui vient d'un autre programme.
    public sealed class Depot : IDropTarget
    {
        public const int AUCUN = 0, COPIER = 1, LIEN = 4;

        // Noms complets déposés et position à l'écran. Rendent l'effet accepté.
        public Func<List<string>, int, int, int> Survol;
        public Action Sortie;
        public Action<List<string>, int, int> Deposer;
        List<string> elements = new List<string>();

        public static bool Inscrire(IntPtr fenetre, Depot cible)
        {
            OleInitialize(IntPtr.Zero);
            int r = RegisterDragDrop(fenetre, cible);
            if (r != 0) Journal.Erreur("Glisser-déposer refusé par Windows : 0x" + r.ToString("X8"));
            return r == 0;
        }

        public static void Retirer(IntPtr fenetre) { RevokeDragDrop(fenetre); }

        // Copier ou lier, jamais déplacer : la source supprimerait l'original.
        public static int Effet(int voulu, int permis)
        {
            if (voulu == AUCUN) return AUCUN;
            int e = voulu & permis & (COPIER | LIEN);
            if (e != 0) return e;
            return permis & (COPIER | LIEN) & (voulu == LIEN ? COPIER : LIEN);
        }

        int Repondre(int x, int y, ref int effet)
        {
            int voulu = Survol == null ? AUCUN : Survol(elements, x, y);
            effet = Effet(voulu, effet);
            return 0;
        }

        int IDropTarget.DragEnter(IntPtr donnees, int touches, PointDepot pt, ref int effet)
        {
            elements = Applications.Deposes(donnees);
            return Repondre(pt.X, pt.Y, ref effet);
        }

        int IDropTarget.DragOver(int touches, PointDepot pt, ref int effet) { return Repondre(pt.X, pt.Y, ref effet); }

        int IDropTarget.DragLeave() { if (Sortie != null) Sortie(); return 0; }

        int IDropTarget.Drop(IntPtr donnees, int touches, PointDepot pt, ref int effet)
        {
            var l = Applications.Deposes(donnees);
            if (l.Count == 0) l = elements;
            Repondre(pt.X, pt.Y, ref effet);
            if (effet != AUCUN && Deposer != null) Deposer(l, pt.X, pt.Y);
            if (Sortie != null) Sortie();
            return 0;
        }

        [DllImport("ole32.dll")] static extern int OleInitialize(IntPtr reserve);
        [DllImport("ole32.dll")] static extern int RegisterDragDrop(IntPtr fenetre, IDropTarget cible);
        [DllImport("ole32.dll")] static extern int RevokeDragDrop(IntPtr fenetre);
    }

    [StructLayout(LayoutKind.Sequential)] public struct PointDepot { public int X, Y; }

    [ComImport, Guid("00000122-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IDropTarget
    {
        [PreserveSig] int DragEnter(IntPtr donnees, int touches, PointDepot pt, ref int effet);
        [PreserveSig] int DragOver(int touches, PointDepot pt, ref int effet);
        [PreserveSig] int DragLeave();
        [PreserveSig] int Drop(IntPtr donnees, int touches, PointDepot pt, ref int effet);
    }
}
