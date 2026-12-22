using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Windows.UI.Composition;

namespace Design.Natif
{
    // Plaque de verre : fenêtre vide, transparente à la souris, posée sous une surface dessinée. Windows y
    // compose le flou de l'arrière-plan, découpé par des rectangles arrondis. Le flou d'accent de DWM ne
    // connaît que le rectangle de la fenêtre et déborderait dans les coins.
    public sealed class Plaque : IDisposable
    {
        const string CLASSE = "Design.Verre";
        const int WS_EX_NOREDIRECTIONBITMAP = 0x00200000, LWA_ALPHA = 2;
        const int DWMWA_USE_HOSTBACKDROPBRUSH = 17, DWMWA_WINDOW_CORNER_PREFERENCE = 33, DWMWCP_DONOTROUND = 1;
        static Compositor compositeur;
        static IntPtr fileMessages;
        static bool essaye;
        static Win32.WndProc procedure;
        static bool refusNote;

        // Vrai seulement si Windows accepte le pinceau.
        public static bool PinceauAccepte(int resultat) { return resultat == 0; }

        public IntPtr Hwnd { get; private set; }
        public bool Visible { get; private set; }
        int x, y, l, h;          // surface couverte, à l'écran
        int fx, fy, fl, fh;      // la fenêtre est plus grande, pour que la surface puisse y bouger sans la déplacer
        CompositionTarget cible;
        ContainerVisual racine;
        readonly List<SpriteVisual> verres = new List<SpriteVisual>();
        string formes = "";

        Plaque() { }

        // Compositor du fil de l'interface, créé une fois.
        static bool Initialiser()
        {
            if (essaye) return compositeur != null;
            essaye = true;
            try
            {
                var o = new OPTIONS { Taille = Marshal.SizeOf(typeof(OPTIONS)), Type = DQTYPE_THREAD_CURRENT, Appartement = DQTAT_COM_STA };
                int r = CreateDispatcherQueueController(o, out fileMessages);
                if (r != 0) { Journal.Erreur("Verre : file de composition refusée (" + r.ToString("X") + ")"); return false; }
                compositeur = new Compositor();
                procedure = (h, m, w, lp) => Win32.DefWindowProc(h, m, w, lp);
                var wc = new Win32.WNDCLASSEX();
                wc.cbSize = Marshal.SizeOf(typeof(Win32.WNDCLASSEX));
                wc.lpfnWndProc = procedure; wc.hInstance = Win32.GetModuleHandle(null); wc.lpszClassName = CLASSE;
                if (Win32.RegisterClassEx(ref wc) == 0) { compositeur = null; return false; }
                return true;
            }
            catch (Exception e) { Journal.Erreur("Verre : composition indisponible : " + e.Message); compositeur = null; return false; }
        }

        // Null si la composition n'est pas disponible : la surface garde alors le flou d'accent.
        public static Plaque Creer(string titre, bool auFond)
        {
            if (refusNote || !Initialiser()) return null;   // un refus vaut pour toutes les surfaces
            var p = new Plaque();
            try
            {
                int ex = WS_EX_NOREDIRECTIONBITMAP | Win32.WS_EX_LAYERED | Win32.WS_EX_TRANSPARENT | Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE | (auFond ? 0 : Win32.WS_EX_TOPMOST);
                p.Hwnd = Win32.CreateWindowEx(ex, CLASSE, titre, Win32.WS_POPUP, 0, 0, 1, 1, IntPtr.Zero, IntPtr.Zero, Win32.GetModuleHandle(null), IntPtr.Zero);
                if (p.Hwnd == IntPtr.Zero) return null;
                SetLayeredWindowAttributes(p.Hwnd, 0, 255, LWA_ALPHA);
                // HostBackdropBrush n'est accepté pour une fenêtre classique que depuis Windows 11 (build
                // 22000). Sur Windows 10, il laisserait la plaque vide : on prend le flou d'accent.
                int v = 1, r = Win32.DwmSetWindowAttribute(p.Hwnd, DWMWA_USE_HOSTBACKDROPBRUSH, ref v, 4);
                if (!PinceauAccepte(r))
                {
                    if (!refusNote) { refusNote = true; Journal.Info("Verre : pinceau d'arrière-plan refusé par Windows (" + r.ToString("X8") + "), flou d'accent"); }
                    p.Dispose();
                    return null;
                }
                int coins = DWMWCP_DONOTROUND; Win32.DwmSetWindowAttribute(p.Hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref coins, 4);
                IntPtr t;
                ((IInteropBureau)(object)compositeur).CreateDesktopWindowTarget(p.Hwnd, !auFond, out t);
                try { p.cible = (CompositionTarget)Marshal.GetObjectForIUnknown(t); }
                finally { Marshal.Release(t); }
                p.racine = compositeur.CreateContainerVisual();
                p.cible.Root = p.racine;
                return p;
            }
            catch (Exception e)
            {
                Journal.Erreur("Verre : plaque non créée : " + e.Message);
                p.Dispose();
                return null;
            }
        }

        // Position de la plaque à l'écran, et formes de verre dans son repère, toutes de même rayon.
        public void Poser(int x, int y, int l, int h, IList<RectF> formes, float rayon)
        {
            Cadrer(x, y, l, h);
            var s = new System.Text.StringBuilder().Append(rayon);
            foreach (var f in formes) s.Append('|').Append(f.G).Append(',').Append(f.H).Append(',').Append(f.D).Append(',').Append(f.B);
            string signature = s.ToString();
            if (signature == this.formes) return;
            this.formes = signature;
            while (verres.Count > formes.Count) { var v = verres[verres.Count - 1]; racine.Children.Remove(v); v.Dispose(); verres.RemoveAt(verres.Count - 1); }
            for (int i = 0; i < formes.Count; i++)
            {
                if (i == verres.Count)
                {
                    var v = compositeur.CreateSpriteVisual();
                    v.Brush = compositeur.CreateHostBackdropBrush();
                    v.Clip = compositeur.CreateGeometricClip(compositeur.CreateRoundedRectangleGeometry());
                    v.Opacity = endormie ? 0 : opacite;
                    if (dessus != null) racine.Children.InsertBelow(v, dessus); else racine.Children.InsertAtTop(v);
                    verres.Add(v);
                }
                var f = formes[i];
                var taille = new Vector2(f.D - f.G, f.B - f.H);
                verres[i].Offset = new Vector3(f.G, f.H, 0);
                verres[i].Size = taille;
                var g = (CompositionRoundedRectangleGeometry)((CompositionGeometricClip)verres[i].Clip).Geometry;
                g.Size = taille;
                g.CornerRadius = new Vector2(rayon, rayon);
            }
        }

        public void Deplacer(int x, int y) { Cadrer(x, y, l, h); }

        // Ombre, fond et lumière composés par Windows autour du verre, à la première demande.
        Decor decor;
        ContainerVisual sous, dessus;
        public Decor Decor
        {
            get
            {
                if (decor != null) return decor;
                sous = compositeur.CreateContainerVisual(); dessus = compositeur.CreateContainerVisual();
                racine.Children.InsertAtBottom(sous); racine.Children.InsertAtTop(dessus);
                decor = new Decor(compositeur, sous, dessus);
                return decor;
            }
        }
        // Au cube pour l'ombre : tant que le verre n'est pas plein, elle se verrait au travers.
        void OpaciteDecor(float o) { if (decor != null) { sous.Opacity = o * o * o; dessus.Opacity = o; } }

        // Le verre paraît et s'efface avec sa surface. L'opacité se donne à chaque forme : sur leur conteneur,
        // Windows composerait à part et le flou ne verrait plus l'arrière-plan.
        public void Presenter(float opacite, float echelle, float pivotX, float pivotY)
        {
            racine.CenterPoint = new Vector3(pivotX, pivotY, 0);
            racine.Scale = new Vector3(echelle, echelle, 1);
            this.opacite = opacite;
            if (!endormie) { foreach (var v in verres) v.Opacity = opacite; OpaciteDecor(opacite); }
        }
        float opacite = 1;

        // Montrée à Windows, sans rien peindre : la réveiller ne coûte presque rien, la montrer de 3 à 9 ms.
        bool endormie;
        public bool Montree { get { return Visible || endormie; } }
        public void Endormir()
        {
            if (!Visible) return;
            Visible = false; endormie = true;
            foreach (var v in verres) v.Opacity = 0;
            OpaciteDecor(0);
        }

        // Redimensionner la fenêtre prend de 2 à 10 ms, trop pour le faire à chaque image quand le dock
        // s'agrandit ou que son étiquette glisse. Elle garde donc une marge, et seules les formes bougent dans la composition. Elle ne
        // change que si la surface sort de la marge ou devient bien plus petite.
        public int MargeL = 192, MargeH = 48;
        void Cadrer(int x, int y, int l, int h)
        {
            this.x = x; this.y = y; this.l = l; this.h = h;
            bool dedans = x >= fx && y >= fy && x + l <= fx + fl && y + h <= fy + fh;
            if (!dedans || fl > l * 2 + 4 * MargeL || fh > h * 2 + 4 * MargeH)
            {
                int mx = Math.Max(MargeL, l / 4), my = Math.Max(MargeH, h / 4);
                fx = x - mx; fy = y - my; fl = l + 2 * mx; fh = h + 2 * my;
                Win32.SetWindowPos(Hwnd, IntPtr.Zero, fx, fy, fl, fh, Win32.SWP_NOZORDER | Win32.SWP_NOACTIVATE);
            }
            var decalage = new Vector3(x - fx, y - fy, 0);
            if (racine.Offset != decalage) racine.Offset = decalage;
        }

        // Montre la plaque juste sous « dessus ».
        public void AfficherSous(IntPtr dessus)
        {
            Visible = true;
            if (endormie)
            {
                endormie = false;
                foreach (var v in verres) v.Opacity = opacite;
                OpaciteDecor(opacite);
                if (Win32.GetWindow(Hwnd, Win32.GW_HWNDPREV) != dessus) PoserSous(dessus);
                return;
            }
            Win32.SetWindowPos(Hwnd, dessus, fx, fy, fl, fh, Win32.SWP_SHOWWINDOW | Win32.SWP_NOACTIVATE);
        }

        public void PoserSous(IntPtr dessus)
        {
            Win32.SetWindowPos(Hwnd, dessus, 0, 0, 0, 0, Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
        }

        public void Masquer()
        {
            if (!Montree) return;
            Visible = false; endormie = false;
            Win32.ShowWindow(Hwnd, Win32.SW_HIDE);
        }

        public void Dispose()
        {
            foreach (var v in verres) v.Dispose();
            verres.Clear();
            if (decor != null) { decor.Dispose(); decor = null; }
            if (racine != null) { racine.Dispose(); racine = null; }
            if (cible != null) { cible.Dispose(); cible = null; }
            if (Hwnd != IntPtr.Zero) { Win32.DestroyWindow(Hwnd); Hwnd = IntPtr.Zero; }
        }

        // ---------- appels à Windows ----------

        const int DQTYPE_THREAD_CURRENT = 2, DQTAT_COM_STA = 2;
        [StructLayout(LayoutKind.Sequential)] struct OPTIONS { public int Taille, Type, Appartement; }
        [DllImport("CoreMessaging.dll")] static extern int CreateDispatcherQueueController(OPTIONS o, out IntPtr controleur);
        [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, int cle, byte alpha, int drapeaux);

        // ICompositorDesktopInterop : relie le compositor à une fenêtre Win32.
        [ComImport, Guid("29E691FA-4567-4DCA-B319-D0F207EB6807"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IInteropBureau { void CreateDesktopWindowTarget(IntPtr fenetre, [MarshalAs(UnmanagedType.Bool)] bool devant, out IntPtr cible); }
    }
}
