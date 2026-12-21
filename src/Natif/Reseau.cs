using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace Design.Natif
{
    public enum Liaison { Aucune, Filaire, SansFil }

    // Connexion au réseau : filaire, Wi-Fi avec sa force, ou aucune. Windows et le service Wi-Fi préviennent
    // sur leurs propres fils ; « signaler » poste un message et la fenêtre relit.
    public sealed class Reseau : IDisposable
    {
        public struct Carte { public NetworkInterfaceType Type; public bool Active, Passerelle; }

        readonly Action signaler;
        readonly NetworkAddressChangedEventHandler surAdresse;
        readonly NetworkAvailabilityChangedEventHandler surDisponibilite;
        bool demarre;
        volatile bool adressesChangees = true;
        IntPtr wlan;
        RappelWlan rappelWlan;
        public Liaison Etat { get; private set; }
        public int Signal { get; private set; }   // qualité du Wi-Fi, 0 à 100 ; -1 si inconnue ou sans Wi-Fi

        public Reseau(Action signaler)
        {
            this.signaler = signaler;
            surAdresse = delegate { adressesChangees = true; this.signaler(); };
            surDisponibilite = delegate { adressesChangees = true; this.signaler(); };
            Signal = -1;
        }

        public void Demarrer()
        {
            NetworkChange.NetworkAddressChanged += surAdresse;
            NetworkChange.NetworkAvailabilityChanged += surDisponibilite;
            demarre = true;
            OuvrirWlan();
        }

        // Avis de connexion (ACM) et de qualité du signal (MSM). Rien n'est ouvert s'il n'y a pas de carte
        // Wi-Fi.
        void OuvrirWlan()
        {
            int version;
            if (WlanOpenHandle(2, IntPtr.Zero, out version, out wlan) != 0) { wlan = IntPtr.Zero; return; }
            rappelWlan = delegate { signaler(); };
            int avant, r = WlanRegisterNotification(wlan, SOURCE_ACM | SOURCE_MSM, true, rappelWlan, IntPtr.Zero, IntPtr.Zero, out avant);
            if (r != 0) Journal.Info("Réseau : avis du Wi-Fi refusés (" + r + "), force lue aux changements d'adresse");
        }

        // Qualité du signal, de 0 à 100 ; -1 sans connexion Wi-Fi.
        int LireSignal()
        {
            if (wlan == IntPtr.Zero) return -1;
            IntPtr liste;
            if (WlanEnumInterfaces(wlan, IntPtr.Zero, out liste) != 0) return -1;
            try
            {
                int n = Marshal.ReadInt32(liste);
                for (int i = 0; i < n; i++)
                {
                    IntPtr info = new IntPtr(liste.ToInt64() + 8 + i * TAILLE_INTERFACE);
                    if (Marshal.ReadInt32(info, 528) != CONNECTEE) continue;
                    Guid g = (Guid)Marshal.PtrToStructure(info, typeof(Guid));
                    int taille, type; IntPtr d;
                    if (WlanQueryInterface(wlan, ref g, CONNEXION_EN_COURS, IntPtr.Zero, out taille, out d, out type) != 0) continue;
                    try { if (taille > DECALAGE_QUALITE) return Math.Max(0, Math.Min(100, Marshal.ReadInt32(d, DECALAGE_QUALITE))); }
                    finally { WlanFreeMemory(d); }
                }
            }
            finally { WlanFreeMemory(liste); }
            return -1;
        }

        // Vrai si l'affichage doit changer. Les cartes ne sont relues qu'après un avis d'adresse, le signal à
        // chaque avis.
        public bool Relire() { return Appliquer(Lire()); }

        public struct Lu { public Liaison Etat; public int Signal; }
        Liaison derniere;   // utilisé par le fil de lecture seulement

        // Le service Wi-Fi met parfois plusieurs secondes à répondre : la barre appelle cette lecture hors du
        // fil de l'interface (LectureAPart).
        public Lu Lire()
        {
            var l = derniere;
            if (adressesChangees)
            {
                adressesChangees = false;
                var cartes = new List<Carte>();
                try
                {
                    foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
                    {
                        bool active = n.OperationalStatus == OperationalStatus.Up;
                        cartes.Add(new Carte { Type = n.NetworkInterfaceType, Active = active, Passerelle = active && APasserelle(n) });
                    }
                }
                catch (NetworkInformationException e) { Journal.Erreur("Réseau illisible : " + e.Message); }
                l = Choisir(cartes);
                derniere = l;
            }
            return new Lu { Etat = l, Signal = l == Liaison.SansFil ? LireSignal() : -1 };
        }

        // Vrai après la première lecture : avant, l'état précédent n'est pas connu.
        public bool Connu { get; private set; }

        // Sur le fil de l'interface. Vrai si l'affichage doit changer.
        public bool Appliquer(Lu lu)
        {
            bool change = lu.Etat != Etat || Barres(lu.Signal) != Barres(Signal);
            Etat = lu.Etat; Signal = lu.Signal; Connu = true;
            return change;
        }

        // La première lecture n'est pas un changement, sinon Design annoncerait « Connecté » à chaque
        // démarrage.
        public static bool Annoncer(bool connuAvant, Liaison avant, Liaison apres) { return connuAvant && avant != apres; }

        static bool APasserelle(NetworkInterface n)
        {
            foreach (var g in n.GetIPProperties().GatewayAddresses)
                if (!g.Address.Equals(IPAddress.Any) && !g.Address.Equals(IPAddress.IPv6Any)) return true;
            return false;
        }

        // Une carte compte si elle est active et a une passerelle. Le filaire l'emporte, comme dans Windows.
        public static Liaison Choisir(IEnumerable<Carte> cartes)
        {
            bool filaire = false, sansFil = false;
            foreach (var c in cartes)
            {
                if (!c.Active || !c.Passerelle) continue;
                if (c.Type == NetworkInterfaceType.Loopback || c.Type == NetworkInterfaceType.Tunnel) continue;
                if (c.Type == NetworkInterfaceType.Wireless80211) sansFil = true; else filaire = true;
            }
            return filaire ? Liaison.Filaire : sansFil ? Liaison.SansFil : Liaison.Aucune;
        }

        public static string Glyphe(Liaison l)
        {
            return l == Liaison.Filaire ? "\uE839" : l == Liaison.SansFil ? "\uE701" : "\uF384";
        }

        // Barres du Wi-Fi, de 1 à 4 ; 4 si la force est inconnue.
        public static int Barres(int signal)
        {
            if (signal < 0) return 4;
            return signal >= 75 ? 4 : signal >= 50 ? 3 : signal >= 25 ? 2 : 1;
        }

        // Partie allumée de l'icône, dessinée par-dessus l'éventail éteint.
        public static string GlypheAllume(Liaison l, int signal)
        {
            if (l != Liaison.SansFil) return Glyphe(l);
            switch (Barres(signal)) { case 1: return "\uE872"; case 2: return "\uE873"; case 3: return "\uE874"; default: return "\uE701"; }
        }

        public void Dispose()
        {
            if (wlan != IntPtr.Zero) { WlanCloseHandle(wlan, IntPtr.Zero); wlan = IntPtr.Zero; }   // ferme aussi les avis
            if (!demarre) return;
            NetworkChange.NetworkAddressChanged -= surAdresse;
            NetworkChange.NetworkAvailabilityChanged -= surDisponibilite;
            demarre = false;
        }

        // ---------- service Wi-Fi (wlanapi) ----------

        const int SOURCE_ACM = 0x8, SOURCE_MSM = 0x10, CONNEXION_EN_COURS = 7, CONNECTEE = 1;
        // WLAN_INTERFACE_INFO : identifiant (16), description (512), état. WLAN_CONNECTION_ATTRIBUTES : état,
        // mode, profil (512), SSID (4 + 32), type, BSSID (6 + 2 d'alignement), type de couche, indice,
        // qualité. La qualité est donc à 4 + 4 + 512 + 36 + 4 + 6 + 2 + 4 + 4 = 576.
        const int TAILLE_INTERFACE = 532, DECALAGE_QUALITE = 576;
        delegate void RappelWlan(IntPtr donnees, IntPtr contexte);
        [DllImport("wlanapi.dll")] static extern int WlanOpenHandle(int version, IntPtr r, out int negociee, out IntPtr h);
        [DllImport("wlanapi.dll")] static extern int WlanCloseHandle(IntPtr h, IntPtr r);
        [DllImport("wlanapi.dll")] static extern int WlanEnumInterfaces(IntPtr h, IntPtr r, out IntPtr liste);
        [DllImport("wlanapi.dll")] static extern int WlanQueryInterface(IntPtr h, ref Guid g, int operation, IntPtr r, out int taille, out IntPtr donnees, out int type);
        [DllImport("wlanapi.dll")] static extern void WlanFreeMemory(IntPtr p);
        [DllImport("wlanapi.dll")] static extern int WlanRegisterNotification(IntPtr h, int sources, bool ignorerDoubles, RappelWlan rappel, IntPtr contexte, IntPtr r, out int avant);
    }
}
