using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Design.Interface;
using Design.Natif;

namespace Design.Widgets
{
    // Ombre d'une carte, dans sa propre fenêtre transparente à la souris.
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

        readonly OmbreCarte ombre = new OmbreCarte();
        Format format;
        RectF cadre;
        bool appui, glisse, avalerDroit;
        int ax, ay, ox, oy;   // curseur à l'appui, coin de la carte à l'appui

        public Carte(string cle) : base("Design.Widget" + (cle == null ? "s" : "." + cle), false, true, false, true) { }

        public bool Glisse { get { return glisse; } }

        // Zone occupée à l'écran.
        public Win32.RECT Occupee { get { return new Win32.RECT(X, Y, X + Largeur, Y + Hauteur); } }

        // Change le widget, la taille et la place ; widget nul : carte cachée. Pendant un glisser, seul le
        // contenu est repeint.
        public void Disposer(Widget w, Format f, int x, int y)
        {
            if (glisse && w == Widget) { Redessiner(); return; }
            if (glisse) Annuler();
            Widget = w;
            if (w == null) { if (Visible) { Masquer(); ombre.Masquer(); } return; }
            int l = (int)Grille.Largeur(f), h = (int)Grille.Hauteur(f);
            format = f; cadre = new RectF(0, 0, l, h);
            if (!Visible || l != Largeur || h != Hauteur) { Placer(x, y, l, h); ombre.Poser(x, y, l, h); }
            else { Deplacer(x, y); ombre.Suivre(x, y); Redessiner(); }
            if (!Visible) { Afficher(false); ombre.Afficher(false); }
        }

        // Place la carte sous « dessus », et son ombre sous elle.
        public void Ranger(IntPtr dessus)
        {
            PoserSous(dessus);
            ombre.PoserSous(Dessous);
        }

        // Fenêtres de la carte : elle-même, sa plaque de verre et son ombre.
        public void Fenetres(ICollection<IntPtr> f)
        {
            f.Add(Hwnd);
            if (Dessous != Hwnd) f.Add(Dessous);
            if (ombre.Visible) f.Add(ombre.Hwnd);
        }

        protected override float RayonVerre { get { return Theme.WidgetRayon; } }
        protected override void FormesVerre(List<RectF> formes) { if (Widget != null) formes.Add(cadre); }

        protected override void Dessiner(Pinceau p)
        {
            var w = Widget;
            if (w == null) return;
            Action menu = delegate { if (Menu != null) Menu(w); };
            // La carte entière est cliquable ; les boutons, déclarés après, passent devant.
            DeclarerZone(w.Cle, cadre, w.Ouvrir, menu);
            var s = new Scene(p, cadre, format, w.Cle, EstSurvolee, (cle, r, clic) => DeclarerZone(cle, r, clic, menu), Hwnd);
            s.Commencer();
            try { w.Peindre(s); }
            catch (Exception e) { Journal.Erreur("Widget " + w.Cle + " : " + e.Message); }
            s.Finir();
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
                    if (Widget != null) { Win32.POINT c; Win32.GetCursorPos(out c); appui = true; ax = c.X; ay = c.Y; ox = X; oy = Y; }
                    break;
                case Win32.WM_MOUSEMOVE:
                    if (!appui) break;
                    if (((long)wp & MK_LBUTTON) == 0) { if (glisse) Lacher(); else appui = false; traite = glisse; break; }
                    {
                        Win32.POINT c; Win32.GetCursorPos(out c);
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
                            if (Saisie != null) Saisie(this);
                        }
                        Suivre(ox + dx, oy + dy);
                        traite = true;
                    }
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

        void Suivre(int x, int y) { Deplacer(x, y); ombre.Suivre(x, y); }

        void Finir()
        {
            glisse = false; appui = false;
            Win32.KillTimer(Hwnd, new IntPtr(MINUTERIE_ECHAP));
            Win32.ReleaseCapture();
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

        public override void Dispose() { ombre.Dispose(); base.Dispose(); }

        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
    }
}
