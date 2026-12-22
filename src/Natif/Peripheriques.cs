using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;
using Windows.Storage.Streams;

namespace Design.Natif
{
    public enum GenreAppareil { Poste, Souris, Clavier, Casque, Enceinte, Micro, Manette, Ecran, Autre }

    public sealed class Peripherique
    {
        public string Nom;
        public GenreAppareil Genre;
        public int Pourcent = -1;      // charge connue, de 0 à 100 ; -1 : sans batterie ou charge inconnue
        public bool EnCharge;
        public string Liaison = "";    // Bluetooth, Récepteur, USB, Câble
        public DateTime? Releve;       // heure du relevé quand l'appareil dort ; nul : il vient de répondre
    }

    // Appareils reliés au PC, avec leur charge quand on peut la lire : batterie ou onduleur, Logitech
    // (HID++), Bluetooth, manettes Xbox, autres souris et claviers USB, micros et sorties audio. Chaque
    // source est indépendante : si l'une échoue, les autres répondent quand même. À appeler hors du fil de
    // l'interface.
    public static class Peripheriques
    {
        public static List<Peripherique> Lire()
        {
            var l = new List<Peripherique>();
            Systeme(l);
            Source("Logitech", delegate { foreach (var a in Logitech.Lire()) l.Add(new Peripherique { Nom = a.Nom, Genre = Logitech.Genre(a.Type) == GenreAppareil.Autre ? GenreDuNom(a.Nom) : Logitech.Genre(a.Type), Pourcent = a.Pourcent, EnCharge = a.EnCharge, Releve = a.Present ? (DateTime?)null : a.Vu, Liaison = a.Recepteur ? Langue.T("Récepteur", "Receiver") : Langue.T("Câble", "Cable") }); });
            Source("Bluetooth basse énergie", delegate { BasseEnergie(l); });
            Source("Bluetooth (charge)", delegate { ChargesDuPilote(l); });
            Source("Bluetooth (connectés)", delegate { Connectes(l); });
            Source("manettes", delegate { Manettes(l); });
            Source("souris et claviers", delegate { Saisie(l); });
            Source("audio", delegate { Audio(l, DeviceClass.AudioCapture, true); Audio(l, DeviceClass.AudioRender, false); });
            return Trier(Fondre(l));
        }

        static void Source(string nom, Action lire)
        {
            try { lire(); } catch (Exception e) { Journal.Erreur("Appareils : " + nom + " : " + e.Message); }
        }

        // Un même appareil peut être vu par deux sources (Logitech en Bluetooth, casque et sa sortie audio).
        // On garde la première place et la charge la plus fraîche : une souris branchée vit aussi dans la mémoire de son
        // récepteur, avec sa charge d'avant.
        public static List<Peripherique> Fondre(List<Peripherique> l)
        {
            var r = new List<Peripherique>();
            foreach (var p in l)
            {
                if (string.IsNullOrEmpty(p.Nom)) continue;
                var meme = r.Find(x => Meme(x.Nom, p.Nom));
                if (meme == null) { r.Add(p); continue; }
                if (p.Pourcent < 0 || (meme.Pourcent >= 0 && !PlusFrais(p, meme))) continue;
                if (meme.Pourcent >= 0) meme.Liaison = p.Liaison;
                meme.Pourcent = p.Pourcent; meme.EnCharge = p.EnCharge; meme.Releve = p.Releve;
            }
            return r;
        }

        static bool PlusFrais(Peripherique a, Peripherique b) { return b.Releve.HasValue && (!a.Releve.HasValue || a.Releve.Value > b.Releve.Value); }

        // Vrai si les noms sont égaux ou si l'un contient l'autre (« Casque (WH-1000XM4) » et « WH-1000XM4
        // »).
        public static bool Meme(string a, string b)
        {
            a = a.Trim(); b = b.Trim();
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase)
                || (a.Length >= 4 && b.IndexOf(a, StringComparison.OrdinalIgnoreCase) >= 0)
                || (b.Length >= 4 && a.IndexOf(b, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        // D'abord les charges connues, la plus basse en tête, puis les autres par genre.
        public static List<Peripherique> Trier(List<Peripherique> l)
        {
            var r = new List<Peripherique>(l);
            r.Sort((x, y) =>
            {
                bool cx = x.Pourcent >= 0, cy = y.Pourcent >= 0;
                if (cx != cy) return cx ? -1 : 1;
                if (cx && x.Pourcent != y.Pourcent) return x.Pourcent.CompareTo(y.Pourcent);
                int g = x.Genre.CompareTo(y.Genre);
                return g != 0 ? g : string.Compare(x.Nom, y.Nom, StringComparison.CurrentCultureIgnoreCase);
            });
            return r;
        }

        // Genre d'après le nom, quand la source ne le dit pas.
        public static GenreAppareil GenreDuNom(string nom)
        {
            string n = (nom ?? "").ToLowerInvariant();
            if (n.Contains("souris") || n.Contains("mouse") || n.Contains("trackball") || n.Contains("trackpad")) return GenreAppareil.Souris;
            if (n.Contains("clavier") || n.Contains("keyboard") || n.Contains("keys")) return GenreAppareil.Clavier;
            if (n.Contains("micro")) return GenreAppareil.Micro;
            if (n.Contains("casque") || n.Contains("écouteur") || n.Contains("headphone") || n.Contains("headset") || n.Contains("buds") || n.Contains("airpods")) return GenreAppareil.Casque;
            if (n.Contains("enceinte") || n.Contains("speaker") || n.Contains("haut-parleur") || n.Contains("jbl") || n.Contains("soundbar") || n.Contains("flip")) return GenreAppareil.Enceinte;
            if (n.Contains("manette") || n.Contains("controller") || n.Contains("gamepad") || n.Contains("xbox") || n.Contains("dualsense")) return GenreAppareil.Manette;
            return GenreAppareil.Autre;
        }

        static void Systeme(List<Peripherique> l)
        {
            ETAT e;
            if (!GetSystemPowerStatus(out e) || (e.Drapeaux & 128) != 0 || e.Pourcent > 100) return;   // 128 : aucune batterie
            l.Add(new Peripherique { Nom = Langue.T("Ce poste", "This PC"), Genre = GenreAppareil.Poste, Pourcent = e.Pourcent, EnCharge = e.Secteur == 1, Liaison = Langue.T("Batterie", "Battery") });
        }

        // Service « Battery » des appareils basse énergie : valeur en cache, sans émission radio.
        static void BasseEnergie(List<Peripherique> l)
        {
            var tous = Asynchrone.Attendre(DeviceInformation.FindAllAsync(GattDeviceService.GetDeviceSelectorFromUuid(GattServiceUuids.Battery)), 5000);
            if (tous == null) return;
            foreach (var di in tous)
            {
                GattDeviceService s = null;
                try
                {
                    s = Asynchrone.Attendre(GattDeviceService.FromIdAsync(di.Id), 3000);
                    if (s == null) continue;
                    var c = Asynchrone.Attendre(s.GetCharacteristicsForUuidAsync(GattCharacteristicUuids.BatteryLevel, BluetoothCacheMode.Cached), 3000);
                    if (c == null || c.Status != GattCommunicationStatus.Success || c.Characteristics.Count == 0) continue;
                    var v = Asynchrone.Attendre(c.Characteristics[0].ReadValueAsync(BluetoothCacheMode.Cached), 3000);
                    if (v == null || v.Status != GattCommunicationStatus.Success) continue;
                    int p = DataReader.FromBuffer(v.Value).ReadByte();
                    if (p <= 100) l.Add(new Peripherique { Nom = di.Name, Genre = GenreDuNom(di.Name), Pourcent = p, Liaison = "Bluetooth" });
                }
                catch (Exception) { }   // hors de portée ou refusé
                finally { if (s != null) s.Dispose(); }
            }
        }

        // Appareils dont le pilote déclare une charge ({104EA319-6EE2-4701-BD47-8DDBF425BBE5}, 2), celle de
        // Paramètres > Bluetooth.
        static void ChargesDuPilote(List<Peripherique> l)
        {
            IntPtr liste = SetupDiGetClassDevs(IntPtr.Zero, null, IntPtr.Zero, DIGCF_PRESENT | DIGCF_ALLCLASSES);
            if (liste == new IntPtr(-1)) return;
            try
            {
                var d = new SP_DEVINFO_DATA { cbSize = Marshal.SizeOf(typeof(SP_DEVINFO_DATA)) };
                var cleCharge = new DEVPROPKEY { fmtid = new Guid("104EA319-6EE2-4701-BD47-8DDBF425BBE5"), pid = 2 };
                var buf = new byte[512];
                for (uint i = 0; SetupDiEnumDeviceInfo(liste, i, ref d); i++)
                {
                    uint type, taille;
                    if (!SetupDiGetDevicePropertyW(liste, ref d, ref cleCharge, out type, buf, (uint)buf.Length, out taille, 0) || taille < 1) continue;
                    int p = buf[0];
                    if (p > 100) continue;
                    string nom = Nom(liste, ref d, buf);
                    l.Add(new Peripherique { Nom = nom ?? Langue.T("Appareil Bluetooth", "Bluetooth device"), Genre = GenreDuNom(nom), Pourcent = p, Liaison = "Bluetooth" });
                }
            }
            finally { SetupDiDestroyDeviceInfoList(liste); }
        }

        // Appareils Bluetooth connectés, avec ou sans charge connue.
        static void Connectes(List<Peripherique> l)
        {
            foreach (var selecteur in new[] { BluetoothDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected),
                                              BluetoothLEDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected) })
            {
                var tous = Asynchrone.Attendre(DeviceInformation.FindAllAsync(selecteur), 5000);
                if (tous == null) continue;
                foreach (var di in tous)
                    if (!string.IsNullOrEmpty(di.Name)) l.Add(new Peripherique { Nom = di.Name, Genre = GenreDuNom(di.Name), Liaison = "Bluetooth" });
            }
        }

        // Manettes Xbox (XInput, quatre au plus). La charge n'a que quatre niveaux.
        static void Manettes(List<Peripherique> l)
        {
            for (int i = 0; i < 4; i++)
            {
                XINPUT_STATE s;
                if (XInputGetState(i, out s) != 0) continue;
                XINPUT_BATTERY_INFORMATION b;
                int p = -1; string liaison = "USB";
                if (XInputGetBatteryInformation(i, 0, out b) == 0 && b.Type != 0 && b.Type != 1)   // 0 : déconnectée, 1 : par câble
                {
                    p = b.Niveau == 0 ? 5 : b.Niveau == 1 ? 30 : b.Niveau == 2 ? 65 : 100;
                    liaison = Langue.T("Sans fil", "Wireless");
                }
                l.Add(new Peripherique { Nom = Langue.T("Manette ", "Controller ") + (i + 1), Genre = GenreAppareil.Manette, Pourcent = p, Liaison = liaison });
            }
        }

        // Souris et claviers USB, sauf Logitech, déjà lu par son protocole. Le nom est celui donné sur le
        // bus.
        static void Saisie(List<Peripherique> l)
        {
            foreach (var classe in new[] { new KeyValuePair<Guid, GenreAppareil>(new Guid("4d36e96f-e325-11ce-bfc1-08002be10318"), GenreAppareil.Souris),
                                           new KeyValuePair<Guid, GenreAppareil>(new Guid("4d36e96b-e325-11ce-bfc1-08002be10318"), GenreAppareil.Clavier) })
            {
                Guid g = classe.Key;
                IntPtr liste = SetupDiGetClassDevsG(ref g, null, IntPtr.Zero, DIGCF_PRESENT);
                if (liste == new IntPtr(-1)) continue;
                try
                {
                    var d = new SP_DEVINFO_DATA { cbSize = Marshal.SizeOf(typeof(SP_DEVINFO_DATA)) };
                    var buf = new byte[1024];
                    var vus = new HashSet<string>();
                    for (uint i = 0; SetupDiEnumDeviceInfo(liste, i, ref d); i++)
                    {
                        string id = Texte(liste, ref d, CleIdentifiant, buf) ?? "";
                        var m = System.Text.RegularExpressions.Regex.Match(id, @"VID_([0-9A-F]{4})&PID_([0-9A-F]{4})", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                        if (!m.Success || m.Groups[1].Value.Equals("046D", StringComparison.OrdinalIgnoreCase) || !vus.Add(m.Value.ToUpperInvariant())) continue;
                        string nom = Texte(liste, ref d, CleNomBus, buf);
                        if (string.IsNullOrEmpty(nom)) nom = classe.Value == GenreAppareil.Souris ? Langue.T("Souris USB", "USB mouse") : Langue.T("Clavier USB", "USB keyboard");
                        l.Add(new Peripherique { Nom = nom, Genre = classe.Value, Liaison = "USB" });
                    }
                }
                finally { SetupDiDestroyDeviceInfoList(liste); }
            }
        }

        // Micros et sorties audio en service. Les sorties HDMI et DisplayPort sont ignorées : c'est l'écran
        // lui-même.
        static void Audio(List<Peripherique> l, DeviceClass classe, bool entree)
        {
            var tous = Asynchrone.Attendre(DeviceInformation.FindAllAsync(classe), 5000);
            if (tous == null) return;
            foreach (var di in tous)
            {
                if (!di.IsEnabled || string.IsNullOrEmpty(di.Name)) continue;
                string nom, detail;
                Separer(di.Name, out nom, out detail);
                GenreAppareil g;
                if (entree) g = GenreAppareil.Micro;
                else if (EstEcran(detail)) g = GenreAppareil.Ecran;
                else { g = GenreDuNom(di.Name); if (g == GenreAppareil.Autre || g == GenreAppareil.Micro) g = GenreAppareil.Enceinte; }
                // Pour un appareil Bluetooth, le nom utile est entre parenthèses (« Casque (WH-1000XM4) ») ;
                // Fondre fera le lien.
                string montre = !string.IsNullOrEmpty(detail) && Bluetooth(detail) ? detail : nom;
                l.Add(new Peripherique { Nom = montre, Genre = g, Liaison = entree || g != GenreAppareil.Ecran ? Langue.T("Câble", "Cable") : Langue.T("Écran", "Display") });
            }
        }

        // « Microphone (Realtek(R) Audio) » : nom « Microphone », détail « Realtek(R) Audio ».
        public static void Separer(string brut, out string nom, out string detail)
        {
            int p = brut.IndexOf(" (", StringComparison.Ordinal);
            if (p < 0 || !brut.EndsWith(")")) { nom = brut.Trim(); detail = ""; return; }
            nom = brut.Substring(0, p).Trim();
            detail = brut.Substring(p + 2, brut.Length - p - 3).Trim();
        }

        public static bool EstEcran(string detail)
        {
            string d = (detail ?? "").ToLowerInvariant();
            return d.Contains("high definition audio") && (d.Contains("nvidia") || d.Contains("amd")) || d.Contains("display audio") || d.Contains("hdmi") || d.Contains("displayport");
        }

        static bool Bluetooth(string detail)
        {
            string d = detail.ToLowerInvariant();
            return !(d.Contains("realtek") || d.Contains("audio") || d.Contains("usb") || d.Contains("high definition"));
        }

        static readonly DEVPROPKEY CleNom = new DEVPROPKEY { fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), pid = 14 };
        static readonly DEVPROPKEY CleNomBus = new DEVPROPKEY { fmtid = new Guid("540b947e-8b40-45bc-a8a2-6a0b894cbda2"), pid = 4 };
        static readonly DEVPROPKEY CleIdentifiant = new DEVPROPKEY { fmtid = new Guid("78c34fc8-104a-4aca-9ea4-524d52996e57"), pid = 256 };

        static string Nom(IntPtr liste, ref SP_DEVINFO_DATA d, byte[] buf) { return Texte(liste, ref d, CleNom, buf); }

        static string Texte(IntPtr liste, ref SP_DEVINFO_DATA d, DEVPROPKEY cle, byte[] buf)
        {
            uint type, taille;
            if (!SetupDiGetDevicePropertyW(liste, ref d, ref cle, out type, buf, (uint)buf.Length, out taille, 0) || taille < 2) return null;
            return System.Text.Encoding.Unicode.GetString(buf, 0, (int)taille - 2).Trim();
        }

        [StructLayout(LayoutKind.Sequential)] struct ETAT { public byte Secteur, Drapeaux, Pourcent, Economie; public int Restant, Totale; }
        [StructLayout(LayoutKind.Sequential)] struct SP_DEVINFO_DATA { public int cbSize; public Guid ClassGuid; public uint DevInst; public IntPtr Reserved; }
        [StructLayout(LayoutKind.Sequential)] struct DEVPROPKEY { public Guid fmtid; public uint pid; }
        [StructLayout(LayoutKind.Sequential)] struct XINPUT_STATE { public uint Paquet; public ushort Boutons; public byte GaucheG, DroiteG; public short GX, GY, DX, DY; }
        [StructLayout(LayoutKind.Sequential)] struct XINPUT_BATTERY_INFORMATION { public byte Type, Niveau; }
        const int DIGCF_PRESENT = 2, DIGCF_ALLCLASSES = 4;
        [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out ETAT e);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevs(IntPtr classe, string enumerateur, IntPtr parent, int drapeaux);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, EntryPoint = "SetupDiGetClassDevsW")] static extern IntPtr SetupDiGetClassDevsG(ref Guid classe, string enumerateur, IntPtr parent, int drapeaux);
        [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInfo(IntPtr liste, uint index, ref SP_DEVINFO_DATA d);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr liste);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)]
        static extern bool SetupDiGetDevicePropertyW(IntPtr liste, ref SP_DEVINFO_DATA d, ref DEVPROPKEY cle, out uint type, byte[] tampon, uint taille, out uint requis, uint drapeaux);
        [DllImport("xinput1_4.dll")] static extern int XInputGetState(int i, out XINPUT_STATE s);
        [DllImport("xinput1_4.dll")] static extern int XInputGetBatteryInformation(int i, byte type, out XINPUT_BATTERY_INFORMATION b);
    }
}
