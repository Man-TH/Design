using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;
using Windows.Foundation;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace Design.Natif
{
    public sealed class NotificationRecue
    {
        public uint Id;
        public string Application = "", Identifiant;   // nom affiché, identifiant d'application (AUMID)
        public string Titre = "", Texte = "";
        public DateTime Quand;
    }

    // Notifications des applications, lues avec UserNotificationListener si l'utilisateur l'autorise dans les
    // Paramètres. Windows refuse NotificationChanged aux programmes non empaquetés (0x80070490). On relit
    // donc la liste quand le Shell publie ses compteurs de notifications, environ 0,3 s après chaque arrivée.
    // Seuls les numéros jamais vus sont annoncés.
    public sealed class Notifications : IDisposable
    {
        const int CALME_MS = 120;   // une rafale d'avis donne une seule relecture
        // Compteurs publiés par le Shell (états WNF de la famille « SHEL ») : total du centre de
        // notifications, et arrivées depuis sa dernière ouverture. Un seul suffirait ; les deux se secourent.
        public static readonly ulong[] AvisDuShell = { 0x0D83063EA3B8D035UL, 0x0D83063EA3BC1035UL };
        readonly Action signaler;
        readonly Queue<NotificationRecue> recues = new Queue<NotificationRecue>();
        readonly object verrou = new object();
        readonly List<IntPtr> abonnements = new List<IntPtr>();
        RappelAvis rappel;
        Timer calme;
        bool actif;
        uint dernier;
        bool pret;

        public Notifications(Action signaler) { this.signaler = signaler; }

        // Vrai si l'utilisateur autorise la lecture des notifications.
        public bool Autorisees { get; private set; }

        // Vrai si tout est en place pour recevoir chaque nouvelle notification.
        public bool Annoncees { get { return actif && abonnements.Count > 0; } }

        public void Demarrer()
        {
            if (actif) return;
            try
            {
                Autorisees = UserNotificationListener.Current.GetAccessStatus() == UserNotificationListenerAccessStatus.Allowed;
                if (!Autorisees) { Journal.Info("Île : notifications non autorisées par Windows (Paramètres > Confidentialité > Notifications)"); return; }
                actif = true;
                calme = new Timer(delegate { Relire(); }, null, Timeout.Infinite, Timeout.Infinite);
                // Appelé sur un fil de Windows : on réarme la minuterie, la lecture se fait sur le pool.
                rappel = delegate { Timer c = calme; if (c != null) c.Change(CALME_MS, Timeout.Infinite); return 0; };
                foreach (ulong nom in AvisDuShell)
                {
                    // On s'abonne à partir de l'état présent, pour ne pas être rappelé pour une valeur déjà
                    // là.
                    ulong k = nom; uint tampon, taille = 0;
                    NtQueryWnfStateData(ref k, IntPtr.Zero, IntPtr.Zero, out tampon, IntPtr.Zero, ref taille);
                    IntPtr abonnement;
                    int statut = RtlSubscribeWnfStateChangeNotification(out abonnement, nom, tampon, rappel, IntPtr.Zero, IntPtr.Zero, 0, 0);
                    if (statut == 0) abonnements.Add(abonnement);
                    else Journal.Erreur("Île : avis " + nom.ToString("X16") + " du Shell refusé (statut 0x" + statut.ToString("X8") + ")");
                }
                if (abonnements.Count == 0) Journal.Erreur("Île : aucun avis du Shell : les nouvelles notifications ne seront pas annoncées");
                // Les notifications déjà présentes au démarrage ne sont pas annoncées : on note seulement
                // leur plus grand numéro.
                ThreadPool.QueueUserWorkItem(delegate { Relire(); });
            }
            catch (Exception e) { Journal.Erreur("Île : écouteur de notifications indisponible : " + e.Message); }
        }

        // Notifications reçues depuis le dernier appel. Sur le fil de l'interface.
        public List<NotificationRecue> Prendre()
        {
            lock (verrou) { var l = new List<NotificationRecue>(recues); recues.Clear(); return l; }
        }

        void Relire()
        {
            if (!actif) return;
            // L'écouteur doit être créé sur le fil qui lit : pris sur celui de l'interface, il échoue
            // ailleurs (RPC_E_WRONG_THREAD).
            IReadOnlyList<UserNotification> liste;
            try { liste = Attendre(UserNotificationListener.Current.GetNotificationsAsync(NotificationKinds.Toast)); }
            catch (Exception e) { Journal.Erreur("Île : notifications illisibles : " + e.Message); return; }
            if (liste == null) return;
            var nouvelles = new List<NotificationRecue>();
            lock (verrou)
            {
                if (!actif) return;   // arrêtées pendant la lecture
                uint max = dernier;
                foreach (var n in liste)
                {
                    if (n.Id > max) max = n.Id;
                    if (!pret || n.Id <= dernier) continue;
                    var r = Lire(n);
                    if (r != null) nouvelles.Add(r);
                }
                dernier = max;
                bool premiere = !pret;
                pret = true;
                if (premiere) return;
                nouvelles.Sort((a, b) => a.Id.CompareTo(b.Id));
                foreach (var r in nouvelles) recues.Enqueue(r);
            }
            if (nouvelles.Count > 0) signaler();
        }

        static NotificationRecue Lire(UserNotification n)
        {
            var r = new NotificationRecue { Id = n.Id, Quand = n.CreationTime.LocalDateTime };
            try
            {
                r.Identifiant = n.AppInfo.AppUserModelId;
                r.Application = n.AppInfo.DisplayInfo.DisplayName ?? "";
            }
            catch (Exception) { }
            try
            {
                var b = n.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric);
                if (b != null)
                {
                    var textes = new List<string>();
                    foreach (var t in b.GetTextElements()) if (!string.IsNullOrEmpty(t.Text)) textes.Add(t.Text.Trim());
                    if (textes.Count > 0) r.Titre = textes[0];
                    if (textes.Count > 1) r.Texte = string.Join(" · ", textes.GetRange(1, textes.Count - 1));
                }
            }
            catch (Exception) { }
            if (r.Titre.Length == 0) r.Titre = r.Application;
            return r;
        }

        // Vrai si les notifications de cette application sont permises. Le réglage « Afficher les bannières »
        // ne compte pas : il ne concerne que les bannières de Windows, que l'île remplace.
        public static bool Permises(string identifiant)
        {
            if (string.IsNullOrEmpty(identifiant)) return true;
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings\" + identifiant))
                {
                    if (k == null) return true;
                    object a = k.GetValue("Enabled");
                    return !(a is int && (int)a == 0);
                }
            }
            catch (Exception) { return true; }
        }

        // Vrai si Windows afficherait une bannière maintenant (ni présentation, ni plein écran, ni heures
        // calmes).
        public static bool BannieresDuSysteme()
        {
            int etat;
            return SHQueryUserNotificationState(out etat) != 0 || etat == QUNS_ACCEPTS_NOTIFICATIONS || etat == QUNS_APP;
        }

        static T Attendre<T>(IAsyncOperation<T> op) { return Asynchrone.Attendre(op, 5000); }

        // Peut reprendre avec Demarrer(), sans annoncer ce qui est arrivé entre-temps.
        public void Dispose()
        {
            lock (verrou) { actif = false; pret = false; recues.Clear(); }
            foreach (var a in abonnements) RtlUnsubscribeWnfStateChangeNotification(a);
            abonnements.Clear();
            Timer c = calme; calme = null;
            if (c != null) c.Dispose();
        }

        const int QUNS_ACCEPTS_NOTIFICATIONS = 5, QUNS_APP = 7;
        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int etat);

        // Abonnement à un état WNF (ntdll).
        delegate int RappelAvis(ulong nom, uint tampon, IntPtr type, IntPtr contexte, IntPtr donnees, uint taille);
        [DllImport("ntdll.dll")] static extern int RtlSubscribeWnfStateChangeNotification(out IntPtr abonnement, ulong nom, uint tampon, RappelAvis rappel, IntPtr contexte, IntPtr type, uint groupe, uint reserve);
        [DllImport("ntdll.dll")] static extern int RtlUnsubscribeWnfStateChangeNotification(IntPtr abonnement);
        [DllImport("ntdll.dll")] static extern int NtQueryWnfStateData(ref ulong nom, IntPtr type, IntPtr portee, out uint tampon, IntPtr donnees, ref uint taille);
    }
}
