using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Design.Natif;

namespace Design.Capsule
{
    // Annonces des appareils : connexion, retrait, batterie faible (20, 10 puis 5 %), mise en charge, charge
    // terminée. Le relevé vient de SuiviAppareils, à qui l'île transmet les avis de Windows.
    public sealed partial class SourcesIle
    {
        const int DBT_DEVTYP_DEVICEINTERFACE = 5, DEVICE_NOTIFY_ALL_INTERFACE_CLASSES = 4, PBT_APMRESUMEAUTOMATIC = 0x12;
        public static readonly TimeSpan RepitConnexion = TimeSpan.FromMinutes(30);   // une connexion annoncée, pas ses rebonds
        public static readonly int[] SeuilsBatterie = { 20, 10, 5 };

        // Interfaces qui déclenchent une relecture : clavier, souris, HID, manette Xbox, audio, Bluetooth
        // basse énergie.
        static readonly Guid[] InterfacesSuivies =
        {
            new Guid("884b96c3-56ef-11d1-bc8c-00a0c91e6bf6"), new Guid("378de44c-56ef-11d1-bc8c-00a0c91e6bf6"),
            new Guid("4d1e55b2-f16f-11cf-88cb-001111000030"), new Guid("ec87f1e3-c13b-4100-b5f7-8b84d54260cb"),
            new Guid("6994ad04-93ef-11d0-a3cc-00a0c9223196"), new Guid("781aee18-7733-4ce4-add0-91f41c67b592"),
        };

        IntPtr avisInterfaces;
        volatile bool appareilsAvises;
        List<Peripherique> appareilsVus;
        readonly Dictionary<string, DateTime> appareilsAnnonces = new Dictionary<string, DateTime>();

        void DemarrerAppareils()
        {
            // Toutes les classes d'interfaces : seuls la taille et le type du filtre comptent, le reste est à
            // zéro.
            IntPtr filtre = Marshal.AllocHGlobal(32);
            try
            {
                for (int i = 0; i < 32; i += 4) Marshal.WriteInt32(filtre, i, 0);
                Marshal.WriteInt32(filtre, 0, 32); Marshal.WriteInt32(filtre, 4, DBT_DEVTYP_DEVICEINTERFACE);
                avisInterfaces = RegisterDeviceNotification(fenetre, filtre, DEVICE_NOTIFY_ALL_INTERFACE_CLASSES);
                if (avisInterfaces == IntPtr.Zero) Journal.Erreur("Île : appareils branchés non suivis (" + Marshal.GetLastWin32Error() + ")");
            }
            finally { Marshal.FreeHGlobal(filtre); }
            SuiviAppareils.Commun.Change += AppareilsChanges;
            SuiviAppareils.Commun.Demarrer();
        }

        void ArreterAppareils()
        {
            SuiviAppareils.Commun.Change -= AppareilsChanges;
            SuiviAppareils.Commun.Arreter();
            if (avisInterfaces != IntPtr.Zero) { UnregisterDeviceNotification(avisInterfaces); avisInterfaces = IntPtr.Zero; }
        }

        void AppareilsChanges() { appareilsAvises = true; Poster(); }

        // WM_DEVICECHANGE : relit si l'interface est d'une classe suivie.
        void InterfaceAppareil(IntPtr l)
        {
            var classe = (Guid)Marshal.PtrToStructure(new IntPtr(l.ToInt64() + 12), typeof(Guid));
            if (Array.IndexOf(InterfacesSuivies, classe) >= 0) SuiviAppareils.Commun.Signaler();
        }

        void Appareils()
        {
            var apres = SuiviAppareils.Commun.Liste;
            if (apres == null) return;
            var annonces = AnnoncesAppareils(appareilsVus, apres, appareilsAnnonces, DateTime.Now);
            appareilsVus = apres;
            foreach (var a in annonces) Annoncer(a);
        }

        static string CleAppareil(Peripherique p) { return p.Genre + "|" + (p.Nom ?? "").Trim().ToLowerInvariant(); }

        // Annonces entre deux relevés, de la moins à la plus importante, car la dernière reste affichée. Au
        // premier relevé, seulement les batteries déjà faibles. Une souris Bluetooth qui s'endort et se
        // réveille ne doit pas faire parler l'île à chaque fois : une connexion par appareil et par
        // RepitConnexion, et rien quand une souris ou un clavier disparaît. Le PC et l'écran ont leurs
        // propres annonces.
        public static List<Activite> AnnoncesAppareils(List<Peripherique> avant, List<Peripherique> apres, Dictionary<string, DateTime> annonces, DateTime maintenant)
        {
            var connexions = new List<Activite>();
            var charges = new List<Activite>();
            var faibles = new List<KeyValuePair<int, Activite>>();
            var anciens = new Dictionary<string, Peripherique>();
            if (avant != null) foreach (var p in avant) anciens[CleAppareil(p)] = p;
            var presents = new HashSet<string>();
            foreach (var p in apres)
            {
                string cle = CleAppareil(p);
                presents.Add(cle);
                if (p.Genre == GenreAppareil.Poste || p.Genre == GenreAppareil.Ecran) continue;
                Peripherique a;
                bool connu = anciens.TryGetValue(cle, out a);
                if (avant != null && !connu && Permis(annonces, "+" + cle, maintenant))
                    connexions.Add(Annonce(p, Connecte(p), p.Pourcent >= 0 ? Activites.Pourcent(p.Pourcent / 100f) + (p.EnCharge ? Langue.T(" · en charge", " · charging") : "") : p.Liaison, false, false));
                if (p.Pourcent < 0) continue;
                if (connu && !a.EnCharge && p.EnCharge)
                    charges.Add(Annonce(p, Langue.T("En charge", "Charging"), Activites.Pourcent(p.Pourcent / 100f), false, false));
                else if (connu && a.EnCharge && a.Pourcent < 100 && p.Pourcent >= 100)
                    charges.Add(Annonce(p, Langue.T("Charge terminée", "Fully charged"), Activites.Pourcent(1f), true, false));
                if (p.EnCharge) continue;
                int avantPc = connu && a.Pourcent >= 0 && !a.EnCharge ? a.Pourcent : int.MaxValue;
                int seuil = -1;
                foreach (int s in SeuilsBatterie) if (p.Pourcent <= s && avantPc > s) seuil = s;
                if (seuil < 0) continue;
                string detail = seuil <= 5 ? Langue.T("Presque vide · ", "Almost empty · ") + Activites.Pourcent(p.Pourcent / 100f) : Activites.Pourcent(p.Pourcent / 100f) + Langue.T(" restants", " left");
                faibles.Add(new KeyValuePair<int, Activite>(p.Pourcent, Annonce(p, Langue.T("Batterie faible", "Low battery"), detail, true, seuil <= 10)));
            }
            if (avant != null)
                foreach (var p in avant)
                {
                    string cle = CleAppareil(p);
                    if (presents.Contains(cle)) continue;
                    if (p.Genre != GenreAppareil.Casque && p.Genre != GenreAppareil.Enceinte && p.Genre != GenreAppareil.Manette && p.Genre != GenreAppareil.Micro) continue;
                    if (Permis(annonces, "-" + cle, maintenant)) connexions.Add(Annonce(p, Deconnecte(p), p.Liaison, false, false));
                }
            faibles.Sort((x, y) => y.Key.CompareTo(x.Key));   // la plus basse en dernier, pour qu'elle reste affichée
            var l = new List<Activite>(connexions);
            l.AddRange(charges);
            foreach (var f in faibles) l.Add(f.Value);
            return l;
        }

        static bool Permis(Dictionary<string, DateTime> annonces, string cle, DateTime maintenant)
        {
            DateTime t;
            if (annonces.TryGetValue(cle, out t) && maintenant - t < RepitConnexion) return false;
            annonces[cle] = maintenant;
            return true;
        }

        static bool Feminin(Peripherique p) { return p.Genre == GenreAppareil.Souris || p.Genre == GenreAppareil.Enceinte || p.Genre == GenreAppareil.Manette; }
        static string Connecte(Peripherique p) { return Feminin(p) ? Langue.T("Connectée", "Connected") : Langue.T("Connecté", "Connected"); }
        static string Deconnecte(Peripherique p) { return Feminin(p) ? Langue.T("Déconnectée", "Disconnected") : Langue.T("Déconnecté", "Disconnected"); }

        // Le nom de l'appareil en titre, l'événement et la charge en détail.
        static Activite Annonce(Peripherique p, string quoi, string detail, bool etendue, bool erreur)
        {
            return new Activite
            {
                Genre = Genre.Appareil, Cle = "appareil", Titre = p.Nom, Detail = quoi + (detail.Length > 0 ? " · " + detail : ""),
                Glyphe = Design.Widgets.Appareils.GlypheDe(p.Genre), Part = p.Pourcent >= 0 ? p.Pourcent / 100f : -1,
                Etendue = etendue, Erreur = erreur,
                Ouvrir = delegate { Applications.Lancer("ms-settings:bluetooth"); },
            };
        }

        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr RegisterDeviceNotification(IntPtr h, IntPtr filtre, int drapeaux);
        [DllImport("user32.dll")] static extern bool UnregisterDeviceNotification(IntPtr avis);
    }
}
