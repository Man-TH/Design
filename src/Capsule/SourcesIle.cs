using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Design.Interface;
using Design.Natif;

namespace Design.Capsule
{
    // Tout ce que Windows annonce à l'île, sauf la lecture : progressions, demandes d'attention, micro,
    // volume, disques, captures, presse-papiers. Les avis arrivent par messages ou par surveillance de
    // dossiers, et sont traités sur le fil de l'île par Message().
    public sealed partial class SourcesIle : IDisposable
    {
        static readonly int MessageAvis = Win32.RegisterWindowMessage("Design.Ile.Avis");
        const int WM_DEVICECHANGE = 0x0219, WM_CLIPBOARDUPDATE = 0x031D, DBT_DEVICEARRIVAL = 0x8000, DBT_DEVICEREMOVECOMPLETE = 0x8004;
        const int WM_POWERBROADCAST = 0x0218, PBT_POWERSETTINGCHANGE = 0x8013;
        static Guid SOURCE_ALIMENTATION = new Guid("5d3e9a59-e9d5-4b00-a6bd-ff34ff516548"), RESTE_BATTERIE = new Guid("a7ad8041-b45a-4cae-87a3-eecbb468a9e1");
        const int DBT_DEVTYP_VOLUME = 2, DBTF_NET = 2;
        const long HSHELL_FLASH = 0x8006, HSHELL_WINDOWACTIVATED = 4, HSHELL_RUDEAPPACTIVATED = 0x8004, HSHELL_WINDOWDESTROYED = 2;
        const int ICONE = 64, VIGNETTE = 160;

        readonly IntPtr fenetre;
        readonly Son son;
        readonly Confidentialite confidentialite;
        readonly Notifications notifications;
        readonly Capacites capacites;
        readonly List<FileSystemWatcher> dossiers = new List<FileSystemWatcher>();
        readonly Queue<string> captures = new Queue<string>();
        readonly Dictionary<string, Activite> durables = new Dictionary<string, Activite>();
        readonly List<Activite> recents = new List<Activite>();   // en mémoire seulement, car le contenu peut être privé
        readonly Dictionary<string, ImagePixels> icones = new Dictionary<string, ImagePixels>();
        readonly Dictionary<IntPtr, float> dernieresParts = new Dictionary<IntPtr, float>();
        int messageShell;
        float niveau = -1; bool muet; int sorties;
        bool copieActive;
        int source = -1, reste = -1;            // -1 avant le premier avis, qui donne l'état du moment sans l'annoncer
        IntPtr avisSource, avisReste;

        public BoutonsTaches Boutons;          // progression des applications, reçue par la barre
        public Activite Alerte { get; private set; }
        public event Action Change;
        public event Action<NotificationRecue> Recue;   // appelé pour toute notification lue, bannière montrée ou non
        public bool NotificationsAnnoncees { get { return notifications.Annoncees; } }

        // Réglages changés à chaud, depuis le menu de la barre.
        public void AnnoncerNotifications(bool oui)
        {
            Reglages.Ecrire("ile.notifications", oui ? 1 : 0);
            Journal.Info("Île : notifications " + (oui ? "annoncées" : "laissées à Windows"));
            if (!oui) { notifications.Dispose(); return; }
            notifications.Demarrer();
            if (!notifications.Autorisees) Journal.Echouer(Langue.T("Windows bloque la lecture des notifications", "Windows blocks access to notifications"), Langue.T("Paramètres > Confidentialité > Notifications", "Settings > Privacy > Notifications"));
        }

        public bool CopieAnnoncee
        {
            get { return copieActive; }
            set
            {
                if (value == copieActive) return;
                Reglages.Ecrire("ile.copie", value ? 1 : 0);
                Journal.Info("Île : texte copié " + (value ? "annoncé" : "non annoncé"));
                if (value) EcouterCopie(); else { copieActive = false; RemoveClipboardFormatListener(fenetre); }
            }
        }

        void EcouterCopie()
        {
            copieActive = AddClipboardFormatListener(fenetre);
            if (!copieActive) Journal.Erreur("Île : presse-papiers non écouté (" + Marshal.GetLastWin32Error() + ")");
        }

        public SourcesIle(IntPtr fenetre)
        {
            this.fenetre = fenetre;
            Action poster = delegate { Win32.PostMessage(fenetre, MessageAvis, IntPtr.Zero, IntPtr.Zero); };
            son = new Son(poster);
            confidentialite = new Confidentialite(poster);
            notifications = new Notifications(poster);
            capacites = new Capacites(poster);
        }

        public IEnumerable<Activite> Durables { get { return durables.Values; } }
        public List<Activite> Recents { get { return recents; } }

        // Oublie une activité récente, ou toutes.
        public bool Oublier(Activite a) { if (!recents.Remove(a)) return false; Journal.Info("Île : récente oubliée (" + Nom(a.Genre) + ")"); Signaler(); return true; }
        public void OublierTout() { if (recents.Count == 0) return; recents.Clear(); Journal.Info("Île : activités récentes oubliées"); Signaler(); }
        public List<string> Micro { get { return confidentialite.Micro; } }
        public List<string> Camera { get { return capacites.Camera; } }

        public void Demarrer()
        {
            son.Demarrer(); niveau = son.Niveau; muet = son.Muet; sorties = son.ChangementsDeSortie;
            confidentialite.Demarrer(); confidentialite.Relire();
            capacites.Demarrer(); capacites.Relire();
            if (Reglages.Entier("ile.copie", 1) == 1) EcouterCopie();
            messageShell = Win32.RegisterWindowMessage("SHELLHOOK");
            Win32.RegisterShellHookWindow(fenetre);
            Surveiller(new Guid("b7bede81-df94-4682-a7d8-57a52620b86f"));   // Images\Captures d'écran
            Surveiller(new Guid("EDC0FE71-98D8-4F4A-B920-C8DC133CB165"));   // Vidéos\Captures (enregistrements)
            if (Boutons != null) Boutons.Change += Progressions;
            if (Reglages.Entier("ile.notifications", 1) == 1) notifications.Demarrer();
            avisSource = RegisterPowerSettingNotification(fenetre, ref SOURCE_ALIMENTATION, 0);
            avisReste = RegisterPowerSettingNotification(fenetre, ref RESTE_BATTERIE, 0);
            DemarrerMachine();
        }

        void Surveiller(Guid dossierConnu)
        {
            string chemin = DossiersConnus.Chemin(dossierConnu);
            if (chemin == null || !Directory.Exists(chemin)) return;
            try
            {
                var w = new FileSystemWatcher(chemin) { NotifyFilter = NotifyFilters.FileName, IncludeSubdirectories = false };
                w.Created += (o, e) => { lock (captures) captures.Enqueue(e.FullPath); Win32.PostMessage(fenetre, MessageAvis, IntPtr.Zero, IntPtr.Zero); };
                w.Renamed += (o, e) => { lock (captures) captures.Enqueue(e.FullPath); Win32.PostMessage(fenetre, MessageAvis, IntPtr.Zero, IntPtr.Zero); };
                w.EnableRaisingEvents = true;
                dossiers.Add(w);
            }
            catch (Exception e) { Journal.Erreur("Île : dossier non surveillé (" + chemin + ") : " + e.Message); }
        }

        // Messages de la fenêtre de l'île ; vrai si le message était pour ces sources.
        public bool Message(int msg, IntPtr w, IntPtr l)
        {
            if (msg == MessageAvis) { Relire(); return true; }
            if (msg == WM_CLIPBOARDUPDATE) { Copie(); return true; }
            if (msg == WM_DEVICECHANGE) { Disques((int)(long)w, l); return false; }
            if (msg == WM_POWERBROADCAST && (long)w == PBT_POWERSETTINGCHANGE && l != IntPtr.Zero) { Alimentation(l); return true; }
            if (msg == WM_POWERBROADCAST && (long)w == PBT_APMRESUMEAUTOMATIC) { SuiviAppareils.Commun.Signaler(); return false; }
            if (messageShell != 0 && msg == messageShell) { Shell((long)w, l); return true; }
            return MessageMachine(msg, w, l);
        }

        void Annoncer(Activite a)
        {
            a.Debut = DateTime.Now;
            a.Fin = a.Debut + Activites.Duree(a.Genre);
            Alerte = a;
            Activites.Retenir(recents, a);
            // Le journal ne garde ni le texte d'une notification, ni ce qui a été copié.
            bool prive = a.Genre == Genre.Notification || a.Genre == Genre.Copie;
            Journal.Info("Île : " + Nom(a.Genre) + (prive ? (a.Genre == Genre.Notification ? " de " + a.Source : "") : (a.Titre.Length > 0 ? " « " + a.Titre + " »" : "") + (a.Detail.Length > 0 ? " (" + a.Detail + ")" : "")));
            Signaler();
        }

        void Signaler() { if (Change != null) Change(); }

        // Refus de Windows (Journal.Echouer) : bannière orange.
        public void Echec(string titre, string detail)
        {
            Annoncer(new Activite { Genre = Genre.Systeme, Cle = "echec", Titre = titre, Detail = detail ?? "", Glyphe = "\uE7BA", Etendue = true });
        }

        public static string Nom(Genre g)
        {
            switch (g)
            {
                case Genre.Lecture: return "lecture";
                case Genre.Progression: return "progression";
                case Genre.Attention: return "attention";
                case Genre.Volume: return "volume";
                case Genre.Sortie: return "sortie audio";
                case Genre.Disque: return "disque";
                case Genre.Capture: return "capture";
                case Genre.Notification: return "notification";
                case Genre.Alimentation: return "alimentation";
                case Genre.Reseau: return "réseau";
                case Genre.Telechargement: return "téléchargement";
                case Genre.Micro: return "micro";
                case Genre.Ecran: return "écran";
                case Genre.Apparence: return "apparence";
                case Genre.Clavier: return "clavier";
                case Genre.Radio: return "radio";
                case Genre.Systeme: return "système";
                case Genre.Installation: return "installation";
                case Genre.Appareil: return "appareil";
                default: return "copie";
            }
        }

        // ---------- son, micro, captures : avis d'autres fils ----------

        void Relire()
        {
            bool change = confidentialite.Relire();
            if (change) Journal.Info("Île : micro " + (Micro.Count > 0 ? "en usage par " + string.Join(", ", Micro) : "libre"));
            if (capacites.Relire())
            {
                change = true;
                Journal.Info("Île : caméra " + (Camera.Count > 0 ? "en usage par " + string.Join(", ", Camera) : "libre"));
            }
            son.Relire();
            if (son.ChangementsDeSortie != sorties)
            {
                sorties = son.ChangementsDeSortie;
                string n = son.NomSortie ?? Langue.T("Sortie audio", "Audio output");
                bool casque = n.IndexOf("casque", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("head", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("ecouteur", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("écouteur", StringComparison.OrdinalIgnoreCase) >= 0;
                Annoncer(new Activite { Genre = Genre.Sortie, Cle = "sortie", Titre = Langue.T("Sortie audio", "Audio output"), Detail = n, Glyphe = casque ? "\uE7F6" : "\uE7F5", Etendue = true });
                niveau = son.Niveau; muet = son.Muet;
            }
            else if (son.Disponible && (Math.Abs(son.Niveau - niveau) > .004f || son.Muet != muet))
            {
                bool premiere = niveau < 0;
                niveau = son.Niveau; muet = son.Muet;
                if (!premiere)
                    Annoncer(new Activite { Genre = Genre.Volume, Cle = "volume", Titre = muet ? Langue.T("Son coupé", "Muted") : "Volume", Part = muet ? 0 : niveau, Glyphe = Son.Glyphe(true, niveau, muet) });
            }
            foreach (var n in notifications.Prendre()) { if (Recue != null) Recue(n); Notifier(n); }
            for (;;)
            {
                string chemin;
                lock (captures) { if (captures.Count == 0) break; chemin = captures.Dequeue(); }
                Capture(chemin);
            }
            RelireMachine();
            if (change) Signaler();
        }

        void Capture(string chemin)
        {
            string ext = Path.GetExtension(chemin).ToLowerInvariant();
            bool video = ext == ".mp4" || ext == ".mkv" || ext == ".mov";
            if (!video && ext != ".png" && ext != ".jpg" && ext != ".jpeg") return;
            if (!Lisible(chemin)) return;
            var vignette = Applications.Vignette(chemin, VIGNETTE);
            if (vignette != null)
            {
                float vl, vh;
                FormesCapsule.TailleVignette(vignette.Largeur, vignette.Hauteur, out vl, out vh);
                vignette = vignette.Arrondie(Theme.CapsuleVignetteRayon * vignette.Hauteur / vh);
            }
            var a = new Activite
            {
                Genre = Genre.Capture, Cle = "capture", Titre = video ? Langue.T("Enregistrement d’écran", "Screen recording") : Langue.T("Capture d’écran", "Screenshot"), Detail = Path.GetFileName(chemin),
                Glyphe = video ? "\uE714" : "\uE722", Etendue = true, ImageLarge = true,
                Image = vignette,
                Ouvrir = delegate { Applications.Lancer(chemin); },
            };
            Annoncer(a);
        }

        // Le fichier est complet quand il s'ouvre sans partage d'écriture : l'outil de capture l'a refermé.
        static bool Lisible(string chemin)
        {
            for (int i = 0; i < 10; i++)
            {
                try { using (File.Open(chemin, FileMode.Open, FileAccess.Read, FileShare.Read)) return true; }
                catch (IOException) { System.Threading.Thread.Sleep(60); }
                catch (UnauthorizedAccessException) { return false; }
            }
            return false;
        }

        // ---------- alimentation et réseau ----------

        // Passage sur batterie, retour du secteur, batterie à 20 % puis 10 %. Un onduleur compte comme une
        // batterie. Windows envoie l'état du moment à l'inscription : on n'annonce que les changements.
        void Alimentation(IntPtr l)
        {
            var g = (Guid)Marshal.PtrToStructure(l, typeof(Guid));
            int v = Marshal.ReadInt32(l, 20);
            if (g == SOURCE_ALIMENTATION)
            {
                int avant = source; source = v;
                if (avant < 0 || avant == v) return;
                string charge = reste >= 0 ? reste + Langue.PourCent : "";
                if (v == 0) Annoncer(new Activite { Genre = Genre.Alimentation, Cle = "alimentation", Titre = Langue.T("Secteur rétabli", "Power restored"), Detail = charge, Glyphe = "\uE83E", Etendue = false });
                else Annoncer(new Activite { Genre = Genre.Alimentation, Cle = "alimentation", Titre = v == 2 ? Langue.T("Sur onduleur", "On UPS power") : Langue.T("Sur batterie", "On battery"), Detail = charge.Length > 0 ? charge + Langue.T(" restants", " left") : "", Glyphe = "\uE850", Etendue = true });
            }
            else if (g == RESTE_BATTERIE)
            {
                int avant = reste; reste = v;
                if (avant < 0 || source == 0) return;
                foreach (int seuil in new[] { 20, 10 })
                    if (avant > seuil && v <= seuil)
                        Annoncer(new Activite { Genre = Genre.Alimentation, Cle = "alimentation", Titre = Langue.T("Batterie faible", "Low battery"), Detail = v + Langue.PourCent + Langue.T(" restants", " left"), Glyphe = "\uE850", Etendue = true });
            }
        }

        // Réseau perdu, ou retrouvé après une coupure.
        public void Reseau(Liaison avant, Liaison apres)
        {
            if (apres == Liaison.Aucune)
                Annoncer(new Activite { Genre = Genre.Reseau, Cle = "reseau", Titre = Langue.T("Hors ligne", "Offline"), Detail = Langue.T("Aucune connexion", "No connection"), Glyphe = Natif.Reseau.Glyphe(Liaison.Aucune) });
            else if (avant == Liaison.Aucune)
                Annoncer(new Activite { Genre = Genre.Reseau, Cle = "reseau", Titre = Langue.T("Connecté", "Connected"), Detail = apres == Liaison.SansFil ? "Wi-Fi" : "Ethernet", Glyphe = Natif.Reseau.Glyphe(apres) });
        }

        // ---------- notifications des applications ----------

        // Pas de bannière si l'utilisateur a coupé les notifications de l'application, ou si Windows n'en
        // montre pas en ce moment. La notification reste dans le centre de Windows.
        void Notifier(NotificationRecue n)
        {
            if (!Notifications.Permises(n.Identifiant) || !Notifications.BannieresDuSysteme())
            {
                Journal.Info("Île : notification de " + n.Application + " gardée sans bannière (réglage de Windows)");
                return;
            }
            string id = n.Identifiant;
            Annoncer(new Activite
            {
                Genre = Genre.Notification, Cle = "notification", Source = n.Application,
                Titre = n.Titre, Detail = n.Texte.Length > 0 ? n.Texte : (n.Titre == n.Application ? "" : n.Application),
                Image = Icone(id), Glyphe = "\uEA8F", Etendue = true, SansBouton = true,
                Ouvrir = id == null ? (Action)null : delegate { Fenetres.MontrerOuLancer(id); },
            });
        }

        // ---------- presse-papiers ----------

        string derniereCopie;
        DateTime derniereCopieA;

        void Copie()
        {
            int pid;
            Win32.GetWindowThreadProcessId(GetClipboardOwner(), out pid);
            if (pid == System.Diagnostics.Process.GetCurrentProcess().Id) return;
            string apercu = PressePapiers.Apercu();
            if (apercu == null) return;   // contenu protégé ou vide
            // Une copie donne souvent deux avis (vidage, puis dépôt) : le même aperçu dans la seconde ne
            // compte qu'une fois.
            var maintenant = DateTime.Now;
            if (apercu == derniereCopie && maintenant - derniereCopieA < TimeSpan.FromSeconds(1)) return;
            derniereCopie = apercu; derniereCopieA = maintenant;
            Annoncer(new Activite { Genre = Genre.Copie, Cle = "copie", Titre = Langue.T("Copié", "Copied"), Detail = apercu, Glyphe = "\uE8C8" });
        }

        // ---------- disques ----------

        void Disques(int evenement, IntPtr l)
        {
            if ((evenement != DBT_DEVICEARRIVAL && evenement != DBT_DEVICEREMOVECOMPLETE) || l == IntPtr.Zero) return;
            if (Marshal.ReadInt32(l, 4) == DBT_DEVTYP_DEVICEINTERFACE) { InterfaceAppareil(l); return; }
            if (Marshal.ReadInt32(l, 4) != DBT_DEVTYP_VOLUME) return;
            int masque = Marshal.ReadInt32(l, 12), drapeaux = Marshal.ReadInt16(l, 16);
            if ((drapeaux & DBTF_NET) != 0) return;
            for (int i = 0; i < 26; i++)
            {
                if ((masque & (1 << i)) == 0) continue;
                string lettre = (char)('A' + i) + ":";
                if (evenement == DBT_DEVICEREMOVECOMPLETE)
                {
                    Annoncer(new Activite { Genre = Genre.Disque, Cle = "disque", Titre = Langue.T("Disque retiré", "Drive removed"), Detail = lettre, Glyphe = "\uE88E" });
                    continue;
                }
                string titre = Langue.T("Disque amovible", "Removable drive"), detail = lettre;
                try
                {
                    var d = new DriveInfo(lettre);
                    if (d.IsReady)
                    {
                        if (!string.IsNullOrEmpty(d.VolumeLabel)) titre = d.VolumeLabel;
                        detail = lettre + " · " + Taille(d.TotalSize);
                    }
                }
                catch (IOException) { }
                string racine = lettre + "\\";
                Annoncer(new Activite { Genre = Genre.Disque, Cle = "disque", Titre = titre, Detail = detail, Glyphe = "\uE88E", Etendue = true, Ouvrir = delegate { Applications.Lancer(racine); } });
            }
        }

        // Taille en unités décimales, une décimale sous 10 : « 1,8 Ko », « 25 Mo ». L'unité change dès que
        // l'arrondi atteindrait 1000.
        public static string Taille(long octets)
        {
            if (octets < 1000) return octets + (octets > 1 ? Langue.T(" octets", " bytes") : Langue.T(" octet", " byte"));
            string[] unites = { Langue.T("Ko", "KB"), Langue.T("Mo", "MB"), Langue.T("Go", "GB"), Langue.T("To", "TB") };
            double v = octets / 1000.0; int u = 0;
            while (u < unites.Length - 1 && Math.Round(v, v >= 10 ? 0 : 1) >= 1000) { v /= 1000; u++; }
            return v.ToString(Math.Round(v, 1) >= 10 ? "0" : "0.0", Langue.Culture) + " " + unites[u];
        }

        // ---------- progression des applications ----------

        void Progressions()
        {
            var vues = new HashSet<string>();
            bool change = false;
            foreach (var p in Boutons.Etats)
            {
                var b = p.Value;
                if (b.Etat == BoutonsTaches.SANS || !Win32.IsWindow(p.Key)) continue;
                string cle = "progression:" + p.Key.ToInt64();
                vues.Add(cle);
                Activite a;
                if (!durables.TryGetValue(cle, out a))
                {
                    string id = IdDeFenetre(p.Key);
                    IntPtr h = p.Key;
                    a = new Activite { Genre = Genre.Progression, Cle = cle, Debut = DateTime.Now, Des = DateTime.Now + Activites.ProgressionInstallee, Titre = id == null ? "Application" : Applications.Nom(id), Image = Icone(id), Glyphe = "\uE896", Ouvrir = delegate { Fenetres.Montrer(new List<FenetreApp> { new FenetreApp { Hwnd = h } }); } };
                    durables[cle] = a;
                    Journal.Info("Île : progression de « " + a.Titre + " »");
                    change = true;
                }
                float part = b.Etat == BoutonsTaches.INDETERMINEE ? -1 : b.Valeur / (float)BoutonsTaches.PLEIN;
                string detail = Win32.Titre(p.Key);
                if (Math.Abs(part - a.Part) > .001f || a.Detail != detail || a.Erreur != (b.Etat == BoutonsTaches.ERREUR) || a.Pause != (b.Etat == BoutonsTaches.PAUSE)) change = true;
                a.Part = part; a.Detail = detail; a.Erreur = b.Etat == BoutonsTaches.ERREUR; a.Pause = b.Etat == BoutonsTaches.PAUSE;
                dernieresParts[p.Key] = part;
            }
            foreach (var cle in new List<string>(durables.Keys))
            {
                if (!cle.StartsWith("progression:") || vues.Contains(cle)) continue;
                var a = durables[cle];
                durables.Remove(cle);
                change = true;
                // Une progression retirée tout près de la fin est considérée comme terminée. Jamais montrée,
                // elle s'efface sans rien dire.
                if (a.Part >= .95f && !a.Erreur && a.Des <= DateTime.Now)
                    Annoncer(new Activite { Genre = Genre.Progression, Cle = "fini", Titre = a.Titre, Detail = Langue.T("Terminé", "Done"), Image = a.Image, Glyphe = "\uE73E", Part = 1, Ouvrir = a.Ouvrir });
            }
            if (change) Signaler();
        }

        string IdDeFenetre(IntPtr h)
        {
            string id = Applications.IdentifiantDeFenetre(h);
            if (id != null) return id;
            int pid; Win32.GetWindowThreadProcessId(h, out pid);
            string exe = Win32.CheminProcessus(pid);
            return Applications.IdentifiantDeProcessus(pid, exe) ?? exe;
        }

        ImagePixels Icone(string id)
        {
            if (id == null) return null;
            ImagePixels i;
            if (!icones.TryGetValue(id, out i)) { i = Applications.Icone(id, ICONE); icones[id] = i; }
            return i;
        }

        // ---------- attention ----------

        void Shell(long code, IntPtr h)
        {
            if (code == HSHELL_LANGUAGE) { Clavier(h); return; }
            string cle = "attention:" + h.ToInt64();
            if (code == HSHELL_FLASH)
            {
                // Seule une fenêtre de la barre des tâches peut demander l'attention. Une fenêtre cachée qui
                // clignote (celle de WSLg, msrdc.exe) n'a rien à montrer.
                if (h == Win32.GetForegroundWindow() || durables.ContainsKey(cle) || !Fenetres.DeLaBarre(h)) return;
                string id = IdDeFenetre(h);
                IntPtr f = h;
                var a = new Activite { Genre = Genre.Attention, Cle = cle, Debut = DateTime.Now, Titre = id == null ? "Application" : Applications.Nom(id), Detail = Win32.Titre(h), Image = Icone(id), Glyphe = "\uEA8F", Ouvrir = delegate { Fenetres.Montrer(new List<FenetreApp> { new FenetreApp { Hwnd = f } }); } };
                durables[cle] = a;
                Journal.Info("Île : « " + a.Titre + " » demande l'attention");
                Signaler();
            }
            else if ((code == HSHELL_WINDOWACTIVATED || code == HSHELL_RUDEAPPACTIVATED || code == HSHELL_WINDOWDESTROYED) && durables.Remove(cle)) Signaler();
        }

        // Retire l'alerte affichée.
        public void Effacer() { if (Alerte != null) { Alerte = null; Signaler(); } }

        public void Dispose()
        {
            foreach (var w in dossiers) w.Dispose();
            dossiers.Clear();
            if (copieActive) RemoveClipboardFormatListener(fenetre);
            Win32.DeregisterShellHookWindow(fenetre);
            son.Dispose();
            confidentialite.Dispose();
            notifications.Dispose();
            capacites.Dispose();
            ArreterMachine();
            if (avisSource != IntPtr.Zero) UnregisterPowerSettingNotification(avisSource);
            if (avisReste != IntPtr.Zero) UnregisterPowerSettingNotification(avisReste);
        }

        [DllImport("user32.dll", SetLastError = true)] static extern bool AddClipboardFormatListener(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr RegisterPowerSettingNotification(IntPtr h, ref Guid g, int drapeaux);
        [DllImport("user32.dll")] static extern bool UnregisterPowerSettingNotification(IntPtr avis);
        [DllImport("user32.dll")] static extern bool RemoveClipboardFormatListener(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetClipboardOwner();
    }
}
