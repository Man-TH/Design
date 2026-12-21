using System;
using System.Runtime.InteropServices;

namespace Design.Natif
{
    // Flou d'accent de DWM, utilisé quand la composition n'est pas disponible (Plaque). Il couvre tout le
    // rectangle de la fenêtre ; la teinte est dessinée par la fenêtre.
    public static class Verre
    {
        const int WCA_ACCENT_POLICY = 19, ACCENT_ENABLE_BLURBEHIND = 3;

        public static bool Flouter(IntPtr h)
        {
            var accent = new Win32.ACCENTPOLICY { AccentState = ACCENT_ENABLE_BLURBEHIND };
            int taille = Marshal.SizeOf(accent);
            IntPtr p = Marshal.AllocHGlobal(taille);
            try
            {
                Marshal.StructureToPtr(accent, p, false);
                var d = new Win32.WINCOMPATTRDATA { Attribute = WCA_ACCENT_POLICY, Data = p, SizeOfData = taille };
                return Win32.SetWindowCompositionAttribute(h, ref d) != 0;
            }
            finally { Marshal.FreeHGlobal(p); }
        }
    }
}
