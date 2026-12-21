using System;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Design.Natif
{
    // Effets de transparence coupés, ou contraste élevé activé, dans les Paramètres de Windows : les fonds de verre
    // deviennent alors pleins. Suivi à chaud.
    public static class Transparence
    {
        const string PERSONNALISER = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", CONTRASTE = @"Control Panel\Accessibility\HighContrast";
        const int SPI_GETHIGHCONTRAST = 0x42, HCF_HIGHCONTRASTON = 1;
        static VeilleRegistre effets, contraste;

        // Levé sur un fil du pool.
        public static event Action Change;

        public static void Suivre()
        {
            if (effets != null) return;
            Action annonce = delegate { var c = Change; if (c != null) c(); };
            effets = new VeilleRegistre(PERSONNALISER, annonce);
            contraste = new VeilleRegistre(CONTRASTE, annonce);
        }

        public static bool Refusee()
        {
            object v = null;
            try { using (var k = Registry.CurrentUser.OpenSubKey(PERSONNALISER)) if (k != null) v = k.GetValue("EnableTransparency"); }
            catch (Exception e) { Journal.Erreur("Effets de transparence illisibles : " + e.Message); }
            var h = new HIGHCONTRAST { cbSize = Marshal.SizeOf(typeof(HIGHCONTRAST)) };
            return Refusee(v, SystemParametersInfo(SPI_GETHIGHCONTRAST, h.cbSize, ref h, 0) ? h.dwFlags : 0);
        }

        public static bool Refusee(object effets, int contraste)
        {
            return (effets is int && (int)effets == 0) || (contraste & HCF_HIGHCONTRASTON) != 0;
        }

        struct HIGHCONTRAST { public int cbSize, dwFlags; public IntPtr lpszDefaultScheme; }
        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] static extern bool SystemParametersInfo(int action, int param, ref HIGHCONTRAST h, int winIni);
    }
}
