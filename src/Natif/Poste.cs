using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace Design.Natif
{
    // Processeur, mémoire, carte graphique et disque du système. Un relevé prend moins d'une milliseconde. La
    // charge et la mémoire vidéo viennent des compteurs de performance, la température de l'interface noyau
    // de l'affichage (D3DKMT).
    public sealed class Volume { public string Nom; public ulong Total, Libre; }

    public sealed class Poste : IDisposable
    {
        public float Processeur { get; private set; }          // part de 0 à 1 ; -1 avant le second relevé
        public ulong MemoireTotale { get; private set; }
        public ulong MemoireUtilisee { get; private set; }
        public string Carte { get; private set; }              // nom de la carte graphique principale, ou null
        public float CarteCharge { get; private set; }         // part de 0 à 1 du moteur le plus chargé ; -1 inconnue
        public float CarteTemperature { get; private set; }    // °C ; -1 inconnue
        public ulong MemoireVideoTotale { get; private set; }
        public ulong MemoireVideoUtilisee { get; private set; }
        public readonly List<Volume> Disques = new List<Volume>();   // disques internes prêts, dans l'ordre des lettres

        long inactif0, noyau0, utilisateur0;
        uint luidBas; int luidHaut; uint adaptateur;
        IntPtr requete, moteurs, memoireCarte;

        public Poste()
        {
            Processeur = -1; CarteCharge = -1; CarteTemperature = -1;
            ChoisirCarte();
            if (PdhOpenQuery(null, IntPtr.Zero, out requete) == 0)
            {
                PdhAddEnglishCounter(requete, @"\GPU Engine(*)\Utilization Percentage", IntPtr.Zero, out moteurs);
                PdhAddEnglishCounter(requete, @"\GPU Adapter Memory(*)\Dedicated Usage", IntPtr.Zero, out memoireCarte);
                PdhCollectQueryData(requete);   // les taux se calculent entre deux collectes
            }
        }

        public void Relire()
        {
            LireProcesseur();
            var m = new ETATMEMOIRE { Taille = (uint)Marshal.SizeOf(typeof(ETATMEMOIRE)) };
            if (GlobalMemoryStatusEx(ref m)) { MemoireTotale = m.Totale; MemoireUtilisee = m.Totale - m.Disponible; }
            LireCarte();
            Disques.Clear();
            foreach (var d in DriveInfo.GetDrives())
            {
                if (d.DriveType != DriveType.Fixed) continue;
                try { if (d.IsReady && d.TotalSize > 0) Disques.Add(new Volume { Nom = d.Name.TrimEnd('\\'), Total = (ulong)d.TotalSize, Libre = (ulong)d.AvailableFreeSpace }); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        void LireProcesseur()
        {
            long i, n, u;
            if (!Win32.GetSystemTimes(out i, out n, out u)) return;
            long di = i - inactif0, dt = (n - noyau0) + (u - utilisateur0);   // le temps noyau compte l'inactivité
            if (inactif0 != 0 && dt > 0) Processeur = Math.Max(0, Math.Min(1, 1 - di / (float)dt));
            inactif0 = i; noyau0 = n; utilisateur0 = u;
        }

        // Carte principale : celle qui a le plus de mémoire dédiée, hors rendu logiciel.
        void ChoisirCarte()
        {
            IDXGIFactory1 f = null;
            try
            {
                var g = typeof(IDXGIFactory1).GUID;
                if (CreateDXGIFactory1(ref g, out f) != 0) return;
                ulong meilleure = 0;
                for (uint i = 0; i < 16; i++)
                {
                    IDXGIAdapter1 a;
                    if (f.EnumAdapters1(i, out a) != 0) break;
                    try
                    {
                        DESCRIPTION d;
                        if (a.GetDesc1(out d) != 0 || (d.Drapeaux & 2) != 0) continue;   // 2 : adaptateur logiciel
                        ulong m = d.MemoireDediee.ToUInt64();
                        if (m <= meilleure) continue;
                        meilleure = m; Carte = d.Nom; MemoireVideoTotale = m; luidBas = d.LuidBas; luidHaut = d.LuidHaut;
                    }
                    finally { Marshal.ReleaseComObject(a); }
                }
                if (Carte == null) return;
                var o = new OUVERTURE { LuidBas = luidBas, LuidHaut = luidHaut };
                if (D3DKMTOpenAdapterFromLuid(ref o) == 0) adaptateur = o.Adaptateur;
            }
            catch (Exception e) { Journal.Erreur("Poste : carte graphique illisible : " + e.Message); Carte = null; }
            finally { if (f != null) Marshal.ReleaseComObject(f); }
        }

        void LireCarte()
        {
            if (Carte == null) return;
            if (adaptateur != 0)
            {
                int t = Marshal.SizeOf(typeof(PERFORMANCES));
                IntPtr p = Marshal.AllocHGlobal(t);
                try
                {
                    Marshal.StructureToPtr(new PERFORMANCES(), p, false);
                    var q = new REQUETE { Adaptateur = adaptateur, Type = KMTQAITYPE_ADAPTERPERFDATA, Donnees = p, Taille = (uint)t };
                    if (D3DKMTQueryAdapterInfo(ref q) == 0)
                    {
                        var perf = (PERFORMANCES)Marshal.PtrToStructure(p, typeof(PERFORMANCES));
                        CarteTemperature = perf.Temperature > 0 ? perf.Temperature / 10f : -1;   // dixièmes de degré
                    }
                }
                finally { Marshal.FreeHGlobal(p); }
            }
            if (requete == IntPtr.Zero || PdhCollectQueryData(requete) != 0) return;
            string luid = "luid_0x" + ((uint)luidHaut).ToString("X8") + "_0x" + luidBas.ToString("X8");
            // Somme par type de moteur (3D, calcul, copie, vidéo) ; on garde le plus chargé, comme le
            // Gestionnaire des tâches.
            var parType = new Dictionary<string, double>();
            foreach (var e in Valeurs(moteurs))
            {
                if (e.Key.IndexOf(luid, StringComparison.OrdinalIgnoreCase) < 0) continue;
                int k = e.Key.IndexOf("engtype_", StringComparison.Ordinal);
                if (k < 0) continue;
                string type = e.Key.Substring(k + 8);
                double s; parType.TryGetValue(type, out s); parType[type] = s + e.Value;
            }
            double max = 0;
            foreach (var v in parType.Values) max = Math.Max(max, v);
            CarteCharge = parType.Count > 0 ? (float)Math.Min(1, max / 100) : -1;
            foreach (var e in Valeurs(memoireCarte))
                if (e.Key.IndexOf(luid, StringComparison.OrdinalIgnoreCase) >= 0) { MemoireVideoUtilisee = (ulong)e.Value; break; }
        }

        static List<KeyValuePair<string, double>> Valeurs(IntPtr compteur)
        {
            var l = new List<KeyValuePair<string, double>>();
            if (compteur == IntPtr.Zero) return l;
            uint taille = 0, n;
            PdhGetFormattedCounterArray(compteur, PDH_FMT_DOUBLE, ref taille, out n, IntPtr.Zero);
            if (taille == 0) return l;
            IntPtr t = Marshal.AllocHGlobal((int)taille);
            try
            {
                if (PdhGetFormattedCounterArray(compteur, PDH_FMT_DOUBLE, ref taille, out n, t) != 0) return l;
                int pas = IntPtr.Size + 16;   // nom, puis état sur 4 octets, 4 de remplissage et la valeur double
                for (int i = 0; i < n; i++)
                {
                    IntPtr e = t + i * pas;
                    if (Marshal.ReadInt32(e + IntPtr.Size) != 0) continue;   // valeur invalide pour cette instance
                    l.Add(new KeyValuePair<string, double>(Marshal.PtrToStringUni(Marshal.ReadIntPtr(e)), BitConverter.Int64BitsToDouble(Marshal.ReadInt64(e + IntPtr.Size + 8))));
                }
            }
            finally { Marshal.FreeHGlobal(t); }
            return l;
        }

        public void Dispose()
        {
            if (requete != IntPtr.Zero) { PdhCloseQuery(requete); requete = IntPtr.Zero; }
            if (adaptateur != 0) { var f = new FERMETURE { Adaptateur = adaptateur }; D3DKMTCloseAdapter(ref f); adaptateur = 0; }
        }

        // ---------- appels à Windows ----------

        [StructLayout(LayoutKind.Sequential)] struct ETATMEMOIRE { public uint Taille, Charge; public ulong Totale, Disponible, PagesTotal, PagesDispo, VirtuelleTotale, VirtuelleDispo, Etendue; }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref ETATMEMOIRE m);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DESCRIPTION
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Nom;
            public uint Fabricant, Modele, SousSysteme, Revision;
            public UIntPtr MemoireDediee, MemoireSystemeDediee, MemoirePartagee;
            public uint LuidBas; public int LuidHaut; public uint Drapeaux;
        }
        [ComImport, Guid("770aae78-f26f-4dba-a829-253c83d1b387"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDXGIFactory1
        {
            void SetPrivateData(); void SetPrivateDataInterface(); void GetPrivateData(); void GetParent();
            void EnumAdapters(); void MakeWindowAssociation(); void GetWindowAssociation(); void CreateSwapChain(); void CreateSoftwareAdapter();
            [PreserveSig] int EnumAdapters1(uint i, out IDXGIAdapter1 a);
        }
        [ComImport, Guid("29038f61-3839-4626-91fd-086879011a05"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDXGIAdapter1
        {
            void SetPrivateData(); void SetPrivateDataInterface(); void GetPrivateData(); void GetParent();
            void EnumOutputs(); void GetDesc(); void CheckInterfaceSupport();
            [PreserveSig] int GetDesc1(out DESCRIPTION d);
        }
        [DllImport("dxgi.dll")] static extern int CreateDXGIFactory1(ref Guid g, out IDXGIFactory1 f);

        const int KMTQAITYPE_ADAPTERPERFDATA = 62;
        [StructLayout(LayoutKind.Sequential)] struct OUVERTURE { public uint LuidBas; public int LuidHaut; public uint Adaptateur; }
        [StructLayout(LayoutKind.Sequential)] struct FERMETURE { public uint Adaptateur; }
        [StructLayout(LayoutKind.Sequential)] struct REQUETE { public uint Adaptateur; public int Type; public IntPtr Donnees; public uint Taille; }
        [StructLayout(LayoutKind.Sequential, Pack = 8)]
        struct PERFORMANCES
        {
            public uint IndexPhysique; public ulong FreqMemoire, FreqMemoireMax, FreqMemoireMaxSurcadencee, BandeMemoire, BandePcie;
            public uint Ventilateur, Puissance, Temperature; public byte ForcageAlimentation;
        }
        [DllImport("gdi32.dll")] static extern int D3DKMTOpenAdapterFromLuid(ref OUVERTURE o);
        [DllImport("gdi32.dll")] static extern int D3DKMTCloseAdapter(ref FERMETURE f);
        [DllImport("gdi32.dll")] static extern int D3DKMTQueryAdapterInfo(ref REQUETE r);

        const uint PDH_FMT_DOUBLE = 0x200;
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhOpenQuery(string source, IntPtr utilisateur, out IntPtr requete);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhAddEnglishCounter(IntPtr requete, string chemin, IntPtr utilisateur, out IntPtr compteur);
        [DllImport("pdh.dll")] static extern int PdhCollectQueryData(IntPtr requete);
        [DllImport("pdh.dll")] static extern int PdhCloseQuery(IntPtr requete);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhGetFormattedCounterArray(IntPtr compteur, uint format, ref uint taille, out uint n, IntPtr tampon);
    }
}
