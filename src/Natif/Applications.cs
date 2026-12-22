using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Design.Interface;

namespace Design.Natif
{
    // Entrée du dossier Applications. Dossier : sous-dossier du menu Démarrer (nom traduit), null s'il n'y en
    // a pas.
    public sealed class Logiciel { public string Id, Nom, Dossier; }

    // Les applications vues par le Shell. Une application est désignée par son AppUserModelID ou, à défaut,
    // par le chemin de son exécutable. Nom, icône, cible et lancement passent par le Shell, comme pour la
    // barre des tâches.
    public static class Applications
    {
        const string DOSSIER = "shell:AppsFolder\\";

        public static bool EstChemin(string id) { return id != null && id.Length > 2 && id[1] == ':' && id[2] == '\\'; }

        // Forme que l'Explorateur sait ouvrir : un chemin tel quel, un AppUserModelID préfixé par le dossier
        // des applications s'il y figure, sinon l'adresse ou la commande telle quelle (« shell:… »,
        // « ms-settings:… », « taskmgr.exe »).
        public static string Analyse(string id)
        {
            if (EstChemin(id)) return id;
            string app = DOSSIER + id;
            var iid = typeof(IShellItem2).GUID;
            object o;
            if (SHCreateItemFromParsingName(app, IntPtr.Zero, ref iid, out o) != 0) return id;
            Marshal.ReleaseComObject(o);
            return app;
        }

        // Identifiant d'application porté par une fenêtre (null si elle n'en déclare pas).
        public static string IdentifiantDeFenetre(IntPtr h)
        {
            IPropertyStore magasin = null;
            var iid = typeof(IPropertyStore).GUID;
            try
            {
                if (SHGetPropertyStoreForWindow(h, ref iid, out magasin) != 0 || magasin == null) return null;
                var cle = CleId; Valeur v;
                if (magasin.GetValue(ref cle, out v) != 0) return null;
                try { return v.Type == 31 && v.Pointeur != IntPtr.Zero ? Marshal.PtrToStringUni(v.Pointeur) : null; }
                finally { PropVariantClear(ref v); }
            }
            catch (COMException) { return null; }
            finally { if (magasin != null) Marshal.ReleaseComObject(magasin); }
        }

        // Identifiant d'un processus dont la fenêtre n'en déclare pas : celui de son paquet pour le Microsoft
        // Store, ou celui de l'Explorateur pour ses propres fenêtres.
        public static string IdentifiantDeProcessus(int pid, string exe)
        {
            IntPtr p = Win32.OpenProcess(Win32.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (p != IntPtr.Zero)
                try
                {
                    var sb = new System.Text.StringBuilder(256); uint n = (uint)sb.Capacity;
                    if (GetApplicationUserModelId(p, ref n, sb) == 0) return sb.ToString();
                }
                finally { Win32.CloseHandle(p); }
            return EstExplorateur(exe) ? EXPLORATEUR : null;
        }

        public const string EXPLORATEUR = "Microsoft.Windows.Explorer";

        public static bool EstExplorateur(string exe)
        {
            return exe != null && Chemins.MemeChemin(exe, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"));
        }

        // Un nom lu reste connu : Windows met jusqu'à 27 ms à le donner, soit trois images au survol d'une icône.
        // Un identifiant qu'il ne connaît pas encore n'est pas retenu.
        static readonly ConcurrentDictionary<string, string> nomsLus = new ConcurrentDictionary<string, string>();
        public static string Nom(string id)
        {
            string n;
            if (string.IsNullOrEmpty(id)) return LireNom(id);
            if (nomsLus.TryGetValue(id, out n)) return n;
            n = LireNom(id);
            if (!string.IsNullOrEmpty(n) && n != id) nomsLus[id] = n;
            return n;
        }

        // Une application sans raccourci au menu Démarrer peut déclarer un identifiant que Windows ne connaît pas : ni nom
        // ni icône. On garde alors l'exécutable vu avec sa fenêtre.
        static readonly ConcurrentDictionary<string, string> executables = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public static void Retenir(string id, string exe) { if (id != null && exe != null && !EstChemin(id)) executables[id] = exe; }
        static string Executable(string id) { string exe; return id != null && executables.TryGetValue(id, out exe) ? exe : null; }

        // Certaines applications s'annoncent par leur fichier (« Lecteur.exe ») : le nom suffit.
        public static string SansExtension(string n) { return n != null && n.Length > 4 && n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? ApplicationActive.NomDepuis(null, n) : n; }

        static string LireNom(string id)
        {
            // Un exécutable porte le nom de sa description (« Windows PowerShell »), pas celui de son
            // fichier.
            if (EstChemin(id) && id.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return ApplicationActive.NomAffiche(id, Path.GetFileName(id));
            var e = Element(id);
            string exe = EstChemin(id) ? id : Executable(id);
            if (e == null) return exe != null ? ApplicationActive.NomAffiche(exe, Path.GetFileName(exe)) : SansExtension(id);
            try
            {
                IntPtr p;
                if (e.GetDisplayName(0, out p) != 0 || p == IntPtr.Zero) return SansExtension(id);
                try { return SansExtension(Marshal.PtrToStringUni(p)); } finally { Marshal.FreeCoTaskMem(p); }
            }
            finally { Marshal.ReleaseComObject(e); }
        }

        // Exécutable lancé par l'application (raccourci du menu Démarrer ou chemin), null si elle n'en a pas.
        public static string Cible(string id)
        {
            if (EstChemin(id)) return id;
            var e = Element(id);
            if (e == null) return null;
            try
            {
                var cle = CleCible; IntPtr p;
                if (e.GetString(ref cle, out p) == 0 && p != IntPtr.Zero)
                    try { return Marshal.PtrToStringUni(p); } finally { Marshal.FreeCoTaskMem(p); }
            }
            finally { Marshal.ReleaseComObject(e); }
            return CheminConnu(id);
        }

        // Cible d'un raccourci .lnk ; null si ce n'est ni un fichier ni un dossier.
        public static string CibleDuRaccourci(string lnk)
        {
            var e = Element(lnk);
            if (e == null) return null;
            try
            {
                var cle = CleCible; IntPtr p;
                if (e.GetString(ref cle, out p) == 0 && p != IntPtr.Zero)
                    try { return Marshal.PtrToStringUni(p); } finally { Marshal.FreeCoTaskMem(p); }
                return null;
            }
            finally { Marshal.ReleaseComObject(e); }
        }

        // « {dossier connu}\reste » : la forme que Windows donne aux applications sans raccourci propre.
        public static string CheminConnu(string id)
        {
            if (id == null || id.Length < 40 || id[0] != '{' || id[37] != '}' || id[38] != '\\') return null;
            Guid g;
            if (!Guid.TryParse(id.Substring(0, 38), out g)) return null;
            string racine = DossiersConnus.Chemin(g);
            return racine == null ? null : Path.Combine(racine, id.Substring(39));
        }

        public static ImagePixels Icone(string id, int taille)
        {
            var e = Element(id) ?? Element(Executable(id));
            if (e == null) return null;
            IntPtr image = IntPtr.Zero;
            try
            {
                var fabrique = (IShellItemImageFactory)e;
                if (fabrique.GetImage(new Win32.SIZE { cx = taille, cy = taille }, ICONE_SEULE, out image) != 0) return null;
                return ImagePixels.DepuisImage(image);
            }
            catch (InvalidCastException) { return null; }
            finally
            {
                if (image != IntPtr.Zero) Win32.DeleteObject(image);
                Marshal.ReleaseComObject(e);
            }
        }

        // Hors du fil du dessin. Windows, occupé, refuse parfois une icône qu'il rend l'instant d'après ; un refus
        // gardé laisserait la case vide jusqu'à la fermeture.
        public static ImagePixels IconeApart(string id, int taille) { return Insister(() => Icone(id, taille), 150); }

        public static T Insister<T>(Func<T> lire, int pauseMs) where T : class
        {
            for (int essai = 1; ; essai++)
            {
                var r = lire();
                if (r != null || essai == 3) return r;
                System.Threading.Thread.Sleep(pauseMs);
            }
        }

        // Vignette d'une image ou d'une vidéo, dans un carré de « taille » sans déformation. À défaut,
        // l'icône du type.
        public static ImagePixels Vignette(string chemin, int taille)
        {
            var e = Element(chemin);
            if (e == null) return null;
            IntPtr image = IntPtr.Zero;
            try
            {
                var fabrique = (IShellItemImageFactory)e;
                if (fabrique.GetImage(new Win32.SIZE { cx = taille, cy = taille }, 0, out image) != 0) return null;
                return ImagePixels.DepuisImage(image);
            }
            catch (InvalidCastException) { return null; }
            finally
            {
                if (image != IntPtr.Zero) Win32.DeleteObject(image);
                Marshal.ReleaseComObject(e);
            }
        }

        public static void Lancer(string id)
        {
            Lancement.Ouvrir(new ProcessStartInfo(Analyse(id)) { UseShellExecute = true }, Langue.T("Lancement de ", "Launching ") + id);
            if (EstApplication(id)) PremierPlan.SuivreLancement(id);
        }

        // Toutes les applications du menu Démarrer, Microsoft Store compris, dans l'ordre de Windows. Les
        // liens web, documents et dossiers déposés par les installateurs sont écartés (EstLogiciel). Le
        // dossier vient de « System.Tile.SuiteDisplayName », la propriété que le menu Démarrer utilise pour
        // grouper. Rien n'est mis en cache ici.
        public static List<Logiciel> Toutes()
        {
            var liste = new List<Logiciel>();
            var iid = typeof(IShellItem2).GUID;
            object o;
            if (SHCreateItemFromParsingName("shell:AppsFolder", IntPtr.Zero, ref iid, out o) != 0) return liste;
            var dossier = o as IShellItem2;
            if (dossier == null) return liste;
            IntPtr p = IntPtr.Zero;
            IEnumShellItems parcours = null;
            try
            {
                var bhid = BHID_EnumItems; var iidEnum = typeof(IEnumShellItems).GUID;
                if (dossier.BindToHandler(IntPtr.Zero, ref bhid, ref iidEnum, out p) != 0 || p == IntPtr.Zero) return liste;
                parcours = (IEnumShellItems)Marshal.GetObjectForIUnknown(p);
                while (true)
                {
                    object element; uint lus;
                    if (parcours.Next(1, out element, out lus) != 0 || lus == 0 || element == null) break;
                    var e = element as IShellItem2;
                    try
                    {
                        if (e == null) continue;
                        string id = Texte(e, SIGDN_RELATIF), nom = Texte(e, 0);
                        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(nom)) continue;
                        if (EstLogiciel(id, Propriete(e, CleCible)))
                            liste.Add(new Logiciel { Id = id, Nom = nom, Dossier = NomDeDossier(Propriete(e, CleSuite)) });
                    }
                    finally { Marshal.ReleaseComObject(element); }
                }
            }
            finally
            {
                if (parcours != null) Marshal.ReleaseComObject(parcours);
                if (p != IntPtr.Zero) Marshal.Release(p);
                Marshal.ReleaseComObject(dossier);
            }
            return liste;
        }

        static readonly HashSet<string> Executables = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".exe", ".msc", ".cpl", ".com", ".bat", ".cmd", ".ps1", ".vbs", ".appref-ms" };

        // Garde les applications du Store et les raccourcis vers un programme ou un objet du Shell. Écarte
        // les liens web, les documents (« ChangeLog.txt », « Guide.html ») et les dossiers.
        public static bool EstLogiciel(string id, string cible)
        {
            if (string.IsNullOrEmpty(id)) return false;
            if (id.IndexOf("://", StringComparison.Ordinal) > 0 || id.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)) return false;
            string c = !string.IsNullOrEmpty(cible) ? cible : EstChemin(id) || id.StartsWith("{") ? id : null;
            if (c == null) return true;
            // Objet du Shell (« ::{…} », « shell:… ») : Explorateur, Panneau de configuration et autres
            // outils de Windows.
            if (c.StartsWith("::", StringComparison.Ordinal) || c.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)) return true;
            if (c.IndexOf("://", StringComparison.Ordinal) > 0) return false;
            string ext;
            try { ext = Path.GetExtension(c); } catch (ArgumentException) { return true; }
            return Executables.Contains(ext);
        }

        public static string NomDeDossier(string suite)
        {
            if (suite == null) return null;
            suite = suite.Trim();
            return suite.Length == 0 ? null : suite;
        }

        static string Propriete(IShellItem2 e, CleProp c)
        {
            var cle = c; IntPtr p;
            if (e.GetString(ref cle, out p) != 0 || p == IntPtr.Zero) return null;
            try { return Marshal.PtrToStringUni(p); } finally { Marshal.FreeCoTaskMem(p); }
        }

        const uint SIGDN_RELATIF = 0x80018001;
        static string Texte(IShellItem2 e, uint forme)
        {
            IntPtr p;
            if (e.GetDisplayName(forme, out p) != 0 || p == IntPtr.Zero) return null;
            try { return Marshal.PtrToStringUni(p); } finally { Marshal.FreeCoTaskMem(p); }
        }

        // Épingles de la barre des tâches rangées en raccourcis, donc les applications classiques seulement.
        // Elles remplissent le dock au premier lancement.
        public static List<string> EpinglesWindows()
        {
            var l = new List<string>();
            string lancement = DossiersConnus.Chemin(new Guid("52a4f021-7b75-48a9-9f6b-4b87a210bc8f"));
            if (lancement == null) return l;
            string dossier = Path.Combine(lancement, "User Pinned", "TaskBar");
            if (!Directory.Exists(dossier)) return l;
            foreach (var lnk in Directory.GetFiles(dossier, "*.lnk"))
            {
                string id = IdDeRaccourci(lnk);
                if (id != null && !l.Contains(id)) l.Add(id);
            }
            return l;
        }

        // Application visée par un raccourci : son AppUserModelID s'il en porte un, sinon son exécutable.
        public static string IdDeRaccourci(string lnk)
        {
            var e = Element(lnk);
            if (e == null) return null;
            try
            {
                foreach (var c in new[] { CleId, CleCible })
                {
                    var cle = c; IntPtr p;
                    if (e.GetString(ref cle, out p) == 0 && p != IntPtr.Zero)
                        try { string s = Marshal.PtrToStringUni(p); if (!string.IsNullOrEmpty(s)) return s; } finally { Marshal.FreeCoTaskMem(p); }
                }
                return null;
            }
            finally { Marshal.ReleaseComObject(e); }
        }

        // ---------- éléments déposés (glisser-déposer) ----------

        const string PREFIXE_APPLICATIONS = "::{4234D49B-0245-4DF3-B780-3893943456E1}\\";

        // Identifiant à garder dans le dock pour un élément déposé, d'après son nom complet dans le Shell.
        public static string IdDepuisAnalyse(string analyse)
        {
            if (string.IsNullOrEmpty(analyse)) return null;
            if (analyse.StartsWith(PREFIXE_APPLICATIONS, StringComparison.OrdinalIgnoreCase)) return analyse.Substring(PREFIXE_APPLICATIONS.Length);
            if (analyse.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return IdDeRaccourci(analyse) ?? analyse;
            return analyse;
        }

        // Vrai pour une application, faux pour un document ou un dossier.
        public static bool EstApplication(string id)
        {
            return id != null && (!EstChemin(id) || id.EndsWith(".exe", StringComparison.OrdinalIgnoreCase));
        }

        // Noms complets des éléments d'un glisser-déposer OLE.
        public static List<string> Deposes(IntPtr objetDonnees)
        {
            var l = new List<string>();
            object o; var iid = typeof(IShellItemArray).GUID;
            if (objetDonnees == IntPtr.Zero || SHCreateShellItemArrayFromDataObject(objetDonnees, ref iid, out o) != 0) return l;
            var tableau = o as IShellItemArray;
            if (tableau == null) return l;
            try
            {
                uint n; tableau.GetCount(out n);
                for (uint i = 0; i < n; i++)
                {
                    object e; if (tableau.GetItemAt(i, out e) != 0) continue;
                    var element = e as IShellItem2;
                    if (element == null) continue;
                    try
                    {
                        IntPtr p;
                        if (element.GetDisplayName(0x80028000, out p) == 0 && p != IntPtr.Zero)
                            try { l.Add(Marshal.PtrToStringUni(p)); } finally { Marshal.FreeCoTaskMem(p); }
                    }
                    finally { Marshal.ReleaseComObject(element); }
                }
            }
            finally { Marshal.ReleaseComObject(tableau); }
            return l;
        }

        // Ouvre des documents avec l'application (glissés sur son icône).
        public static void OuvrirAvec(string id, List<string> fichiers)
        {
            string exe = Cible(id);
            if (exe == null || !exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                if (EstChemin(id) || !OuvrirParGestionnaire(id, fichiers)) Journal.Echouer(Langue.T("Ouverture impossible", "Could not open"), Nom(id) + Langue.T(" n’a pas pu ouvrir ", " could not open ") + (fichiers.Count == 1 ? Path.GetFileName(fichiers[0]) : fichiers.Count + " documents"));
                return;
            }
            var args = new System.Text.StringBuilder();
            foreach (var f in fichiers) args.Append('"').Append(f).Append("\" ");
            Lancement.Ouvrir(new ProcessStartInfo(exe, args.ToString().TrimEnd()) { UseShellExecute = true }, Langue.T("Ouverture avec ", "Opening with ") + id);
        }

        // Une application empaquetée n'a pas d'exécutable à lancer avec un fichier en argument. On passe par
        // le gestionnaire d'association qu'elle déclare, celui de « Ouvrir avec », avec un appel par
        // extension.
        static bool OuvrirParGestionnaire(string id, List<string> fichiers)
        {
            string famille = FamilleDepuisId(id);
            if (famille == null) return false;
            var groupes = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in fichiers)
            {
                string ext = Path.GetExtension(f);
                List<string> g;
                if (!groupes.TryGetValue(ext, out g)) { g = new List<string>(); groupes[ext] = g; }
                g.Add(f);
            }
            bool tout = true;
            foreach (var paire in groupes)
            {
                IAssocHandler h = Gestionnaire(famille, paire.Key);
                if (h == null) { Journal.Erreur(id + " ne déclare pas les fichiers « " + paire.Key + " »"); tout = false; continue; }
                try
                {
                    int hr = Invoquer(h, paire.Value);
                    if (hr != 0) { Journal.Erreur("Ouverture avec " + id + " refusée : 0x" + hr.ToString("X8")); tout = false; }
                    else Journal.Info("Ouvert avec " + id + " : " + paire.Value.Count + " document(s) « " + paire.Key + " »");
                }
                finally { Marshal.ReleaseComObject(h); }
            }
            return tout;
        }

        // Vrai si l'application empaquetée déclare ce type de fichier.
        public static bool OuvrePar(string id, string fichier)
        {
            string famille = FamilleDepuisId(id), ext = Path.GetExtension(fichier ?? "");
            if (famille == null || ext.Length < 2 || Directory.Exists(fichier)) return false;
            IAssocHandler h = Gestionnaire(famille, ext);
            if (h == null) return false;
            Marshal.ReleaseComObject(h);
            return true;
        }

        // « Famille!Application » : la famille du paquet est avant le point d'exclamation.
        public static string FamilleDepuisId(string id)
        {
            if (id == null || EstChemin(id)) return null;
            int i = id.IndexOf('!'), t = id.IndexOf('_');
            return i > 0 && t > 0 && t < i ? id.Substring(0, i) : null;
        }

        // Icône d'un gestionnaire empaqueté : «
        // @{Nom_Version_Architecture_Ressource_Editeur?ms-resource:…} ». La famille est « Nom_Editeur » ; un nom de paquet ne contient jamais de trait bas.
        public static string FamilleDepuisIcone(string emplacement)
        {
            if (emplacement == null || !emplacement.StartsWith("@{", StringComparison.Ordinal)) return null;
            int fin = emplacement.IndexOf('?');
            if (fin < 0) return null;
            string[] m = emplacement.Substring(2, fin - 2).Split('_');
            return m.Length == 5 && m[0].Length > 0 && m[4].Length > 0 ? m[0] + "_" + m[4] : null;
        }

        static IAssocHandler Gestionnaire(string famille, string extension)
        {
            IEnumAssocHandlers liste;
            if (SHAssocEnumHandlers(extension, 0, out liste) != 0 || liste == null) return null;
            try
            {
                IAssocHandler h; int n;
                while (liste.Next(1, out h, out n) == 0 && n == 1)
                {
                    string icone; int rang;
                    if (h.GetIconLocation(out icone, out rang) == 0
                        && string.Equals(FamilleDepuisIcone(icone), famille, StringComparison.OrdinalIgnoreCase)) return h;
                    Marshal.ReleaseComObject(h);
                }
                return null;
            }
            finally { Marshal.ReleaseComObject(liste); }
        }

        static int Invoquer(IAssocHandler h, List<string> fichiers)
        {
            var pidls = new List<IntPtr>();
            IShellItemArray tableau = null;
            IntPtr donnees = IntPtr.Zero;
            try
            {
                foreach (var f in fichiers) { IntPtr p = ILCreateFromPathW(f); if (p != IntPtr.Zero) pidls.Add(p); }
                if (pidls.Count == 0) return unchecked((int)0x80004005);
                int hr = SHCreateShellItemArrayFromIDLists((uint)pidls.Count, pidls.ToArray(), out tableau);
                if (hr != 0) return hr;
                Guid objet = BHID_DataObject, iid = IID_IDataObject;
                hr = tableau.BindToHandler(IntPtr.Zero, ref objet, ref iid, out donnees);
                return hr != 0 ? hr : h.Invoke(donnees);
            }
            finally
            {
                if (donnees != IntPtr.Zero) Marshal.Release(donnees);
                if (tableau != null) Marshal.ReleaseComObject(tableau);
                foreach (var p in pidls) ILFree(p);
            }
        }

        // Montre l'élément sélectionné dans l'Explorateur, s'il a un chemin.
        public static void MontrerDansExplorateur(string id)
        {
            string chemin = Cible(id);
            if (chemin == null || !EstChemin(chemin)) return;
            Lancement.Ouvrir(new ProcessStartInfo("explorer.exe", "/select,\"" + chemin + "\"") { UseShellExecute = true }, Langue.T("Explorateur", "File Explorer"));
        }

        static IShellItem2 Element(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            var iid = typeof(IShellItem2).GUID;
            object o;
            return SHCreateItemFromParsingName(Analyse(id), IntPtr.Zero, ref iid, out o) == 0 ? o as IShellItem2 : null;
        }

        // ---------- déclarations ----------

        const int ICONE_SEULE = 4;
        [StructLayout(LayoutKind.Sequential)] public struct CleProp { public Guid Format; public int Id; }
        static readonly CleProp CleId = new CleProp { Format = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Id = 5 };
        static readonly CleProp CleCible = new CleProp { Format = new Guid("B9B4B3FC-2B51-4A42-B5D8-324146AFCF25"), Id = 2 };
        static readonly CleProp CleSuite = new CleProp { Format = new Guid("86D40B4D-9069-443C-819A-2A54090DCCEC"), Id = 16 };

        [StructLayout(LayoutKind.Explicit, Size = 24)]
        public struct Valeur { [FieldOffset(0)] public ushort Type; [FieldOffset(8)] public IntPtr Pointeur; }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
        static extern int SHCreateItemFromParsingName(string chemin, IntPtr contexte, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object element);
        [DllImport("shell32.dll", PreserveSig = true)]
        static extern int SHGetPropertyStoreForWindow(IntPtr h, ref Guid iid, out IPropertyStore magasin);
        [DllImport("ole32.dll")] public static extern int PropVariantClear(ref Valeur v);
        [DllImport("shell32.dll", PreserveSig = true)]
        static extern int SHCreateShellItemArrayFromDataObject(IntPtr objet, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object tableau);

        [ComImport, Guid("b63ea76d-1f85-456f-a19c-48159efa858b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItemArray
        {
            [PreserveSig] int BindToHandler(IntPtr contexte, ref Guid bhid, ref Guid iid, out IntPtr ppv);
            [PreserveSig] int GetPropertyStore(int options, ref Guid iid, out IntPtr ppv);
            [PreserveSig] int GetPropertyDescriptionList(IntPtr cle, ref Guid iid, out IntPtr ppv);
            [PreserveSig] int GetAttributes(int options, uint masque, out uint attributs);
            [PreserveSig] int GetCount(out uint n);
            [PreserveSig] int GetItemAt(uint i, [MarshalAs(UnmanagedType.Interface)] out object element);
        }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr ILCreateFromPathW(string chemin);
        [DllImport("shell32.dll")] static extern void ILFree(IntPtr pidl);
        [DllImport("shell32.dll")] static extern int SHCreateShellItemArrayFromIDLists(uint n, IntPtr[] pidls, out IShellItemArray tableau);

        static readonly Guid BHID_EnumItems = new Guid("94f60519-2850-4924-aa5a-d15e84868039");
        [ComImport, Guid("70629033-e363-4a28-a567-0db78006e6d7"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IEnumShellItems { [PreserveSig] int Next(uint n, [MarshalAs(UnmanagedType.IUnknown)] out object element, out uint lus); }
        static readonly Guid BHID_DataObject = new Guid("B8C0BD9F-ED24-455c-83E6-D5390C4FE8C4");
        static readonly Guid IID_IDataObject = new Guid("0000010e-0000-0000-C000-000000000046");
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHAssocEnumHandlers(string extension, int filtre, out IEnumAssocHandlers liste);

        [ComImport, Guid("973810ae-9599-4b88-9e4d-6ee98c9552da"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IEnumAssocHandlers { [PreserveSig] int Next(int n, out IAssocHandler h, out int obtenus); }

        [ComImport, Guid("F04061AC-1659-4a3f-A954-775AA57FC083"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAssocHandler
        {
            [PreserveSig] int GetName([MarshalAs(UnmanagedType.LPWStr)] out string nom);
            [PreserveSig] int GetUIName([MarshalAs(UnmanagedType.LPWStr)] out string nom);
            [PreserveSig] int GetIconLocation([MarshalAs(UnmanagedType.LPWStr)] out string chemin, out int rang);
            [PreserveSig] int IsRecommended();
            [PreserveSig] int MakeDefault([MarshalAs(UnmanagedType.LPWStr)] string description);
            [PreserveSig] int Invoke(IntPtr donnees);
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern int GetApplicationUserModelId(IntPtr processus, ref uint longueur, System.Text.StringBuilder id);

        [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IPropertyStore
        {
            [PreserveSig] int GetCount(out uint n);
            [PreserveSig] int GetAt(uint i, out CleProp cle);
            [PreserveSig] int GetValue(ref CleProp cle, out Valeur v);
        }

        // IShellItem puis IShellItem2, dans l'ordre de la vtable, jusqu'à GetString.
        [ComImport, Guid("7e9fb0d3-919f-4307-ab2e-9b1860310c93"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItem2
        {
            [PreserveSig] int BindToHandler(IntPtr contexte, ref Guid bhid, ref Guid iid, out IntPtr ppv);
            [PreserveSig] int GetParent(out IntPtr parent);
            [PreserveSig] int GetDisplayName(uint forme, out IntPtr nom);
            [PreserveSig] int GetAttributes(uint masque, out uint attributs);
            [PreserveSig] int Compare(IntPtr autre, uint indice, out int ordre);
            [PreserveSig] int GetPropertyStore(int options, ref Guid iid, out IntPtr ppv);
            [PreserveSig] int GetPropertyStoreWithCreateObject(int options, IntPtr createur, ref Guid iid, out IntPtr ppv);
            [PreserveSig] int GetPropertyStoreForKeys(IntPtr cles, uint n, int options, ref Guid iid, out IntPtr ppv);
            [PreserveSig] int GetPropertyDescriptionList(ref CleProp cle, ref Guid iid, out IntPtr ppv);
            [PreserveSig] int Update(IntPtr contexte);
            [PreserveSig] int GetProperty(ref CleProp cle, IntPtr valeur);
            [PreserveSig] int GetCLSID(ref CleProp cle, out Guid clsid);
            [PreserveSig] int GetFileTime(ref CleProp cle, out long date);
            [PreserveSig] int GetInt32(ref CleProp cle, out int i);
            [PreserveSig] int GetString(ref CleProp cle, out IntPtr texte);
        }

        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItemImageFactory
        {
            [PreserveSig] int GetImage(Win32.SIZE taille, int options, out IntPtr image);
        }
    }
}
