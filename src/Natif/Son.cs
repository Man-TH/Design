using System;
using System.Runtime.InteropServices;

namespace Design.Natif
{
    // Volume et silence de la sortie par défaut (Core Audio). Les avis arrivent sur un fil de Windows ;
    // « signaler » poste un message et la fenêtre relit sur le sien.
    public sealed class Son : IDisposable
    {
        const int RENDU = 0, CAPTURE = 1, CONSOLE = 0, CLSCTX_ALL = 0x17;
        static readonly Guid IID_VOLUME = new Guid("5CDF2C82-841E-4546-9722-0CF74078229A");

        readonly Action signaler;
        readonly Avis avis;
        readonly int flux;                                // RENDU (sortie) ou CAPTURE (micro)
        IMMDeviceEnumerator enumerateur;
        IAudioEndpointVolume volume;
        volatile bool peripheriqueChange = true;
        bool sortie = true;

        public bool Disponible { get { return volume != null; } }
        public string NomSortie { get; private set; }     // nom de la sortie par défaut (« Casque », « Haut-parleurs »…)
        public int ChangementsDeSortie { get; private set; }   // nombre de changements de sortie depuis le démarrage
        string idSortie;
        public float Niveau { get; private set; }
        public bool Muet { get; private set; }

        public Son(Action signaler) : this(signaler, false) { }

        // Coupe ou rétablit le périphérique. Faux si Windows refuse.
        public bool Couper(bool muet)
        {
            if (volume == null) return false;
            var contexte = Guid.Empty;
            return volume.SetMute(muet, ref contexte) >= 0;
        }

        // Niveau de Windows à l'instant, de 0 à 1. L'écrire rétablit le son, comme les touches du clavier.
        public float NiveauDirect
        {
            get { float n; return volume != null && volume.GetMasterVolumeLevelScalar(out n) == 0 ? n : 0; }
            set
            {
                if (volume == null) return;
                var contexte = Guid.Empty;
                volume.SetMasterVolumeLevelScalar(Math.Max(0, Math.Min(1, value)), ref contexte);
                if (value > 0 && Muet) volume.SetMute(false, ref contexte);
            }
        }

        // capture : suit le micro par défaut au lieu de la sortie.
        public Son(Action signaler, bool capture) { this.signaler = signaler; flux = capture ? CAPTURE : RENDU; avis = new Avis(this); }

        public void Demarrer()
        {
            try
            {
                enumerateur = (IMMDeviceEnumerator)new EnumerateurAudio();
                enumerateur.RegisterEndpointNotificationCallback(avis);
            }
            catch (Exception e) { Journal.Erreur("Son : interface audio indisponible : " + e.Message); enumerateur = null; }
            Relire();
        }

        // Icône de la barre : coupé, puis trois paliers, comme la barre des tâches.
        public static string Glyphe(bool disponible, float niveau, bool muet)
        {
            if (!disponible || muet) return "";
            if (niveau < .005f) return "";
            if (niveau < .34f) return "";
            if (niveau < .67f) return "";
            return "";
        }

        // Relit le périphérique par défaut et son état ; vrai si l'affichage doit changer.
        public bool Relire()
        {
            if (enumerateur == null) return false;
            if (peripheriqueChange) { peripheriqueChange = false; Rattacher(); }
            float n = 0; bool m = false;
            if (volume != null)
            {
                if (volume.GetMasterVolumeLevelScalar(out n) != 0) n = 0;
                if (volume.GetMute(out m) != 0) m = false;
            }
            bool change = Glyphe(Disponible, n, m) != Glyphe(Disponible, Niveau, Muet) || m != Muet
                          || (int)Math.Round(n * 100) != (int)Math.Round(Niveau * 100);
            Niveau = n; Muet = m;
            return change;
        }

        void Rattacher()
        {
            Detacher();
            IMMDevice d;
            int hr = enumerateur.GetDefaultAudioEndpoint(flux, CONSOLE, out d);
            // Un retrait de sortie arrive en rafale : on ne note que le passage à « aucune sortie ».
            if (hr != 0 || d == null) { if (sortie) Journal.Info("Son : aucun" + (flux == CAPTURE ? " micro" : "e sortie audio") + " (0x" + hr.ToString("X8") + ")"); sortie = false; return; }
            sortie = true;
            try
            {
                string id = Identifiant(d);
                if (idSortie != null && id != idSortie) ChangementsDeSortie++;
                idSortie = id;
                NomSortie = NomConvivial(d);
                object o; Guid iid = IID_VOLUME;
                if (d.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out o) == 0 && o != null)
                {
                    volume = (IAudioEndpointVolume)o;
                    volume.RegisterControlChangeNotify(avis);
                }
            }
            finally { Marshal.ReleaseComObject(d); }
        }

        // Nom convivial du périphérique.
        static readonly Applications.CleProp NomPeripherique = new Applications.CleProp { Format = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), Id = 14 };

        static string NomConvivial(IMMDevice d)
        {
            Applications.IPropertyStore magasin;
            if (d.OpenPropertyStore(0, out magasin) != 0 || magasin == null) return null;
            try
            {
                var cle = NomPeripherique; Applications.Valeur v;
                if (magasin.GetValue(ref cle, out v) != 0) return null;
                try { return v.Type == 31 && v.Pointeur != IntPtr.Zero ? Marshal.PtrToStringUni(v.Pointeur) : null; }
                finally { Applications.PropVariantClear(ref v); }
            }
            finally { Marshal.ReleaseComObject(magasin); }
        }

        static string Identifiant(IMMDevice d)
        {
            IntPtr p;
            if (d.GetId(out p) != 0 || p == IntPtr.Zero) return null;
            try { return Marshal.PtrToStringUni(p); } finally { Marshal.FreeCoTaskMem(p); }
        }

        void Detacher()
        {
            if (volume == null) return;
            volume.UnregisterControlChangeNotify(avis);
            Marshal.ReleaseComObject(volume);
            volume = null;
        }

        public void Dispose()
        {
            Detacher();
            if (enumerateur != null) { enumerateur.UnregisterEndpointNotificationCallback(avis); Marshal.ReleaseComObject(enumerateur); enumerateur = null; }
        }

        // Appelé par Windows sur ses propres fils.
        public sealed class Avis : IAudioEndpointVolumeCallback, IMMNotificationClient
        {
            readonly Son son;
            public Avis(Son son) { this.son = son; }
            public int OnNotify(IntPtr donnees) { son.signaler(); return 0; }
            public int OnDeviceStateChanged(string id, int etat) { son.peripheriqueChange = true; son.signaler(); return 0; }
            public int OnDeviceAdded(string id) { return 0; }
            public int OnDeviceRemoved(string id) { return 0; }
            public int OnDefaultDeviceChanged(int flux, int role, string id)
            {
                if (flux == son.flux && role == CONSOLE) { son.peripheriqueChange = true; son.signaler(); }
                return 0;
            }
            public int OnPropertyValueChanged(string id, CleePropriete cle) { return 0; }
        }
    }

    [StructLayout(LayoutKind.Sequential)] public struct CleePropriete { public Guid Format; public int Numero; }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class EnumerateurAudio { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flux, int etats, out IntPtr collection);
        [PreserveSig] int GetDefaultAudioEndpoint(int flux, int role, out IMMDevice peripherique);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice peripherique);
        [PreserveSig] int RegisterEndpointNotificationCallback(IMMNotificationClient client);
        [PreserveSig] int UnregisterEndpointNotificationCallback(IMMNotificationClient client);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int contexte, IntPtr parametres, [MarshalAs(UnmanagedType.IUnknown)] out object obtenu);
        [PreserveSig] int OpenPropertyStore(int acces, out Applications.IPropertyStore magasin);
        [PreserveSig] int GetId(out IntPtr id);

    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IAudioEndpointVolumeCallback avis);
        [PreserveSig] int UnregisterControlChangeNotify(IAudioEndpointVolumeCallback avis);
        [PreserveSig] int GetChannelCount(out int n);
        [PreserveSig] int SetMasterVolumeLevel(float db, ref Guid contexte);
        [PreserveSig] int SetMasterVolumeLevelScalar(float niveau, ref Guid contexte);
        [PreserveSig] int GetMasterVolumeLevel(out float db);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float niveau);
        [PreserveSig] int SetChannelVolumeLevel(int canal, float db, ref Guid contexte);
        [PreserveSig] int SetChannelVolumeLevelScalar(int canal, float niveau, ref Guid contexte);
        [PreserveSig] int GetChannelVolumeLevel(int canal, out float db);
        [PreserveSig] int GetChannelVolumeLevelScalar(int canal, out float niveau);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool muet, ref Guid contexte);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool muet);
    }

    [ComImport, Guid("657804FA-D6AD-4496-8A60-352752AF4F89"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IAudioEndpointVolumeCallback
    {
        [PreserveSig] int OnNotify(IntPtr donnees);
    }

    [ComImport, Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMMNotificationClient
    {
        [PreserveSig] int OnDeviceStateChanged([MarshalAs(UnmanagedType.LPWStr)] string id, int etat);
        [PreserveSig] int OnDeviceAdded([MarshalAs(UnmanagedType.LPWStr)] string id);
        [PreserveSig] int OnDeviceRemoved([MarshalAs(UnmanagedType.LPWStr)] string id);
        [PreserveSig] int OnDefaultDeviceChanged(int flux, int role, [MarshalAs(UnmanagedType.LPWStr)] string id);
        [PreserveSig] int OnPropertyValueChanged([MarshalAs(UnmanagedType.LPWStr)] string id, CleePropriete cle);
    }
}
