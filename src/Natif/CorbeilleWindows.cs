using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace Design.Natif
{
    // La corbeille de Windows, pour le dock et le widget : contenu, ouverture, vidage, envoi de fichiers, et
    // dossiers à surveiller pour savoir quand elle change.
    public static class CorbeilleWindows
    {
        public const string Element = "::{645FF040-5081-101B-9F08-00AA002F954E}";   // la corbeille vue par l'Explorateur

        // Nombre d'éléments et octets sur tous les disques. Faux si Windows ne répond pas.
        public static bool Lire(out long nombre, out long octets)
        {
            var q = new INFO { Taille = Marshal.SizeOf(typeof(INFO)) };
            bool ok = SHQueryRecycleBin(null, ref q) == 0;
            nombre = ok ? q.Nombre : -1; octets = ok ? q.Octets : 0;
            return ok;
        }

        public static void Ouvrir() { Applications.Lancer("shell:RecycleBinFolder"); }

        // Windows demande confirmation et montre la progression. Une corbeille déjà vide (E_UNEXPECTED) et un
        // vidage annulé ne sont pas des erreurs.
        public static void Vider()
        {
            int r = SHEmptyRecycleBin(IntPtr.Zero, null, 0);
            if (!VidageEchoue(r)) return;
            Journal.Echouer(Langue.T("Corbeille non vidée", "Recycle Bin not emptied"), new System.ComponentModel.Win32Exception(r).Message + " (0x" + r.ToString("X8") + ")");
        }

        public static bool VidageEchoue(int r)
        {
            return r != 0 && r != unchecked((int)0x8000FFFF) && r != unchecked((int)0x800704C7) && r != unchecked((int)0x80270000);
        }

        // Envoie à la corbeille, comme la touche Suppr de l'Explorateur. Pas de confirmation : c'est
        // annulable, et le geste suffit. Windows affiche lui-même les erreurs (fichier ouvert, droits).
        public static bool Jeter(List<string> chemins)
        {
            var l = chemins.FindAll(c => !string.IsNullOrEmpty(c) && (File.Exists(c) || Directory.Exists(c)));
            if (l.Count == 0) return false;
            var op = new OPERATION
            {
                Fonction = FO_DELETE,
                De = string.Join("\0", l) + "\0\0",
                Drapeaux = FOF_ALLOWUNDO | FOF_NOCONFIRMATION,
            };
            int r = SHFileOperation(ref op);
            if (r != 0) Journal.Erreur("Corbeille : envoi refusé (" + r.ToString("X") + ")");
            return r == 0 && !op.Annule;
        }

        // Dossiers $Recycle.Bin de l'utilisateur, un par disque fixe.
        public static List<string> Dossiers()
        {
            var l = new List<string>();
            string sid;
            try { sid = WindowsIdentity.GetCurrent().User.Value; } catch (Exception) { return l; }
            foreach (var d in DriveInfo.GetDrives())
            {
                try
                {
                    if (d.DriveType != DriveType.Fixed || !d.IsReady) continue;
                    string c = Path.Combine(d.RootDirectory.FullName, "$Recycle.Bin", sid);
                    if (Directory.Exists(c)) l.Add(c);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return l;
        }

        const uint FO_DELETE = 3;
        const ushort FOF_ALLOWUNDO = 0x40, FOF_NOCONFIRMATION = 0x10;

        [StructLayout(LayoutKind.Sequential)] struct INFO { public int Taille; public long Octets, Nombre; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct OPERATION
        {
            public IntPtr Fenetre; public uint Fonction; public string De, Vers; public ushort Drapeaux;
            [MarshalAs(UnmanagedType.Bool)] public bool Annule; public IntPtr Noms; public string Titre;
        }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHQueryRecycleBin(string racine, ref INFO info);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHEmptyRecycleBin(IntPtr fenetre, string racine, int drapeaux);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHFileOperation(ref OPERATION op);
    }
}
