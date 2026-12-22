using System;
using System.Collections.Generic;
using System.Threading;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;

namespace Design.Natif
{
    // Relevé des appareils partagé par l'île et le widget. Il n'est refait que sur avis : appareil branché ou
    // retiré, réveil du PC, connexion Bluetooth, activité d'un récepteur Logitech. Une rafale d'avis donne
    // une seule relecture, CALME_MS après le dernier, hors du fil de l'interface.
    public sealed class SuiviAppareils
    {
        public static readonly SuiviAppareils Commun = new SuiviAppareils();
        public const int CALME_MS = 1500;

        readonly object verrou = new object();
        List<Peripherique> liste;            // null avant la première relecture
        string resume;
        bool demarre, enLecture, encore;
        int usagers;                         // île et widget : s'arrête quand le dernier s'en va
        Timer calme;
        volatile EcouteLogitech ecoute;
        readonly Dictionary<string, Action> bluetooth = new Dictionary<string, Action>();   // appareil suivi → retrait de l'abonnement
        readonly List<object> gardes = new List<object>();   // objets de Windows gardés vivants

        public event Action Change;           // levé hors du fil de l'interface, quand le relevé a changé

        public List<Peripherique> Liste { get { lock (verrou) return liste == null ? null : new List<Peripherique>(liste); } }

        public void Demarrer()
        {
            lock (verrou) { usagers++; if (demarre) return; demarre = true; calme = new Timer(delegate { Relire(); }, null, 0, Timeout.Infinite); }
        }

        // Relit une fois la rafale passée.
        public void Signaler()
        {
            lock (verrou) { if (!demarre || calme == null) return; calme.Change(CALME_MS, Timeout.Infinite); }
        }

        void Relire()
        {
            lock (verrou) { if (enLecture) { encore = true; return; } enLecture = true; reprise = demandeReprise; demandeReprise = false; }
            try
            {
                Ecouter();
                SuivreBluetooth();
                var l = Peripheriques.Lire();
                string r = Resume(l);
                bool change;
                lock (verrou) { change = r != resume; resume = r; liste = l; }
                if (change)
                {
                    Journal.Info("Appareils : " + (r.Length > 0 ? r : "aucun"));
                    var e = Change; if (e != null) e();
                }
            }
            catch (Exception e) { Journal.Erreur("Appareils : relevé impossible : " + e.Message); }
            finally
            {
                bool rejouer;
                lock (verrou) { enLecture = false; finLecture = DateTime.UtcNow; rejouer = encore; encore = false; if (avisPendant && Reprendre(liste, reprise)) rejouer = demandeReprise = true; avisPendant = false; }
                if (rejouer) Signaler();
            }
        }

        public static string Resume(List<Peripherique> l)
        {
            return string.Join(", ", l.ConvertAll(x => x.Nom + (x.Pourcent >= 0 ? " " + x.Pourcent + " %" + (x.EnCharge ? " en charge" : "") + (x.Releve.HasValue ? " à " + x.Releve.Value.ToString("HH:mm") : "") : "") + " (" + x.Liaison + ")"));
        }

        // Reprend l'écoute quand un récepteur Logitech est branché ou retiré.
        string logitechEcoutes;
        void Ecouter()
        {
            var presents = new List<string>();
            foreach (var c in Hid.Chemins()) if (c.IndexOf("vid_046d", StringComparison.OrdinalIgnoreCase) >= 0) presents.Add(c);
            presents.Sort(StringComparer.OrdinalIgnoreCase);
            string cle = string.Join("|", presents);
            if (ecoute != null && cle == logitechEcoutes) return;
            if (ecoute != null) ecoute.Dispose();
            var n = new EcouteLogitech(SignalerLogitech);
            lock (verrou) { if (!demarre) { n.Dispose(); return; } ecoute = n; logitechEcoutes = cle; }
        }

        // Pendant une relecture et juste après, un avis peut n'être que l'écho de nos questions. Il peut aussi
        // annoncer le réveil d'un appareil qu'on vient de trouver muet : on relit alors, une seule fois.
        DateTime finLecture = DateTime.MinValue;
        bool avisPendant, reprise, demandeReprise;
        public static bool Reprendre(List<Peripherique> l, bool dejaReprise) { return !dejaReprise && l != null && l.Exists(p => p.Releve.HasValue); }

        void SignalerLogitech()
        {
            lock (verrou)
            {
                if (enLecture) { avisPendant = true; return; }
                if (DateTime.UtcNow - finLecture < TimeSpan.FromSeconds(2)) { if (!Reprendre(liste, reprise)) return; demandeReprise = true; }
            }
            Signaler();
        }

        // Suit la connexion de chaque appareil Bluetooth appairé.
        void SuivreBluetooth()
        {
            var vus = new HashSet<string>();
            Suivre(BluetoothDevice.GetDeviceSelectorFromPairingState(true), false, vus);
            Suivre(BluetoothLEDevice.GetDeviceSelectorFromPairingState(true), true, vus);
            lock (verrou)
                foreach (var id in new List<string>(bluetooth.Keys))
                    if (!vus.Contains(id)) { try { bluetooth[id](); } catch (Exception) { } bluetooth.Remove(id); }
        }

        void Suivre(string selecteur, bool basseEnergie, HashSet<string> vus)
        {
            var tous = Asynchrone.Attendre(DeviceInformation.FindAllAsync(selecteur), 5000);
            if (tous == null) return;
            foreach (var di in tous)
            {
                string id = di.Id;
                vus.Add(id);
                lock (verrou) if (bluetooth.ContainsKey(id)) continue;
                try
                {
                    Action retrait;
                    if (basseEnergie)
                    {
                        var d = Asynchrone.Attendre(BluetoothLEDevice.FromIdAsync(id), 5000);
                        if (d == null) continue;
                        Windows.Foundation.TypedEventHandler<BluetoothLEDevice, object> h = delegate { Signaler(); };
                        d.ConnectionStatusChanged += h;
                        retrait = delegate { d.ConnectionStatusChanged -= h; d.Dispose(); };
                        lock (verrou) gardes.Add(d);
                    }
                    else
                    {
                        var d = Asynchrone.Attendre(BluetoothDevice.FromIdAsync(id), 5000);
                        if (d == null) continue;
                        Windows.Foundation.TypedEventHandler<BluetoothDevice, object> h = delegate { Signaler(); };
                        d.ConnectionStatusChanged += h;
                        retrait = delegate { d.ConnectionStatusChanged -= h; d.Dispose(); };
                        lock (verrou) gardes.Add(d);
                    }
                    lock (verrou) bluetooth[id] = retrait;
                }
                catch (Exception e) { Journal.Erreur("Appareils : Bluetooth non suivi (" + di.Name + ") : " + e.Message); }
            }
        }

        public void Arreter()
        {
            Action[] retraits;
            lock (verrou)
            {
                if (usagers > 0) usagers--;
                if (usagers > 0 || !demarre) return;
                demarre = false;
                if (calme != null) { calme.Dispose(); calme = null; }
                retraits = new List<Action>(bluetooth.Values).ToArray();
                bluetooth.Clear(); gardes.Clear();
            }
            foreach (var r in retraits) { try { r(); } catch (Exception) { } }
            var e = ecoute; ecoute = null;
            if (e != null) e.Dispose();
        }
    }
}
