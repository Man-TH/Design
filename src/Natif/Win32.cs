using System;
using System.Runtime.InteropServices;
using System.Text;

namespace Design.Natif
{
    // Déclarations Win32 communes à toutes les surfaces.
    public static class Win32
    {
        // ---------- messages ----------
        public const int WM_CLOSE = 0x0010, WM_COPYDATA = 0x004A, WM_COMMAND = 0x0111,
            WM_SYSCOMMAND = 0x0112, WM_USER = 0x0400, WM_CONTEXTMENU = 0x007B, WM_MOUSEMOVE = 0x0200,
            WM_LBUTTONDOWN = 0x0201, WM_LBUTTONUP = 0x0202, WM_LBUTTONDBLCLK = 0x0203,
            WM_RBUTTONDOWN = 0x0204, WM_RBUTTONUP = 0x0205, WM_DISPLAYCHANGE = 0x007E, WM_SETTINGCHANGE = 0x001A,
            WM_DWMCOLORIZATIONCOLORCHANGED = 0x0320;
        public const int SC_CLOSE = 0xF060;
        public const int NIN_SELECT = 0x0400, NIN_POPUPOPEN = 0x0406, NIN_POPUPCLOSE = 0x0407;

        // ---------- styles ----------
        public const int GWL_EXSTYLE = -20, GWL_STYLE = -16;
        public const long WS_THICKFRAME = 0x40000;
        public const int WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOPMOST = 0x8, WS_EX_LAYERED = 0x80000, WS_EX_TRANSPARENT = 0x20;
        public const uint WS_POPUP = 0x80000000;

        // ---------- fenêtres ----------
        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1), HWND_NOTOPMOST = new IntPtr(-2),
            HWND_BROADCAST = new IntPtr(0xFFFF);
        public const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10,
            SWP_SHOWWINDOW = 0x40, SWP_NOOWNERZORDER = 0x200;
        public const int SW_HIDE = 0, SW_SHOWNORMAL = 1, SW_MINIMIZE = 6, SW_SHOWNA = 8, SW_RESTORE = 9, SW_MAXIMIZE = 3, SW_SHOW = 5;

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left, Top, Right, Bottom;
            public RECT(int l, int t, int r, int b) { Left = l; Top = t; Right = r; Bottom = b; }
            public int Largeur { get { return Right - Left; } }
            public int Hauteur { get { return Bottom - Top; } }
            public override string ToString() { return Left + "," + Top + "," + Right + "," + Bottom; }
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT { public int X, Y; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string classe, string titre);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr apres, string classe, string titre);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetProp(IntPtr h, string nom);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr apres, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr BeginDeferWindowPos(int n);
        [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr DeferWindowPos(IntPtr lot, IntPtr h, IntPtr apres, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool EndDeferWindowPos(IntPtr lot);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int pid);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder sb, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder sb, int n);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] public static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
        [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessageTimeout(IntPtr h, int msg, IntPtr w, IntPtr l, uint flags, uint ms, out IntPtr res);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool SendNotifyMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int RegisterWindowMessage(string nom);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO mi);
        [DllImport("user32.dll")] public static extern bool SystemParametersInfo(int action, int param, ref RECT r, int winIni);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        // Où était la souris quand le message en cours a été émis. Après un geste vif, elle est déjà loin quand on le
        // traite : juger un clic ou un glisser sur GetCursorPos les confondrait.
        public static POINT PlaceDuMessage() { int p = GetMessagePos(); return new POINT { X = (short)(p & 0xFFFF), Y = (short)(p >> 16) }; }
        [DllImport("user32.dll")] static extern int GetMessagePos();
        [DllImport("user32.dll")] public static extern int GetMessageTime();
        public const uint SMTO_ABORTIFHUNG = 0x2, MONITOR_DEFAULTTOPRIMARY = 1, MONITOR_DEFAULTTONEAREST = 2, GA_ROOT = 2;
        public const int SPI_GETWORKAREA = 0x30, SPI_SETWORKAREA = 0x2F;

        // ---------- classe de fenêtre brute (zone de notification) ----------
        public delegate IntPtr WndProc(IntPtr h, int msg, IntPtr w, IntPtr l);
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct WNDCLASSEX
        {
            public int cbSize; public uint style; public WndProc lpfnWndProc; public int cbClsExtra, cbWndExtra;
            public IntPtr hInstance, hIcon, hCursor, hbrBackground; public string lpszMenuName, lpszClassName; public IntPtr hIconSm;
        }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern ushort RegisterClassEx(ref WNDCLASSEX wc);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool UnregisterClass(string classe, IntPtr inst);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr CreateWindowEx(int exStyle, string classe, string titre, uint style, int x, int y, int w, int h,
            IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
        [DllImport("user32.dll")] public static extern bool DestroyWindow(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr DefWindowProc(IntPtr h, int msg, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string nom);
        [DllImport("kernel32.dll")] public static extern void ExitProcess(uint code);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int MessageBoxW(IntPtr fenetre, string texte, string titre, uint drapeaux);
        public const uint MB_ICONWARNING = 0x30, MB_SETFOREGROUND = 0x10000, MB_TOPMOST = 0x40000;

        [StructLayout(LayoutKind.Sequential)]
        public struct COPYDATASTRUCT { public IntPtr dwData; public int cbData; public IntPtr lpData; }

        // ---------- icônes ----------

        // ---------- barres réservées (appbar) ----------
        [StructLayout(LayoutKind.Sequential)]
        public struct APPBARDATA
        {
            public int cbSize; public IntPtr hWnd; public int uCallbackMessage; public int uEdge; public RECT rc; public IntPtr lParam;
        }
        public const int ABM_NEW = 0, ABM_REMOVE = 1, ABM_QUERYPOS = 2, ABM_SETPOS = 3, ABM_GETSTATE = 4,
            ABM_GETTASKBARPOS = 5, ABM_ACTIVATE = 6, ABM_WINDOWPOSCHANGED = 9, ABM_SETSTATE = 10;
        public const int ABN_POSCHANGED = 1, ABN_FULLSCREENAPP = 2, ABN_WINDOWARRANGE = 3;
        public const int ABE_TOP = 1, ABE_BOTTOM = 3;
        public const int ABS_AUTOHIDE = 1, ABS_ALWAYSONTOP = 2;
        [DllImport("shell32.dll")] public static extern IntPtr SHAppBarMessage(int msg, ref APPBARDATA d);

        // ---------- processus ----------
        [DllImport("kernel32.dll")] public static extern IntPtr OpenProcess(int acces, bool herite, int pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern bool QueryFullProcessImageName(IntPtr p, int f, StringBuilder sb, ref int n);
        [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
        public const int PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

        // ---------- événements de Windows, hors processus ----------
        public delegate void WinEventProc(IntPtr hook, uint evt, IntPtr h, int idObj, int idChild, uint thread, uint temps);
        [DllImport("user32.dll")]
        public static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc f, int pid, int thread, uint flags);
        [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr h);
        public const uint EVENT_SYSTEM_FOREGROUND = 0x3, EVENT_SYSTEM_MINIMIZEEND = 0x17, EVENT_OBJECT_SHOW = 0x8002,
            EVENT_OBJECT_LOCATIONCHANGE = 0x800B, EVENT_OBJECT_NAMECHANGE = 0x800C, WINEVENT_OUTOFCONTEXT = 0, WINEVENT_SKIPOWNPROCESS = 2,
            EVENT_SYSTEM_MOVESIZEEND = 0xB, EVENT_SYSTEM_MINIMIZESTART = 0x16;

        // ---------- composition (verre) ----------
        [StructLayout(LayoutKind.Sequential)]
        public struct ACCENTPOLICY { public int AccentState, AccentFlags; public uint GradientColor; public int AnimationId; }
        [StructLayout(LayoutKind.Sequential)]
        public struct WINCOMPATTRDATA { public int Attribute; public IntPtr Data; public int SizeOfData; }
        [DllImport("user32.dll")] public static extern int SetWindowCompositionAttribute(IntPtr h, ref WINCOMPATTRDATA d);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int taille);

        // ---------- clavier synthétique, pour ouvrir les volets de Windows ----------
        [StructLayout(LayoutKind.Sequential)]
        public struct INPUT { public int type; public KEYBDINPUT ki; public long pad; }
        [StructLayout(LayoutKind.Sequential)]
        public struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }
        [DllImport("user32.dll")] public static extern uint SendInput(uint n, INPUT[] entrees, int taille);
        public const uint KEYEVENTF_KEYUP = 0x2, KEYEVENTF_EXTENDEDKEY = 0x1;

        // ---------- boucle de messages, souris, minuteries ----------
        public const int WM_ACTIVATE = 0x0006, WM_SETCURSOR = 0x0020, WM_MOUSEACTIVATE = 0x0021,
            WM_ACTIVATEAPP = 0x001C, WM_WINDOWPOSCHANGED = 0x0047, WM_KEYDOWN = 0x0100, WM_TIMER = 0x0113,
            WM_MOUSELEAVE = 0x02A3, WM_DPICHANGED = 0x02E0, WM_MOUSEWHEEL = 0x020A, WM_MBUTTONUP = 0x0208, WM_APP = 0x8000;
        public const int CRAN_MOLETTE = 120;
        public const ushort VK_VOLUME_MUET = 0xAD, VK_VOLUME_MOINS = 0xAE, VK_VOLUME_PLUS = 0xAF;
        public const int MA_NOACTIVATE = 3, WA_INACTIVE = 0, TME_LEAVE = 2;
        [StructLayout(LayoutKind.Sequential)]
        public struct MSG { public IntPtr hwnd; public int message; public IntPtr wParam, lParam; public uint time; public POINT pt; }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetMessage(out MSG m, IntPtr h, int min, int max);
        [DllImport("user32.dll")] public static extern bool TranslateMessage(ref MSG m);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr DispatchMessage(ref MSG m);
        [DllImport("user32.dll")] public static extern void PostQuitMessage(int code);
        [DllImport("user32.dll")] public static extern IntPtr SetTimer(IntPtr h, IntPtr id, uint ms, IntPtr f);
        [DllImport("user32.dll")] public static extern bool KillTimer(IntPtr h, IntPtr id);
        [StructLayout(LayoutKind.Sequential)]
        public struct TRACKMOUSEEVENT { public int cbSize; public int dwFlags; public IntPtr hwndTrack; public int dwHoverTime; }
        [DllImport("user32.dll")] public static extern bool TrackMouseEvent(ref TRACKMOUSEEVENT t);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr LoadCursor(IntPtr inst, IntPtr id);
        [DllImport("user32.dll")] public static extern IntPtr SetCursor(IntPtr c);
        public static readonly IntPtr IDC_ARROW = new IntPtr(32512), IDC_SIZEWE = new IntPtr(32644);
        [DllImport("user32.dll")] public static extern IntPtr SetCapture(IntPtr h);
        [DllImport("user32.dll")] public static extern bool ReleaseCapture();
        [DllImport("user32.dll")] public static extern short GetKeyState(int vk);
        public const int WM_CAPTURECHANGED = 0x0215;
        public static int BasMot(IntPtr l) { return (short)((long)l & 0xFFFF); }
        public static int HautMot(IntPtr l) { return (short)(((long)l >> 16) & 0xFFFF); }

        // ---------- fenêtres en couche (dessin par pixel, transparence) ----------
        [StructLayout(LayoutKind.Sequential)]
        public struct SIZE { public int cx, cy; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }
        [StructLayout(LayoutKind.Sequential)]
        public struct BITMAPINFOHEADER
        {
            public int biSize, biWidth, biHeight; public short biPlanes, biBitCount; public int biCompression, biSizeImage,
                biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
        }
        [DllImport("user32.dll")]
        public static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dcEcran, ref POINT pos, ref SIZE taille, IntPtr dcSource,
            ref POINT posSource, int cle, ref BLENDFUNCTION melange, int drapeaux);
        // Surcharge sans position (IntPtr.Zero) : la fenêtre garde la sienne.
        [DllImport("user32.dll")]
        public static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dcEcran, IntPtr pos, ref SIZE taille, IntPtr dcSource,
            ref POINT posSource, int cle, ref BLENDFUNCTION melange, int drapeaux);
        public const int ULW_ALPHA = 2;
        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr obj);
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint relation);
        [DllImport("user32.dll")] public static extern IntPtr GetTopWindow(IntPtr parent);
        public const uint GW_HWNDNEXT = 2, GW_HWNDPREV = 3;
        [DllImport("gdi32.dll")] public static extern IntPtr GetCurrentObject(IntPtr dc, int type);
        [DllImport("gdi32.dll")]
        public static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFOHEADER bi, int usage, out IntPtr bits, IntPtr section, int offset);
        [DllImport("gdi32.dll")]
        public static extern int GetDIBits(IntPtr dc, IntPtr bmp, int debut, int lignes, byte[] bits, ref BITMAPINFOHEADER bi, int usage);
        [StructLayout(LayoutKind.Sequential)]
        public struct ICONINFO { public bool fIcon; public int xHotspot, yHotspot; public IntPtr hbmMask, hbmColor; }
        [DllImport("user32.dll")] public static extern bool GetIconInfo(IntPtr icone, out ICONINFO info);
        [StructLayout(LayoutKind.Sequential)]
        public struct BITMAP { public int bmType, bmWidth, bmHeight, bmWidthBytes; public short bmPlanes, bmBitsPixel; public IntPtr bmBits; }
        [DllImport("gdi32.dll")] public static extern int GetObject(IntPtr obj, int taille, out BITMAP bm);

        // ---------- divers ----------
        [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
        [DllImport("user32.dll")] public static extern bool RegisterShellHookWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool DeregisterShellHookWindow(IntPtr h);
        [DllImport("kernel32.dll")] public static extern bool GetSystemTimes(out long inactif, out long noyau, out long utilisateur);
        [DllImport("ntdll.dll")] public static extern int NtQuerySystemInformation(int classe, IntPtr tampon, int taille, out int rendu);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int val, int taille);
        public const int DWMWA_CLOAKED = 14;
        // Vrai si la fenêtre se voit : visible, ni réduite ni masquée par le système.
        public static bool Montree(IntPtr h)
        {
            if (!IsWindowVisible(h) || IsIconic(h)) return false;
            int masquee; DwmGetWindowAttribute(h, DWMWA_CLOAKED, out masquee, 4);
            return masquee == 0;
        }

        public static void Touches(params ushort[] vk)
        {
            // Appuie sur les touches dans l'ordre, puis les relâche dans l'ordre inverse.
            var entrees = new INPUT[vk.Length * 2];
            for (int i = 0; i < vk.Length; i++)
            {
                entrees[i].type = 1; entrees[i].ki.wVk = vk[i]; entrees[i].ki.dwFlags = Etendue(vk[i]);
                int j = vk.Length * 2 - 1 - i;
                entrees[j].type = 1; entrees[j].ki.wVk = vk[i]; entrees[j].ki.dwFlags = KEYEVENTF_KEYUP | Etendue(vk[i]);
            }
            SendInput((uint)entrees.Length, entrees, Marshal.SizeOf(typeof(INPUT)));
        }

        static uint Etendue(ushort vk)
        {
            return (vk >= 0x21 && vk <= 0x2E) || vk == 0x5B ? KEYEVENTF_EXTENDEDKEY : 0;
        }

        public static string Classe(IntPtr h)
        {
            var sb = new StringBuilder(256); GetClassName(h, sb, 256); return sb.ToString();
        }

        public static string Titre(IntPtr h)
        {
            var sb = new StringBuilder(512); GetWindowText(h, sb, 512); return sb.ToString();
        }

        public static string CheminProcessus(int pid)
        {
            IntPtr p = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (p == IntPtr.Zero) return null;
            try
            {
                var sb = new StringBuilder(1024); int n = sb.Capacity;
                return QueryFullProcessImageName(p, 0, sb, ref n) ? sb.ToString() : null;
            }
            finally { CloseHandle(p); }
        }

        public static RECT EcranPrincipal()
        {
            var mi = new MONITORINFO(); mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
            GetMonitorInfo(MonitorFromWindow(IntPtr.Zero, MONITOR_DEFAULTTOPRIMARY), ref mi);
            return mi.rcMonitor;
        }

        public static RECT ZoneDeTravail()
        {
            var r = new RECT(); SystemParametersInfo(SPI_GETWORKAREA, 0, ref r, 0); return r;
        }
    }
}
