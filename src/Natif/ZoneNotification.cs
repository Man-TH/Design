using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using Design.Interface;

namespace Design.Natif
{
    public sealed class IconeNotification
    {
        public IntPtr Hwnd; public uint Uid; public Guid Guid; public uint Message; public uint Version;
        public string Bulle = ""; public ImagePixels Image; public bool Cachee;
    }

    // Reçoit les icônes de notification sans toucher à l'Explorateur. Les applications cherchent la barre des
    // tâches par sa classe, « Shell_TrayWnd » : on place une fenêtre de ce nom devant la vraie. Chaque
    // message est relayé à l'Explorateur, qui reste à jour et reprend la main à l'arrêt.
    public sealed class ZoneNotification : IDisposable
    {
        const int DONNEES_BARRE = 0, DONNEES_ICONE = 1, DONNEES_POSITION = 3;
        const uint NIM_ADD = 0, NIM_MODIFY = 1, NIM_DELETE = 2, NIM_SETVERSION = 4;
        const uint NIF_MESSAGE = 1, NIF_ICON = 2, NIF_TIP = 4, NIF_STATE = 8, NIF_GUID = 0x20;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct NOTIFYICONDATA32
        {
            public int cbSize; public uint hWnd, uID, uFlags, uCallbackMessage, hIcon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
            public int dwState, dwStateMask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
            public uint uVersion;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
            public int dwInfoFlags; public Guid guidItem; public uint hBalloonIcon;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct SHELLTRAYDATA { public int dwSignature; public uint dwMessage; public NOTIFYICONDATA32 nid; }
        [StructLayout(LayoutKind.Sequential)]
        struct IDENTIFIANTICONE { public int dwMagic, dwMessage, cbSize, dwPadding; public uint hWnd, uID; public Guid guidItem; }

        // Contenu d'un message d'icône, copié en mémoire gérée pour pouvoir essayer Traiter sans fenêtre.
        public struct Donnees
        {
            public IntPtr Hwnd; public uint Uid, Drapeaux, Message, Version; public IntPtr HIcone;
            public string Bulle; public int Etat; public Guid Guid;
        }

        public readonly List<IconeNotification> Icones = new List<IconeNotification>();
        public event Action Change;
        public IntPtr Fenetre { get; private set; }
        public Win32.RECT Ancre;   // position des icônes à donner aux applications
        readonly Func<IntPtr, ImagePixels> convertir;
        IntPtr enfant, explorateur;
        Win32.WndProc procedure;
        public static readonly int MessageBarreCreee = Win32.RegisterWindowMessage("TaskbarCreated");

        public ZoneNotification(Func<IntPtr, ImagePixels> convertir) { this.convertir = convertir; }

        public void Demarrer(Win32.RECT place)
        {
            procedure = Journal.Chronometrer("zone de notification", Procedure);
            IntPtr inst = Win32.GetModuleHandle(null);
            foreach (string c in new[] { "Shell_TrayWnd", "TrayNotifyWnd" })
            {
                var wc = new Win32.WNDCLASSEX { cbSize = Marshal.SizeOf(typeof(Win32.WNDCLASSEX)), style = 8, lpfnWndProc = procedure, hInstance = inst, lpszClassName = c };
                if (Win32.RegisterClassEx(ref wc) == 0) Journal.Erreur("Classe " + c + " refusée : " + Marshal.GetLastWin32Error());
            }
            Fenetre = Win32.CreateWindowEx(Win32.WS_EX_TOPMOST | Win32.WS_EX_TOOLWINDOW, "Shell_TrayWnd", "",
                Win32.WS_POPUP | 0x02000000 | 0x04000000, place.Left, place.Top, place.Largeur, place.Hauteur, IntPtr.Zero, IntPtr.Zero, inst, IntPtr.Zero);
            enfant = Win32.CreateWindowEx(0, "TrayNotifyWnd", null, 0x40000000 | 0x02000000 | 0x04000000,
                0, 0, place.Largeur, place.Hauteur, Fenetre, IntPtr.Zero, inst, IntPtr.Zero);
            Ancre = place;
            explorateur = TrouverExplorateur();
            if (explorateur != IntPtr.Zero)
                Win32.SetWindowPos(explorateur, new IntPtr(1), 0, 0, 0, 0, Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
            Reaffirmer();
            Journal.Info("Zone de notification ouverte");
            AnnoncerBientot();
        }

        // Chaque demande de place nous écarte un instant derrière l'Explorateur (BarreReservee), et une icône
        // envoyée à ce moment lui échappe. Une fois les demandes calmées, 300 ms, on repasse en tête et on
        // redemande les icônes.
        const int MINUTERIE_ANNONCE = 1;
        const uint DELAI_ANNONCE = 300;

        // Appelable depuis n'importe quel fil ; une minuterie, elle, ne s'arme que sur celui de la fenêtre.
        public void AnnoncerBientot()
        {
            if (Fenetre != IntPtr.Zero) Win32.PostMessage(Fenetre, MessageAnnonce, IntPtr.Zero, IntPtr.Zero);
        }
        static readonly int MessageAnnonce = Win32.RegisterWindowMessage("Design.ZoneNotification.Annonce");

        // Sert aussi après un redémarrage de l'Explorateur, dont la nouvelle barre a pu recevoir des icônes
        // avant nous.
        public void Annoncer()
        {
            if (Fenetre == IntPtr.Zero) return;
            Win32.KillTimer(Fenetre, new IntPtr(MINUTERIE_ANNONCE));
            explorateur = TrouverExplorateur();
            Reaffirmer();
            Win32.SendNotifyMessage(Win32.HWND_BROADCAST, MessageBarreCreee, IntPtr.Zero, IntPtr.Zero);
            Journal.Info("Zone de notification : icônes redemandées");
        }

        IntPtr TrouverExplorateur()
        {
            IntPtr h = IntPtr.Zero;
            while ((h = Win32.FindWindowEx(IntPtr.Zero, h, "Shell_TrayWnd", null)) != IntPtr.Zero)
                if (h != Fenetre) return h;
            return IntPtr.Zero;
        }

        // Notre fenêtre doit rester la première trouvée. Vérifié à chaque changement de premier plan.
        public void Reaffirmer()
        {
            if (Fenetre == IntPtr.Zero || ecartee) return;
            if (Win32.FindWindow("Shell_TrayWnd", null) != Fenetre)
                Win32.SetWindowPos(Fenetre, Win32.HWND_TOPMOST, 0, 0, 0, 0, Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
        }

        // Passe derrière la barre de l'Explorateur, le temps d'une demande de place, puis revient. Entre les deux,
        // un changement de premier plan ne nous remet pas en tête.
        volatile bool ecartee;
        public void Revenir() { ecartee = false; Reaffirmer(); }
        public void Ecarter()
        {
            ecartee = true;
            if (Fenetre != IntPtr.Zero) Win32.SetWindowPos(Fenetre, new IntPtr(1), 0, 0, 0, 0, Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
        }

        // L'Explorateur ignore nos propres demandes de place quand elles passent par ici : on les refuse, et
        // BarreReservee les refait. Vrai une seule fois par demande refusée.
        volatile bool interceptee;
        public bool Interceptee() { bool oui = interceptee; interceptee = false; return oui; }

        // Demande de barre réservée : taille, puis fenêtre qui demande, sur 32 bits chacune.
        public static bool DeNous(IntPtr demande, int taille)
        {
            if (taille < 8) return false;
            int pid; Win32.GetWindowThreadProcessId(new IntPtr(Marshal.ReadInt32(demande, 4)), out pid);
            return pid == NotreProcessus;
        }
        static readonly int NotreProcessus = System.Diagnostics.Process.GetCurrentProcess().Id;

        IntPtr Procedure(IntPtr h, int msg, IntPtr w, IntPtr l)
        {
            try
            {
                if (msg == Win32.WM_TIMER && (long)w == MINUTERIE_ANNONCE) { Annoncer(); return IntPtr.Zero; }
                if (msg == MessageAnnonce) { Win32.SetTimer(Fenetre, new IntPtr(MINUTERIE_ANNONCE), DELAI_ANNONCE, IntPtr.Zero); return IntPtr.Zero; }
                if (msg == Win32.WM_COPYDATA && l != IntPtr.Zero)
                {
                    var cd = (Win32.COPYDATASTRUCT)Marshal.PtrToStructure(l, typeof(Win32.COPYDATASTRUCT));
                    int type = (int)(long)cd.dwData;
                    if (type == DONNEES_ICONE && cd.cbData >= Marshal.SizeOf(typeof(SHELLTRAYDATA)) - 4)
                    {
                        var std = (SHELLTRAYDATA)Marshal.PtrToStructure(cd.lpData, typeof(SHELLTRAYDATA));
                        bool ok = Traiter(std.dwMessage, Lire(std.nid));
                        RelayerIcone(w, cd);
                        return new IntPtr(ok ? 1 : 0);
                    }
                    if (type == DONNEES_POSITION && cd.cbData >= Marshal.SizeOf(typeof(IDENTIFIANTICONE)))
                    {
                        var id = (IDENTIFIANTICONE)Marshal.PtrToStructure(cd.lpData, typeof(IDENTIFIANTICONE));
                        return id.dwMessage == 1 ? DeuxMots(Ancre.Left, Ancre.Top) : DeuxMots(Ancre.Right, Ancre.Bottom);
                    }
                    if (type == DONNEES_BARRE && DeNous(cd.lpData, cd.cbData))
                    {
                        interceptee = true;
                        return IntPtr.Zero;
                    }
                    return Relayer(h, msg, w, l);   // barres réservées et le reste : l'Explorateur répond
                }
                if (msg == Win32.WM_WINDOWPOSCHANGED && h == Fenetre)
                {
                    // La fenêtre reste invisible : seule sa place dans l'ordre des fenêtres compte.
                    long style = (long)Win32.GetWindowLongPtr(h, -16);
                    if ((style & 0x10000000) != 0) Win32.SetWindowLongPtr(h, -16, new IntPtr(style & ~0x10000000L));
                }
                if (msg == Win32.WM_ACTIVATEAPP || msg == Win32.WM_COMMAND || msg >= Win32.WM_USER)
                    return Relayer(h, msg, w, l);
            }
            catch (Exception e) { Journal.Erreur("Zone de notification : " + e); }
            return Win32.DefWindowProc(h, msg, w, l);
        }

        // Icônes copiées pour l'Explorateur, dans l'ordre, sur un fil à part : sa réponse ne sert pas, et l'attendre
        // figerait Design chaque fois qu'il est occupé.
        readonly BlockingCollection<KeyValuePair<IntPtr, byte[]>> relais = new BlockingCollection<KeyValuePair<IntPtr, byte[]>>();
        Thread filRelais;

        void RelayerIcone(IntPtr emetteur, Win32.COPYDATASTRUCT cd)
        {
            if (explorateur == IntPtr.Zero || !Win32.IsWindow(explorateur)) explorateur = TrouverExplorateur();
            if (explorateur == IntPtr.Zero) return;
            var octets = new byte[cd.cbData];
            Marshal.Copy(cd.lpData, octets, 0, octets.Length);
            if (filRelais == null) { filRelais = new Thread(BoucleRelais) { IsBackground = true, Name = "Relais des icônes" }; filRelais.Start(); }
            relais.Add(new KeyValuePair<IntPtr, byte[]>(emetteur, octets));
        }

        void BoucleRelais()
        {
            foreach (var m in relais.GetConsumingEnumerable())
            {
                var donnees = GCHandle.Alloc(m.Value, GCHandleType.Pinned);
                var cd = new Win32.COPYDATASTRUCT { dwData = new IntPtr(DONNEES_ICONE), cbData = m.Value.Length, lpData = donnees.AddrOfPinnedObject() };
                IntPtr p = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(Win32.COPYDATASTRUCT)));
                try
                {
                    Marshal.StructureToPtr(cd, p, false);
                    IntPtr r;
                    Win32.SendMessageTimeout(explorateur, Win32.WM_COPYDATA, m.Key, p, Win32.SMTO_ABORTIFHUNG, 2000, out r);
                }
                finally { Marshal.FreeHGlobal(p); donnees.Free(); }
            }
        }

        IntPtr Relayer(IntPtr h, int msg, IntPtr w, IntPtr l)
        {
            if (explorateur == IntPtr.Zero || !Win32.IsWindow(explorateur)) explorateur = TrouverExplorateur();
            if (explorateur == IntPtr.Zero) return Win32.DefWindowProc(h, msg, w, l);
            if (msg == Win32.WM_USER + 372) { Win32.PostMessage(explorateur, msg, w, l); return IntPtr.Zero; }
            IntPtr r;
            Win32.SendMessageTimeout(explorateur, msg, w, l, Win32.SMTO_ABORTIFHUNG, 2000, out r);
            return r;
        }

        static IntPtr DeuxMots(int bas, int haut) { return new IntPtr((bas & 0xFFFF) | (haut << 16)); }

        static Donnees Lire(NOTIFYICONDATA32 n)
        {
            return new Donnees
            {
                Hwnd = new IntPtr((int)n.hWnd), Uid = n.uID, Drapeaux = n.uFlags, Message = n.uCallbackMessage,
                Version = n.uVersion, HIcone = new IntPtr((int)n.hIcon), Bulle = n.szTip, Etat = n.dwState, Guid = n.guidItem
            };
        }

        IconeNotification Trouver(Donnees d)
        {
            foreach (var i in Icones)
                if ((i.Hwnd == d.Hwnd && i.Uid == d.Uid && d.Hwnd != IntPtr.Zero) || (d.Guid != Guid.Empty && i.Guid == d.Guid))
                    return i;
            return null;
        }

        // Ajout, modification, retrait et version d'une icône.
        public bool Traiter(uint message, Donnees d)
        {
            if (d.Hwnd == IntPtr.Zero && (d.Guid == Guid.Empty || message == NIM_ADD)) return false;
            var icone = Trouver(d);
            bool ok = true;
            if (message == NIM_ADD || message == NIM_MODIFY)
            {
                bool nouvelle = icone == null;
                if (nouvelle) icone = new IconeNotification();
                if ((d.Drapeaux & NIF_STATE) != 0) icone.Cachee = (d.Etat & 1) != 0;
                if ((d.Drapeaux & NIF_TIP) != 0 && !string.IsNullOrEmpty(d.Bulle)) icone.Bulle = d.Bulle;
                if ((d.Drapeaux & NIF_ICON) != 0) icone.Image = d.HIcone == IntPtr.Zero ? null : convertir(d.HIcone);
                if (d.Hwnd != IntPtr.Zero) { icone.Hwnd = d.Hwnd; icone.Uid = d.Uid; }
                if ((d.Drapeaux & NIF_GUID) != 0) icone.Guid = d.Guid;
                if ((d.Drapeaux & NIF_MESSAGE) != 0) icone.Message = d.Message;
                if (nouvelle)
                {
                    if (d.Hwnd == IntPtr.Zero) return false;
                    Icones.Add(icone);
                    ok = message == NIM_ADD;   // modifier une icône inconnue l'ajoute, mais Windows répond « échec »
                }
            }
            else if (message == NIM_DELETE)
            {
                if (icone == null) return false;
                Icones.Remove(icone);
            }
            else if (message == NIM_SETVERSION)
            {
                if (d.Version > 4 || icone == null) return false;
                icone.Version = d.Version;
            }
            if (Change != null) Change();
            return ok;
        }

        // Retire les icônes des applications fermées sans prévenir.
        public void Nettoyer()
        {
            int avant = Icones.Count;
            Icones.RemoveAll(i => !Win32.IsWindow(i.Hwnd));
            if (Icones.Count != avant && Change != null) Change();
        }

        // Transmet un clic, dans le format attendu par la version de l'icône. x, y : point d'ancrage à
        // l'écran.
        public static void Cliquer(IconeNotification i, bool droit, int x, int y)
        {
            int pid; Win32.GetWindowThreadProcessId(i.Hwnd, out pid);
            Win32.AllowSetForegroundWindow(pid);
            foreach (int m in droit
                ? new[] { Win32.WM_RBUTTONDOWN, Win32.WM_RBUTTONUP, Win32.WM_CONTEXTMENU }
                : new[] { Win32.WM_LBUTTONDOWN, Win32.WM_LBUTTONUP, Win32.NIN_SELECT })
            {
                if ((m == Win32.WM_CONTEXTMENU || m == Win32.NIN_SELECT) && i.Version < 3) continue;
                IntPtr w, l;
                MessageClic(i, m, x, y, out w, out l);
                Win32.SendNotifyMessage(i.Hwnd, (int)i.Message, w, l);
            }
        }

        public static void MessageClic(IconeNotification i, int message, int x, int y, out IntPtr w, out IntPtr l)
        {
            if (i.Version > 3) { w = DeuxMots(x, y); l = new IntPtr(message | (int)(i.Uid << 16)); }
            else { w = new IntPtr((int)i.Uid); l = new IntPtr(message); }
        }

        public void Dispose()
        {
            if (Fenetre == IntPtr.Zero) return;
            relais.CompleteAdding();
            Win32.DestroyWindow(Fenetre);
            Fenetre = IntPtr.Zero;
            IntPtr inst = Win32.GetModuleHandle(null);
            Win32.UnregisterClass("TrayNotifyWnd", inst); Win32.UnregisterClass("Shell_TrayWnd", inst);
            // L'Explorateur redevient la première barre trouvée, et les applications lui renvoient leurs
            // icônes.
            Win32.SendNotifyMessage(Win32.HWND_BROADCAST, MessageBarreCreee, IntPtr.Zero, IntPtr.Zero);
        }
    }
}
