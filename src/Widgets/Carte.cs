using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Design.Interface;
using Design.Natif;

namespace Design.Widgets
{
    // Ombre d'une carte, dans sa propre fenêtre transparente à la souris. Ne sert que sur les versions de Windows qui ne
    // composent pas le fond des cartes.
    sealed class OmbreCarte : Surface
    {
        RectF carte;
        public OmbreCarte() : base("Design.WidgetsOmbre", false, false, true, true) { }

        public static int Marge { get { return Theme.WidgetOmbreFlou * 3 / 2 + 2; } }

        public void Poser(int x, int y, int l, int h)
        {
            int m = Marge;
            carte = new RectF(m, m, m + l, m + h);
            Placer(x - m, y - m, l + 2 * m, h + 2 * m + Theme.WidgetOmbreDecalage);
        }

        public void Suivre(int x, int y) { Deplacer(x - Marge, y - Marge); }

        protected override void Dessiner(Pinceau p)
        {
            p.Ombre(carte, Theme.WidgetRayon, Theme.WidgetOmbreDecalage, Theme.WidgetOmbreFlou, Theme.WidgetOmbre);
        }
    }

    // Une carte de widget : une fenêtre de verre posée sous les applications, qui ne prend jamais le focus.
    // Glissée, elle passe devant et suit le curseur ; lâchée, Tableau lui trouve une place. Échap, un clic
    // droit ou la perte de la souris annulent le geste. Une carte sans widget, le « pilote », reste invisible
    // et sert de fenêtre de messages aux minuteries et aux relevés.
    public sealed class Carte : Surface
    {
        public const int WM_SIGNAL = Win32.WM_APP + 0x57;
        const int MINUTERIE_ECHAP = 1, SM_CXDRAG = 68, SM_CYDRAG = 69, MK_LBUTTON = 1, VK_ESCAPE = 0x1B;

        public Widget Widget { get; private set; }
        internal override string NomLu { get { return Widget == null ? "Widgets" : Widget.Nom; } }
        public Action<Widget> Menu;                 // clic droit
        public Action<int> Minuterie;               // WM_TIMER du pilote
        public Action Signal;                       // un relevé a changé un contenu
        public Action<Carte> Saisie;                // geste commencé
        public Action<Carte> Deposee;               // lâchée : sa position est celle voulue
        public Action<Carte> Rendue;                // geste annulé : remise à sa place

        OmbreCarte ombre;   // nulle quand Windows compose le fond
        readonly Fond fond = new Fond();
        Decor decor;
        Format format;
        RectF cadre;
        bool appui, glisse, avalerDroit;
        int ax, ay, ox, oy;   // curseur à l'appui, coin de la carte à l'appui

        public Carte(string cle) : base("Design.Widget" + (cle == null ? "s" : "." + cle), false, true, false, true) { }

        public bool Glisse { get { return glisse; } }

        // Zone occupée à l'écran.
        public Win32.RECT Occupee { get { return new Win32.RECT(X, Y, X + Largeur, Y + Hauteur); } }

        // Change le widget, la taille et la place ; widget nul : carte cachée. Le contenu n'est repeint que si le
        // widget ou sa taille change : peindre une carte prend une vingtaine de millisecondes, et une seule
        // question de place les repeindrait toutes. Avec « lot », une carte qui ne fait que changer de place s'y inscrit :
        // DeplacerLot les bouge toutes à la fois.
        public void Disposer(Widget w, Format f, int x, int y, List<KeyValuePair<Carte, Win32.POINT>> lot = null)
        {
            if (glisse && w == Widget) return;
            if (glisse) Annuler();
            bool meme = w == Widget && f == format;
            Widget = w;
            if (w == null) { if (Visible) { Masquer(); if (ombre != null) ombre.Masquer(); } return; }
            if (decor == null && ombre == null) { decor = Decor; if (decor == null) ombre = new OmbreCarte(); }
            int l = (int)Grille.Largeur(f), h = (int)Grille.Hauteur(f);
            format = f; cadre = new RectF(0, 0, l, h);
            if (!Visible || l != Largeur || h != Hauteur) { Placer(x, y, l, h); if (ombre != null) ombre.Poser(x, y, l, h); }
            else
            {
                if (x != X || y != Y)
                {
                    if (lot == null) Suivre(x, y); else lot.Add(new KeyValuePair<Carte, Win32.POINT>(this, new Win32.POINT { X = x, Y = y }));
                }
                if (!meme) Redessiner();
            }
            if (!Visible) { Afficher(false); if (ombre != null) ombre.Afficher(false); }
        }

        // Déplacer une fenêtre en couche coûte plusieurs millisecondes à Windows, et une carte en a deux. Une seule
        // transaction pour toutes ne coûte guère plus qu'un déplacement.
        public static void DeplacerLot(List<KeyValuePair<Carte, Win32.POINT>> lot)
        {
            if (lot.Count == 0) return;
            var s = new List<Surface>(); var x = new List<int>(); var y = new List<int>();
            foreach (var p in lot)
            {
                s.Add(p.Key); x.Add(p.Value.X); y.Add(p.Value.Y);
                if (p.Key.ombre == null) continue;
                s.Add(p.Key.ombre); x.Add(p.Value.X - OmbreCarte.Marge); y.Add(p.Value.Y - OmbreCarte.Marge);
            }
            DeplacerEnsemble(s.ToArray(), x.ToArray(), y.ToArray());
        }

        // Place la carte sous « dessus », et son ombre sous elle.
        public void Ranger(IntPtr dessus)
        {
            PoserSous(dessus);
            if (ombre != null) ombre.PoserSous(Dessous);
        }

        // Fenêtres de la carte : elle-même, sa plaque de verre et son ombre.
        public void Fenetres(ICollection<IntPtr> f)
        {
            f.Add(Hwnd);
            if (Dessous != Hwnd) f.Add(Dessous);
            if (ombre != null && ombre.Visible) f.Add(ombre.Hwnd);
        }

        protected override int MargeVerre { get { return MARGE_DECOR; } }
        protected override int MargeVerreHaut { get { return MARGE_DECOR; } }
        const int MARGE_DECOR = 72;   // place de l'ombre, saisie comprise

        protected override float RayonVerre { get { return Theme.WidgetRayon; } }
        protected override void FormesVerre(List<RectF> formes) { if (Widget != null) formes.Add(cadre); }

        protected override void Dessiner(Pinceau p)
        {
            var w = Widget;
            if (w == null) return;
            Action menu = delegate { if (Menu != null) Menu(w); };
            // La carte entière est cliquable ; les boutons, déclarés après, passent devant.
            DeclarerZone(w.Cle, cadre, w.Ouvrir, menu);
            var s = new Scene(p, cadre, format, w.Cle, EstSurvolee, (cle, r, clic) => DeclarerZone(cle, r, clic, menu), Hwnd, decor == null ? null : fond);
            s.Commencer();
            try { w.Peindre(s); }
            catch (Exception e) { Journal.Erreur("Widget " + w.Cle + " : " + e.Message); }
            s.Finir();
            if (decor == null) return;
            decor.Tailler(cadre.D, cadre.B, Theme.WidgetRayon, Theme.WidgetOmbre, Theme.WidgetOmbreFlou, Theme.WidgetOmbreDecalage);
            decor.Poser(fond);
        }

        // Le bureau vient de paraître : l'atmosphère des cartes joue quelques secondes.
        public void Vivre() { if (decor != null && Visible) decor.Vivre(); }

        // Lumière sous la souris et ombre plus marquée : la carte répond avant le clic, sans être repeinte.
        bool eclairee;
        void Eclairer(bool survol)
        {
            if (decor == null) return;
            if (survol != eclairee && survol && !glisse) decor.Vivre();
            eclairee = survol; decor.Attention(survol, glisse);
        }

        protected override IntPtr Message(int msg, IntPtr wp, IntPtr lp, ref bool traite)
        {
            switch (msg)
            {
                case Win32.WM_TIMER:
                    if (Minuterie != null) { traite = true; Minuterie((int)wp); }
                    else if ((int)wp == MINUTERIE_ECHAP)
                    {
                        traite = true;
                        if (!glisse) Win32.KillTimer(Hwnd, new IntPtr(MINUTERIE_ECHAP));
                        else if ((GetAsyncKeyState(VK_ESCAPE) & 0x8001) != 0) Annuler();
                    }
                    break;
                case WM_SIGNAL:
                    if (Signal != null) { traite = true; Signal(); }
                    break;
                case Win32.WM_LBUTTONDOWN:
                    if (Widget != null) { var c = Win32.PlaceDuMessage(); appui = true; ax = c.X; ay = c.Y; ox = X; oy = Y; }
                    break;
                case Win32.WM_MOUSEMOVE:
                    if (decor != null) { decor.Eclairer(DansX(Win32.BasMot(lp)), DansY(Win32.HautMot(lp))); if (!eclairee) Eclairer(true); }
                    if (!appui) break;
                    if (((long)wp & MK_LBUTTON) == 0) { if (glisse) Lacher(); else appui = false; traite = glisse; break; }
                    {
                        var c = Win32.PlaceDuMessage();
                        int dx = c.X - ax, dy = c.Y - ay;
                        if (!glisse)
                        {
                            if (Math.Abs(dx) < Win32.GetSystemMetrics(SM_CXDRAG) && Math.Abs(dy) < Win32.GetSystemMetrics(SM_CYDRAG)) break;
                            glisse = true;
                            Win32.SetCapture(Hwnd);
                            // La carte n'a pas le focus : on relève Échap toutes les 15 ms pendant le geste.
                            // Le bit bas de GetAsyncKeyState attrape un appui bref ; on l'efface ici pour
                            // oublier ceux d'avant.
                            GetAsyncKeyState(VK_ESCAPE);
                            Win32.SetTimer(Hwnd, new IntPtr(MINUTERIE_ECHAP), 15, IntPtr.Zero);
                            Ranger(IntPtr.Zero);
                            if (decor != null) decor.Attention(true, true);
                            if (Saisie != null) Saisie(this);
                        }
                        Suivre(ox + dx, oy + dy);
                        traite = true;
                    }
                    break;
                case Win32.WM_MOUSELEAVE:
                    if (eclairee) Eclairer(false);
                    break;
                case Win32.WM_LBUTTONUP:
                    appui = false;
                    if (glisse) { traite = true; Lacher(); }
                    break;
                case Win32.WM_RBUTTONDOWN:
                    if (glisse) { traite = true; avalerDroit = true; Annuler(); }
                    break;
                case Win32.WM_RBUTTONUP:
                    if (avalerDroit) { traite = true; avalerDroit = false; }
                    break;
                case Win32.WM_CAPTURECHANGED:
                    if (glisse && lp != Hwnd) Annuler();
                    break;
            }
            return IntPtr.Zero;
        }

        void Suivre(int x, int y) { Deplacer(x, y); if (ombre != null) ombre.Suivre(x, y); }

        void Finir()
        {
            glisse = false; appui = false;
            Win32.KillTimer(Hwnd, new IntPtr(MINUTERIE_ECHAP));
            Win32.ReleaseCapture();
            if (decor != null) decor.Attention(eclairee, false);
        }

        void Lacher()
        {
            Finir();
            if (Deposee != null) Deposee(this);
        }

        // Geste annulé : la carte revient à son point de départ.
        public void Annuler()
        {
            if (!glisse) return;
            Finir();
            Suivre(ox, oy);
            if (Rendue != null) Rendue(this);
        }

        public override void Dispose() { if (ombre != null) ombre.Dispose(); base.Dispose(); }

        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
    }
}
