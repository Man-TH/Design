using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace Design.Natif
{
    // Applications qui utilisent le micro : une session audio active sur un périphérique d'enregistrement
    // (Core Audio). Les avis arrivent sur des fils de Windows ; « signaler » poste un message et la fenêtre
    // relit sur son propre fil. Le registre ConsentStore, utilisé pour la caméra, reste parfois vide pour le
    // micro.
    public sealed class Confidentialite : IDisposable
    {
        const int ENREGISTREMENT = 1, ACTIF = 1, CLSCTX_ALL = 0x17, SESSION_ACTIVE = 1;
        static readonly Guid IID_SESSIONS = new Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F");

        readonly Action signaler;
        readonly Avis avis;
        readonly List<IAudioSessionManager2> gestionnaires = new List<IAudioSessionManager2>();
        readonly List<IAudioSessionControl> suivies = new List<IAudioSessionControl>();
        IMMDeviceEnumerator enumerateur;

        public List<string> Micro { get; private set; }   // noms des applications qui écoutent

        public Confidentialite(Action signaler) { this.signaler = signaler; avis = new Avis(this); Micro = new List<string>(); }

        public void Demarrer()
        {
            try
            {
                enumerateur = (IMMDeviceEnumerator)new EnumerateurAudio();   // une seule classe COM pour cet objet de Windows, partagée avec Son
                enumerateur.RegisterEndpointNotificationCallback(avis);
            }
            catch (Exception e) { Journal.Erreur("Micro : interface audio indisponible : " + e.Message); enumerateur = null; return; }
            Rattacher();
        }

        // Gestionnaire de sessions de chaque périphérique d'enregistrement actif, abonné aux sessions créées.
        void Rattacher()
        {
            Detacher();
            if (enumerateur == null) return;
            IntPtr pc;
            if (enumerateur.EnumAudioEndpoints(ENREGISTREMENT, ACTIF, out pc) != 0 || pc == IntPtr.Zero) return;
            var collection = (IMMDeviceCollection)Marshal.GetObjectForIUnknown(pc);
            Marshal.Release(pc);
            try
            {
                uint n;
                if (collection.GetCount(out n) != 0) return;
                for (uint i = 0; i < n; i++)
                {
                    IMMDevice d;
                    if (collection.Item(i, out d) != 0 || d == null) continue;
                    try
                    {
                        object o; Guid iid = IID_SESSIONS;
                        if (d.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out o) != 0 || o == null) continue;
                        var g = (IAudioSessionManager2)o;
                        // Windows n'annonce les nouvelles sessions qu'après une première énumération.
                        IAudioSessionEnumerator e;
                        if (g.GetSessionEnumerator(out e) == 0 && e != null) Marshal.ReleaseComObject(e);
                        g.RegisterSessionNotification(avis);
                        gestionnaires.Add(g);
                    }
                    finally { Marshal.ReleaseComObject(d); }
                }
            }
            finally { Marshal.ReleaseComObject(collection); }
        }

        void Detacher()
        {
            foreach (var s in suivies) { try { s.UnregisterAudioSessionNotification(avis); } catch (COMException) { } Marshal.ReleaseComObject(s); }
            suivies.Clear();
            foreach (var g in gestionnaires) { try { g.UnregisterSessionNotification(avis); } catch (COMException) { } Marshal.ReleaseComObject(g); }
            gestionnaires.Clear();
        }

        volatile bool peripheriquesChanges;

        // Relit les sessions de tous les périphériques ; vrai si la liste des applications change.
        public bool Relire()
        {
            if (peripheriquesChanges) { peripheriquesChanges = false; Rattacher(); }
            var noms = new List<string>();
            foreach (var s in suivies) { try { s.UnregisterAudioSessionNotification(avis); } catch (COMException) { } Marshal.ReleaseComObject(s); }
            suivies.Clear();
            foreach (var g in gestionnaires)
            {
                IAudioSessionEnumerator e;
                if (g.GetSessionEnumerator(out e) != 0 || e == null) continue;
                try
                {
                    int n;
                    if (e.GetCount(out n) != 0) continue;
                    for (int i = 0; i < n; i++)
                    {
                        IAudioSessionControl c;
                        if (e.GetSession(i, out c) != 0 || c == null) continue;
                        // On s'abonne à chaque session pour savoir quand elle devient inactive.
                        c.RegisterAudioSessionNotification(avis);
                        suivies.Add(c);
                        int etat;
                        if (c.GetState(out etat) != 0 || etat != SESSION_ACTIVE) continue;
                        var c2 = c as IAudioSessionControl2;
                        uint pid;
                        if (c2 == null || c2.GetProcessId(out pid) != 0 || pid == 0) continue;
                        string nom = NomProcessus((int)pid);
                        if (nom != null && !noms.Contains(nom)) noms.Add(nom);
                    }
                }
                finally { Marshal.ReleaseComObject(e); }
            }
            noms.Sort(StringComparer.CurrentCultureIgnoreCase);
            bool change = string.Join("|", noms) != string.Join("|", Micro);
            Micro = noms;
            return change;
        }

        // Description de l'exécutable, sinon son nom de fichier.
        static string NomProcessus(int pid)
        {
            string chemin = Win32.CheminProcessus(pid);
            if (chemin == null) return null;
            try
            {
                var info = System.Diagnostics.FileVersionInfo.GetVersionInfo(chemin);
                if (!string.IsNullOrWhiteSpace(info.FileDescription)) return info.FileDescription.Trim();
            }
            catch (Exception) { }
            return Path.GetFileNameWithoutExtension(chemin);
        }

        public void Dispose()
        {
            Detacher();
            if (enumerateur != null) { enumerateur.UnregisterEndpointNotificationCallback(avis); Marshal.ReleaseComObject(enumerateur); enumerateur = null; }
        }

        // Appelé par Windows sur ses propres fils.
        public sealed class Avis : IAudioSessionNotification, IAudioSessionEvents, IMMNotificationClient
        {
            readonly Confidentialite c;
            public Avis(Confidentialite c) { this.c = c; }
            public int OnSessionCreated(IAudioSessionControl nouvelle) { c.signaler(); return 0; }
            public int OnDisplayNameChanged(string nom, ref Guid contexte) { return 0; }
            public int OnIconPathChanged(string chemin, ref Guid contexte) { return 0; }
            public int OnSimpleVolumeChanged(float volume, bool muet, ref Guid contexte) { return 0; }
            public int OnChannelVolumeChanged(int n, IntPtr volumes, int canal, ref Guid contexte) { return 0; }
            public int OnGroupingParamChanged(ref Guid groupe, ref Guid contexte) { return 0; }
            public int OnStateChanged(int etat) { c.signaler(); return 0; }
            public int OnSessionDisconnected(int raison) { c.signaler(); return 0; }
            public int OnDeviceStateChanged(string id, int etat) { c.peripheriquesChanges = true; c.signaler(); return 0; }
            public int OnDeviceAdded(string id) { return 0; }
            public int OnDeviceRemoved(string id) { return 0; }
            public int OnDefaultDeviceChanged(int flux, int role, string id) { return 0; }
            public int OnPropertyValueChanged(string id, CleePropriete cle) { return 0; }
        }
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out uint n);
        [PreserveSig] int Item(uint i, out IMMDevice peripherique);
    }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IAudioSessionManager2
    {
        [PreserveSig] int GetAudioSessionControl(IntPtr groupe, int drapeaux, out IntPtr controle);
        [PreserveSig] int GetSimpleAudioVolume(IntPtr groupe, int drapeaux, out IntPtr volume);
        [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator sessions);
        [PreserveSig] int RegisterSessionNotification(IAudioSessionNotification avis);
        [PreserveSig] int UnregisterSessionNotification(IAudioSessionNotification avis);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IAudioSessionEnumerator
    {
        [PreserveSig] int GetCount(out int n);
        [PreserveSig] int GetSession(int i, out IAudioSessionControl session);
    }

    [ComImport, Guid("F4B1A599-7266-4319-A8CA-E70ACB11E8CD"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IAudioSessionControl
    {
        [PreserveSig] int GetState(out int etat);
        [PreserveSig] int GetDisplayName(out IntPtr nom);
        [PreserveSig] int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string nom, ref Guid contexte);
        [PreserveSig] int GetIconPath(out IntPtr chemin);
        [PreserveSig] int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string chemin, ref Guid contexte);
        [PreserveSig] int GetGroupingParam(out Guid groupe);
        [PreserveSig] int SetGroupingParam(ref Guid groupe, ref Guid contexte);
        [PreserveSig] int RegisterAudioSessionNotification(IAudioSessionEvents avis);
        [PreserveSig] int UnregisterAudioSessionNotification(IAudioSessionEvents avis);
    }

    // IAudioSessionControl puis IAudioSessionControl2, dans l'ordre de la vtable.
    [ComImport, Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IAudioSessionControl2
    {
        [PreserveSig] int GetState(out int etat);
        [PreserveSig] int GetDisplayName(out IntPtr nom);
        [PreserveSig] int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string nom, ref Guid contexte);
        [PreserveSig] int GetIconPath(out IntPtr chemin);
        [PreserveSig] int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string chemin, ref Guid contexte);
        [PreserveSig] int GetGroupingParam(out Guid groupe);
        [PreserveSig] int SetGroupingParam(ref Guid groupe, ref Guid contexte);
        [PreserveSig] int RegisterAudioSessionNotification(IAudioSessionEvents avis);
        [PreserveSig] int UnregisterAudioSessionNotification(IAudioSessionEvents avis);
        [PreserveSig] int GetSessionIdentifier(out IntPtr id);
        [PreserveSig] int GetSessionInstanceIdentifier(out IntPtr id);
        [PreserveSig] int GetProcessId(out uint pid);
        [PreserveSig] int IsSystemSoundsSession();
        [PreserveSig] int SetDuckingPreference(bool exclure);
    }

    [ComImport, Guid("641DD20B-4D41-49CC-ABA3-174B9477BB08"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IAudioSessionNotification
    {
        [PreserveSig] int OnSessionCreated(IAudioSessionControl nouvelle);
    }

    [ComImport, Guid("24918ACC-64B3-37C1-8CA9-74A66E9957A8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IAudioSessionEvents
    {
        [PreserveSig] int OnDisplayNameChanged([MarshalAs(UnmanagedType.LPWStr)] string nom, ref Guid contexte);
        [PreserveSig] int OnIconPathChanged([MarshalAs(UnmanagedType.LPWStr)] string chemin, ref Guid contexte);
        [PreserveSig] int OnSimpleVolumeChanged(float volume, bool muet, ref Guid contexte);
        [PreserveSig] int OnChannelVolumeChanged(int n, IntPtr volumes, int canal, ref Guid contexte);
        [PreserveSig] int OnGroupingParamChanged(ref Guid groupe, ref Guid contexte);
        [PreserveSig] int OnStateChanged(int etat);
        [PreserveSig] int OnSessionDisconnected(int raison);
    }
}
