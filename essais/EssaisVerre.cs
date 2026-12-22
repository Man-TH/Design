using System;
using System.Runtime.InteropServices;
using System.Threading;
using Design.Interface;
using Design.Natif;

namespace Design.Essais
{
    // Verre d'une vraie fenêtre, posée sur un damier et lue à l'écran. Juste hors de l'arrondi, le damier
    // doit rester net ; dedans, deux cases voisines doivent se fondre. Le flou d'accent échoue au premier
    // contrôle, une simple teinte au second.
    public static partial class Lanceur
    {
        sealed class Damier : Surface
        {
            public Damier() : base("Design.Essai.Damier", false, false) { }
            protected override void Dessiner(Pinceau p)
            {
                for (int y = 0; y < Hauteur; y += 4)
                    for (int x = 0; x < Largeur; x += 4)
                        p.Remplir(new RectF(x, y, x + 4, y + 4), ((x + y) / 4) % 2 == 0 ? new Couleur(0, 0, 0, 1f) : new Couleur(255, 255, 255, 1f));
            }
        }

        sealed class VoletEssai : Volet
        {
            public VoletEssai() : base("Design.Essai.Volet", false) { }
            protected override float Rayon { get { return Theme.ApercuRayon; } }
            protected override Couleur Fond { get { return Theme.BulleFond; } }
            protected override void DessinerContenu(Pinceau p) { }
            public void Ouvrir(int x, int y, int l, int h) { OuvrirVolet(x, y, l, h, null); }
            public void Bouger(int x, int y) { DeplacerVolet(x, y); }
        }

        // Surface qui redemande une autre taille pendant son premier dessin, comme quand le Shell lit une
        // icône.
        sealed class Redemandee : Surface
        {
            public int Passages, LargeurVue, HauteurVue;
            public bool PinceauGarde = true;
            public Redemandee() : base("Design.Essai.Redemandee", false, false) { }
            protected override void Dessiner(Pinceau p)
            {
                Passages++;
                if (Passages == 1)
                {
                    Placer(X, Y, Largeur * 4, Hauteur * 4);
                    // Le pinceau en cours est toujours celui de la surface, et son image est intacte.
                    var champ = typeof(Surface).GetField("pinceau", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    PinceauGarde = champ != null && ReferenceEquals(champ.GetValue(this), p);
                }
                p.Remplir(new RectF(0, 0, Largeur, Hauteur), new Couleur(200, 40, 40, 1f));
                LargeurVue = p.Toile.Largeur; HauteurVue = p.Toile.Hauteur;
            }
        }

        // La demande faite pendant le dessin est servie après, avant la pose.
        static void DessinRedemande()
        {
            var s = new Redemandee();
            try
            {
                s.Placer(-4000, -4000, 40, 30);   // hors de l'écran, jamais montrée
                Verifier(s.PinceauGarde, "image redemandée pendant son dessin : l'image mémoire n'est pas refaite sous le pinceau qui y écrit");
                Egal(2, s.Passages, "image redemandée pendant son dessin : refaite une fois après lui, jamais au milieu");
                Verifier(s.Largeur == 160 && s.Hauteur == 120 && s.LargeurVue == 160 && s.HauteurVue == 120, "image redemandée : la seconde passe peint à la nouvelle taille (" + s.LargeurVue + " × " + s.HauteurVue + ")");
                s.Redessiner();
                Egal(3, s.Passages, "image suivante : une seule passe");
            }
            finally { s.Dispose(); }
            // Taille refusée par Windows (160 Go) : rien n'est écrit, et la taille suivante fonctionne.
            var g = new Redemandee { Passages = 1 };
            try
            {
                g.Placer(-4000, -4000, 200000, 200000);
                Egal(1, g.Passages, "image refusée par Windows : rien n'est peint");
                g.Placer(-4000, -4000, 40, 30);
                Egal(2, g.Passages, "après une image refusée : la taille suivante se peint");
            }
            finally { g.Dispose(); }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern IntPtr OpenInputDesktop(int drapeaux, bool heriter, int acces);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool CloseDesktop(IntPtr bureau);

        // Le bureau sécurisé de Windows remplace le nôtre : tout pixel se lit noir.
        static bool EcranLisible()
        {
            IntPtr b = OpenInputDesktop(0, false, 1);
            if (b == IntPtr.Zero) return false;
            CloseDesktop(b);
            return true;
        }

        static void Verre()
        {
            // La composition demande un fil STA avec sa file de messages : c'est le fil principal. Un mutex
            // évite deux essais du verre en même temps à l'écran.
            if (!EcranLisible()) { Console.WriteLine("Non vérifié : verre à l'écran (session verrouillée ou demande d'autorisation de Windows ouverte)"); return; }
            using (var tour = new Mutex(false, "Design.Essai.Verre"))
            {
                try { tour.WaitOne(); } catch (AbandonedMutexException) { }
                try { VerreSurSonFil(); OmbreEnFenetre(); }
                finally { tour.ReleaseMutex(); }
            }
        }

        static void VerreSurSonFil()
        {
            const int X = 300, Y = 300, L = 240, H = 96;
            var damier = new Damier();
            var volet = new VoletEssai();
            try
            {
                damier.Placer(X - 40, Y - 40, L + 80, H + 80);
                damier.Afficher(false);
                volet.Ouvrir(X, Y, L, H);
                Pomper(600);
                // Hors de l'arrondi, à plus de 3 px de la courbe : damier intact.
                int dehors = Gris(X + 1, Y + 1), attendu = (((X + 1) - (X - 40)) / 4 + ((Y + 1) - (Y - 40)) / 4) % 2 == 0 ? 0 : 255;
                Verifier(Math.Abs(dehors - attendu) <= 3, "verre : aucun flou hors de l'arrondi (coin : " + dehors + ", damier : " + attendu + ")");
                // À gauche du bord, l'ombre assombrit le damier mais garde son contraste.
                int g1 = Gris(X - 2, Y + H / 2), g2 = Gris(X - 6, Y + H / 2);
                Verifier(Math.Abs(g1 - g2) > 100, "verre : aucun flou au-delà du bord gauche (cases voisines " + g1 + " et " + g2 + ")");
                // Dedans, deux cases voisines se fondent.
                int a = Gris(X + L / 2, Y + H / 2), b = Gris(X + L / 2 + 4, Y + H / 2);
                Verifier(Math.Abs(a - b) < 16, "verre : l'intérieur est flou (cases voisines " + a + " et " + b + ")");
                // L'ombre se voit sous le volet.
                int sousVolet = Clair(X + L / 2, Y + H + 5), avantDroite = Clair(X + L + 30, Y + H + 14);
                Verifier(sousVolet < 235, "verre : l'ombre assombrit ce qui est sous le volet (case blanche à " + sousVolet + ")");
                // Dans l'ordre : le volet puis sa plaque, sans rien entre eux.
                IntPtr dessous = GetWindow(volet.Hwnd, GW_HWNDNEXT);
                Verifier(dessous == volet.Dessous && dessous != volet.Hwnd, "verre : la plaque est juste sous le volet");
                var c = new System.Text.StringBuilder(64); GetClassName(dessous, c, 64);
                Egal("Design.Verre", c.ToString(), "verre : la fenêtre sous le volet est sa plaque");
                // Volet déplacé : la plaque et l'ombre suivent.
                volet.Bouger(X + 37, Y + 11);
                Pomper(100);
                Win32.RECT rv;
                GetWindowRect(volet.Hwnd, out rv);
                Verifier(rv.Left == X + 37 && rv.Top == Y + 11 && volet.X == X + 37 && volet.Y == Y + 11, "verre : volet déplacé à sa place (" + rv.Left + "," + rv.Top + ")");
                int apresDroite = Clair(X + L + 30, Y + H + 14);
                Verifier(apresDroite < avantDroite - 10, "verre : son ombre l'a suivi (" + avantDroite + " puis " + apresDroite + ")");
                Verifier(GetWindow(volet.Hwnd, GW_HWNDNEXT) == volet.Dessous, "verre : après déplacement, la plaque est toujours juste sous le volet");
                // Point couvert par la nouvelle place seulement : flou si la plaque a suivi.
                int dans = Gris(X + 37 + L - 16, Y + 11 + H / 2), dans2 = Gris(X + 37 + L - 12, Y + 11 + H / 2);
                Verifier(Math.Abs(dans - dans2) < 16, "verre : la plaque a suivi, le bord neuf est flou (" + dans + " et " + dans2 + ")");
                volet.Fermer();
                Pomper(200);
                Verifier(!IsWindowVisible(dessous), "verre : la plaque disparaît avec son volet");
                // Sans animations, rien ne passe après la fermeture : elle doit retirer le verre elle-même.
                Mouvement.Forcer(false);
                try
                {
                    volet.Ouvrir(X, Y, L, H); Pomper(60);
                    bool vue = IsWindowVisible(volet.Dessous);
                    volet.Fermer();
                    Verifier(vue && !IsWindowVisible(volet.Dessous), "verre : sans animations, la plaque part en même temps que le volet");
                }
                finally { Mouvement.Forcer(null); }
            }
            finally { volet.Dispose(); damier.Dispose(); }
        }

        // Windows 10 refuse la plaque : l'ombre a sa propre fenêtre, juste sous le volet, et le suit.
        static void OmbreEnFenetre()
        {
            const int X = 300, Y = 300, L = 240, H = 96;
            var refus = typeof(Plaque).GetField("refusNote", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            bool avant = (bool)refus.GetValue(null);
            refus.SetValue(null, true);
            var volet = new VoletEssai();
            try
            {
                volet.Ouvrir(X, Y, L, H); Pomper(300);
                IntPtr ombre = GetWindow(volet.Hwnd, GW_HWNDNEXT);
                Verifier(volet.Dessous == volet.Hwnd, "ombre en fenêtre : aucune plaque");
                Egal("Design.Ombre", Win32.Titre(ombre), "ombre en fenêtre : juste sous le volet");
                Win32.RECT a, b, v;
                Win32.GetWindowRect(ombre, out a);
                volet.Bouger(X + 37, Y + 11); Pomper(60);
                Win32.GetWindowRect(ombre, out b);
                Win32.GetWindowRect(volet.Hwnd, out v);
                Verifier(v.Left == X + 37 && v.Top == Y + 11, "ombre en fenêtre : le volet va où on le pose (" + v.Left + "," + v.Top + ")");
                Verifier(b.Left - a.Left == 37 && b.Top - a.Top == 11, "ombre en fenêtre : suit du même pas (" + (b.Left - a.Left) + "," + (b.Top - a.Top) + ")");
                Verifier(GetWindow(volet.Hwnd, GW_HWNDNEXT) == ombre, "ombre en fenêtre : toujours juste sous le volet");
                volet.Fermer(); Pomper(300);
                Verifier(!IsWindowVisible(ombre), "ombre en fenêtre : disparaît avec le volet");
            }
            finally { refus.SetValue(null, avant); volet.Dispose(); }
        }

        // Traite les messages du fil, dont la composition a besoin.
        static void Pomper(int ms)
        {
            var fin = DateTime.Now.AddMilliseconds(ms);
            Win32.MSG m;
            while (DateTime.Now < fin)
            {
                while (PeekMessage(out m, IntPtr.Zero, 0, 0, 1)) { Win32.TranslateMessage(ref m); Win32.DispatchMessage(ref m); }
                Thread.Sleep(10);
            }
        }

        // Case blanche la plus proche : la plus claire sur huit pixels, une case en faisant quatre.
        static int Clair(int x, int y) { int m = 0; for (int i = 0; i < 8; i++) m = Math.Max(m, Gris(x + i, y)); return m; }

        // Niveau de gris d'un pixel de l'écran.
        // La zone entière est copiée : lu seul, un pixel est recomposé à part et perd l'ombre qui déborde sur lui.
        static int Gris(int x, int y)
        {
            const int M = 256;
            IntPtr dc = Win32.GetDC(IntPtr.Zero), copie = CreateCompatibleDC(dc), image = CreateCompatibleBitmap(dc, 2 * M, 2 * M), avant = SelectObject(copie, image);
            try
            {
                BitBlt(copie, 0, 0, 2 * M, 2 * M, dc, x - M, y - M, SRCCOPY);
                uint c = GetPixel(copie, M, M);
                return (int)(((c & 0xFF) + ((c >> 8) & 0xFF) + ((c >> 16) & 0xFF)) / 3);
            }
            finally { SelectObject(copie, avant); DeleteObject(image); DeleteDC(copie); Win32.ReleaseDC(IntPtr.Zero, dc); }
        }

        const int SRCCOPY = 0x00CC0020;
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int l, int h);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr vers, int x, int y, int l, int h, IntPtr de, int dx, int dy, int mode);
        const uint GW_HWNDNEXT = 2;
        [DllImport("gdi32.dll")] static extern uint GetPixel(IntPtr dc, int x, int y);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint relation);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder s, int n);
        [DllImport("user32.dll")] static extern bool PeekMessage(out Win32.MSG m, IntPtr h, int min, int max, int retirer);
    }
}
