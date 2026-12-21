using System;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace Design.Natif
{
    // Aperçu de ce qui vient d'être copié. On respecte les marques des gestionnaires de mots de passe, les
    // mêmes que l'historique de Windows : « ExcludeClipboardContentFromMonitorProcessing », « Clipboard
    // Viewer Ignore », ou « CanIncludeInClipboardHistory » à 0. Le contenu n'est alors jamais lu.
    public static class PressePapiers
    {
        const uint CF_BITMAP = 2, CF_DIB = 8, CF_UNICODETEXT = 13, CF_HDROP = 15, CF_DIBV5 = 17;
        public const int APERCU_MAX = 60;
        static readonly uint Exclure = RegisterClipboardFormat("ExcludeClipboardContentFromMonitorProcessing");
        static readonly uint Ignorer = RegisterClipboardFormat("Clipboard Viewer Ignore");
        static readonly uint Historique = RegisterClipboardFormat("CanIncludeInClipboardHistory");

        // Null s'il n'y a rien à montrer : contenu protégé, vide, ou presse-papiers occupé.
        public static string Apercu()
        {
            if (!Ouvrir(IntPtr.Zero)) return null;
            try
            {
                // Les marques se vérifient une fois le presse-papiers ouvert, sinon le contenu pourrait
                // changer entre-temps.
                if (IsClipboardFormatAvailable(Exclure) || IsClipboardFormatAvailable(Ignorer)) return null;
                if (IsClipboardFormatAvailable(Historique))
                {
                    IntPtr hh = GetClipboardData(Historique);
                    if (hh == IntPtr.Zero || GlobalSize(hh).ToUInt64() < 4) return null;
                    IntPtr ph = GlobalLock(hh);
                    if (ph == IntPtr.Zero) return null;
                    try { if (Marshal.ReadInt32(ph) != 1) return null; } finally { GlobalUnlock(hh); }
                }
                if (IsClipboardFormatAvailable(CF_HDROP))
                {
                    IntPtr h = GetClipboardData(CF_HDROP);
                    uint n = h == IntPtr.Zero ? 0 : DragQueryFile(h, 0xFFFFFFFF, null, 0);
                    if (n == 0) return null;
                    var nom = new System.Text.StringBuilder(260);
                    DragQueryFile(h, 0, nom, 260);
                    return n == 1 ? System.IO.Path.GetFileName(nom.ToString()) : n + Langue.T(" éléments", " items");
                }
                if (IsClipboardFormatAvailable(CF_UNICODETEXT))
                {
                    IntPtr h = GetClipboardData(CF_UNICODETEXT);
                    IntPtr p = h == IntPtr.Zero ? IntPtr.Zero : GlobalLock(h);
                    if (p == IntPtr.Zero) return null;
                    try { return Resumer(Marshal.PtrToStringUni(p)); } finally { GlobalUnlock(h); }
                }
                if (IsClipboardFormatAvailable(CF_DIB) || IsClipboardFormatAvailable(CF_DIBV5) || IsClipboardFormatAvailable(CF_BITMAP)) return "Image";
                return CountClipboardFormats() > 0 ? Langue.T("Contenu", "Content") : null;
            }
            finally { CloseClipboard(); }
        }

        // Première ligne non vide, espaces resserrés, coupée à APERCU_MAX caractères. Null si rien n'est
        // lisible.
        public static string Resumer(string texte)
        {
            if (string.IsNullOrEmpty(texte)) return null;
            foreach (var brute in texte.Split('\n'))
            {
                string l = Regex.Replace(brute, @"\s+", " ").Trim();
                if (l.Length == 0) continue;
                return l.Length <= APERCU_MAX ? l : l.Substring(0, Interface.Texte.Coupure(l, APERCU_MAX - 1)).TrimEnd() + "…";
            }
            return null;
        }

        public static void Ecrire(IntPtr fenetre, string texte)
        {
            if (!Copier(fenetre, texte))
                Journal.Echouer(Langue.T("Copie impossible", "Could not copy"), Langue.T("Réessayez quand le presse-papiers sera disponible.", "Try again when the clipboard is available."));
        }

        static bool Ouvrir(IntPtr fenetre)
        {
            for (int i = 0; i < 5; i++)
            {
                if (i > 0) System.Threading.Thread.Sleep(15);
                if (OpenClipboard(fenetre)) return true;
            }
            return false;
        }

        static bool Copier(IntPtr fenetre, string texte)
        {
            if (fenetre == IntPtr.Zero) return false;
            var octets = System.Text.Encoding.Unicode.GetBytes(texte + "\0");
            IntPtr h = GlobalAlloc(2, (UIntPtr)octets.Length);
            if (h == IntPtr.Zero) return false;
            try
            {
                IntPtr p = GlobalLock(h);
                if (p == IntPtr.Zero) return false;
                try { Marshal.Copy(octets, 0, p, octets.Length); }
                finally { GlobalUnlock(h); }

                // La fenêtre qui a reçu le geste devient propriétaire. On prépare la copie avant de vider le
                // presse-papiers.
                if (!Ouvrir(fenetre)) return false;
                try
                {
                    if (!EmptyClipboard() || SetClipboardData(CF_UNICODETEXT, h) == IntPtr.Zero) return false;
                    h = IntPtr.Zero;   // la mémoire appartient maintenant à Windows
                    return true;
                }
                finally { CloseClipboard(); }
            }
            finally { if (h != IntPtr.Zero) GlobalFree(h); }
        }

        [DllImport("user32.dll")] static extern bool EmptyClipboard();
        [DllImport("kernel32.dll")] static extern IntPtr GlobalAlloc(uint drapeaux, UIntPtr taille);
        [DllImport("kernel32.dll")] static extern IntPtr GlobalFree(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr SetClipboardData(uint format, IntPtr donnees);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterClipboardFormat(string nom);
        [DllImport("user32.dll")] static extern bool IsClipboardFormatAvailable(uint format);
        [DllImport("user32.dll")] static extern bool OpenClipboard(IntPtr h);
        [DllImport("user32.dll")] static extern bool CloseClipboard();
        [DllImport("user32.dll")] static extern IntPtr GetClipboardData(uint format);
        [DllImport("user32.dll")] static extern int CountClipboardFormats();
        [DllImport("kernel32.dll")] static extern UIntPtr GlobalSize(IntPtr h);
        [DllImport("kernel32.dll")] static extern IntPtr GlobalLock(IntPtr h);
        [DllImport("kernel32.dll")] static extern bool GlobalUnlock(IntPtr h);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern uint DragQueryFile(IntPtr h, uint i, System.Text.StringBuilder nom, int n);
    }
}
