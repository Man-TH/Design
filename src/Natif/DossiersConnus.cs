using System;
using System.Runtime.InteropServices;
using System.Text;

namespace Design.Natif
{
    // Dossiers connus (Bureau, Documents, Images…) : chemin réel et nom traduit. Le nom vient de la
    // définition du dossier, car son desktop.ini peut manquer.
    public static class DossiersConnus
    {
        public static readonly Guid Telechargements = new Guid("374DE290-123F-4565-9164-39C4925E467B");
        public static readonly Guid Documents = new Guid("FDD39AD0-238F-46AF-ADB4-6C85480369C7");

        public static string Chemin(Guid id)
        {
            string chemin;
            return SHGetKnownFolderPath(ref id, 0, IntPtr.Zero, out chemin) == 0 ? chemin : null;
        }

        // Nom traduit du dossier connu situé exactement à ce chemin, sinon null.
        public static string Nom(string chemin)
        {
            IKnownFolderManager gestionnaire = null; IKnownFolder dossier = null;
            try
            {
                gestionnaire = (IKnownFolderManager)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("4df0c730-df9d-4ae3-9153-aa6b82e9795a")));
                if (gestionnaire.FindFolderFromPath(chemin, 0, out dossier) != 0 || dossier == null) return null;
                Definition d;
                dossier.GetFolderDefinition(out d);
                try
                {
                    string ressource = Marshal.PtrToStringUni(d.NomTraduit);
                    if (string.IsNullOrEmpty(ressource)) return null;
                    var nom = new StringBuilder(260);
                    return SHLoadIndirectString(ressource, nom, (uint)nom.Capacity, IntPtr.Zero) == 0 && nom.Length > 0 ? nom.ToString() : null;
                }
                finally { d.Liberer(); }
            }
            catch (COMException) { return null; }
            finally
            {
                if (dossier != null) Marshal.ReleaseComObject(dossier);
                if (gestionnaire != null) Marshal.ReleaseComObject(gestionnaire);
            }
        }

        [DllImport("shell32.dll")]
        static extern int SHGetKnownFolderPath(ref Guid id, uint options, IntPtr jeton, [MarshalAs(UnmanagedType.LPWStr)] out string chemin);
        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
        static extern int SHLoadIndirectString(string source, StringBuilder sortie, uint taille, IntPtr reserve);

        [StructLayout(LayoutKind.Sequential)]
        struct Definition
        {
            public int Categorie;
            public IntPtr Nom, Description;
            public Guid Parent;
            public IntPtr CheminRelatif, NomAnalyse, Bulle, NomTraduit, Icone, Securite;
            public uint Attributs; public int Options;
            public Guid Type;

            public void Liberer()
            {
                foreach (var p in new[] { Nom, Description, CheminRelatif, NomAnalyse, Bulle, NomTraduit, Icone, Securite })
                    if (p != IntPtr.Zero) Marshal.FreeCoTaskMem(p);
            }
        }

        // Seules les méthodes utilisées sont déclarées, dans l'ordre de la vtable.
        [ComImport, Guid("8BE2D872-86AA-4d47-B776-32CCA40C7018"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IKnownFolderManager
        {
            void FolderIdFromCsidl(int csidl, out Guid id);
            void FolderIdToCsidl(ref Guid id, out int csidl);
            void GetFolderIds(out IntPtr ids, out uint nombre);
            void GetFolder(ref Guid id, out IKnownFolder dossier);
            void GetFolderByName([MarshalAs(UnmanagedType.LPWStr)] string nom, out IKnownFolder dossier);
            void RegisterFolder(ref Guid id, IntPtr definition);
            void UnregisterFolder(ref Guid id);
            [PreserveSig] int FindFolderFromPath([MarshalAs(UnmanagedType.LPWStr)] string chemin, int mode, out IKnownFolder dossier);
        }

        [ComImport, Guid("3AA7AF7E-9B36-420c-A8E3-F77D4674A488"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IKnownFolder
        {
            void GetId(out Guid id);
            void GetCategory(out int categorie);
            void GetShellItem(int options, ref Guid interfaceVoulue, out IntPtr element);
            void GetPath(int options, out IntPtr chemin);
            void SetPath(int options, [MarshalAs(UnmanagedType.LPWStr)] string chemin);
            void GetIDList(int options, out IntPtr liste);
            void GetFolderType(out Guid type);
            void GetRedirectionCapabilities(out int capacites);
            void GetFolderDefinition(out Definition definition);
        }
    }
}
