using System;
using System.Runtime.InteropServices;

namespace Design.Natif
{
    // Miniature vivante d'une fenêtre, dessinée par DWM dans l'une des nôtres.
    public static class Miniature
    {
        const int RECT_DESTINATION = 0x1, OPACITE = 0x4, VISIBLE = 0x8, CLIENT_SEULEMENT = 0x10;

        public static IntPtr Creer(IntPtr destination, IntPtr source)
        {
            IntPtr m;
            return DwmRegisterThumbnail(destination, source, out m) == 0 ? m : IntPtr.Zero;
        }

        public static Win32.SIZE TailleSource(IntPtr m)
        {
            Win32.SIZE t; if (DwmQueryThumbnailSourceSize(m, out t) != 0) t = new Win32.SIZE(); return t;
        }

        public static void Placer(IntPtr m, Win32.RECT r)
        {
            var p = new Proprietes { Drapeaux = RECT_DESTINATION | OPACITE | VISIBLE | CLIENT_SEULEMENT, Destination = r, Opacite = 255, Visible = true };
            DwmUpdateThumbnailProperties(m, ref p);
        }

        public static void Retirer(IntPtr m) { if (m != IntPtr.Zero) DwmUnregisterThumbnail(m); }

        // Plus grand rectangle aux proportions de la source qui tient dans la boîte, centré.
        public static Win32.RECT Ajuster(int largeurSource, int hauteurSource, Win32.RECT boite)
        {
            if (largeurSource <= 0 || hauteurSource <= 0) return boite;
            double e = Math.Min(boite.Largeur / (double)largeurSource, boite.Hauteur / (double)hauteurSource);
            int l = (int)Math.Round(largeurSource * e), h = (int)Math.Round(hauteurSource * e);
            int x = boite.Left + (boite.Largeur - l) / 2, y = boite.Top + (boite.Hauteur - h) / 2;
            return new Win32.RECT(x, y, x + l, y + h);
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Proprietes
        {
            public int Drapeaux; public Win32.RECT Destination, Source; public byte Opacite;
            [MarshalAs(UnmanagedType.Bool)] public bool Visible;
            [MarshalAs(UnmanagedType.Bool)] public bool ClientSeulement;
        }

        [DllImport("dwmapi.dll")] static extern int DwmRegisterThumbnail(IntPtr destination, IntPtr source, out IntPtr miniature);
        [DllImport("dwmapi.dll")] static extern int DwmUnregisterThumbnail(IntPtr miniature);
        [DllImport("dwmapi.dll")] static extern int DwmUpdateThumbnailProperties(IntPtr miniature, ref Proprietes p);
        [DllImport("dwmapi.dll")] static extern int DwmQueryThumbnailSourceSize(IntPtr miniature, out Win32.SIZE taille);
    }
}
