using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Design.Natif
{
    // Charge des souris, claviers et casques Logitech, que Windows ne connaît pas. On la demande à l'appareil
    // en HID++ 2.0, sur la collection fabricant du récepteur (page 0xFF00, rapports de 20 octets). On
    // n'envoie que des questions : nom, type, charge. Chaque question porte un numéro, qui distingue sa
    // réponse de celles des autres logiciels. À appeler hors du fil de l'interface.
    public static class Logitech
    {
        const ushort VID = 0x046D;
        const byte LONG = 0x11, ERREUR_20 = 0xFF, ERREUR_10 = 0x8F;
        const int ATTENTE_MS = 400;
        // Fonctions utilisées : racine (0x0000), nom et type (0x0005), charge unifiée (0x1004), niveau
        // (0x1000), tension (0x1001).
        const ushort NOM = 0x0005, UNIFIEE = 0x1004, NIVEAU = 0x1000, TENSION = 0x1001;

        public sealed class Lu { public string Nom; public int Type = -1; public int Pourcent = -1; public bool EnCharge; public bool Recepteur, Present; public DateTime Vu; }

        // Un appareil en veille ne répond pas : on montre son dernier relevé s'il a moins de GARDE et que le
        // récepteur est toujours branché. Ce relevé est gardé dans appareils.txt pour survivre à un
        // redémarrage de Design.
        public static readonly TimeSpan GARDE = TimeSpan.FromDays(7);
        static readonly Dictionary<string, Lu> derniers = new Dictionary<string, Lu>();
        static bool charges;
        static string Fichier { get { return Path.Combine(Journal.Dossier, "appareils.txt"); } }

        public static List<Lu> Lire()
        {
            var l = new List<Lu>();
            var maintenant = DateTime.Now;
            bool nouveau = false;
            lock (derniers) if (!charges) { charges = true; Charger(); }
            foreach (var chemin in Hid.Chemins())
            {
                if (chemin.IndexOf("vid_046d", StringComparison.OrdinalIgnoreCase) < 0) continue;
                using (var h = Hid.Ouvrir(chemin))
                {
                    if (h == null) continue;
                    ushort vid, pid, page, usage; int sortie;
                    if (!Hid.Decrire(h, out vid, out pid, out page, out usage, out sortie) || vid != VID || page != 0xFF00 || sortie != 20) continue;
                    try
                    {
                        using (var fs = new FileStream(h, FileAccess.ReadWrite, 20, true))
                        {
                            // Un récepteur porte les appareils 1 à 6. Un appareil relié par câble répond en
                            // 0xFF ; un récepteur y répond par une erreur.
                            for (int i = 0; i <= 6; i++)
                            {
                                byte idx = i == 0 ? (byte)0xFF : (byte)i;
                                string cle = chemin + "#" + idx;
                                var a = Appareil(fs, idx);
                                lock (derniers)
                                {
                                    if (a != null) { a.Recepteur = idx != 0xFF; a.Vu = maintenant; derniers[cle] = a; nouveau = true; a.Present = true; }
                                    else { Lu ancien; if (derniers.TryGetValue(cle, out ancien) && Garde(ancien.Vu, maintenant)) a = Souvenir(ancien, derniers.Values); }
                                }
                                if (a != null) l.Add(a);
                                if (a != null && idx == 0xFF) break;   // par câble, il répond à tous les numéros
                            }
                        }
                    }
                    catch (IOException) { }   // récepteur retiré pendant la lecture
                }
            }
            if (nouveau) lock (derniers) Enregistrer();
            return l;
        }

        // Une ligne par appareil : clé, nom, type, charge, en charge, heure du relevé.
        static void Charger()
        {
            try
            {
                if (!File.Exists(Fichier)) return;
                foreach (var ligne in File.ReadAllLines(Fichier, System.Text.Encoding.UTF8))
                {
                    string cle; Lu a;
                    if (Relire(ligne, out cle, out a)) derniers[cle] = a;
                }
            }
            catch (IOException e) { Journal.Erreur("Appareils : relevés non relus : " + e.Message); }
            catch (UnauthorizedAccessException e) { Journal.Erreur("Appareils : relevés non relus : " + e.Message); }
        }

        static void Enregistrer()
        {
            var lignes = new List<string>();
            foreach (var p in derniers) lignes.Add(Ligne(p.Key, p.Value));
            try { Sauvegarde.Lignes(Fichier, lignes); }
            catch (IOException e) { Journal.Erreur("Appareils : relevés non gardés : " + e.Message); }
            catch (UnauthorizedAccessException e) { Journal.Erreur("Appareils : relevés non gardés : " + e.Message); }
        }

        public static string Ligne(string cle, Lu a)
        {
            return cle + "\t" + (a.Nom ?? "").Replace('\t', ' ') + "\t" + a.Type + "\t" + a.Pourcent + "\t" + (a.EnCharge ? "1" : "0") + "\t" + a.Vu.ToString("o", System.Globalization.CultureInfo.InvariantCulture);
        }

        public static bool Relire(string ligne, out string cle, out Lu a)
        {
            cle = null; a = null;
            var c = (ligne ?? "").Split('\t');
            int type, pourcent; DateTime vu;
            if (c.Length != 6 || c[1].Length == 0 || !int.TryParse(c[2], out type) || !int.TryParse(c[3], out pourcent)
                || !DateTime.TryParse(c[5], System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind, out vu)) return false;
            cle = c[0];
            a = new Lu { Nom = c[1], Type = type, Pourcent = pourcent, EnCharge = c[4] == "1", Recepteur = !cle.EndsWith("#255"), Vu = vu };
            return true;
        }

        // Dernier relevé connu d'un appareil muet. Il a pu être lu depuis par son câble : le plus récent des deux vaut. On ne
        // sait pas s'il charge encore.
        public static Lu Souvenir(Lu ancien, IEnumerable<Lu> tous)
        {
            var r = ancien;
            foreach (var x in tous) if (x.Nom == ancien.Nom && x.Vu > r.Vu) r = x;
            return new Lu { Nom = r.Nom, Type = r.Type, Pourcent = r.Pourcent, Recepteur = ancien.Recepteur, Vu = r.Vu };
        }

        public static bool Garde(DateTime vu, DateTime maintenant) { return maintenant - vu < GARDE; }

        static Lu Appareil(FileStream fs, byte idx)
        {
            int fNom = Fonction(fs, idx, NOM);
            if (fNom <= 0) return null;   // éteint, en veille profonde ou absent : il ne répond pas
            var a = new Lu();
            var n = Demander(fs, idx, (byte)fNom, 0, null);
            if (n != null)
            {
                int longueur = n[4];
                var nom = new System.Text.StringBuilder();
                for (int o = 0; o < longueur && o < 64; o += 16)
                {
                    var q = Demander(fs, idx, (byte)fNom, 1, new[] { (byte)o });
                    if (q == null) break;
                    for (int j = 4; j < 20 && nom.Length < longueur; j++) nom.Append((char)q[j]);
                }
                a.Nom = nom.ToString().Trim();
            }
            var t = Demander(fs, idx, (byte)fNom, 2, null);
            if (t != null) a.Type = t[4];
            foreach (ushort code in new[] { UNIFIEE, NIVEAU, TENSION })
            {
                int f = Fonction(fs, idx, code);
                if (f == 0) continue;
                var r = f < 0 ? null : Demander(fs, idx, (byte)f, code == UNIFIEE ? 1 : 0, null);
                if (r == null || r[2] != f) return null;   // rendormi en route : son dernier relevé reste
                Charge(code, r, a);
                break;
            }
            return string.IsNullOrEmpty(a.Nom) ? null : a;
        }

        // Charge et état d'une réponse. Branché ne veut pas dire en charge : une fois pleine, la batterie ne charge plus.
        public static void Charge(ushort code, byte[] r, Lu a)
        {
            bool pleine;
            if (code == TENSION)
            {
                bool secteur = (r[6] & 0x80) != 0; int etat = r[6] & 7;
                a.Pourcent = PourcentDeTension(r[4] << 8 | r[5]);
                pleine = secteur && etat == 1; a.EnCharge = secteur && etat == 0;
            }
            else
            {
                a.Pourcent = r[4] <= 100 && (r[4] > 0 || code == UNIFIEE) ? r[4] : -1;
                pleine = r[6] == 3; a.EnCharge = r[6] == 1 || r[6] == 2 || (code == NIVEAU && r[6] == 4);
            }
            if (pleine) a.Pourcent = 100;
        }

        // Charge estimée d'après la tension à vide d'un élément lithium-ion de 3,7 V, interpolée sur sa
        // courbe de décharge typique.
        static readonly int[] Tensions = { 3500, 3600, 3680, 3730, 3770, 3800, 3840, 3900, 3970, 4060, 4150 };
        public static int PourcentDeTension(int mv)
        {
            if (mv <= Tensions[0]) return 0;
            for (int i = 1; i < Tensions.Length; i++)
                if (mv <= Tensions[i]) return (int)Math.Round(10 * (i - 1 + (mv - Tensions[i - 1]) / (double)(Tensions[i] - Tensions[i - 1])));
            return 100;
        }

        // Type HID++ : 0 clavier, 2 pavé numérique, 3 souris, 4 pavé tactile, 5 boule, 8 casque, 12 manette.
        public static GenreAppareil Genre(int type)
        {
            switch (type)
            {
                case 0: case 2: return GenreAppareil.Clavier;
                case 3: case 4: case 5: return GenreAppareil.Souris;
                case 8: return GenreAppareil.Casque;
                case 11: case 12: return GenreAppareil.Manette;
                default: return GenreAppareil.Autre;
            }
        }

        // Index de la fonction dans l'appareil (getFeature). 0 : absente ; -1 : pas de réponse.
        static int Fonction(FileStream fs, byte idx, ushort code)
        {
            var r = Demander(fs, idx, 0, 0, new[] { (byte)(code >> 8), (byte)code });
            if (r == null || r[2] == ERREUR_20 || r[2] == ERREUR_10) return -1;
            return r[4];
        }

        // Le numéro change à chaque question. Un appareil qui se réveille répond en retard : sa réponse, gardée au même
        // numéro, passait pour celle de la question suivante.
        static int tour;
        public static byte Numero(int tour) { return (byte)(8 + (tour & 7)); }

        static byte[] Demander(FileStream fs, byte idx, byte fonction, int appel, byte[] parametres)
        {
            byte numero = Numero(System.Threading.Interlocked.Increment(ref tour));
            var o = new byte[20];
            o[0] = LONG; o[1] = idx; o[2] = fonction; o[3] = (byte)(appel << 4 | numero);
            if (parametres != null) Array.Copy(parametres, 0, o, 4, Math.Min(16, parametres.Length));
            fs.Write(o, 0, 20);
            var fin = DateTime.UtcNow.AddMilliseconds(ATTENTE_MS);
            while (true)
            {
                var reste = fin - DateTime.UtcNow;
                if (reste <= TimeSpan.Zero) return null;
                var b = new byte[20];
                var ar = fs.BeginRead(b, 0, 20, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(reste)) { Hid.Annuler(fs.SafeFileHandle); try { fs.EndRead(ar); } catch (Exception) { } return null; }
                int n = fs.EndRead(ar);
                if (n < 7 || b[1] != idx) continue;
                if (b[2] == fonction && (b[3] & 0x0F) == numero) return b;
                if ((b[2] == ERREUR_20 || b[2] == ERREUR_10) && b[3] == fonction && (b[4] & 0x0F) == numero) return b;
            }
        }
    }

    // Accès aux appareils HID.
    public static class Hid
    {
        public static List<string> Chemins()
        {
            var l = new List<string>();
            Guid g; HidD_GetHidGuid(out g);
            IntPtr liste = SetupDiGetClassDevs(ref g, null, IntPtr.Zero, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
            if (liste == new IntPtr(-1)) return l;
            try
            {
                var d = new SP_DEVICE_INTERFACE_DATA { cbSize = Marshal.SizeOf(typeof(SP_DEVICE_INTERFACE_DATA)) };
                for (int i = 0; SetupDiEnumDeviceInterfaces(liste, IntPtr.Zero, ref g, i, ref d); i++)
                {
                    int requis;
                    SetupDiGetDeviceInterfaceDetail(liste, ref d, IntPtr.Zero, 0, out requis, IntPtr.Zero);
                    if (requis <= 0) continue;
                    IntPtr b = Marshal.AllocHGlobal(requis);
                    try
                    {
                        Marshal.WriteInt32(b, IntPtr.Size == 8 ? 8 : 6);   // cbSize de SP_DEVICE_INTERFACE_DETAIL_DATA_W
                        if (SetupDiGetDeviceInterfaceDetail(liste, ref d, b, requis, out requis, IntPtr.Zero)) l.Add(Marshal.PtrToStringUni(b + 4));
                    }
                    finally { Marshal.FreeHGlobal(b); }
                }
            }
            finally { SetupDiDestroyDeviceInfoList(liste); }
            return l;
        }

        // Ouverture partagée, asynchrone. Null si un autre programme tient l'appareil en exclusivité.
        public static SafeFileHandle Ouvrir(string chemin)
        {
            var h = CreateFileW(chemin, 0xC0000000, 3, IntPtr.Zero, 3, 0x40000000, IntPtr.Zero);
            if (!h.IsInvalid) return h;
            h.Dispose();
            return null;
        }

        public static bool Decrire(SafeFileHandle h, out ushort vid, out ushort pid, out ushort page, out ushort usage, out int sortie)
        {
            vid = pid = page = usage = 0; sortie = 0;
            var a = new HIDD_ATTRIBUTES { Size = Marshal.SizeOf(typeof(HIDD_ATTRIBUTES)) };
            if (!HidD_GetAttributes(h, ref a)) return false;
            vid = a.Vendeur; pid = a.Produit;
            IntPtr p;
            if (!HidD_GetPreparsedData(h, out p)) return false;
            try
            {
                HIDP_CAPS c;
                if (HidP_GetCaps(p, out c) != 0x00110000) return false;   // HIDP_STATUS_SUCCESS
                page = c.Page; usage = c.Usage; sortie = c.LongueurSortie;
                return true;
            }
            finally { HidD_FreePreparsedData(p); }
        }

        public static void Annuler(SafeFileHandle h) { CancelIo(h); }

        const int DIGCF_PRESENT = 2, DIGCF_DEVICEINTERFACE = 0x10;
        [StructLayout(LayoutKind.Sequential)] public struct SP_DEVICE_INTERFACE_DATA { public int cbSize; public Guid Classe; public int Drapeaux; public IntPtr Reserve; }
        [StructLayout(LayoutKind.Sequential)] public struct HIDD_ATTRIBUTES { public int Size; public ushort Vendeur, Produit, Version; }
        [StructLayout(LayoutKind.Sequential)]
        public struct HIDP_CAPS
        {
            public ushort Usage, Page, LongueurEntree, LongueurSortie, LongueurFonction;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)] public ushort[] Reserve;
            public ushort NbLiensCollection, NbBoutonsEntree, NbValeursEntree, NbDonneesEntree, NbBoutonsSortie, NbValeursSortie,
                NbDonneesSortie, NbBoutonsFonction, NbValeursFonction, NbDonneesFonction;
        }
        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g);
        [DllImport("hid.dll")] static extern bool HidD_GetAttributes(SafeFileHandle h, ref HIDD_ATTRIBUTES a);
        [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr p);
        [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr p);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr p, out HIDP_CAPS c);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevs(ref Guid g, string e, IntPtr parent, int drapeaux);
        [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInterfaces(IntPtr liste, IntPtr appareil, ref Guid g, int i, ref SP_DEVICE_INTERFACE_DATA d);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr liste, ref SP_DEVICE_INTERFACE_DATA d, IntPtr detail, int taille, out int requis, IntPtr appareil);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr liste);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFileW(string nom, uint acces, uint partage, IntPtr securite, uint creation, uint drapeaux, IntPtr modele);
        [DllImport("kernel32.dll")] static extern bool CancelIo(SafeFileHandle h);
    }
}
