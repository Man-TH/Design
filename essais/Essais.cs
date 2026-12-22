using System;
using System.Collections.Generic;
using System.IO;
using System.Net.NetworkInformation;
using System.Text.RegularExpressions;
using Design.Barre;
using Design.Interface;
using Design.Natif;

namespace Design.Essais
{
    // Lance les essais des règles. Rend 0 si tout passe, 1 sinon, 2 pour une option inconnue.
    // /groupes:A,B, /arret, /chrono, /serie : voir Main.
    // /lecteur <secondes> [video] : publie une session de lecture muette, pour essayer l'île.
    // /micro <secondes> : garde le micro par défaut ouvert.
    // /anglais : relit les tables de l'interface en anglais.
    // Un dossier en argument désigne le prototype HTML des débuts, dont les essais peuvent vérifier les
    // valeurs. Il n'est pas dans le dépôt.
    public static partial class Lanceur
    {
        static int echecs, reussis;

        static void Verifier(bool condition, string quoi)
        {
            if (condition) reussis++;
            else { echecs++; Console.WriteLine("ÉCHEC : " + quoi); }
        }

        static void Egal<T>(T attendu, T obtenu, string quoi)
        {
            Verifier(Equals(attendu, obtenu), quoi + " (attendu « " + attendu + " », obtenu « " + obtenu + " »)");
        }

        // Au-delà de 1 Mo, le journal est archivé et non effacé : on y perdrait la trace des échecs.
        static void JournalTournant()
        {
            string j = Path.Combine(Journal.Dossier, "journal.txt"), p = Path.Combine(Journal.Dossier, "journal.precedent.txt");
            File.WriteAllText(p, "ancienne génération");
            File.WriteAllText(j, "témoin de la génération courante");
            using (var s = File.OpenWrite(j)) s.SetLength(1024 * 1024 + 64);   // la taille seule compte : rien à écrire
            Journal.Info("après la bascule");
            Verifier(File.Exists(p) && File.ReadAllText(p).StartsWith("témoin de la génération courante"), "journal passé 1 Mo : gardé en génération précédente, l'ancienne remplacée");
            Verifier(File.ReadAllText(j).Contains("après la bascule") && new FileInfo(j).Length < 1000, "journal passé 1 Mo : un nouveau journal commence");
            File.Delete(p);
        }

        [STAThread]   // comme le programme : DirectWrite et les fenêtres vivent sur un fil STA
        public static int Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            // Une exception perdue est un échec comme un autre : dite, code 1, sans le rapport ni le vidage mémoire de Windows.
            AppDomain.CurrentDomain.UnhandledException += (s, e) => { Console.WriteLine("ÉCHEC : exception non rattrapée : " + e.ExceptionObject); Environment.Exit(1); };
            // Les essais ont leur propre dossier de données, vidé au début d'un passage complet. Les lecteurs
            // d'essai, lancés pendant ce passage, ne le vident pas.
            string donnees = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "donnees_essais");
            // « /lot:2 » en tête : essais joués en même temps que d'autres, dans leur propre sous-dossier.
            string lot = args.Length > 0 && args[0].StartsWith("/lot:") ? args[0].Substring(5) : null;
            if (lot != null) { donnees = System.IO.Path.Combine(donnees, "lot" + lot); var reste = new string[args.Length - 1]; Array.Copy(args, 1, reste, 0, reste.Length); args = reste; }
            Journal.Isoler(donnees);
            // Essais en français, quelle que soit la langue de Windows. « /langue:en » en tête pour une
            // planche en anglais.
            bool enAnglais = args.Length > 0 && args[0] == "/langue:en";
            Langue.Forcer(enAnglais || (args.Length > 0 && args[0] == "/anglais") ? "en" : "fr");
            if (enAnglais) { var suite = new string[args.Length - 1]; Array.Copy(args, 1, suite, 0, suite.Length); args = suite; }
            if (args.Length > 0 && args[0] == "/anglais") return TablesEnAnglais();
            if (args.Length > 1 && args[0] == "/planche-remplie") return PlancheRemplie(args[1]);
            if (args.Length > 0 && args[0] == "/lecteur")
            {
                // Pas sur le fil principal : un fil STA qui dort sans traiter ses messages bloque les
                // changements d'état du lecteur, et Windows ne les voit jamais.
                int rendu = 0;
                var fil = new System.Threading.Thread(delegate() { rendu = Lecteur(args.Length > 1 ? int.Parse(args[1]) : 30, args.Length > 2 && args[2] == "video", args.Length > 3 ? args[3] : "Essai de la capsule"); });
                fil.SetApartmentState(System.Threading.ApartmentState.MTA);
                fil.Start(); fil.Join();
                return rendu;
            }
            if (args.Length > 1 && args[0] == "/micro") return MicroOuvert(int.Parse(args[1]));
            if (args.Length > 1 && args[0] == "/planche-lanceur") return PlancheLanceur(args[1]);
            if (System.IO.Directory.Exists(donnees)) System.IO.Directory.Delete(donnees, true);
            Verifier(Journal.Dossier == donnees && !System.IO.File.Exists(System.IO.Path.Combine(donnees, "reglages.txt")), "essais : dossier de données à eux, vide au départ (" + Journal.Dossier + ")");
            // /groupes:A,B : joue ces groupes seuls, dans cet ordre. /arret : s'arrête au premier groupe en
            // échec. /chrono : affiche la durée de chaque groupe. Le premier groupe en échec est toujours
            // nommé, pour que le banc de mutants le rejoue en premier. /serie : un seul processus.
            string maquette = null, choisis = null; bool arret = false, chrono = false, serie = false;
            foreach (var a in args)
            {
                if (a.StartsWith("/groupes:")) choisis = a.Substring(9);
                else if (a == "/arret") arret = true;
                else if (a == "/chrono") chrono = true;
                else if (a == "/serie") serie = true;
                else if (a.StartsWith("/")) { Console.WriteLine("Option inconnue : " + a); return 2; }
                else maquette = a;
            }
            // Ordre d'un passage complet.
            var groupes = new List<KeyValuePair<string, Action>>();
            Action<string, Action> ajouter = (n, f) => groupes.Add(new KeyValuePair<string, Action>(n, f));
            ajouter("JournalTournant", JournalTournant);
            ajouter("NomsApplications", NomsApplications);
            ajouter("ClassesCom", ClassesCom);
            ajouter("PleinEcran", PleinEcran);
            ajouter("Affichage", Affichage);
            ajouter("Heure", Heure);
            ajouter("Raccourcis", Raccourcis);
            ajouter("DeuxLangues", DeuxLangues);
            ajouter("EtatSysteme", EtatSysteme);
            ajouter("Reserve", Reserve);
            ajouter("Notifications", Notifications);
            ajouter("BannieresDeWindows", BannieresDeWindows);
            ajouter("AuDessusDesFenetres", AuDessusDesFenetres);
            ajouter("PremierPlanTenace", PremierPlanTenace);
            ajouter("PremierPlanParUneSeuleVoie", PremierPlanParUneSeuleVoie);
            ajouter("VersionsDeWindows", VersionsDeWindows);
            ajouter("Clics", Clics);
            ajouter("Icones", Icones);
            ajouter("OuvrirAvec", OuvrirAvec);
            ajouter("Dock", Dock);
            ajouter("Capsule", Capsule);
            ajouter("LanceurApplications", LanceurApplications);
            ajouter("CommandesDuLanceur", CommandesDuLanceur);
            ajouter("Accessibilite", Accessibilite);
            ajouter("ReglagesDuMenu", ReglagesDuMenu);
            ajouter("Formes", Formes);
            ajouter("NavigationMenu", NavigationMenu);
            ajouter("Interactions", Interactions);
            ajouter("Enregistrements", Enregistrements);
            ajouter("Menus", Menus);
            ajouter("Mouvements", Mouvements);
            ajouter("BandeSansAttente", BandeSansAttente);
            ajouter("CarteSansRepeint", CarteSansRepeint);
            ajouter("ParcoursAuClavier", ParcoursAuClavier);
            ajouter("RetourAuxOrigines", RetourAuxOrigines);
            ajouter("DoublesAppuis", DoublesAppuis);
            ajouter("PastilleEtEtiquette", PastilleEtEtiquette);
            ajouter("FenetreImmobile", FenetreImmobile);
            ajouter("SurfacePrete", SurfacePrete);
            ajouter("Dossiers", Dossiers);
            ajouter("Widgets", Widgets);
            ajouter("GalerieDesWidgets", GalerieDesWidgets);
            ajouter("AccentDeWindows", AccentDeWindows);
            ajouter("ArretEtLectures", ArretEtLectures);
            ajouter("CompositionBureau", CompositionBureau);
            ajouter("AppareilsLents", AppareilsLents);
            ajouter("LancementsSansFenetre", LancementsSansFenetre);
            ajouter("Verre", Verre);
            ajouter("DecorDesCartes", DecorDesCartes);
            ajouter("DessinRedemande", DessinRedemande);
            ajouter("TranchesEtirees", TranchesEtirees);
            ajouter("PlacementDesCartes", PlacementDesCartes);
            if (maquette != null) groupes.Add(new KeyValuePair<string, Action>("ThemeContreMaquette", delegate { ThemeContreMaquette(maquette); }));
            // Passage complet : plusieurs processus à la fois. Le banc de mutants joue en série (/serie), car il
            // occupe déjà la machine.
            if (choisis == null && !serie && !arret && Environment.ProcessorCount >= 4) return EnParallele(groupes, maquette, chrono);
            var ordre = groupes;
            if (choisis != null)
            {
                ordre = new List<KeyValuePair<string, Action>>();
                foreach (var n in choisis.Split(','))
                {
                    var g = groupes.Find(x => x.Key == n);
                    if (g.Value == null) { Console.WriteLine("Groupe inconnu : " + n); return 2; }
                    ordre.Add(g);
                }
            }
            IgnorerLaSouris();
            foreach (var g in ordre)
            {
                int avant = echecs; var debut = DateTime.UtcNow;
                if (arret) Console.WriteLine("Groupe en cours : " + g.Key);   // nomme aussi le groupe d'un plantage
                g.Value();
                if (chrono) Console.WriteLine("Durée : " + g.Key + " " + (int)(DateTime.UtcNow - debut).TotalMilliseconds + " ms");
                if (echecs > avant) { Console.WriteLine("Groupe en échec : " + g.Key); if (arret) break; }
            }
            if (maquette == null && choisis == null) Console.WriteLine("Non vérifié : thème contre maquette (dossier de la maquette non donné)");
            Console.WriteLine(reussis + " assertion(s) réussie(s), " + echecs + " échec(s)");
            return echecs == 0 ? 0 : 1;
        }

        // Les fenêtres d'essai paraissent à l'écran : la vraie souris, en passant dessus, changerait la ligne visée
        // d'un menu. Les essais envoient les leurs par SendMessage, que ce filtre ne voit pas.
        delegate IntPtr ProcCrochet(int code, IntPtr w, IntPtr l);
        static readonly ProcCrochet sourd = (code, w, l) => code >= 0 ? new IntPtr(1) : CallNextHookEx(IntPtr.Zero, code, w, l);
        static void IgnorerLaSouris()
        {
            const int WH_MOUSE = 7;
            Verifier(SetWindowsHookEx(WH_MOUSE, sourd, IntPtr.Zero, GetCurrentThreadId()) != IntPtr.Zero, "essais : la vraie souris est ignorée sur ce fil");
        }
        [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int genre, ProcCrochet p, IntPtr module, uint fil);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();

        // Groupes les plus longs, en millisecondes. Une durée fausse ne coûte que du temps : les lots sont
        // seulement moins égaux.
        static readonly Dictionary<string, int> Durees = new Dictionary<string, int>
        {
            { "Capsule", 3300 }, { "LanceurApplications", 3000 }, { "CompositionBureau", 2400 }, { "AccentDeWindows", 1800 }, { "BannieresDeWindows", 1550 }, { "ArretEtLectures", 1500 },
            { "Menus", 1350 }, { "DeuxLangues", 1050 }, { "Verre", 1000 }, { "Enregistrements", 800 }, { "Interactions", 600 }, { "Raccourcis", 600 }, { "VersionsDeWindows", 250 },
        };

        // Chaque groupe, du plus long au plus court, va au lot le moins chargé.
        static List<List<string>> Lots(List<string> noms, int nombre)
        {
            var lots = new List<List<string>>(); var charges = new int[nombre];
            for (int i = 0; i < nombre; i++) lots.Add(new List<string>());
            Func<string, int> duree = n => { int d; return Durees.TryGetValue(n, out d) ? d : 50; };
            foreach (var n in System.Linq.Enumerable.OrderByDescending(noms, duree))
            {
                int k = Array.IndexOf(charges, System.Linq.Enumerable.Min(charges));
                lots[k].Add(n); charges[k] += duree(n);
            }
            return lots;
        }

        static int EnParallele(List<KeyValuePair<string, Action>> groupes, string maquette, bool chrono)
        {
            var noms = groupes.ConvertAll(g => g.Key); noms.Remove("ThemeContreMaquette");
            var lots = Lots(noms, Math.Min(6, Environment.ProcessorCount / 2));
            var enCours = new List<System.Threading.Tasks.Task<string>>(); var processus = new List<System.Diagnostics.Process>();
            for (int i = 0; i < lots.Count; i++)
            {
                string options = "/lot:" + i + " /groupes:" + string.Join(",", lots[i]) + (chrono ? " /chrono" : "");
                if (i == 0 && maquette != null) options = options.Insert(options.IndexOf("/groupes:") + 9, "ThemeContreMaquette,") + " \"" + maquette.TrimEnd('\\') + "\"";
                var d = new System.Diagnostics.ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, options) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = System.Text.Encoding.UTF8 };
                var p = System.Diagnostics.Process.Start(d);
                processus.Add(p);
                p.ErrorDataReceived += (o, e) => { if (e.Data != null) Console.Error.WriteLine(e.Data); };
                p.BeginErrorReadLine();
                enCours.Add(p.StandardOutput.ReadToEndAsync());
            }
            // Un lot sans total n'est pas allé au bout : il compte comme un échec.
            for (int i = 0; i < lots.Count; i++)
            {
                string texte = enCours[i].Result; processus[i].WaitForExit();
                var total = Regex.Match(texte, @"^(\d+) assertion\(s\) réussie\(s\), (\d+) échec\(s\)\s*$", RegexOptions.Multiline);
                if (total.Success) { reussis += int.Parse(total.Groups[1].Value); echecs += int.Parse(total.Groups[2].Value); texte = texte.Remove(total.Index, total.Length); }
                if (!total.Success || (processus[i].ExitCode != 0 && total.Groups[2].Value == "0"))
                { echecs++; Console.WriteLine("Lot interrompu (code " + processus[i].ExitCode + ") : " + string.Join(", ", lots[i])); }
                if (texte.Trim().Length > 0) Console.WriteLine(texte.Trim());
            }
            if (maquette == null) Console.WriteLine("Non vérifié : thème contre maquette (dossier de la maquette non donné)");
            Console.WriteLine(reussis + " assertion(s) réussie(s), " + echecs + " échec(s)");
            return echecs == 0 ? 0 : 1;
        }

        static void NomsApplications()
        {
            Egal("Excel", ApplicationActive.NomDepuis("Microsoft Excel", "excel.exe"), "préfixe Microsoft retiré");
            Egal("Explorateur", ApplicationActive.NomDepuis("Explorateur Windows", "explorer.exe"), "suffixe Windows retiré");
            Egal("Google Chrome", ApplicationActive.NomDepuis("Google Chrome", "chrome.exe"), "nom gardé tel quel");
            Egal("Notepad", ApplicationActive.NomDepuis(null, "notepad.exe"), "sans description : nom du fichier");
            Egal("Application", ApplicationActive.NomDepuis("", ""), "rien du tout : nom générique");
            Egal("Windows", ApplicationActive.NomDepuis("Windows", "x.exe"), "un mot seul n'est pas tronqué");
            string explorateur = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            string nom = Applications.Nom(explorateur);
            Verifier(nom == ApplicationActive.NomAffiche(explorateur, "explorer.exe") && !nom.EndsWith(".exe", StringComparison.OrdinalIgnoreCase),
                     "exécutable réel nommé par sa description, pas par son fichier (« " + nom + " »)");
            var lus = (System.Collections.IDictionary)typeof(Applications).GetField("nomsLus", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).GetValue(null);
            Verifier(lus.Contains(explorateur) && Applications.Nom(explorateur) == nom, "un nom lu reste connu");
            const string INCONNUE = "Design.Essai.ApplicationInconnue";
            Verifier(Applications.Nom(INCONNUE) == INCONNUE && !lus.Contains(INCONNUE), "un identifiant encore inconnu de Windows sera redemandé");
            Verifier(ApplicationActive.EstBureau("Progman") && ApplicationActive.EstBureau("WorkerW"), "le bureau est reconnu");
            Verifier(!ApplicationActive.EstBureau("Notepad"), "une application n'est pas le bureau");
        }

        // Un objet de Windows ne doit avoir qu'une classe COM : avec deux classes de même identifiant, la
        // seconde reçoit l'objet déjà typé par la première et échoue à l'exécution.
        static void ClassesCom()
        {
            var vues = new Dictionary<Guid, string>();
            int n = 0;
            foreach (var t in typeof(Design.Programme).Assembly.GetTypes())
            {
                if (!t.IsClass || !t.IsImport) continue;
                n++;
                string deja;
                Verifier(!vues.TryGetValue(t.GUID, out deja), "classe COM unique pour " + t.GUID + " (" + t.Name + (deja != null ? ", déjà " + deja : "") + ")");
                vues[t.GUID] = t.Name;
            }
            Verifier(n > 0, "classes COM du programme trouvées (" + n + ")");
        }

        static void PleinEcran()
        {
            var ecran = new Win32.RECT(0, 0, 1920, 1080);
            Verifier(ApplicationActive.CouvreEcran(new Win32.RECT(0, 0, 1920, 1080), ecran), "fenêtre exactement plein écran");
            Verifier(ApplicationActive.CouvreEcran(new Win32.RECT(-8, -8, 1928, 1088), ecran), "fenêtre qui déborde de l'écran");
            Verifier(!ApplicationActive.CouvreEcran(new Win32.RECT(-8, 22, 1928, 1088), ecran), "fenêtre agrandie sous la barre");
            Verifier(!ApplicationActive.CouvreEcran(new Win32.RECT(0, 0, 1919, 1080), ecran), "un pixel manquant à droite");
            Verifier(!ApplicationActive.CouvreEcran(new Win32.RECT(0, 0, 1920, 1079), ecran), "un pixel manquant en bas");
            Verifier(!ApplicationActive.CouvreEcran(new Win32.RECT(1, 0, 1920, 1080), ecran), "un pixel manquant à gauche");

            // Fenêtres réelles et plein écran connus. Ici, une fenêtre agrandie sans barre de titre, à cadre
            // redimensionnable, que Windows étend à tout l'écran.
            Verifier(!ApplicationActive.EstPleinEcran(new Win32.RECT(-7, -7, 1927, 1087), ecran, true, true, 0x15070000L, false),
                "fenêtre agrandie sans barre de titre : pas un plein écran");
            Verifier(!ApplicationActive.EstPleinEcran(new Win32.RECT(-8, 22, 1928, 1018), ecran, true, true, 0x15C70000L, false),
                "fenêtre agrandie ordinaire : pas un plein écran");
            // Chrome en F11 depuis une fenêtre agrandie : le cadre disparaît, l'état agrandi reste.
            Verifier(ApplicationActive.EstPleinEcran(new Win32.RECT(0, 0, 1920, 1080), ecran, true, true, 0x17000000L, false),
                "F11 depuis une fenêtre agrandie : plein écran");
            Verifier(ApplicationActive.EstPleinEcran(new Win32.RECT(0, 0, 1920, 1080), ecran, true, false, 0x90000000L, false),
                "jeu ou vidéo sans bordure : plein écran");
            Verifier(ApplicationActive.EstPleinEcran(new Win32.RECT(0, 0, 1920, 1080), ecran, true, false, 0x16CF0000L, false),
                "fenêtre redimensionnable non agrandie posée sur tout l'écran : plein écran");
            Verifier(!ApplicationActive.EstPleinEcran(new Win32.RECT(1920, 0, 3840, 1080), ecran, true, false, 0x90000000L, false),
                "plein écran sur un second écran : la barre du premier reste");
            Verifier(!ApplicationActive.EstPleinEcran(new Win32.RECT(0, 0, 1920, 1080), ecran, false, false, 0x90000000L, false),
                "fenêtre cachée, réduite ou masquée par le système : pas un plein écran");
            Verifier(!ApplicationActive.EstPleinEcran(new Win32.RECT(0, 0, 1920, 1080), ecran, true, false, 0x90000000L, true),
                "fenêtre qui se déclare non envahissante : pas un plein écran");
        }

        // Avis de Windows qui obligent les surfaces à relire l'écran, et ceux qui ne le doivent pas.
        static void Affichage()
        {
            Verifier(BarreDuHaut.ChangeAffichage(Win32.WM_DISPLAYCHANGE, IntPtr.Zero), "résolution ou écran changés : surfaces replacées");
            Verifier(BarreDuHaut.ChangeAffichage(Win32.WM_SETTINGCHANGE, new IntPtr(Win32.SPI_SETWORKAREA)), "zone de travail changée : surfaces replacées");
            Verifier(!BarreDuHaut.ChangeAffichage(Win32.WM_SETTINGCHANGE, IntPtr.Zero), "autre réglage (thème, langue) : rien replacé");
            Verifier(!BarreDuHaut.ChangeAffichage(Win32.WM_SETTINGCHANGE, new IntPtr(Win32.SPI_SETWORKAREA + 1)), "réglage au numéro voisin : rien replacé");
        }

        static void Heure()
        {
            Egal("mer. 16 déc.\u00A0\u00A008:59", BarreDuHaut.TexteHeure(new DateTime(2026, 12, 16, 8, 59, 0)), "heure du matin");
            Egal("mar. 15 déc.\u00A0\u00A014:32", BarreDuHaut.TexteHeure(new DateTime(2026, 12, 15, 14, 32, 0)), "heure de l'après-midi");
            Egal("ven. 1 janv.\u00A0\u00A000:05", BarreDuHaut.TexteHeure(new DateTime(2027, 1, 1, 0, 5, 0)), "jour sans zéro, minuit");
        }

        static void Raccourcis()
        {
            var ctrlMajN = Raccourci.Touches("Ctrl+Maj+N");
            Verifier(ctrlMajN != null && ctrlMajN.Length == 3 && ctrlMajN[0] == 0x11 && ctrlMajN[1] == 0x10 && ctrlMajN[2] == 'N', "Ctrl+Maj+N lu");
            var winGauche = Raccourci.Touches("Win+Gauche");
            Verifier(winGauche != null && winGauche[0] == 0x5B && winGauche[1] == 0x25, "Win+Gauche lu");
            var f12 = Raccourci.Touches("F12");
            Verifier(f12 != null && f12[0] == 0x7B, "F12 lu par la règle des touches de fonction");
            Verifier(Raccourci.Touches("F25") == null && Raccourci.Touches("F0") == null, "touche de fonction hors bornes refusée");
            Verifier(Raccourci.Touches("Hyper+X") == null, "touche inconnue refusée");
            Verifier(Raccourci.Touches("") == null, "raccourci vide refusé");
            // Tout raccourci affiché dans un menu doit pouvoir s'envoyer.
            var tous = new List<ElementMenu>();
            foreach (var t in MenusBarre.Applications.Values) tous.AddRange(MenusBarre.Construire(t, IntPtr.Zero));
            var systeme = MenusBarre.Systeme(delegate { }, () => true, delegate { }, () => true, delegate { }, delegate { }, delegate { });
            tous.AddRange(systeme);
            // Les réglages de Design restent dans son sous-menu.
            var sousMenu = systeme.Find(e => e.Libelle == "Design" && e.SousMenu != null);
            Verifier(sousMenu != null, "menu système : sous-menu « Design »");
            if (sousMenu != null)
            {
                tous.AddRange(sousMenu.SousMenu);
                Verifier(sousMenu.SousMenu.Exists(e => e.Libelle == "Île active" && e.Coche && e.Raccourci == null) && sousMenu.SousMenu.Exists(e => e.Libelle == "Widgets du bureau" && e.Coche),
                         "menu système : île et widgets en cases cochées, jamais en raccourci");
                Verifier(sousMenu.SousMenu.Exists(e => e.Libelle == "Quitter Design" && e.Action != null), "menu système : quitter Design, dans son sous-menu");
            }
            Verifier(!systeme.Exists(e => e.ACocher), "menu système : aucune case au premier niveau");
            var sansCoche = MenusBarre.Systeme(delegate { }, () => false, delegate { }, () => false, delegate { }, delegate { }, delegate { }).Find(e => e.Libelle == "Design");
            Verifier(sansCoche != null && !sansCoche.SousMenu.Exists(e => e.Coche), "île et widgets retirés : aucune coche");
            Verifier(systeme.Exists(e => e.Libelle == "Documents récents" && e.SousMenu != null), "menu système : documents récents en sous-menu");
            foreach (var cle in new[] { "reseau", "volume", "reglages", "heure", "rechercher" })
            {
                var l = MenusBarre.ClicDroit(cle, false);
                Verifier(l != null && l.Count > 0, "clic droit de « " + cle + " » : un menu");
                if (l != null) tous.AddRange(l);
            }
            int lus = 0;
            foreach (var e in tous)
                if (!string.IsNullOrEmpty(e.Raccourci)) { lus++; Verifier(Raccourci.Touches(e.Raccourci) != null, "raccourci de menu lisible : " + e.Raccourci); }
            Verifier(lus > 50, "la classe des raccourcis est bien parcourue (" + lus + ")");
            Verifier(MenusBarre.PourApplication("inconnu.exe") == MenusBarre.Applications["*"], "application sans table : menu générique");
            Egal("Rétablir le son", MenusBarre.ClicDroit("volume", true)[0].Libelle, "son coupé : le menu propose de le rétablir");
            Egal("Couper le son", MenusBarre.ClicDroit("volume", false)[0].Libelle, "son actif : le menu propose de le couper");
            Egal("Câble", MenusBarre.ClicDroit("reseau", false, null, "Câble").Find(e => e.Detail != null).Detail, "menu du réseau : la liaison en état");
            var casque = MenusBarre.ClicDroit("volume", false, null, "Casque " + new string('x', 90)).Find(e => e.Detail != null);
            Verifier(casque != null && casque.Detail.StartsWith("Casque") && casque.Detail.Length < 60, "menu du son : la sortie en état, coupée si elle est trop longue");
            Verifier(!MenusBarre.ClicDroit("volume", false).Exists(e => e.Detail != null), "menu du son : aucun état sans sortie");
            Verifier(!MenusBarre.ClicDroit("volume", false, null, "").Exists(e => e.Detail != null), "menu du son : une sortie sans nom ne laisse pas de marge vide");
            Verifier(MenusBarre.ClicDroit("notification", false) == null, "le panneau des icônes n'a pas de menu propre");
        }

        static void EtatSysteme()
        {
            Egal("", Son.Glyphe(true, .5f, true), "son coupé");
            Egal("", Son.Glyphe(false, .5f, false), "aucune sortie audio : icône coupée");
            Egal("", Son.Glyphe(true, 0f, false), "volume nul");
            Egal("", Son.Glyphe(true, .2f, false), "volume bas");
            Egal("", Son.Glyphe(true, .34f, false), "volume moyen (palier à 34 %)");
            Egal("", Son.Glyphe(true, .66f, false), "volume moyen (haut du palier)");
            Egal("", Son.Glyphe(true, .67f, false), "volume fort (palier à 67 %)");

            Func<NetworkInterfaceType, bool, bool, Reseau.Carte> c = (t, a, p) => new Reseau.Carte { Type = t, Active = a, Passerelle = p };
            var wifi = c(NetworkInterfaceType.Wireless80211, true, true);
            var filaire = c(NetworkInterfaceType.Ethernet, true, true);
            Egal(Liaison.SansFil, Reseau.Choisir(new[] { wifi }), "Wi-Fi seul");
            Verifier(!Reseau.Annoncer(false, Liaison.Aucune, Liaison.SansFil), "réseau : la première lecture (démarrage) ne s'annonce pas");
            Verifier(Reseau.Annoncer(true, Liaison.Aucune, Liaison.SansFil) && Reseau.Annoncer(true, Liaison.SansFil, Liaison.Aucune), "réseau : liaison retrouvée ou perdue annoncée");
            Verifier(!Reseau.Annoncer(true, Liaison.SansFil, Liaison.SansFil), "réseau : même liaison, rien");
            Egal(Liaison.Filaire, Reseau.Choisir(new[] { wifi, filaire }), "filaire et Wi-Fi : le filaire prime");
            Egal(Liaison.SansFil, Reseau.Choisir(new[] { c(NetworkInterfaceType.Ethernet, true, false), wifi }), "carte filaire sans passerelle ignorée");
            Egal(Liaison.Aucune, Reseau.Choisir(new[] { c(NetworkInterfaceType.Ethernet, false, true) }), "carte inactive ignorée");
            Egal(Liaison.Aucune, Reseau.Choisir(new[] { c(NetworkInterfaceType.Loopback, true, true), c(NetworkInterfaceType.Tunnel, true, true) }), "boucle locale et tunnel ignorés");
            Egal(Liaison.Aucune, Reseau.Choisir(new Reseau.Carte[0]), "aucune carte");
            Verifier(Reseau.Glyphe(Liaison.Filaire) != Reseau.Glyphe(Liaison.SansFil) && Reseau.Glyphe(Liaison.SansFil) != Reseau.Glyphe(Liaison.Aucune)
                     && Reseau.Glyphe(Liaison.Aucune) != Reseau.Glyphe(Liaison.Filaire), "une icône par état du réseau");

            Egal(1, Reseau.Barres(0), "Wi-Fi très faible : une barre");
            Egal(1, Reseau.Barres(24), "Wi-Fi sous le quart : une barre");
            Egal(2, Reseau.Barres(25), "Wi-Fi au quart : deux barres");
            Egal(3, Reseau.Barres(53), "Wi-Fi à 53 % : trois barres");
            Egal(4, Reseau.Barres(75), "Wi-Fi aux trois quarts : pleines barres");
            Egal(4, Reseau.Barres(-1), "force inconnue : pleines barres");
            Egal("", Reseau.GlypheAllume(Liaison.SansFil, 53), "Wi-Fi à 53 % : glyphe à deux arcs");
            Egal("", Reseau.GlypheAllume(Liaison.Filaire, 10), "filaire : la force du Wi-Fi n'y change rien");

            var etats = new Dictionary<IntPtr, EtatBouton>();
            IntPtr f = new IntPtr(42);
            Verifier(BoutonsTaches.Appliquer(etats, BoutonsTaches.PROGRESSION, f, new IntPtr(BoutonsTaches.PLEIN / 2), null)
                     && etats[f].Etat == BoutonsTaches.NORMALE && etats[f].Valeur == BoutonsTaches.PLEIN / 2, "progression sans état : normale, valeur gardée");
            Verifier(!BoutonsTaches.Appliquer(etats, BoutonsTaches.PROGRESSION, f, new IntPtr(BoutonsTaches.PLEIN / 2), null), "même progression : rien ne change");
            BoutonsTaches.Appliquer(etats, BoutonsTaches.ETAT, f, new IntPtr(BoutonsTaches.ERREUR), null);
            BoutonsTaches.Appliquer(etats, BoutonsTaches.PROGRESSION, f, new IntPtr(100000), null);
            Verifier(etats[f].Etat == BoutonsTaches.ERREUR && etats[f].Valeur == BoutonsTaches.PLEIN, "état d'erreur gardé par une progression ; valeur bornée");
            var image = new ImagePixels(1, 1, new byte[4]);
            Verifier(BoutonsTaches.Appliquer(etats, BoutonsTaches.PASTILLE, f, new IntPtr(7), image) && etats[f].Pastille == image, "pastille posée");
            BoutonsTaches.Appliquer(etats, BoutonsTaches.ETAT, f, IntPtr.Zero, null);
            Verifier(etats.ContainsKey(f) && etats[f].Valeur == 0, "progression retirée, pastille gardée");
            BoutonsTaches.Appliquer(etats, BoutonsTaches.PASTILLE, f, IntPtr.Zero, null);
            Verifier(!etats.ContainsKey(f), "ni progression ni pastille : le bouton est oublié");
            Verifier(!BoutonsTaches.Appliquer(etats, BoutonsTaches.PROGRESSION, IntPtr.Zero, new IntPtr(5), null) && etats.Count == 0, "sans fenêtre : ignoré");
            Verifier(!BoutonsTaches.Appliquer(etats, Win32.WM_USER + 50, f, new IntPtr(5), null), "autre message de la barre : ignoré");

            int reste = 0;
            Egal(1, Surface.Crans(ref reste, 120), "un cran de molette");
            Egal(0, Surface.Crans(ref reste, 60), "molette fine : demi-cran gardé");
            Egal(1, Surface.Crans(ref reste, 60), "molette fine : second demi-cran");
            Egal(-2, Surface.Crans(ref reste, -240), "deux crans vers le bas");
            Egal(0, Surface.Crans(ref reste, -60), "demi-cran vers le bas gardé");
            Egal(-1, Surface.Crans(ref reste, -60), "cran complété vers le bas");
            // Repeindre une image au même endroit ne doit pas redonner sa position à Windows (faux mouvement
            // de souris).
            Verifier(Surface.PositionADonner(5, 7, null), "première pose : place donnée");
            Verifier(!Surface.PositionADonner(5, 7, new Win32.POINT { X = 5, Y = 7 }), "image repeinte sur place : place tue");
            Verifier(Surface.PositionADonner(5, 8, new Win32.POINT { X = 5, Y = 7 }) && Surface.PositionADonner(6, 7, new Win32.POINT { X = 5, Y = 7 }), "fenêtre déplacée : place donnée");
            Egal(0, reste, "plus rien de gardé");
        }

        static void Reserve()
        {
            var place = new Win32.RECT(0, 1010, 1920, 1080);
            Verifier(BarreReservee.DoitPoser(false, place, place), "première pose : posée");
            Verifier(!BarreReservee.DoitPoser(true, place, place), "place inchangée : pas reposée");
            Verifier(BarreReservee.DoitPoser(true, place, new Win32.RECT(0, 1000, 1920, 1080)), "place plus haute : reposée");
            Verifier(BarreReservee.DoitPoser(true, place, new Win32.RECT(0, 1010, 1919, 1080)), "place plus étroite : reposée");
            Verifier(BarreReservee.DoitPoser(true, place, new Win32.RECT(1, 1010, 1920, 1080)), "place décalée : reposée");
            Verifier(BarreReservee.DoitPoser(true, place, new Win32.RECT(0, 1010, 1920, 1079)), "place moins basse : reposée");
            var ecran = new Win32.RECT(0, 0, 1920, 1080);
            Egal("0,0,1920,30", BarreReservee.Calculer(ecran, Win32.ABE_TOP, 30).ToString(), "bande du haut");
            Egal("0,1010,1920,1080", BarreReservee.Calculer(ecran, Win32.ABE_BOTTOM, 70).ToString(), "bande du bas");
            Egal("0,0,1920,30", BarreReservee.Ajuster(new Win32.RECT(0, 0, 1920, 1032), Win32.ABE_TOP, 30).ToString(), "épaisseur rétablie en haut");
            Egal("0,962,1920,1032", BarreReservee.Ajuster(new Win32.RECT(0, 0, 1920, 1032), Win32.ABE_BOTTOM, 70).ToString(), "épaisseur rétablie en bas");
        }

        static ZoneNotification.Donnees D(int hwnd, uint uid, uint drapeaux)
        {
            return new ZoneNotification.Donnees { Hwnd = new IntPtr(hwnd), Uid = uid, Drapeaux = drapeaux, Bulle = "" };
        }

        static void Notifications()
        {
            var z = new ZoneNotification(h => new ImagePixels(1, 1, new byte[4]));
            int changements = 0; z.Change += delegate { changements++; };
            var ajout = D(100, 1, 1 | 2 | 4); ajout.Bulle = "OneDrive"; ajout.Message = 0x8001; ajout.HIcone = new IntPtr(5);
            Verifier(z.Traiter(0, ajout), "ajout accepté");
            Verifier(z.Icones.Count == 1 && z.Icones[0].Bulle == "OneDrive" && z.Icones[0].Message == 0x8001 && z.Icones[0].Image != null, "ajout enregistré");
            Verifier(!z.Traiter(0, D(0, 2, 1)), "ajout sans fenêtre refusé");
            var inconnue = D(200, 7, 4); inconnue.Bulle = "Defender";
            Verifier(!z.Traiter(1, inconnue), "modification d'une icône inconnue : réponse d'échec");
            Verifier(z.Icones.Count == 2, "modification d'une icône inconnue : icône ajoutée quand même");
            var bulle = D(100, 1, 4); bulle.Bulle = "OneDrive - à jour";
            Verifier(z.Traiter(1, bulle) && z.Icones[0].Bulle == "OneDrive - à jour", "bulle modifiée");
            var cachee = D(100, 1, 8); cachee.Etat = 1;
            z.Traiter(1, cachee); Verifier(z.Icones[0].Cachee, "icône cachée par son état");
            var montree = D(100, 1, 8); montree.Etat = 0;
            z.Traiter(1, montree); Verifier(!z.Icones[0].Cachee, "icône remontrée");
            var sansImage = D(100, 1, 2);
            z.Traiter(1, sansImage); Verifier(z.Icones[0].Image == null, "icône vidée");
            var v4 = D(100, 1, 0); v4.Version = 4;
            Verifier(z.Traiter(4, v4) && z.Icones[0].Version == 4, "version 4 retenue");
            var v5 = D(100, 1, 0); v5.Version = 5;
            Verifier(!z.Traiter(4, v5) && z.Icones[0].Version == 4, "version inconnue refusée");
            var parGuid = D(0, 0, 0x20 | 4); parGuid.Guid = new Guid("11111111-2222-3333-4444-555555555555");
            var avecGuid = D(300, 3, 0x20 | 1); avecGuid.Guid = parGuid.Guid;
            z.Traiter(0, avecGuid); parGuid.Bulle = "par identifiant";
            Verifier(z.Traiter(1, parGuid) && z.Icones[2].Bulle == "par identifiant", "icône retrouvée par son identifiant");
            Verifier(z.Traiter(2, D(200, 7, 0)) && z.Icones.Count == 2, "retrait accepté");
            Verifier(!z.Traiter(2, D(999, 9, 0)), "retrait d'une icône inconnue refusé");
            Verifier(changements >= 8, "chaque changement est signalé (" + changements + ")");

            // Après un clic droit, le panneau reste derrière le menu de l'application et se ferme quand elle
            // ouvre une vraie fenêtre ou qu'on passe ailleurs.
            Verifier(PanneauNotification.GarderPourMenu(42, false, false, 42, false, false), "clic droit : panneau gardé sous le menu de l'application");
            Verifier(PanneauNotification.GarderPourMenu(42, true, false, 0, false, false), "clic droit : panneau gardé pendant le passage du premier plan");
            Verifier(PanneauNotification.GarderPourMenu(42, false, true, 7, false, false), "clic droit : panneau gardé quand il reprend la main");
            Verifier(!PanneauNotification.GarderPourMenu(42, false, false, 42, true, false), "clic droit : panneau fermé quand l'application ouvre une vraie fenêtre");
            Verifier(!PanneauNotification.GarderPourMenu(42, false, false, 43, false, false), "clic droit : panneau fermé pour une autre application");
            Verifier(!PanneauNotification.GarderPourMenu(42, false, false, 42, false, true), "clic droit : panneau fermé sur le bureau, même de l'Explorateur");
            Verifier(!PanneauNotification.GarderPourMenu(0, false, false, 0, false, false), "sans clic droit : panneau fermé hors de lui");
        }

        static void Clics()
        {
            var v4 = new IconeNotification { Uid = 7, Version = 4 };
            IntPtr w, l;
            ZoneNotification.MessageClic(v4, Win32.WM_LBUTTONUP, 1590, 30, out w, out l);
            Egal((long)((30 << 16) | 1590), (long)w, "version 4 : position du clic");
            Egal((long)(Win32.WM_LBUTTONUP | (7 << 16)), (long)l, "version 4 : message et identifiant");
            var ancienne = new IconeNotification { Uid = 7, Version = 0 };
            ZoneNotification.MessageClic(ancienne, Win32.WM_RBUTTONUP, 1590, 30, out w, out l);
            Egal(7L, (long)w, "ancienne version : identifiant");
            Egal((long)Win32.WM_RBUTTONUP, (long)l, "ancienne version : message seul");
        }

        // Une application empaquetée s'ouvre par le gestionnaire déclaré par son paquet pour ce type.
        static void OuvrirAvec()
        {
            Egal("Microsoft.Windows.Photos_8wekyb3d8bbwe", Applications.FamilleDepuisId("Microsoft.Windows.Photos_8wekyb3d8bbwe!App"), "identifiant d'application : famille du paquet");
            Egal(null, Applications.FamilleDepuisId("Chrome"), "identifiant sans paquet : aucune famille");
            Egal(null, Applications.FamilleDepuisId(@"C:\Outils\a_b!c.exe"), "chemin : aucune famille");
            Egal(null, Applications.FamilleDepuisId("Microsoft.Office.EXCEL.EXE.15"), "identifiant d'application de bureau : aucune famille");
            Egal("Microsoft.Windows.Photos_8wekyb3d8bbwe",
                Applications.FamilleDepuisIcone("@{Microsoft.Windows.Photos_2608.1401.21.0_x64__8wekyb3d8bbwe?ms-resource://Microsoft.Windows.Photos/Files/Assets/Retail/PhotosAppList.png}"),
                "icône d'un gestionnaire empaqueté : famille du paquet (ressource vide)");
            Egal("Microsoft.Foo_abc", Applications.FamilleDepuisIcone("@{Microsoft.Foo_1.0.0.0_neutral_split.scale-100_abc?ms-resource://x}"),
                "icône d'un gestionnaire empaqueté : famille du paquet (ressource nommée)");
            Egal(null, Applications.FamilleDepuisIcone(@"C:\Program Files\VideoLAN\VLC\vlc.exe"), "icône d'un exécutable : aucune famille");
            Egal(null, Applications.FamilleDepuisIcone("@{Microsoft.Foo_1.0_x64__abc}"), "icône sans ressource : aucune famille");
            Verifier(!Applications.OuvrePar("Chrome", @"C:\a.png"), "application de bureau : pas de gestionnaire de paquet");
        }

        static void Icones()
        {
            // Couleurs avec alpha : prémultipliées.
            var c = new byte[] { 200, 100, 50, 128 };
            var r = ImagePixels.Composer(c, null, 1, 1, true);
            Verifier(r[0] == 100 && r[1] == 50 && r[2] == 25 && r[3] == 128, "alpha propre : couleurs prémultipliées");
            // Sans alpha, le masque décide : noir opaque, blanc transparent.
            var sansAlpha = new byte[] { 10, 20, 30, 0, 10, 20, 30, 0 };
            var masque = new byte[] { 0, 0, 0, 0, 255, 255, 255, 0 };
            var m = ImagePixels.Composer(sansAlpha, masque, 2, 1, true);
            Verifier(m[3] == 255 && m[0] == 10, "masque noir : pixel opaque");
            Verifier(m[7] == 0 && m[4] == 0, "masque blanc : pixel transparent");
        }

        // Dessine sur une toile neuve et rend l'opacité de chaque pixel, ligne par ligne.
        static byte[] Opacites(int l, int h, Action<Toile> dessin)
        {
            IntPtr memoire = System.Runtime.InteropServices.Marshal.AllocHGlobal(l * h * 4);
            try
            {
                var t = new Toile(memoire, l, h);
                t.Effacer();
                dessin(t);
                var a = new byte[l * h];
                for (int y = 0; y < h; y++) for (int x = 0; x < l; x++) a[y * l + x] = t.Lire(x, y, 3);
                return a;
            }
            finally { System.Runtime.InteropServices.Marshal.FreeHGlobal(memoire); }
        }

        static void Formes()
        {
            var noir = new Couleur(0, 0, 0, 1);
            var r = Opacites(4, 1, t => t.Rectangle(new RectF(.5f, 0, 2.25f, 1), noir));
            Verifier(r[0] == 128 && r[1] == 255 && r[2] == 64 && r[3] == 0, "rectangle à bords fractionnaires : recouvrement exact (" + string.Join(",", r) + ")");

            var a = Opacites(20, 20, t => t.RectangleArrondi(new RectF(0, 0, 20, 20), 6, noir));
            Verifier(a[0] == 0, "coin arrondi : l'angle reste vide");
            Verifier(a[1 * 20 + 1] > 20 && a[1 * 20 + 1] < 60, "coin arrondi : bord lissé (" + a[21] + ")");
            Verifier(a[10 * 20 + 0] == 255 && a[10 * 20 + 10] == 255, "coin arrondi : bord droit et centre pleins");

            var c = Opacites(20, 20, t => t.Contour(new RectF(0, 0, 20, 20), 0, 1, noir));
            Verifier(c[10 * 20 + 0] == 255 && c[10 * 20 + 1] == 0 && c[10 * 20 + 10] == 0, "contour : un pixel de trait, intérieur vide");

            Verifier(Math.Abs(Toile.Erfc(0) - 1) < 2e-6 && Math.Abs(Toile.Erfc(1) - .1572992f) < 2e-6 && Math.Abs(Toile.Erfc(-1) - 1.8427008f) < 2e-6,
                     "fonction d'erreur complémentaire en 0, 1 et -1");

            var forme = new RectF(10, 10, 50, 50);
            var o = Opacites(60, 60, t => t.Ombre(forme, 0, 0, 4, noir, forme, 0));
            Verifier(o[30 * 60 + 30] == 0 && o[30 * 60 + 11] == 0, "ombre : rien sous la forme (le pixel 10, à moitié couvert, garde son ombre)");
            Verifier(o[30 * 60 + 10] > 0, "ombre : présente sous le bord lissé de la forme");
            Verifier(Math.Abs(o[30 * 60 + 8] - 90) <= 2, "ombre : densité au bord (" + o[30 * 60 + 8] + ", attendu 90 environ)");
            Verifier(o[30 * 60 + 0] < 5 && o[30 * 60 + 0] < o[30 * 60 + 4] && o[30 * 60 + 4] < o[30 * 60 + 8], "ombre : décroît en s'éloignant");
        }

        static void NavigationMenu()
        {
            var l = new List<ElementMenu> { ElementMenu.Entete("Titre"), ElementMenu.Ligne("A", null, null), ElementMenu.Separation(),
                                            new ElementMenu { Libelle = "B", Inactif = true }, ElementMenu.Ligne("C", null, null) };
            Egal(1, Menu.Suivant(l, -1, 1), "flèche bas sans sélection : première ligne choisissable");
            Egal(4, Menu.Suivant(l, -1, -1), "flèche haut sans sélection : dernière ligne choisissable");
            Egal(4, Menu.Suivant(l, 1, 1), "flèche bas : titre, trait et ligne inactive sautés");
            Egal(1, Menu.Suivant(l, 4, 1), "flèche bas sur la dernière : retour à la première");
            Egal(4, Menu.Suivant(l, 1, -1), "flèche haut sur la première : passage à la dernière");
            Egal(-1, Menu.Suivant(new List<ElementMenu> { ElementMenu.Separation() }, -1, 1), "aucune ligne choisissable");
        }

        static void Dossiers()
        {
            Verifier(Chemins.MemeChemin(@"C:\Users\X\Downloads", @"c:\users\x\downloads\"), "même chemin : casse et barre finale ignorées");
            Verifier(Chemins.MemeChemin(@"C:\", @"c:\"), "même chemin : racine d'un disque");
            Verifier(!Chemins.MemeChemin(@"C:\A", @"C:\AB") && !Chemins.MemeChemin(null, @"C:\"), "chemins différents");

            // Noms officiels, même si le dossier a perdu son desktop.ini.
            Verifier(DossiersConnus.Nom(Path.GetTempPath()) == null, "un dossier ordinaire n'a pas de nom de dossier connu");
            string docs = DossiersConnus.Chemin(DossiersConnus.Documents);
            Verifier(docs != null && DossiersConnus.Nom(docs) != null, "Documents : chemin et nom lus");
            if (System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "fr")
            {
                Egal("Images", DossiersConnus.Nom(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)), "nom traduit du dossier Images");
                Egal("Bureau", DossiersConnus.Nom(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)), "nom traduit du dossier Bureau");
            }
            else Console.WriteLine("Non vérifié : noms traduits (Windows n'est pas en français)");
        }

        static void ThemeContreMaquette(string dossier)
        {
            string css = File.ReadAllText(Path.Combine(dossier, "maquette.html"));
            Func<string, string> val = motif => { var mm = Regex.Match(css, motif); return mm.Success ? mm.Groups[1].Value : null; };
            Egal(Theme.BarreHauteur.ToString(), val(@"--barre-h:\s*(\d+)px"), "hauteur de barre");
            Egal(Theme.BmHauteur.ToString(), val(@"\.bm \{ height:\s*(\d+)px"), "hauteur d'un élément de barre");
            Egal(Theme.BmMarge.ToString(), val(@"\.bm \{[^}]*padding:\s*0 (\d+)px"), "marge d'un élément de barre");
            Egal(Theme.BmRayon.ToString(), val(@"\.bm \{[^}]*border-radius:\s*(\d+)px"), "arrondi d'un élément de barre");
            Egal(Theme.MenuLargeurMin.ToString(), val(@"\.menu \{[^}]*min-width:\s*(\d+)px"), "largeur minimale des menus");
            Egal(Theme.MenuRayon.ToString(), val(@"\.menu \{[^}]*border-radius:\s*(\d+)px"), "arrondi des menus");
            Egal(".58", val(@"--verre:\s*rgba\(16,20,28,(\.\d+)\)"), "opacité du verre lue");
            Egal(.58f, Theme.Verre.A, "opacité du verre reprise");
            CapsuleContreMaquette(css);
        }
    }
}
