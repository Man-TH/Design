using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Design.Dock;
using Design.Interface;
using Design.Natif;

namespace Design.Essais
{
    // Dock : règles, puis icônes et dépôts réels du Shell.
    public static partial class Lanceur
    {
        static void Dock()
        {
            MesuresEtTaille();
            Composition();
            Ordre();
            Appartenance();
            Depots();
            BasculeDeLApercu();
            Images();
            DeposesReels();
        }

        static void MesuresEtTaille()
        {
            var m = MesuresDock.Pour(48, 12, 1);
            Verifier(m.Marge == 5 && m.Separateur == 13 && m.Hauteur == 58 && m.Largeur == 599 && m.Icone == 40 && m.Reserve == 70,
                     "mesures du dock à 48 px (" + m.Marge + "," + m.Separateur + "," + m.Hauteur + "," + m.Largeur + "," + m.Icone + "," + m.Reserve + ")");
            var g = MesuresDock.Pour(96, 12, 1);
            Verifier(g.Marge == 10 && g.Separateur == 26 && g.Hauteur == 116, "mesures proportionnelles à la taille");
            Egal(64, MesuresDock.TailleDepuisLargeur(799, 12, 1), "étirement : largeur 799 donne la taille 64");
            Egal(Theme.DockCaseMax, MesuresDock.TailleDepuisLargeur(99999, 12, 1), "étirement borné en haut");
            Egal(Theme.DockCaseMin, MesuresDock.TailleDepuisLargeur(10, 12, 1), "étirement borné en bas");
        }

        static FenetreApp F(int n, string id, string exe) { return new FenetreApp { Hwnd = new IntPtr(n), Id = id, Exe = exe, Arrivee = n, RangApp = n }; }

        static void Composition()
        {
            var pins = new List<ElementDock> {
                new ElementDock { Id = "App.A", Cible = @"C:\a.exe", Section = ContenuDock.GAUCHE },
                new ElementDock { Id = @"C:\b.exe", Cible = @"C:\b.exe" },
                new ElementDock { Id = "Microsoft.Windows.Explorer", Cible = "::{52205FD8-5DFB-447D-801A-D0B52F2E83E1}" } };
            var fen = new List<FenetreApp> { F(1, "App.A", @"C:\a.exe"), F(2, null, @"c:\B.EXE"), F(3, "Autre!App", @"C:\w\autre.exe"),
                F(4, "Autre!App", @"C:\w\autre.exe"), F(5, null, @"C:\x\z.exe"), F(6, "Microsoft.Windows.Explorer", @"C:\Windows\explorer.exe"),
                F(7, "Chrome.Profil2", @"C:\a.exe"), F(8, null, @"C:\x\Z.exe") };
            var r = ContenuDock.Composer(pins, fen);
            Egal(5, r.Count, "composition : trois épingles et deux applications ouvertes");
            Verifier(r[0].Id == "App.A" && r[0].Epingle && r[0].Section == ContenuDock.GAUCHE, "section de gauche : ses épingles d'abord");
            Verifier(r[1].Id == @"C:\b.exe" && r[2].Id == "Microsoft.Windows.Explorer" && r[1].Epingle && r[1].Section == ContenuDock.PRINCIPALE, "section principale après le séparateur, dans son ordre");
            // Les applications ouvertes non épinglées à la fin du dock, tout à droite.
            Verifier(r[3].Id == "Autre!App" && r[4].Id == @"C:\x\z.exe" && !r[3].Epingle && !r[4].Epingle && r[3].Section == ContenuDock.PRINCIPALE && r[4].Section == ContenuDock.PRINCIPALE,
                     "applications ouvertes non épinglées au bout du dock, dans leur ordre d'apparition");
            Egal(1, ContenuDock.NombreAGauche(r), "seules les épingles de gauche dans la section de gauche");
            Egal(2, r[0].Fenetres.Count, "fenêtre rattachée par identifiant, et par exécutable quand l'identifiant diffère");
            Egal(1, r[1].Fenetres.Count, "fenêtre sans identifiant rattachée par exécutable, casse ignorée");
            Egal(2, r[3].Fenetres.Count, "deux fenêtres de la même application regroupées");
            Egal(2, r[4].Fenetres.Count, "deux fenêtres sans identifiant du même exécutable regroupées");
            // Une nouvelle fenêtre prend le rang de son application, même si la première s'est fermée. Seule
            // une nouvelle application va au bout.
            var a1 = F(1, "App.Un", null); var b2 = F(2, "App.Deux", null); var a3 = F(3, "App.Un", null);
            a3.RangApp = Fenetres.RangDeLApplication(new[] { a1, b2 }, a3);
            Egal(1L, a3.RangApp, "fenêtre neuve d'une application ouverte : rang de l'application");
            var c4 = F(4, null, @"C:\x\neuve.exe"); c4.RangApp = Fenetres.RangDeLApplication(new[] { a1, b2, a3 }, c4);
            Egal(4L, c4.RangApp, "application nouvelle : rang neuf, au bout");
            var apres = ContenuDock.Composer(new List<ElementDock>(), new[] { b2, a3, c4 });
            Egal("App.Un,App.Deux," + @"C:\x\neuve.exe", string.Join(",", apres.ConvertAll(x => x.Id)), "première fenêtre fermée : l'application reste avant celles ouvertes après elle");
            var melee = ContenuDock.Ranger(new[] { E("Ouverte", false, ContenuDock.GAUCHE), E("P1", true, ContenuDock.PRINCIPALE), E("G1", true, ContenuDock.GAUCHE) });
            Egal("G1,P1,Ouverte", string.Join(",", melee.ConvertAll(e => e.Id)), "ordre unique : épingles de gauche, principales, puis non épinglées, quelle que soit leur section notée");
            // Un changement de premier plan refait la liste sans changer l'image : le clic suivant doit encore la trouver.
            var refaite = ContenuDock.Composer(pins, fen);
            for (int k = 0; k < r.Count; k++) Egal(k, ContenuDock.Rang(refaite, r[k]), "liste refaite à l'identique : l'élément dessiné " + k + " reste cliquable");
            Egal(-1, ContenuDock.Rang(refaite, new ElementDock { Id = "absent" }), "élément parti du dock : aucune place");
            Verifier(ContenuDock.Signature(r) != ContenuDock.Signature(ContenuDock.Composer(pins, fen.GetRange(0, 7))), "la signature change avec le nombre de fenêtres");
            var lignes = ContenuDock.Lignes(new[] { "# commentaire", "", " App.A ", "App.A", "B" });
            Verifier(lignes.Count == 2 && lignes[0] == "App.A" && lignes[1] == "B", "fichier des épingles : commentaires, vides et doubles ignorés");
        }

        static void Ordre()
        {
            // La ligne « | » sépare les deux sections ; sans elle, tout est dans la principale.
            List<string> g, p;
            ContenuDock.Sections(new List<string> { "A", "B" }, out g, out p);
            Verifier(g.Count == 0 && string.Join(",", p) == "A,B", "fichier sans séparation : tout dans la section principale");
            ContenuDock.Sections(ContenuDock.Lignes(new[] { "A", "|", "B", "C" }), out g, out p);
            Verifier(string.Join(",", g) == "A" && string.Join(",", p) == "B,C", "fichier avec séparation : A à gauche, B et C dans la principale");
            Egal("A,|,B", string.Join(",", ContenuDock.Joindre(new List<string> { "A" }, new List<string> { "B" })), "épingles enregistrées avec la ligne de séparation");

            // Rangement dans les deux sections. À gauche : L1 ; principale : Explorateur, Chrome, Word ; au
            // bout, Paramètres et Bloc-notes, ouverts et non épinglés.
            var v = new List<ElementDock> { E("L1", true, ContenuDock.GAUCHE), E("Explorateur", true, ContenuDock.PRINCIPALE), E("Chrome", true, ContenuDock.PRINCIPALE),
                                            E("Word", true, ContenuDock.PRINCIPALE), E("Paramètres", false, ContenuDock.PRINCIPALE), E("Bloc-notes", false, ContenuDock.PRINCIPALE) };
            Egal("L1,Explorateur,|,Chrome,Word", string.Join(",", ContenuDock.Ordonner(v, "Explorateur", 1, ContenuDock.GAUCHE)), "épingle principale glissée à gauche");
            Egal("Neuf,L1,|,Explorateur,Chrome,Word", string.Join(",", ContenuDock.Ordonner(v, "Neuf", 0, ContenuDock.GAUCHE)), "dépôt en tête de la section de gauche");
            Egal("L1,|,Word,Explorateur,Chrome", string.Join(",", ContenuDock.Ordonner(v, "Word", 1, ContenuDock.PRINCIPALE)), "épingle remise en tête de la section principale");
            Egal("L1,|,Explorateur,Word,Chrome", string.Join(",", ContenuDock.Ordonner(v, "Word", 2, ContenuDock.PRINCIPALE)), "épingle déplacée dans la section principale");
            Egal("|,Explorateur,Chrome,Word,L1", string.Join(",", ContenuDock.Ordonner(v, "L1", 99, ContenuDock.PRINCIPALE)), "épingle de gauche glissée au bout : après les épingles principales");
            Egal("L1,|,Explorateur,Chrome,Word", string.Join(",", ContenuDock.Ordonner(v, "Word", 99, ContenuDock.PRINCIPALE)),
                 "épingle lâchée parmi les non épinglées : rangée au bout des épingles, ses voisines ouvertes restent non épinglées");
            Egal("L1,|,Bloc-notes,Explorateur,Chrome,Word", string.Join(",", ContenuDock.Ordonner(v, "Bloc-notes", 1, ContenuDock.PRINCIPALE)), "application ouverte glissée parmi les épingles : épinglée là");
            Egal("Bloc-notes,L1,|,Explorateur,Chrome,Word", string.Join(",", ContenuDock.Ordonner(v, "Bloc-notes", 0, ContenuDock.GAUCHE)), "application ouverte glissée à gauche : épinglée là");
            Egal("L1,|,Explorateur,Chrome,Word", string.Join(",", ContenuDock.Ordonner(v, "Bloc-notes", 5, ContenuDock.PRINCIPALE)),
                 "application ouverte reposée parmi les non épinglées : reste ouverte, sans épingle");
            Egal("L1,|,Explorateur,Chrome,Word,Bloc-notes", string.Join(",", ContenuDock.Garder(v, "Bloc-notes")), "« Garder dans le Dock » : épinglée au bout des épingles principales, Paramètres reste ouvert");
            bool reste;
            var sansWord = v.FindAll(e => e.Id != "Word");
            Egal(3, ContenuDock.RangDuDepot(sansWord, v[3], 99, ContenuDock.PRINCIPALE, out reste), "case vide d'une épingle lâchée au bout : après la dernière épingle");
            var sansBloc = v.FindAll(e => e.Id != "Bloc-notes");
            Verifier(ContenuDock.RangDuDepot(sansBloc, v[5], 5, ContenuDock.PRINCIPALE, out reste) == 5 && reste, "case vide d'une application ouverte reposée parmi les non épinglées : à sa place");
            Egal(ContenuDock.GAUCHE, ContenuDock.SectionDuPoint(100, 99), "point à gauche du séparateur : section de gauche");
            Egal(ContenuDock.PRINCIPALE, ContenuDock.SectionDuPoint(100, 101), "point à droite du séparateur : section principale");
            var x = new float[] { 5, 53, 101, 162, 210 };
            Egal(0, ContenuDock.RangParCentres(x, 48, 20), "rang par centres : avant la première");
            Egal(3, ContenuDock.RangParCentres(x, 48, 150), "rang par centres : sur le séparateur, avant la première case qui le suit");
            Egal(4, ContenuDock.RangParCentres(x, 48, 210), "rang par centres : entre deux cases");
            Egal(5, ContenuDock.RangParCentres(x, 48, 999), "rang par centres : à la fin");
            Agrandir();
        }

        static ElementDock E(string id, bool epingle, int section) { return new ElementDock { Id = id, Epingle = epingle, Section = section }; }


        // La case visée atteint la taille voulue, l'effet s'éteint à la portée, le point sous le curseur ne
        // bouge pas, et le dock s'élargit d'au plus 2S.
        static void Agrandir()
        {
            var a = new Agrandissement(48, 96, 144);
            float c = 1000;
            Verifier(Math.Abs(a.Echelle(c - 24, c + 24, c) * 48 - 96) < .01f, "agrandissement : la case sous le curseur atteint 96 px (" + a.Echelle(c - 24, c + 24, c) * 48 + ")");
            Verifier(Math.Abs(a.Echelle(c + 150, c + 198, c) - 1) < 1e-4, "agrandissement : une case au-delà de la portée garde sa taille");
            float v1 = a.Echelle(c + 24, c + 72, c), v2 = a.Echelle(c + 72, c + 120, c), v3 = a.Echelle(c + 120, c + 168, c);
            Verifier(v1 > v2 && v2 > v3 && v3 > 1 && v1 < 2, "agrandissement : les voisines décroissent avec la distance (" + v1 + ", " + v2 + ", " + v3 + ")");
            Verifier(Math.Abs(a.Position(c, c) - c) < 1e-4, "agrandissement : le point sous le curseur ne bouge pas");
            bool monotone = true; float avant = float.MinValue;
            for (float p = c - 400; p <= c + 400; p += 1) { float q = a.Position(p, c); if (q <= avant) monotone = false; avant = q; }
            Verifier(monotone, "agrandissement : l'ordre des cases est gardé");
            Verifier(Math.Abs(a.Position(c + 500, c) - (c + 500) - a.S) < 1e-3 && Math.Abs(a.Position(c - 500, c) - (c - 500) + a.S) < 1e-3, "agrandissement : le dock s'élargit de 2S au plus");
            Verifier(new Agrandissement(48, 48, 144).Nul, "agrandissement à 100 % : aucun effet");
            Egal(96f, Agrandissement.Hauteur(48, 200), "taille visée : double de la case");
            Egal(128f, Agrandissement.Hauteur(96, 200), "taille visée bornée à 128 px");
            Egal(48f, Agrandissement.Hauteur(48, 100), "taille visée jamais sous la case");
            Verifier(Agrandissement.Sortante(0) == 0 && Agrandissement.Sortante(1) == 1 && Agrandissement.Sortante(.5f) > .5f, "courbe d'entrée : rapide puis posée");
            Verifier(Agrandissement.Rebond(0, 3) == 0 && Math.Abs(Agrandissement.Rebond(1, 3)) < 1e-4 && Agrandissement.Rebond(1f / 6, 3) > .9f, "rebond : part et revient au sol, sommet au premier bond");
            CentreDeLAgrandissement();
            Egal(1080, DockFlottant.BasFenetre(1074f, 1080), "fenêtre du dock : descend jusqu'au bord de l'écran");
            Egal(1121, DockFlottant.BasFenetre(1120.6f, 1080), "fenêtre du dock : suit le dock qui glisse sous le bord");
        }

        // La souris saute d'une icône à l'autre : le centre la rejoint sans dépassement. Si elle glisse, il
        // la suit exactement. Sans agrandissement visible, il saute.
        static void CentreDeLAgrandissement()
        {
            var c = new CentreAgrandi();
            c.Suivre(200, 0, true, 0, 48);
            Verifier(!c.Libre && c.X == 200, "centre : entrée sur le dock au repos, il est le curseur");
            c.Suivre(230, 200, false, 1, 48);
            Verifier(!c.Libre && c.X == 230, "centre : glissement continu, il suit exactement");
            c.Suivre(800, 230, true, 1, 48);
            Verifier(c.Libre && c.X == 230, "centre : retour ailleurs sur le dock, il ne saute pas");
            float avant = c.X, pasMax = 0, premier = 0; bool depasse = false, monotone = true; int images = 0;
            while (c.Avancer(800, 16) && images < 200)
            {
                float pas = c.X - avant;
                if (images == 0) premier = pas;
                if (pas < 0) monotone = false;
                if (c.X > 800.001f) depasse = true;
                pasMax = Math.Max(pasMax, pas); avant = c.X; images++;
            }
            Verifier(premier > 0 && premier < 30, "centre : départ en douceur, première image " + premier + " px sur 570");
            Verifier(monotone && !depasse, "centre : aucun recul ni dépassement");
            Verifier(images > 5 && images <= 40 && !c.Libre && c.X == 800, "centre : rejoint le curseur en " + images + " images de 16 ms");
            Verifier(pasMax < 570 * .2f, "centre : plus grand pas " + pasMax + " px, aucun bond");
            var d = new CentreAgrandi(); d.Suivre(100, 0, true, 0, 48); d.Suivre(700, 100, true, 1, 48);
            int n = 0; bool sage = true;
            while (d.Avancer(700, 100) && n < 50) { if (d.X > 700.001f || d.X < 99.999f) sage = false; n++; }
            Verifier(sage && !d.Libre && d.X == 700, "centre : stable avec des images lentes (100 ms), arrivé en " + n);
            var e = new CentreAgrandi(); e.Suivre(100, 0, true, 0, 48); e.Suivre(160, 100, false, 1, 48);
            Verifier(e.Libre, "centre : un saut de plus d'une case d'un mouvement à l'autre glisse aussi");
            var f = new CentreAgrandi(); f.Suivre(100, 0, true, 0, 48); f.Suivre(900, 100, true, 0, 48);
            Verifier(!f.Libre && f.X == 900, "centre : sans agrandissement visible, il saute au curseur");
            var g = new CentreAgrandi(); g.Suivre(100, 0, true, 0, 48); g.Suivre(700, 100, true, 1, 48);
            for (int i = 0; i < 8; i++) g.Avancer(700, 16);
            g.Suivre(400, 700, false, 1, 48);
            int k = 0; while (g.Avancer(400, 16) && k < 200) k++;
            Verifier(!g.Libre && g.X == 400, "centre : le curseur qui bouge pendant le glissement est rejoint");
            // Un geste vif, puis la souris continue à 1 000 px/s : l'écart du saut se referme sans attendre qu'elle s'arrête.
            var v = new CentreAgrandi(); float souris = 100; v.Suivre(souris, 0, true, 0, 48);
            v.Suivre(souris + 60, souris, false, 1, 48); souris += 60;
            float retard = 0;
            for (int i = 1; i <= 50; i++) { v.Suivre(souris + 7, souris, false, 1, 48); souris += 7; v.Avancer(souris, 7); if (i == 29) retard = Math.Abs(souris - v.X); }
            Verifier(retard < 6, "centre : 200 ms après un geste vif, " + retard + " px derrière une souris qui bouge encore");
            Verifier(!v.Libre && v.X == souris, "centre : de nouveau collé à la souris sans qu'elle s'arrête");
        }

        static void Appartenance()
        {
            Verifier(Fenetres.EstDeLaBarre(true, false, 0, false), "fenêtre ordinaire dans la barre");
            Verifier(!Fenetres.EstDeLaBarre(false, false, 0, false), "fenêtre invisible exclue");
            Verifier(!Fenetres.EstDeLaBarre(true, true, 0, false), "fenêtre masquée par le système exclue");
            Verifier(!Fenetres.EstDeLaBarre(true, false, Win32.WS_EX_TOOLWINDOW, false), "fenêtre d'outil exclue");
            Verifier(!Fenetres.EstDeLaBarre(true, false, 0, true), "fenêtre possédée exclue");
            Verifier(Fenetres.EstDeLaBarre(true, false, 0x40000, true), "fenêtre qui demande la barre incluse même possédée");
            Verifier(!Fenetres.EstDeLaBarre(true, false, Win32.WS_EX_NOACTIVATE, false), "fenêtre non activable exclue");
            Verifier(!Fenetres.EstDeLaBarre(true, true, 0x40000, false), "fenêtre masquée exclue même si elle demande la barre");

            // Applications de bureau et surfaces du système. Une notification faisait apparaître « Nouvelle
            // notification » dans le dock pendant 6 secondes.
            IntPtr essai = Win32.CreateWindowEx(0, "Static", "Essai du dock", Win32.WS_POPUP | 0x10000000, -3000, -3000, 40, 40, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            try
            {
                Verifier(essai != IntPtr.Zero && Fenetres.DApplicationDeBureau(essai), "fenêtre ordinaire : application de bureau");
                Verifier(essai != IntPtr.Zero && Fenetres.DeLaBarre(essai), "fenêtre ordinaire montrée : dans la barre");
            }
            finally { if (essai != IntPtr.Zero) Win32.DestroyWindow(essai); }
            Verifier(!Fenetres.DApplicationDeBureau(IntPtr.Zero), "fenêtre nulle : pas une application de bureau");
            IntPtr systeme = IntPtr.Zero;
            foreach (var p in System.Diagnostics.Process.GetProcessesByName("ShellExperienceHost"))
                for (IntPtr h = Win32.FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Windows.UI.Core.CoreWindow", null); h != IntPtr.Zero && systeme == IntPtr.Zero;
                     h = Win32.FindWindowEx(IntPtr.Zero, h, "Windows.UI.Core.CoreWindow", null))
                {
                    int pid; Win32.GetWindowThreadProcessId(h, out pid);
                    if (pid == p.Id) systeme = h;
                }
            if (systeme == IntPtr.Zero) Console.WriteLine("Non jugé : aucune fenêtre de ShellExperienceHost (surface du système) trouvée");
            else Verifier(!Fenetres.DApplicationDeBureau(systeme), "surface du système (" + Win32.Titre(systeme) + ") : pas une application de bureau");
        }

        static void Depots()
        {
            bool jamaisDeplacer = true;
            for (int voulu = 0; voulu < 8; voulu++)
                for (int permis = 0; permis < 8; permis++)
                    if ((Depot.Effet(voulu, permis) & 2) != 0 || (Depot.Effet(voulu, permis) & ~permis) != 0) jamaisDeplacer = false;
            Verifier(jamaisDeplacer, "dépôt : jamais « déplacer », jamais un effet que la source ne permet pas");
            Egal(Depot.LIEN, Depot.Effet(Depot.LIEN, 7), "dépôt pour épingler : lien");
            Egal(Depot.COPIER, Depot.Effet(Depot.LIEN, 1 | 2), "dépôt pour épingler : copie si le lien est refusé");
            Egal(Depot.AUCUN, Depot.Effet(Depot.AUCUN, 7), "dépôt refusé hors du dock");
            Egal("Microsoft.Windows.Explorer", Applications.IdDepuisAnalyse("::{4234D49B-0245-4DF3-B780-3893943456E1}\\Microsoft.Windows.Explorer"), "élément du dossier Applications");
            Egal(@"C:\Docs\a.pdf", Applications.IdDepuisAnalyse(@"C:\Docs\a.pdf"), "document gardé par son chemin");
            Verifier(Applications.EstApplication("Chrome") && Applications.EstApplication(@"C:\x\y.exe") && !Applications.EstApplication(@"C:\Docs\a.pdf") && !Applications.EstApplication(@"C:\Docs"),
                     "application ou document");
            var r = Miniature.Ajuster(1920, 1080, new Win32.RECT(10, 10, 246, 148));
            Verifier(r.Largeur == 236 && r.Hauteur == 133 && r.Left == 10 && r.Top == 12, "miniature ajustée à la boîte, proportions gardées, centrée (" + r + ")");
        }

        // Aperçu ouvert : une autre case ne le remplace qu'après le délai ; revenir sur l'icône le garde.
        static void BasculeDeLApercu()
        {
            Egal(ContenuDock.Bascule.Differer, ContenuDock.SurvolPendantApercu("paint", "terminal", false), "aperçu ouvert, autre case survolée : bascule différée");
            Egal(ContenuDock.Bascule.Differer, ContenuDock.SurvolPendantApercu("paint", null, true), "aperçu ouvert, Corbeille survolée : bascule différée");
            Egal(ContenuDock.Bascule.Garder, ContenuDock.SurvolPendantApercu("paint", "paint", false), "aperçu ouvert, souris revenue sur son icône : gardé");
            Egal(ContenuDock.Bascule.Montrer, ContenuDock.SurvolPendantApercu("paint", null, false), "aperçu ouvert, souris hors des cases : la bulle suit");
            Egal(ContenuDock.Bascule.Montrer, ContenuDock.SurvolPendantApercu(null, "terminal", false), "sans aperçu, case survolée : son nom aussitôt");
            Egal(ContenuDock.Bascule.Montrer, ContenuDock.SurvolPendantApercu(null, null, true), "sans aperçu, Corbeille survolée : son nom aussitôt");
            Verifier(Menu.DELAI_BASCULE >= 150 && Menu.DELAI_BASCULE <= 500, "délai de bascule entre 150 et 500 ms (" + Menu.DELAI_BASCULE + ")");
        }

        static void Images()
        {
            Verifier(ImagePixels.EstPremultiplie(new byte[] { 10, 10, 10, 20, 255, 255, 255, 255 }), "image prémultipliée reconnue, blanc opaque compris");
            Verifier(!ImagePixels.EstPremultiplie(new byte[] { 200, 0, 0, 100 }), "image à alpha simple reconnue");
            var p = Pinceau.Poids(96, 40);
            bool sommes = true, bornes = true;
            foreach (var d in p)
            {
                float s = 0; foreach (var w in d) { s += w.Value; if (w.Key < 0 || w.Key >= 96) bornes = false; }
                if (Math.Abs(s - 1) > 1e-4) sommes = false;
            }
            Verifier(sommes && bornes, "réduction d'image : poids de somme 1, pixels source dans l'image");
            var identite = Pinceau.Poids(40, 40);
            Verifier(identite[17].Count == 1 && identite[17][0].Key == 17, "même taille : pixel pour pixel");
            // Identifiant que Windows ne connaît pas : l'exécutable vu avec la fenêtre donne l'icône et le nom.
            const string inconnue = "Essai.Portable.Inconnue"; string blocNotes = System.IO.Path.Combine(Environment.SystemDirectory, "notepad.exe");
            Verifier(Applications.Icone(inconnue, 48) == null && Applications.Nom(inconnue) == inconnue, "application inconnue de Windows, jamais vue : ni icône ni nom");
            Applications.Retenir(inconnue, blocNotes);
            Verifier(Applications.Icone(inconnue, 48) != null, "application inconnue de Windows : l'icône de son exécutable");
            Egal(Applications.Nom(blocNotes), Applications.Nom(inconnue), "application inconnue de Windows : le nom de son exécutable");
            var icone = Applications.Icone(Applications.EXPLORATEUR, Theme.DockIconeSource);
            Verifier(icone != null && icone.Largeur == Theme.DockIconeSource && ImagePixels.EstPremultiplie(icone.Pixels), "icône réelle de l'Explorateur lue en " + Theme.DockIconeSource + " px, prémultipliée");
        }

        // ---------- dépôts réels, fabriqués par le Shell ----------

        static void DeposesReels()
        {
            var vus = new List<string>(); int effet;
            var depot = new Depot();
            depot.Survol = (l, x, y) => Depot.LIEN;
            depot.Deposer = (l, x, y) => vus.AddRange(l);
            IntPtr app = ObjetDeGlisser("shell:AppsFolder\\" + Applications.EXPLORATEUR);
            Verifier(app != IntPtr.Zero, "objet de glisser d'une application du menu Démarrer fabriqué par Windows");
            if (app == IntPtr.Zero) return;
            var cible = (IDropTarget)depot;
            effet = 7; cible.DragEnter(app, 0, new PointDepot(), ref effet);
            Egal(Depot.LIEN, effet, "survol du dock avec une application : lien, jamais déplacer");
            effet = 7; cible.Drop(app, 0, new PointDepot(), ref effet);
            Verifier(vus.Count == 1 && Applications.IdDepuisAnalyse(vus[0]) == Applications.EXPLORATEUR, "application déposée reconnue par son identifiant (" + (vus.Count > 0 ? vus[0] : "rien") + ")");
            Marshal.Release(app);

            string doc = Path.Combine(Path.GetTempPath(), "bureau_essai_depot.txt");
            File.WriteAllText(doc, "essai");
            try
            {
                vus.Clear();
                IntPtr d = ObjetDeGlisser(doc);
                effet = 7; cible.Drop(d, 0, new PointDepot(), ref effet);
                Verifier(vus.Count == 1 && Chemins.MemeChemin(vus[0], doc) && !Applications.EstApplication(Applications.IdDepuisAnalyse(vus[0])), "document déposé reconnu par son chemin");
                if (d != IntPtr.Zero) Marshal.Release(d);
            }
            finally { File.Delete(doc); }
        }

        [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IElementShell { [PreserveSig] int BindToHandler(IntPtr contexte, ref Guid bhid, ref Guid iid, out IntPtr ppv); }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHCreateItemFromParsingName(string chemin, IntPtr contexte, ref Guid iid, out IElementShell element);

        static IntPtr ObjetDeGlisser(string chemin)
        {
            var iid = typeof(IElementShell).GUID; IElementShell e;
            if (SHCreateItemFromParsingName(chemin, IntPtr.Zero, ref iid, out e) != 0) return IntPtr.Zero;
            var bhid = new Guid("B8C0BD9F-ED24-455c-83E6-D5390C4FE8C4"); var iidDo = new Guid("0000010e-0000-0000-C000-000000000046");
            IntPtr o;
            return e.BindToHandler(IntPtr.Zero, ref bhid, ref iidDo, out o) == 0 ? o : IntPtr.Zero;
        }
    }
}
