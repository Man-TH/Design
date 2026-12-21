using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using Design.Natif;

namespace Design.Interface
{
    // Fenêtre en couche, dessinée en mémoire puis posée par UpdateLayeredWindow. Les zones cliquables se
    // déclarent pendant le dessin, pour que ce qu'on voit et ce qu'on clique viennent du même calcul.
    public abstract class Surface : IDisposable
    {
        const string CLASSE = "Design.Surface";
        static readonly Dictionary<IntPtr, Surface> surfaces = new Dictionary<IntPtr, Surface>();
        // Diagnostic : écrit l'image de la surface dans « <titre>.bmp », même si une autre fenêtre la couvre.
        public static readonly int MessageImageDiagnostic = Win32.RegisterWindowMessage("Design.Diagnostic.Image");
        static Win32.WndProc procedure;
        // Couleur d'accent : l'avis arrive sur un fil du pool, on le poste à une surface, qui repeint ensuite
        // toutes les autres.
        static readonly int MessageAccent = Win32.RegisterWindowMessage("Design.Accent");
        static int relectureEnRoute;
        static IntPtr hoteAccent;

        static Surface() { CouleurAccent.Change += DemanderRelecture; CouleurAccent.Suivre(); Transparence.Change += DemanderRelecture; Transparence.Suivre(); }

        static void DemanderRelecture()
        {
            if (Interlocked.Exchange(ref relectureEnRoute, 1) == 1) return;
            if (!Win32.PostMessage(Volatile.Read(ref hoteAccent), MessageAccent, IntPtr.Zero, IntPtr.Zero)) Interlocked.Exchange(ref relectureEnRoute, 0);
        }

        public IntPtr Hwnd { get; private set; }
        public int X { get; private set; }
        public int Y { get; private set; }
        public int Largeur { get; private set; }
        public int Hauteur { get; private set; }
        public bool Visible { get; private set; }

        readonly bool activable, auFond;
        IntPtr dcMemoire, image, ancienne, bitsImage;
        int capaciteL, capaciteH;   // avec de la marge pour les fenêtres qui changent de taille
        Toile toile;
        Pinceau pinceau;
        readonly List<Zone> zones = new List<Zone>();
        string survolee;
        Zone appuyee;
        bool suiviSortie;

        protected sealed class Zone
        {
            public object Cible;
            public string Cle; public RectF Rect; public Action Clic, ClicDroit;
        }

        protected Surface(string titre, bool activable, bool flou) : this(titre, activable, flou, false) { }

        // Laisse passer toute la souris, même là où la surface est opaque (ombre, fond du dock).
        protected Surface(string titre, bool activable, bool flou, bool traversable) : this(titre, activable, flou, traversable, false) { }

        // Vit sous les applications, comme les widgets. Son rang est fixé par PoserSous.
        protected Surface(string titre, bool activable, bool flou, bool traversable, bool auFond)
        {
            this.activable = activable;
            this.auFond = auFond;
            EnregistrerClasse();
            int ex = Win32.WS_EX_LAYERED | Win32.WS_EX_TOOLWINDOW | (auFond ? 0 : Win32.WS_EX_TOPMOST) | (activable ? 0 : Win32.WS_EX_NOACTIVATE)
                | (traversable ? Win32.WS_EX_TRANSPARENT : 0);
            Hwnd = Win32.CreateWindowEx(ex, CLASSE, titre, Win32.WS_POPUP, 0, 0, 1, 1, IntPtr.Zero, IntPtr.Zero, Win32.GetModuleHandle(null), IntPtr.Zero);
            if (Hwnd == IntPtr.Zero) throw new InvalidOperationException("Création de la fenêtre impossible : " + Marshal.GetLastWin32Error());
            surfaces[Hwnd] = this;
            Volatile.Write(ref hoteAccent, Hwnd);
            this.flou = flou;
        }

        // ---------- verre ----------

        // Une surface en verre a une plaque de flou juste sous elle, créée à sa première apparition. À
        // défaut, flou d'accent.
        readonly bool flou;
        Plaque plaque;
        bool repliAccent;

        // Formes de verre dans le repère de la surface. Par défaut, toute la surface sans arrondi.
        protected virtual float RayonVerre { get { return 0; } }
        protected virtual void FormesVerre(List<RectF> formes) { formes.Add(new RectF(0, 0, Largeur, Hauteur)); }

        void PoserVerre()
        {
            if (!flou || repliAccent || Largeur <= 0) return;
            if (plaque == null)
            {
                plaque = Plaque.Creer(Win32.Titre(Hwnd) + ".Verre", auFond);
                if (plaque == null) { repliAccent = true; Verre.Flouter(Hwnd); return; }
            }
            var f = new List<RectF>();
            FormesVerre(f);
            plaque.Poser(X, Y, Largeur, Hauteur, f, RayonVerre);
        }

        // Fenêtre la plus basse de la surface, sous laquelle se range l'ombre.
        public IntPtr Dessous { get { return plaque != null && plaque.Visible ? plaque.Hwnd : Hwnd; } }

        static void EnregistrerClasse()
        {
            if (procedure != null) return;
            procedure = ProcedureCommune;
            var wc = new Win32.WNDCLASSEX();
            wc.cbSize = Marshal.SizeOf(typeof(Win32.WNDCLASSEX));
            wc.lpfnWndProc = procedure; wc.hInstance = Win32.GetModuleHandle(null); wc.lpszClassName = CLASSE;
            wc.hCursor = Win32.LoadCursor(IntPtr.Zero, Win32.IDC_ARROW);
            if (Win32.RegisterClassEx(ref wc) == 0) throw new InvalidOperationException("Classe de fenêtre refusée");
        }

        // ---------- dessin ----------

        protected abstract void Dessiner(Pinceau p);
        const int WM_GETOBJECT = 0x003D;

        public void Placer(int x, int y, int l, int h)
        {
            bool tailleChange = l != Largeur || h != Hauteur;
            X = x; Y = y; Largeur = l; Hauteur = h;
            if (tailleChange) { if (enDessin) imageARefaire = true; else PreparerImage(); }
            Redessiner();
            if (Visible) PoserVerre();
        }

        // Dessiner peut rendre la main à Windows, par exemple quand le Shell lit une icône. Un événement reçu
        // à ce moment peut demander une autre taille ; recréer l'image mémoire la libérerait sous le pinceau
        // qui y écrit. On note donc la demande et on la sert à la fin du dessin.
        bool enDessin, redessinDu, imageARefaire;
        const int REPRISES_MAX = 8;

        // On garde l'image mémoire tant que la nouvelle taille y tient. Sinon on la recrée avec de la marge.
        void PreparerImage()
        {
            if (dcMemoire != IntPtr.Zero && Largeur <= capaciteL && Hauteur <= capaciteH && Largeur * 2 > capaciteL && Hauteur * 2 > capaciteH)
            {
                if (pinceau != null) pinceau.Dispose();
                toile = new Toile(bitsImage, Largeur, Hauteur, capaciteL);
                pinceau = new Pinceau(toile);
                return;
            }
            LibererImage();
            capaciteL = Largeur + Largeur / 8 + 16; capaciteH = Hauteur + Hauteur / 8 + 8;
            IntPtr ecran = Win32.GetDC(IntPtr.Zero);
            dcMemoire = Win32.CreateCompatibleDC(ecran);
            Win32.ReleaseDC(IntPtr.Zero, ecran);
            var bi = new Win32.BITMAPINFOHEADER();
            bi.biSize = Marshal.SizeOf(typeof(Win32.BITMAPINFOHEADER));
            bi.biWidth = capaciteL; bi.biHeight = -capaciteH; bi.biPlanes = 1; bi.biBitCount = 32;
            IntPtr bits;
            image = Win32.CreateDIBSection(dcMemoire, ref bi, 0, out bits, IntPtr.Zero, 0);
            if (image == IntPtr.Zero)
            {
                // Windows a refusé la taille : on ne dessine rien, plutôt que d'écrire à l'adresse zéro.
                Journal.Erreur("Image de " + GetType().Name + " refusée par Windows (" + capaciteL + " × " + capaciteH + ", erreur " + Marshal.GetLastWin32Error() + ")");
                Win32.DeleteDC(dcMemoire);
                dcMemoire = IntPtr.Zero; image = IntPtr.Zero;
                return;
            }
            ancienne = Win32.SelectObject(dcMemoire, image);
            bitsImage = bits;
            toile = new Toile(bits, Largeur, Hauteur, capaciteL);
            pinceau = new Pinceau(toile);
        }

        // Libère l'image d'une surface fermée. La prochaine pose la recrée ; sans effet si elle est visible.
        internal void RendreImage()
        {
            if (Visible) return;
            LibererImage();
            Largeur = 0; Hauteur = 0;
        }

        void LibererImage()
        {
            if (pinceau != null) { pinceau.Dispose(); pinceau = null; }
            toile = null;
            if (dcMemoire != IntPtr.Zero)
            {
                Win32.SelectObject(dcMemoire, ancienne); Win32.DeleteObject(image); Win32.DeleteDC(dcMemoire);
                dcMemoire = IntPtr.Zero;
            }
        }

        // Déplace la fenêtre sans refaire son image.
        public void Deplacer(int x, int y)
        {
            if (x == X && y == Y) return;
            Win32.SetWindowPos(Hwnd, IntPtr.Zero, x, y, 0, 0, DEPLACER);
            NoterPosition(x, y);
        }

        const uint DEPLACER = Win32.SWP_NOSIZE | Win32.SWP_NOZORDER | Win32.SWP_NOACTIVATE;

        // La plaque de verre suit la fenêtre.
        void NoterPosition(int x, int y)
        {
            X = x; Y = y; posee = new Win32.POINT { X = x, Y = y };
            if (plaque != null) plaque.Deplacer(x, y);
        }

        // Déplace plusieurs surfaces dans une même transaction, pour qu'un volet et son ombre ne se décalent
        // jamais. Si Windows refuse le lot, une par une.
        public static void DeplacerEnsemble(Surface[] s, int[] x, int[] y)
        {
            IntPtr lot = Win32.BeginDeferWindowPos(s.Length);
            for (int i = 0; i < s.Length && lot != IntPtr.Zero; i++) lot = Win32.DeferWindowPos(lot, s[i].Hwnd, IntPtr.Zero, x[i], y[i], 0, 0, DEPLACER);
            if (lot == IntPtr.Zero || !Win32.EndDeferWindowPos(lot))
            {
                Journal.Erreur("Déplacement groupé refusé par Windows (erreur " + Marshal.GetLastWin32Error() + ") : fenêtres déplacées une à une");
                for (int i = 0; i < s.Length; i++) Win32.SetWindowPos(s[i].Hwnd, IntPtr.Zero, x[i], y[i], 0, 0, DEPLACER);
            }
            for (int i = 0; i < s.Length; i++) s[i].NoterPosition(x[i], y[i]);
        }

        public void Redessiner()
        {
            if (Hwnd == IntPtr.Zero) return;
            if (enDessin) { redessinDu = true; return; }
            enDessin = true;
            try
            {
                for (int n = 0; ; n++)
                {
                    redessinDu = false;
                    if (imageARefaire) { imageARefaire = false; PreparerImage(); }
                    if (toile == null) return;
                    if (lecteurPresent)
                    {
                        if (n == 0) { zonesLues = zones.ToArray(); textesLus = pinceau.Textes; }
                        pinceau.Textes = new List<KeyValuePair<RectF, string>>();
                    }
                    zones.Clear();
                    toile.Effacer();
                    Dessiner(pinceau);
                    if (!redessinDu && !imageARefaire) break;
                    if (n >= REPRISES_MAX)
                    {
                        Journal.Erreur("Image de " + GetType().Name + " redemandée pendant chacun de ses " + (n + 1) + " dessins : posée telle quelle");
                        if (imageARefaire) return;   // taille différente : la prochaine demande refera l'image
                        break;
                    }
                }
            }
            finally { enDessin = false; }
            PoserImage();
            if (lecteurPresent) { if (lue == null) lue = new SurfaceLue(this); lue.Relire(zones.Count, CleVisee); }
        }

        // ---------- lecteurs d'écran ----------

        static bool lecteurPresent;
        static readonly int MessageAppuyer = Win32.RegisterWindowMessage("Design.Appuyer");
        SurfaceLue lue;
        Action appuiDu;
        // Image précédente, servie au lecteur qui questionne pendant un dessin : les listes en cours sont incomplètes.
        Zone[] zonesLues;
        List<KeyValuePair<RectF, string>> textesLus;

        internal virtual string NomLu { get { return "Design"; } }
        internal virtual int RoleLu { get { return SurfaceLue.DIALOGUE; } }
        internal virtual string ValeurLue { get { return null; } }
        // Zone visée au clavier.
        protected virtual string CleVisee { get { return null; } }
        // Nom d'un bouton sans texte ; null : le texte peint dedans ; vide : pas un bouton.
        protected virtual string NomDeZone(string cle) { return null; }
        protected virtual int EtatDeZone(string cle) { return 0; }

        internal List<ElementLu> ElementsLus()
        {
            var l = new List<ElementLu>();
            if (!Visible) return l;
            string visee = CleVisee;
            var textes = enDessin ? textesLus : pinceau == null ? null : pinceau.Textes;
            foreach (var z in enDessin ? (IEnumerable<Zone>)zonesLues ?? new Zone[0] : zones)
            {
                string nom = NomDeZone(z.Cle) ?? TextesDans(z.Rect, textes);
                if (nom.Length == 0) continue;
                l.Add(new ElementLu { Cle = z.Cle, Nom = nom, Rect = z.Rect, Clic = z.Clic,
                    Etat = EtatDeZone(z.Cle) | (z.Cle == visee ? SurfaceLue.VISE | SurfaceLue.CHOISI : 0) });
            }
            return l;
        }

        static string TextesDans(RectF r, List<KeyValuePair<RectF, string>> textes)
        {
            if (textes == null) return "";
            var l = textes.FindAll(t =>
            {
                float x = (t.Key.G + t.Key.D) / 2, y = (t.Key.H + t.Key.B) / 2;
                return x >= r.G && x <= r.D && y >= r.H && y <= r.B;
            });
            // Dans l'ordre de lecture : ligne par ligne, de gauche à droite.
            l.Sort((a, b) =>
            {
                int ya = (int)(a.Key.H + a.Key.B) / 16, yb = (int)(b.Key.H + b.Key.B) / 16;
                return ya != yb ? ya.CompareTo(yb) : a.Key.G.CompareTo(b.Key.G);
            });
            return string.Join(", ", l.ConvertAll(t => t.Value));
        }

        internal void Appuyer(ElementLu e)
        {
            ClicX = (e.Rect.G + e.Rect.D) / 2; ClicY = (e.Rect.H + e.Rect.B) / 2;
            appuiDu = e.Clic;
            Win32.PostMessage(Hwnd, MessageAppuyer, IntPtr.Zero, IntPtr.Zero);
        }

        IntPtr Presenter(IntPtr w)
        {
            // Première question : les textes du dessin en place n'ont pas été gardés, on le refait.
            if (!lecteurPresent) { lecteurPresent = true; Journal.Info("Lecteur d'écran : Design répond"); }
            if (pinceau == null || pinceau.Textes == null) Redessiner();
            if (lue == null) lue = new SurfaceLue(this);
            return lue.Repondre(w);
        }

        // Pose l'image dessinée dans la fenêtre.
        void PoserImage()
        {
            var taille = new Win32.SIZE { cx = Largeur, cy = Hauteur };
            var source = new Win32.POINT();
            var melange = new Win32.BLENDFUNCTION { BlendOp = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
            IntPtr ecran = Win32.GetDC(IntPtr.Zero);
            if (PositionADonner(X, Y, posee))
            {
                var pos = new Win32.POINT { X = X, Y = Y };
                Win32.UpdateLayeredWindow(Hwnd, ecran, ref pos, ref taille, dcMemoire, ref source, 0, ref melange, Win32.ULW_ALPHA);
                posee = pos;
            }
            else Win32.UpdateLayeredWindow(Hwnd, ecran, IntPtr.Zero, ref taille, dcMemoire, ref source, 0, ref melange, Win32.ULW_ALPHA);
            Win32.ReleaseDC(IntPtr.Zero, ecran);
        }

        // Dernière position donnée à Windows.
        Win32.POINT? posee;

        // On ne passe la position que si elle change. La redonner fait croire à Windows que la fenêtre a
        // bougé : il envoie un faux mouvement de souris, et l'application où l'on tape réaffiche le curseur
        // qu'elle avait caché.
        public static bool PositionADonner(int x, int y, Win32.POINT? posee)
        {
            return !posee.HasValue || posee.Value.X != x || posee.Value.Y != y;
        }

        protected void Image(Pinceau p, ImagePixels img, RectF r, float opacite)
        {
            if (img == null) return;
            p.Image(img, r, opacite);
        }

        // ---------- zones et souris ----------

        protected void DeclarerZone(string cle, RectF r, Action clic, Action clicDroit)
        {
            DeclarerZone(cle, r, clic, clicDroit, null);
        }

        protected void DeclarerZone(string cle, RectF r, Action clic, Action clicDroit, object cible)
        {
            zones.Add(new Zone { Cible = cible, Cle = cle, Rect = r, Clic = clic, ClicDroit = clicDroit });
        }

        // Opacité d'un pixel de l'image, de 0 à 255 ; -1 en dehors.
        protected int Opacite(int x, int y) { return toile == null || x < 0 || y < 0 || x >= Largeur || y >= Hauteur ? -1 : toile.Lire(x, y, 3); }

        protected bool EstSurvolee(string cle) { return cle != null && cle == survolee; }

        // Point du dernier clic, pour une zone qui dépend de l'endroit touché (piste de lecture).
        protected float ClicX { get; private set; }
        protected float ClicY { get; private set; }

        protected RectF? RectDeZone(string cle)
        {
            foreach (var z in zones) if (z.Cle == cle) return z.Rect;
            return null;
        }

        Zone ZoneSous(int x, int y)
        {
            for (int i = zones.Count - 1; i >= 0; i--)
            {
                var r = zones[i].Rect;
                if (x >= r.G && x < r.D && y >= r.H && y < r.B) return zones[i];
            }
            return null;
        }

        protected virtual void SurvolChange(string cle) { }
        protected virtual void Molette(string cle, int delta) { }
        protected virtual void ClicMilieu(string cle) { }

        string CleSous(int x, int y) { var z = ZoneSous(x, y); return z == null ? null : z.Cle; }

        // Crans entiers de la molette. Le reste est gardé, car certaines molettes envoient moins de 120 à la
        // fois.
        public static int Crans(ref int reste, int delta)
        {
            reste += delta;
            int n = reste / Win32.CRAN_MOLETTE;
            reste -= n * Win32.CRAN_MOLETTE;
            return n;
        }
        protected virtual void Touche(int vk) { }
        protected virtual void Desactivee() { }

        void Souris(int msg, int x, int y)
        {
            var z = ZoneSous(x, y);
            string cle = z == null ? null : z.Cle;
            switch (msg)
            {
                case Win32.WM_MOUSEMOVE:
                    if (!suiviSortie)
                    {
                        var t = new Win32.TRACKMOUSEEVENT { cbSize = Marshal.SizeOf(typeof(Win32.TRACKMOUSEEVENT)), dwFlags = Win32.TME_LEAVE, hwndTrack = Hwnd };
                        suiviSortie = Win32.TrackMouseEvent(ref t);
                    }
                    if (cle != survolee) { survolee = cle; SurvolChange(cle); Redessiner(); }
                    break;
                case Win32.WM_LBUTTONDOWN: appuyee = z; break;
                case Win32.WM_LBUTTONUP:
                    ClicX = x; ClicY = y;
                    var depart = appuyee;
                    appuyee = null;
                    if (z != null && depart != null && cle == depart.Cle && Equals(z.Cible, depart.Cible) && z.Clic != null) z.Clic();
                    break;
                case Win32.WM_RBUTTONUP:
                    if (z != null && z.ClicDroit != null) z.ClicDroit();
                    break;
            }
        }

        // ---------- cycle de vie ----------

        public void Afficher() { Afficher(activable); }

        // Peut paraître sans prendre le focus.
        public void Afficher(bool activer)
        {
            Visible = true;
            Win32.SetWindowPos(Hwnd, Win32.HWND_TOPMOST, X, Y, Largeur, Hauteur,
                Win32.SWP_SHOWWINDOW | (activer ? 0 : Win32.SWP_NOACTIVATE) | (auFond ? Win32.SWP_NOZORDER : 0));
            posee = new Win32.POINT { X = X, Y = Y };
            MontrerVerre();
            if (activer) PrendreClavier();
        }

        // Windows refuse le clavier à un programme qui n'a pas reçu la dernière entrée : c'est le cas quand un lecteur
        // d'écran appuie sur un bouton. La surface resterait alors ouverte, sourde à Échap. Un mouvement de souris nul
        // nous rend ce droit.
        protected void PrendreClavier()
        {
            if (Win32.SetForegroundWindow(Hwnd) && Win32.GetForegroundWindow() == Hwnd) return;
            Win32.SendInput(1, new Win32.INPUT[1], Marshal.SizeOf(typeof(Win32.INPUT)));
            if (!Win32.SetForegroundWindow(Hwnd)) Journal.Info(GetType().Name + " : clavier refusé par Windows");
        }

        // La plaque paraît déjà posée sous la surface, jamais devant.
        void MontrerVerre()
        {
            PoserVerre();
            if (plaque != null) plaque.AfficherSous(Hwnd);
        }

        // Paraît directement sous « dessus », sans passer un instant devant tout.
        public void AfficherSous(IntPtr dessus)
        {
            Visible = true;
            Win32.SetWindowPos(Hwnd, dessus, X, Y, Largeur, Hauteur, Win32.SWP_SHOWWINDOW | Win32.SWP_NOACTIVATE);
            posee = new Win32.POINT { X = X, Y = Y };
            MontrerVerre();
        }

        public void Masquer()
        {
            Visible = false;
            survolee = null; appuyee = null;
            Win32.ShowWindow(Hwnd, Win32.SW_HIDE);
            if (plaque != null) plaque.Masquer();
        }

        // Place la fenêtre juste sous « dessus » (IntPtr.Zero : en tête des fenêtres ordinaires).
        public void PoserSous(IntPtr dessus)
        {
            Win32.SetWindowPos(Hwnd, dessus, 0, 0, 0, 0, Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
            if (plaque != null && plaque.Visible) plaque.PoserSous(Hwnd);
        }

        public void RemettreDevant()
        {
            if (!Visible || auFond) return;
            Win32.SetWindowPos(Hwnd, Win32.HWND_TOPMOST, 0, 0, 0, 0, Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
            if (plaque != null && plaque.Visible) plaque.PoserSous(Hwnd);
        }

        static int RepeindreVisibles()
        {
            int n = 0;
            foreach (var s in new List<Surface>(surfaces.Values)) if (s.Visible) { s.Redessiner(); n++; }
            return n;
        }

        public static void SuivreTransparence(bool refusee)
        {
            if (Theme.AppliquerPlein(refusee)) Journal.Info("Transparence de Windows " + (refusee ? "refusée" : "permise") + " : " + RepeindreVisibles() + " surface(s) repeinte(s)");
        }

        // Applique la palette et repeint les surfaces visibles si elle a changé. Rend leur nombre.
        public static int SuivreAccent(Couleur[] palette)
        {
            if (palette == null) return 0;
            string lue = Hex(palette[CouleurAccent.BASE]);
            if (!Theme.AppliquerAccent(palette)) { Journal.Info("Couleur d'accent de Windows relue : inchangée (#" + lue + ")"); return 0; }
            int n = RepeindreVisibles();
            Journal.Info("Couleur d'accent de Windows changée : #" + lue + ", " + n + " surface(s) repeinte(s)");
            return n;
        }

        static string Hex(Couleur c)
        {
            return ((int)Math.Round(c.R * 255)).ToString("X2") + ((int)Math.Round(c.G * 255)).ToString("X2") + ((int)Math.Round(c.B * 255)).ToString("X2");
        }

        void EcrireImage() { EcrireImage(System.IO.Path.Combine(Journal.Dossier, Win32.Titre(Hwnd) + ".bmp")); }

        protected void EcrireImage(string chemin)
        {
            if (toile == null) return;
            int taille = Largeur * Hauteur * 4;
            using (var f = new System.IO.BinaryWriter(System.IO.File.Create(chemin)))
            {
                f.Write((byte)'B'); f.Write((byte)'M'); f.Write(54 + taille); f.Write(0); f.Write(54);
                f.Write(40); f.Write(Largeur); f.Write(-Hauteur); f.Write((short)1); f.Write((short)32); f.Write(0); f.Write(taille); f.Write(2835); f.Write(2835); f.Write(0); f.Write(0);
                for (int y = 0; y < Hauteur; y++) for (int x = 0; x < Largeur; x++) for (int c = 0; c < 4; c++) f.Write(toile.Lire(x, y, c));
            }
            Journal.Info("Diagnostic : image de " + Win32.Titre(Hwnd) + " écrite (" + Largeur + "x" + Hauteur + ")");
        }

        protected virtual IntPtr Message(int msg, IntPtr w, IntPtr l, ref bool traite) { return IntPtr.Zero; }

        static IntPtr ProcedureCommune(IntPtr h, int msg, IntPtr w, IntPtr l)
        {
            Surface s;
            if (!surfaces.TryGetValue(h, out s)) return Win32.DefWindowProc(h, msg, w, l);
            long debut = System.Diagnostics.Stopwatch.GetTimestamp();
            try
            {
                if (msg == MessageImageDiagnostic) { s.EcrireImage(); return IntPtr.Zero; }
                if (msg == MessageAccent) { Interlocked.Exchange(ref relectureEnRoute, 0); SuivreTransparence(Transparence.Refusee()); SuivreAccent(CouleurAccent.Lire()); return IntPtr.Zero; }
                if (msg == WM_GETOBJECT && SurfaceLue.EstDemande(l)) return s.Presenter(w);
                if (msg == MessageAppuyer) { var a = s.appuiDu; s.appuiDu = null; if (a != null) a(); return IntPtr.Zero; }
                bool traite = false;
                IntPtr r = s.Message(msg, w, l, ref traite);
                if (traite) return r;
                switch (msg)
                {
                    case Win32.WM_MOUSEMOVE: case Win32.WM_LBUTTONDOWN: case Win32.WM_LBUTTONUP: case Win32.WM_RBUTTONUP:
                        s.Souris(msg, Win32.BasMot(l), Win32.HautMot(l)); return IntPtr.Zero;
                    case Win32.WM_MOUSEWHEEL:   // position à l'écran
                        s.Molette(s.CleSous(Win32.BasMot(l) - s.X, Win32.HautMot(l) - s.Y), Win32.HautMot(w)); return IntPtr.Zero;
                    case Win32.WM_MBUTTONUP:
                        s.ClicMilieu(s.CleSous(Win32.BasMot(l), Win32.HautMot(l))); return IntPtr.Zero;
                    case Win32.WM_MOUSELEAVE:
                        s.suiviSortie = false;
                        if (s.survolee != null) { s.survolee = null; s.SurvolChange(null); s.Redessiner(); }
                        return IntPtr.Zero;
                    case Win32.WM_MOUSEACTIVATE:
                        if (!s.activable) return new IntPtr(Win32.MA_NOACTIVATE);
                        break;
                    case Win32.WM_CAPTURECHANGED: s.appuyee = null; break;
                    case Win32.WM_ACTIVATE:
                        if (((long)w & 0xFFFF) == Win32.WA_INACTIVE) s.Desactivee();
                        break;
                    case Win32.WM_KEYDOWN:
                        s.Touche((int)w); return IntPtr.Zero;
                }
            }
            catch (Exception e) { Journal.Erreur("Fenêtre " + s.GetType().Name + " : " + e); }
            finally { Journal.SiLent(debut, s.GetType().Name, msg); }
            return Win32.DefWindowProc(h, msg, w, l);
        }

        public virtual void Dispose()
        {
            LibererImage();
            if (plaque != null) { plaque.Dispose(); plaque = null; }
            if (Hwnd != IntPtr.Zero)
            {
                surfaces.Remove(Hwnd);
                if (Volatile.Read(ref hoteAccent) == Hwnd)
                {
                    IntPtr autre = IntPtr.Zero;
                    foreach (var h in surfaces.Keys) { autre = h; break; }
                    Volatile.Write(ref hoteAccent, autre);
                }
                Win32.DestroyWindow(Hwnd); Hwnd = IntPtr.Zero;
            }
        }
    }
}
