using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Design.Interface;
using Design.Natif;

namespace Design.Essais
{
    // Menus : groupes d'icônes, touches, largeur, dessin, puis une vraie fenêtre menée au clavier.
    public static partial class Lanceur
    {
        static void Menus()
        {
            // Touches d'un raccourci.
            Egal(3, LignesMenu.Touches("Ctrl+Maj+N").Count, "raccourci : trois touches");
            var plus = LignesMenu.Touches("Ctrl++");
            Verifier(plus.Count == 2 && plus[0] == "Ctrl" && plus[1] == "+", "raccourci : « Ctrl++ » donne Ctrl puis +");
            Egal(0, LignesMenu.Touches(null).Count, "raccourci absent : aucune touche");

            // La colonne d'icônes se réserve pour tout le groupe ou pas du tout.
            var g = new List<ElementMenu> {
                ElementMenu.Ligne("A", null, "", Rien), ElementMenu.Ligne("B", null, Rien), ElementMenu.Separation(),
                ElementMenu.Ligne("C", null, Rien), ElementMenu.Ligne("D", null, Rien), ElementMenu.Entete("T"), ElementMenu.Case("E", false, Rien) };
            var col = LignesMenu.Colonnes(g);
            Verifier(col[0] && col[1], "colonne d'icônes : réservée à tout le groupe dont une ligne a un glyphe");
            Verifier(!col[3] && !col[4], "colonne d'icônes : absente du groupe sans glyphe");
            Verifier(col[6], "colonne d'icônes : réservée pour une case à cocher, même décochée");

            // Un sous-menu vide est inactif ; la coche ne remplace pas un raccourci.
            Verifier(ElementMenu.Sous("S", null, new List<ElementMenu>()).Inactif, "sous-menu vide : ligne inactive");
            Verifier(!ElementMenu.Sous("S", null, new List<ElementMenu> { ElementMenu.Ligne("x", null, Rien) }).Inactif, "sous-menu garni : ligne active");
            Verifier(ElementMenu.Case("C", true, Rien).ADroite == null, "coche : rien à droite de la ligne");

            // Le raccourci, les icônes et le chevron élargissent le menu.
            float nu = LignesMenu.LargeurListe(new List<ElementMenu> { ElementMenu.Ligne("Ouvrir", null, Rien) }, 0);
            Verifier(LignesMenu.LargeurListe(new List<ElementMenu> { ElementMenu.Ligne("Ouvrir", "Ctrl+O", Rien) }, 0) > nu + Theme.ItemEcart, "largeur : le raccourci élargit le menu");
            Verifier(LignesMenu.LargeurListe(new List<ElementMenu> { ElementMenu.Ligne("Ouvrir", null, "", Rien) }, 0) >= nu + Theme.MenuIcone, "largeur : la colonne d'icônes élargit le menu");
            Verifier(LignesMenu.LargeurListe(new List<ElementMenu> { ElementMenu.Sous("Ouvrir", null, g) }, 0) > nu + Theme.ItemEcart, "largeur : le chevron du sous-menu élargit le menu");

            DessinMenu();
            FenetreMenu();
        }

        static void Rien() { }

        static void DessinMenu()
        {
            var l = new List<ElementMenu> {
                ElementMenu.Ligne("Un", "Ctrl+K", Rien), ElementMenu.Ligne("Deux", null, Rien),
                new ElementMenu { Libelle = "Trois", Inactif = true }, ElementMenu.Case("Quatre", true, Rien) };
            const int L = 300;
            int H = (int)Math.Ceiling(LignesMenu.HauteurListe(l));
            var cadre = new RectF(0, 0, L, H);
            List<RectF> z = null;
            var px = Pixels(L, H, t => z = LignesMenu.Peindre(new Pinceau(t), cadre, l, 1, -1));
            Egal(4, z.Count, "dessin du menu : une zone par ligne");
            // Accent de Windows au milieu de la ligne, à 40 près par canal.
            var ac = Theme.Accent;
            Func<byte[], RectF, bool> accentue = (p, r) => { int i = Index(L, (int)((r.G + r.D) / 2), (int)((r.H + r.B) / 2));
                return p[i + 3] > 200 && Math.Abs(p[i] - ac.B * 255) < 40 && Math.Abs(p[i + 1] - ac.G * 255) < 40 && Math.Abs(p[i + 2] - ac.R * 255) < 40; };
            Verifier(accentue(px, z[1]), "dessin du menu : la ligne choisie prend l'accent");
            Verifier(!accentue(px, z[0]) && !accentue(px, z[3]), "dessin du menu : les autres lignes restent sans accent");
            var sousOuvert = Pixels(L, H, t => LignesMenu.Peindre(new Pinceau(t), cadre, l, -1, 0));
            Verifier(accentue(sousOuvert, z[0]) && !accentue(sousOuvert, z[1]), "dessin du menu : la ligne dont le sous-menu est ouvert reste marquée");
            // Une ligne inactive est nettement plus pâle qu'une ligne active.
            int actif = MaxOpacite(px, L, z[0], 0, L / 2), inactif = MaxOpacite(px, L, z[2], 0, L / 2);
            Verifier(actif > 200 && inactif < actif * .6f, "dessin du menu : ligne inactive estompée (" + inactif + " contre " + actif + ")");
            // Coche dans la colonne d'icônes : présente cochée, absente décochée.
            float xi = z[3].G + Theme.ItemMargeH;
            int coche = MaxOpacite(px, L, z[3], (int)xi, (int)(xi + Theme.MenuIcone));
            l[3] = ElementMenu.Case("Quatre", false, Rien);
            var sansCoche = Pixels(L, H, t => LignesMenu.Peindre(new Pinceau(t), cadre, l, 1, -1));
            Verifier(coche > 150 && MaxOpacite(sansCoche, L, z[3], (int)xi, (int)(xi + Theme.MenuIcone)) == 0, "dessin du menu : coche à gauche, seulement si cochée");
            // Un raccourci dessine des touches près du bord droit ; sans raccourci, rien.
            int xd = (int)(z[0].D - Theme.ItemMargeH - 2);
            Verifier(px[Index(L, xd, (int)((z[0].H + z[0].B) / 2)) + 3] > 0 && px[Index(L, xd, (int)((z[3].H + z[3].B) / 2)) + 3] == 0, "dessin du menu : raccourci dessiné en touches");
            Verifier(px[Index(L, xd, (int)((z[0].H + z[0].B) / 2) - (Theme.ToucheH / 2 + 2)) + 3] == 0, "dessin du menu : la touche s'arrête à sa hauteur");
        }

        static int Index(int l, int x, int y) { return (y * l + x) * 4; }

        static int MaxOpacite(byte[] p, int l, RectF r, int x0, int x1)
        {
            int m = 0;
            for (int y = (int)r.H; y < (int)r.B; y++) for (int x = Math.Max(x0, (int)r.G); x < Math.Min(x1, (int)r.D); x++) m = Math.Max(m, p[Index(l, x, y) + 3]);
            return m;
        }

        // Dessine sur une toile neuve et rend ses pixels (bleu, vert, rouge, opacité).
        static byte[] Pixels(int l, int h, Action<Toile> dessin)
        {
            IntPtr memoire = Marshal.AllocHGlobal(l * h * 4);
            try
            {
                var t = new Toile(memoire, l, h);
                t.Effacer();
                dessin(t);
                var a = new byte[l * h * 4];
                for (int y = 0; y < h; y++) for (int x = 0; x < l; x++) for (int c = 0; c < 4; c++) a[Index(l, x, y) + c] = t.Lire(x, y, c);
                return a;
            }
            finally { Marshal.FreeHGlobal(memoire); }
        }

        // Vraie fenêtre de menu, sur le fil STA principal, pilotée par messages clavier. Une seule à l'écran
        // à la fois.
        static void FenetreMenu()
        {
            using (var tour = new Mutex(false, "Design.Essai.Verre"))
            {
                try { tour.WaitOne(); } catch (AbandonedMutexException) { }
                try { FenetreMenuSurSonFil(); }
                finally { tour.ReleaseMutex(); }
            }
        }

        const int VK_ECHAP = 0x1B, VK_ENTREE = 0x0D, VK_GAUCHE = 0x25, VK_DROITE = 0x27, VK_BAS = 0x28;

        static void FenetreMenuSurSonFil()
        {
            var menu = new Menu();
            int choisi = 0;
            bool menuOuvertPendantLAction = true;
            Func<List<ElementMenu>> liste = () => new List<ElementMenu> {
                ElementMenu.Sous("Taille", "", new List<ElementMenu> {
                    ElementMenu.Case("Petit", false, delegate { choisi = 1; }), ElementMenu.Case("Moyen", true, delegate { choisi = 2; menuOuvertPendantLAction = menu.Ouvert; }) }),
                ElementMenu.Ligne("Fin", null, delegate { choisi = 9; }) };
            // Loin du curseur : un menu qui paraît dessous reçoit un survol, qui change la ligne choisie.
            Win32.POINT cur; Win32.GetCursorPos(out cur);
            int x0 = cur.X >= 100 && cur.X <= 700 ? Math.Min(1200, Win32.EcranPrincipal().Right - 480) : 200;   // menu et sous-menu tiennent sur un écran étroit
            // Un menu se ferme s'il perd le focus, et un autre programme peut le prendre pendant l'essai. On
            // rejoue alors la séquence, trois fois au plus.
            uint moi = (uint)Process.GetCurrentProcess().Id;
            bool fermeParAutrui = false, attendue = false;   // la séquence ferme elle-même le menu
            Action quandFerme = delegate { if (attendue) return; uint pid; GetWindowThreadProcessId(Win32.GetForegroundWindow(), out pid); if (pid != moi) fermeParAutrui = true; };
            Func<bool> ouvrir = () => { fermeParAutrui = false; attendue = false; choisi = 0; menuOuvertPendantLAction = true; menu.Ouvrir(liste(), x0, 200, 240, quandFerme); Pomper(120); return true; };
            Action<int> touche = vk => { Win32.PostMessage(menu.Hwnd, Win32.WM_KEYDOWN, new IntPtr(vk), IntPtr.Zero); Pomper(60); };
            try
            {
                for (int k = 0; k < 3; k++)
                {
                    ouvrir();
                    bool aucun = SousMenuVisible() == IntPtr.Zero;
                    touche(VK_BAS); touche(VK_DROITE);
                    bool ouvert = Attendre(() => SousMenuVisible() != IntPtr.Zero);
                    var enfant = SousMenuVisible();
                    Win32.RECT re = new Win32.RECT(), rp = new Win32.RECT();
                    if (enfant != IntPtr.Zero) { GetWindowRect(enfant, out re); GetWindowRect(menu.Hwnd, out rp); }
                    touche(VK_BAS); attendue = true; touche(VK_ENTREE);
                    bool ferme = Attendre(() => !menu.Ouvert && SousMenuVisible() == IntPtr.Zero);
                    if (fermeParAutrui && k < 2) { Console.WriteLine("Rejoué : menu fermé par une fenêtre d'un autre programme"); continue; }
                    Verifier(aucun, "menu : aucun sous-menu à l'ouverture");
                    Verifier(ouvert, "menu : → sur « Taille › » ouvre son sous-menu");
                    Verifier(enfant != IntPtr.Zero && Math.Abs(re.Left - (rp.Right - Theme.SousMenuChevauchement)) <= 1 && Math.Abs(re.Top - rp.Top) <= 1,
                        "menu : le sous-menu se pose contre le bord droit, sa première ligne en face de la ligne mère (" + re.Left + "," + re.Top + " ; menu " + rp.Right + "," + rp.Top + ")");
                    Egal(2, choisi, "menu : le clavier passe au sous-menu, Entrée choisit sa ligne");
                    Verifier(ferme, "menu : choisir dans le sous-menu ferme les deux menus");
                    // Le menu doit être fermé avant que l'action parte, car elle peut ouvrir une fenêtre ou
                    // un autre menu.
                    Verifier(!menuOuvertPendantLAction, "menu : choisir dans le sous-menu ferme le menu racine avant l'action");
                    break;
                }

                for (int k = 0; k < 3; k++)
                {
                    ouvrir();
                    touche(VK_BAS); touche(VK_DROITE); touche(VK_GAUCHE);
                    bool referme = Attendre(() => menu.Ouvert && SousMenuVisible() == IntPtr.Zero);
                    touche(VK_BAS); attendue = true; touche(VK_ENTREE);
                    if (fermeParAutrui && k < 2) { Console.WriteLine("Rejoué : menu fermé par une fenêtre d'un autre programme"); continue; }
                    Verifier(referme, "menu : ← referme le sous-menu, le menu reste ouvert");
                    Egal(9, choisi, "menu : après ←, les flèches reviennent au menu");
                    break;
                }

                for (int k = 0; k < 3; k++)
                {
                    ouvrir();
                    touche(VK_BAS); touche(VK_DROITE);
                    bool rouvert = Attendre(() => SousMenuVisible() != IntPtr.Zero);
                    attendue = true; menu.Fermer();
                    Pomper(100);
                    bool fermes = Attendre(() => SousMenuVisible() == IntPtr.Zero);
                    if (fermeParAutrui && k < 2) { Console.WriteLine("Rejoué : menu fermé par une fenêtre d'un autre programme"); continue; }
                    Verifier(rouvert, "menu : sous-menu rouvert");
                    Verifier(fermes, "menu : fermer le menu ferme son sous-menu");
                    break;
                }
            }
            finally { menu.Dispose(); }
        }

        // Attend une condition, une seconde au plus, en traitant les messages. Un délai fixe échouerait sur
        // une machine chargée.
        static bool Attendre(Func<bool> condition, int ms = 1000)
        {
            var fin = DateTime.Now.AddMilliseconds(ms);
            while (!condition() && DateTime.Now < fin) Pomper(20);
            return condition();
        }

        // Sous-menu visible de ce processus ; Design, s'il tourne, a les siens.
        static IntPtr SousMenuVisible()
        {
            IntPtr trouve = IntPtr.Zero;
            uint moi = (uint)Process.GetCurrentProcess().Id;
            EnumWindows((h, p) =>
            {
                uint pid; GetWindowThreadProcessId(h, out pid);
                if (pid == moi && Win32.Titre(h) == "Design.SousMenu" && IsWindowVisible(h)) { trouve = h; return false; }
                return true;
            }, IntPtr.Zero);
            return trouve;
        }

        delegate bool ProcFenetre(IntPtr h, IntPtr p);
        [DllImport("user32.dll")] static extern bool EnumWindows(ProcFenetre f, IntPtr p);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Win32.RECT r);
    }
}
