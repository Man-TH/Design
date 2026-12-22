using System;
using System.Runtime.InteropServices;
using Design.Natif;

namespace Design.Interface
{
    // Image de travail gardée à part : fond d'un volet, lignes d'un menu, image réduite d'une fenêtre qui
    // paraît. Son contexte GDI permet de la donner à Windows sans copie.
    sealed class Calque : IDisposable
    {
        IntPtr image, ancienne;
        public IntPtr Dc { get; private set; }
        public Toile Toile { get; private set; }

        Calque() { }

        // Null si Windows refuse la mémoire.
        public static Calque Creer(int l, int h)
        {
            if (l <= 0 || h <= 0) return null;
            var c = new Calque();
            IntPtr ecran = Win32.GetDC(IntPtr.Zero);
            c.Dc = Win32.CreateCompatibleDC(ecran);
            Win32.ReleaseDC(IntPtr.Zero, ecran);
            var bi = new Win32.BITMAPINFOHEADER();
            bi.biSize = Marshal.SizeOf(typeof(Win32.BITMAPINFOHEADER));
            bi.biWidth = l; bi.biHeight = -h; bi.biPlanes = 1; bi.biBitCount = 32;
            IntPtr bits;
            c.image = Win32.CreateDIBSection(c.Dc, ref bi, 0, out bits, IntPtr.Zero, 0);
            if (c.image == IntPtr.Zero)
            {
                Journal.Erreur("Calque refusé par Windows (" + l + " × " + h + ", erreur " + Marshal.GetLastWin32Error() + ")");
                Win32.DeleteDC(c.Dc);
                return null;
            }
            c.ancienne = Win32.SelectObject(c.Dc, c.image);
            c.Toile = new Toile(bits, l, h);
            return c;
        }

        // Le même s'il a la bonne taille, sinon un neuf à sa place.
        public static void Ajuster(ref Calque c, int l, int h)
        {
            if (c != null && c.Toile.Largeur == l && c.Toile.Hauteur == h) return;
            Liberer(ref c);
            c = Creer(l, h);
        }

        public static void Liberer(ref Calque c) { if (c != null) { c.Dispose(); c = null; } }

        public void Dispose()
        {
            if (image == IntPtr.Zero) return;
            Win32.SelectObject(Dc, ancienne); Win32.DeleteObject(image); Win32.DeleteDC(Dc);
            image = IntPtr.Zero; Dc = IntPtr.Zero; Toile = null;
        }
    }
}
