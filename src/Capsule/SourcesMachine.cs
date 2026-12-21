using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;
using Design.Interface;
using Design.Natif;

namespace Design.Capsule
{
    // Annonces de la machine : téléchargement terminé, micro coupé, écran branché, mode sombre, disposition
    // du clavier, Wi-Fi et Bluetooth, redémarrage demandé par Windows Update, antivirus en défaut,
    // installation d'applications. Les avis reçus sur d'autres fils sont notés, puis traités sur celui de
    // l'île.
    public sealed partial class SourcesIle
    {
        const int WM_DISPLAYCHANGE = 0x007E, WM_SETTINGCHANGE = 0x001A, HSHELL_LANGUAGE = 8, SM_CMONITORS = 80;
        const string CLE_REDEMARRAGE = @"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update";

        Son micro;
        bool? microMuet;
        int ecrans = -1, ecranL, ecranH;
        int? sombre;
        IntPtr clavier;
        readonly Queue<string> telechargements = new Queue<string>();
        readonly Dictionary<string, DateTime> telechargesVus = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        VeilleRegistre veilleMiseAJour;
        IntPtr inscriptionSecurite;
        RappelSecurite rappelSecurite;
        volatile bool securiteAvisee = true, miseAJourAvisee = true;
        readonly Dictionary<string, string> radios = new Dictionary<string, string>();          // type et dernier état connu
        readonly Dictionary<string, string> radiosAnnoncees = new Dictionary<string, string>();
        // À retirer avant l'arrêt : un avis livré pendant la sortie du programme le ferait planter
        // (c0020001).
        readonly List<Action> desabonnements = new List<Action>();
        readonly List<object> abonnements = new List<object>();                                // objets de Windows gardés vivants
        readonly Dictionary<string, Installation> installations = new Dictionary<string, Installation>();

        sealed class Installation { public string Nom; public double Progres; public bool Fini, MiseAJour, Erreur; }

        void DemarrerMachine()
        {
            micro = new Son(delegate { Win32.PostMessage(fenetre, MessageAvis, IntPtr.Zero, IntPtr.Zero); }, true);
            micro.Demarrer(); if (micro.Disponible) microMuet = micro.Muet;
            ecrans = Win32.GetSystemMetrics(SM_CMONITORS);
            var e = Win32.EcranPrincipal(); ecranL = e.Right - e.Left; ecranH = e.Bottom - e.Top;
            sombre = ModeSombre();
            clavier = GetKeyboardLayout(0);
            SurveillerTelechargements();
            SurveillerMiseAJour();
            SurveillerSecurite();
            ThreadPool.QueueUserWorkItem(delegate { SurveillerRadios(); SurveillerInstallations(); });
            DemarrerAppareils();
        }

        void ArreterMachine()
        {
            ArreterAppareils();
            Action[] retraits; lock (abonnements) { retraits = desabonnements.ToArray(); desabonnements.Clear(); }
            foreach (var retrait in retraits) { try { retrait(); } catch (Exception) { } }
            if (micro != null) micro.Dispose();
            if (veilleMiseAJour != null) veilleMiseAJour.Dispose();
            if (inscriptionSecurite != IntPtr.Zero) { try { WscUnRegisterChanges(inscriptionSecurite); } catch (Exception) { } }
        }

        void Poster() { Win32.PostMessage(fenetre, MessageAvis, IntPtr.Zero, IntPtr.Zero); }

        // Micro en usage : une ligne dans l'île ouverte nomme l'application et coupe le micro d'un clic. Au
        // repos, le point orange suffit.
        const string CLE_MICRO = "micro:usage";
        void MicroEnUsage()
        {
            Activite a;
            bool present = durables.TryGetValue(CLE_MICRO, out a);
            if (Micro.Count == 0) { if (present) { durables.Remove(CLE_MICRO); Signaler(); } return; }
            bool muet = micro != null && micro.Disponible && micro.Muet;
            string titre = Langue.T("Micro · ", "Microphone · ") + string.Join(", ", Micro);
            if (present && a.Titre == titre && a.Barre == muet) return;
            if (!present)
            {
                a = new Activite { Genre = Genre.Micro, Cle = CLE_MICRO, Debut = DateTime.Now, Discrete = true, Glyphe = "\uE720", Ouvrir = BasculerMicro };
                durables[CLE_MICRO] = a;
            }
            a.Titre = titre; a.Barre = muet;
            a.Detail = muet ? Langue.T("Cliquer pour rétablir le micro", "Click to unmute the microphone") : Langue.T("Cliquer pour couper le micro", "Click to mute the microphone");
            Signaler();
        }

        void BasculerMicro()
        {
            if (micro == null || !micro.Disponible) { Journal.Echouer(Langue.T("Micro introuvable", "Microphone not found"), Langue.T("Aucun micro par défaut dans Windows", "Windows has no default microphone")); return; }
            bool couper = !micro.Muet;
            if (!micro.Couper(couper)) Journal.Echouer(couper ? Langue.T("Micro non coupé", "Microphone not muted") : Langue.T("Micro non rétabli", "Microphone not unmuted"), Langue.T("Windows a refusé le changement", "Windows refused the change"));
        }

        // Messages diffusés à toutes les fenêtres : on les lit sans les consommer (rend faux).
        bool MessageMachine(int msg, IntPtr w, IntPtr l)
        {
            if (msg == WM_DISPLAYCHANGE) { Ecran((int)((long)l & 0xFFFF), (int)(((long)l >> 16) & 0xFFFF)); return false; }
            if (msg == WM_SETTINGCHANGE && l != IntPtr.Zero && Marshal.PtrToStringUni(l) == "ImmersiveColorSet") { Apparence(); return false; }
            return false;
        }

        void RelireMachine()
        {
            if (micro != null)
            {
                micro.Relire();
                if (micro.Disponible && microMuet.HasValue && micro.Muet != microMuet.Value)
                    Annoncer(new Activite { Genre = Genre.Micro, Cle = "micro", Titre = micro.Muet ? Langue.T("Micro coupé", "Microphone muted") : Langue.T("Micro rétabli", "Microphone unmuted"), Detail = micro.NomSortie ?? "", Glyphe = micro.Muet ? "" : "", Barre = micro.Muet });
                if (micro.Disponible) microMuet = micro.Muet;
            }
            MicroEnUsage();
            if (appareilsAvises) { appareilsAvises = false; Appareils(); }
            for (;;)
            {
                string chemin;
                lock (telechargements) { if (telechargements.Count == 0) break; chemin = telechargements.Dequeue(); }
                Telecharge(chemin);
            }
            if (miseAJourAvisee) { miseAJourAvisee = false; MiseAJour(); }
            if (securiteAvisee) { securiteAvisee = false; Securite(); }
            Radios();
            Installations();
        }

        // ---------- écran, apparence, clavier ----------

        void Ecran(int l, int h)
        {
            int n = Win32.GetSystemMetrics(SM_CMONITORS);
            if (n != ecrans && ecrans > 0)
                Annoncer(new Activite { Genre = Genre.Ecran, Cle = "ecran", Titre = n > ecrans ? Langue.T("Écran branché", "Display connected") : Langue.T("Écran retiré", "Display disconnected"), Detail = n + (n > 1 ? Langue.T(" écrans", " displays") : Langue.T(" écran", " display")), Glyphe = "" });
            else if ((l != ecranL || h != ecranH) && l > 0 && h > 0 && ecranL > 0)
                Annoncer(new Activite { Genre = Genre.Ecran, Cle = "ecran", Titre = Langue.T("Définition de l’écran", "Display resolution"), Detail = l + " × " + h, Glyphe = "" });
            ecrans = n; if (l > 0 && h > 0) { ecranL = l; ecranH = h; }
        }

        static int? ModeSombre()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
            {
                object v = k == null ? null : k.GetValue("AppsUseLightTheme");
                return v is int ? (int?)((int)v == 0 ? 1 : 0) : null;
            }
        }

        void Apparence()
        {
            var s = ModeSombre();
            if (s.HasValue && sombre.HasValue && s != sombre)
                Annoncer(new Activite { Genre = Genre.Apparence, Cle = "apparence", Titre = s == 1 ? Langue.T("Mode sombre", "Dark mode") : Langue.T("Mode clair", "Light mode"), Detail = Langue.T("Apparence des applications", "App appearance"), Glyphe = s == 1 ? "" : "" });
            sombre = s;
        }

        void Clavier(IntPtr hkl)
        {
            if (hkl == IntPtr.Zero || hkl == clavier) return;
            bool premiere = clavier == IntPtr.Zero;
            clavier = hkl;
            if (!premiere) Annoncer(new Activite { Genre = Genre.Clavier, Cle = "clavier", Titre = Langue.T("Clavier", "Keyboard"), Detail = NomDisposition(hkl), Glyphe = "" });
        }

        // « Français (France) » : la langue de la disposition, dans sa propre langue.
        public static string NomDisposition(IntPtr hkl)
        {
            int langue = (int)((long)hkl & 0xFFFF);
            try
            {
                string n = new CultureInfo(langue).NativeName;
                return n.Length > 0 ? char.ToUpper(n[0], CultureInfo.CurrentCulture) + n.Substring(1) : n;
            }
            catch (ArgumentException) { return Langue.T("Langue ", "Language ") + langue.ToString("X4", CultureInfo.InvariantCulture); }
        }

        // ---------- téléchargements ----------

        void SurveillerTelechargements()
        {
            string chemin = DossiersConnus.Chemin(DossiersConnus.Telechargements);
            if (chemin == null || !Directory.Exists(chemin)) return;
            try
            {
                var w = new FileSystemWatcher(chemin) { NotifyFilter = NotifyFilters.FileName, IncludeSubdirectories = false };
                FileSystemEventHandler cree = (o, e) => { lock (telechargements) telechargements.Enqueue(e.FullPath); Poster(); };
                w.Created += cree;
                w.Renamed += (o, e) => { lock (telechargements) telechargements.Enqueue(e.FullPath); Poster(); };
                w.EnableRaisingEvents = true;
                dossiers.Add(w);
            }
            catch (Exception e) { Journal.Erreur("Île : téléchargements non surveillés : " + e.Message); }
        }

        // Nom provisoire d'un fichier en cours de téléchargement.
        public static bool Provisoire(string nom)
        {
            string ext = Path.GetExtension(nom ?? "").ToLowerInvariant();
            if (ext == ".crdownload" || ext == ".part" || ext == ".partial" || ext == ".tmp" || ext == ".download" || ext == ".opdownload" || ext == ".!ut" || ext == ".aria2") return true;
            string n = Path.GetFileName(nom ?? "");
            return n.Length == 0 || n.StartsWith("~$", StringComparison.Ordinal) || n.StartsWith(".", StringComparison.Ordinal) || n.StartsWith("Unconfirmed ", StringComparison.OrdinalIgnoreCase);
        }

        void Telecharge(string chemin)
        {
            if (Provisoire(chemin) || !File.Exists(chemin)) return;
            // Un navigateur crée parfois le fichier final vide pendant qu'il écrit dans un « .part » : on
            // attend qu'il soit complet.
            foreach (var suffixe in new[] { ".part", ".crdownload", ".download" }) if (File.Exists(chemin + suffixe)) return;
            var info = new FileInfo(chemin);
            if ((info.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0 || info.Length == 0 || !Lisible(chemin)) return;
            DateTime vu;
            var maintenant = DateTime.Now;
            if (telechargesVus.TryGetValue(chemin, out vu) && maintenant - vu < TimeSpan.FromSeconds(30)) return;
            telechargesVus[chemin] = maintenant;
            var image = Applications.Vignette(chemin, ICONE);
            string dossier = Path.GetDirectoryName(chemin);
            Annoncer(new Activite
            {
                Genre = Genre.Telechargement, Cle = "telechargement", Titre = Langue.T("Téléchargé · ", "Downloaded · ") + Taille(info.Length), Detail = Path.GetFileName(chemin),
                Glyphe = "", Image = image, Etendue = true,
                Ouvrir = delegate { Applications.Lancer(chemin); },
                Afficher = delegate { Applications.MontrerDansExplorateur(chemin); },
            });
        }

        // ---------- Windows Update : redémarrage demandé ----------

        // On ne surveille que l'ajout et le retrait de la clé « RebootRequired ».
        void SurveillerMiseAJour()
        {
            veilleMiseAJour = new VeilleRegistre(RegistryHive.LocalMachine, CLE_REDEMARRAGE, false, delegate { miseAJourAvisee = true; Poster(); });
            if (!veilleMiseAJour.Active) Journal.Erreur("Île : Windows Update non suivi");
        }

        void MiseAJour()
        {
            bool requis;
            using (var k = Registry.LocalMachine.OpenSubKey(CLE_REDEMARRAGE + @"\RebootRequired")) requis = k != null && Reglages.Entier("ile.redemarrage", 1) == 1;
            bool avant = durables.ContainsKey("systeme:redemarrage");
            if (requis == avant) return;
            if (requis)
            {
                durables["systeme:redemarrage"] = new Activite { Genre = Genre.Systeme, Cle = "systeme:redemarrage", Debut = DateTime.Now, Titre = Langue.T("Redémarrage requis", "Restart required"), Detail = Langue.T("Mises à jour de Windows", "Windows updates"), Glyphe = "", Ouvrir = delegate { Applications.Lancer("ms-settings:windowsupdate"); } };
                Journal.Info("Île : Windows Update demande un redémarrage");
            }
            else durables.Remove("systeme:redemarrage");
            Signaler();
        }

        // ---------- centre de sécurité : antivirus et pare-feu ----------

        delegate uint RappelSecurite(IntPtr contexte);

        void SurveillerSecurite()
        {
            try
            {
                rappelSecurite = delegate { securiteAvisee = true; Poster(); return 0; };
                int r = WscRegisterForChanges(IntPtr.Zero, out inscriptionSecurite, rappelSecurite, IntPtr.Zero);
                if (r != 0) Journal.Erreur("Île : centre de sécurité non suivi (0x" + r.ToString("X8") + ")");
            }
            catch (Exception e) { Journal.Erreur("Île : centre de sécurité indisponible : " + e.Message); }
        }

        void Securite()
        {
            const int ANTIVIRUS = 4, PAREFEU = 1, MAUVAIS = 2;
            Etat("systeme:antivirus", Sante(ANTIVIRUS) == MAUVAIS, Langue.T("Protection antivirus désactivée", "Virus protection is off"), "windowsdefender://threat");
            Etat("systeme:parefeu", Sante(PAREFEU) == MAUVAIS, Langue.T("Pare-feu désactivé", "Firewall is off"), "windowsdefender://network");
        }

        static int Sante(int fournisseur)
        {
            int s;
            try { return WscGetSecurityProviderHealth(fournisseur, out s) == 0 ? s : -1; }
            catch (Exception) { return -1; }
        }

        void Etat(string cle, bool present, string titre, string reglage)
        {
            if (present == durables.ContainsKey(cle)) return;
            if (present)
            {
                durables[cle] = new Activite { Genre = Genre.Systeme, Cle = cle, Debut = DateTime.Now, Titre = titre, Detail = Langue.T("Sécurité Windows", "Windows Security"), Glyphe = "", Erreur = true, Ouvrir = delegate { Applications.Lancer(reglage); } };
                Annoncer(new Activite { Genre = Genre.Systeme, Cle = cle + ":alerte", Titre = titre, Detail = Langue.T("Sécurité Windows", "Windows Security"), Glyphe = "", Etendue = true, Erreur = true, Ouvrir = delegate { Applications.Lancer(reglage); } });
            }
            else { durables.Remove(cle); Journal.Info("Île : " + titre.ToLowerInvariant() + " : rétabli"); Signaler(); }
        }

        // ---------- Wi-Fi et Bluetooth ----------

        void SurveillerRadios()
        {
            try
            {
                var liste = Asynchrone.Attendre(Windows.Devices.Radios.Radio.GetRadiosAsync(), 4000);
                if (liste == null) return;
                foreach (var r in liste)
                {
                    if (r.Kind != Windows.Devices.Radios.RadioKind.WiFi && r.Kind != Windows.Devices.Radios.RadioKind.Bluetooth) continue;
                    string type = r.Kind == Windows.Devices.Radios.RadioKind.WiFi ? "Wi-Fi" : "Bluetooth";
                    lock (radios) { radios[type] = r.State.ToString(); radiosAnnoncees[type] = r.State.ToString(); }
                    Windows.Foundation.TypedEventHandler<Windows.Devices.Radios.Radio, object> h = delegate(Windows.Devices.Radios.Radio s, object o)
                    {
                        string etat; try { etat = s.State.ToString(); } catch (Exception) { return; }
                        lock (radios) radios[type] = etat;
                        Poster();
                    };
                    r.StateChanged += h;
                    var radio = r;
                    lock (abonnements) { abonnements.Add(r); desabonnements.Add(delegate { radio.StateChanged -= h; }); }
                }
            }
            catch (Exception e) { Journal.Erreur("Île : radios non suivies : " + e.Message); }
        }

        void Radios()
        {
            var nouveaux = new List<KeyValuePair<string, string>>();
            lock (radios)
                foreach (var p in radios)
                {
                    string avant;
                    if (radiosAnnoncees.TryGetValue(p.Key, out avant) && avant != p.Value) nouveaux.Add(p);
                    radiosAnnoncees[p.Key] = p.Value;
                }
            foreach (var p in nouveaux)
            {
                bool allume = p.Value == "On";
                bool wifi = p.Key == "Wi-Fi";
                Annoncer(new Activite { Genre = Genre.Radio, Cle = "radio", Titre = p.Key, Detail = allume ? Langue.T("Activé", "On") : Langue.T("Désactivé", "Off"), Glyphe = wifi ? "" : "", Barre = !allume });
            }
        }

        // ---------- installations et mises à jour d'applications ----------

        void SurveillerInstallations()
        {
            try
            {
                var c = Windows.ApplicationModel.PackageCatalog.OpenForCurrentUser();
                Windows.Foundation.TypedEventHandler<Windows.ApplicationModel.PackageCatalog, Windows.ApplicationModel.PackageInstallingEventArgs> installe = delegate(Windows.ApplicationModel.PackageCatalog s, Windows.ApplicationModel.PackageInstallingEventArgs a)
                { try { Suivre(a.Package, a.Progress, a.IsComplete, false, a.ErrorCode); } catch (Exception) { } };
                Windows.Foundation.TypedEventHandler<Windows.ApplicationModel.PackageCatalog, Windows.ApplicationModel.PackageUpdatingEventArgs> metAJour = delegate(Windows.ApplicationModel.PackageCatalog s, Windows.ApplicationModel.PackageUpdatingEventArgs a)
                { try { Suivre(a.TargetPackage ?? a.SourcePackage, a.Progress, a.IsComplete, true, a.ErrorCode); } catch (Exception) { } };
                c.PackageInstalling += installe;
                c.PackageUpdating += metAJour;
                lock (abonnements) { abonnements.Add(c); desabonnements.Add(delegate { c.PackageInstalling -= installe; c.PackageUpdating -= metAJour; }); }
            }
            catch (Exception e) { Journal.Erreur("Île : installations non suivies : " + e.Message); }
        }

        void Suivre(Windows.ApplicationModel.Package p, double progres, bool fini, bool miseAJour, Exception erreur)
        {
            if (p == null) return;
            string famille = p.Id.FamilyName, nom;
            try { nom = p.DisplayName; } catch (Exception) { nom = p.Id.Name; }
            if (string.IsNullOrEmpty(nom)) nom = p.Id.Name;
            lock (installations) installations[famille] = new Installation { Nom = nom, Progres = progres, Fini = fini, MiseAJour = miseAJour, Erreur = erreur != null };
            Poster();
        }

        void Installations()
        {
            var liste = new List<KeyValuePair<string, Installation>>();
            lock (installations) { liste.AddRange(installations); installations.Clear(); }
            foreach (var p in liste)
            {
                string cle = "installation:" + p.Key;
                var i = p.Value;
                if (i.Fini || i.Erreur)
                {
                    bool etait = durables.Remove(cle);
                    if (etait || i.Fini)
                        Annoncer(new Activite { Genre = Genre.Installation, Cle = "installation", Titre = i.Nom, Detail = i.Erreur ? Langue.T("Échec de l’installation", "Installation failed") : i.MiseAJour ? Langue.T("Mis à jour", "Updated") : Langue.T("Installé", "Installed"), Glyphe = i.Erreur ? "" : "", Part = i.Erreur ? -1 : 1, Erreur = i.Erreur });
                    continue;
                }
                Activite a;
                if (!durables.TryGetValue(cle, out a))
                {
                    a = new Activite { Genre = Genre.Installation, Cle = cle, Debut = DateTime.Now, Titre = i.Nom, Glyphe = "", Ouvrir = delegate { Applications.Lancer("ms-windows-store://downloadsandupdates"); } };
                    durables[cle] = a;
                    Journal.Info("Île : " + (i.MiseAJour ? "mise à jour" : "installation") + " de « " + i.Nom + " »");
                }
                a.Part = (float)Math.Max(0, Math.Min(1, i.Progres / 100));
                a.Detail = (i.MiseAJour ? Langue.T("Mise à jour", "Updating") : Langue.T("Installation", "Installing")) + " · " + Activites.Pourcent(a.Part);
                Signaler();
            }
        }

        [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(int fil);
        [DllImport("wscapi.dll")] static extern int WscRegisterForChanges(IntPtr reserve, out IntPtr inscription, RappelSecurite rappel, IntPtr contexte);
        [DllImport("wscapi.dll")] static extern int WscUnRegisterChanges(IntPtr inscription);
        [DllImport("wscapi.dll")] static extern int WscGetSecurityProviderHealth(int fournisseurs, out int sante);
    }
}
