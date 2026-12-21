using System;
using System.Collections.Generic;
using Design.Dock;
using Design.Interface;
using Design.Lanceur;
using Design.Natif;

namespace Design.Essais
{
    // Lanceur : recherche, dossiers, clavier, index de Windows et catalogue réel des applications.
    public static partial class Lanceur
    {
        static void LanceurApplications()
        {
            RechercheLanceur();
            TeteDuDock();
            CatalogueReel();
        }

        static void RechercheLanceur()
        {
            Egal("editeur de texte", Recherche.Cle("  Éditeur   de Texte "), "clé : sans accents, minuscules, espaces simples");
            Egal("", Recherche.Cle(null), "clé d'un nom absent : vide");
            Egal(0, Recherche.Rang("bloc-notes", "bloc"), "le nom commence par la recherche : rang 0");
            Egal(1, Recherche.Rang("microsoft edge", "edge"), "un mot commence par la recherche : rang 1");
            Egal(2, Recherche.Rang("notepad++", "pad"), "le nom la contient : rang 2");
            Egal(2, Recherche.Rang("outil capture d'ecran", "capture outil"), "plusieurs mots, dans le désordre : trouvés");
            Egal(-1, Recherche.Rang("paint", "word"), "absente : -1");
            Egal(-1, Recherche.Rang("outil capture", "capture zebre"), "un des mots manque : -1");
            var l = new List<EntreeLanceur>
            {
                new EntreeLanceur("a", "Word"), new EntreeLanceur("b", "Microsoft Word"), new EntreeLanceur("c", "Wordpad"),
                new EntreeLanceur("d", "Paint"), new EntreeLanceur("e", "Éditeur vidéo"), new EntreeLanceur("a", "Word"),
                new EntreeLanceur("f", "Keyword Tool"),
            };
            var r = Recherche.Filtrer(l, "WORD");
            Egal("a,c,b,f", string.Join(",", r.ConvertAll(x => x.Id)), "résultats : début du nom, puis début d'un mot, puis contenu ; sans doublon");
            Egal("a", Recherche.Filtrer(l, "word")[0].Id, "première réponse : celle que lance Entrée");
            Egal("e", Recherche.Filtrer(l, "editeur")[0].Id, "recherche sans accent : trouve le nom accentué");
            var a = Recherche.Alphabetique(l);
            Egal("e,f,b,d,a,c", string.Join(",", a.ConvertAll(x => x.Id)), "ordre alphabétique sans tenir compte des accents ni des majuscules");
            RechercheUnifiee();
            DossiersDuLanceur();
        }

        // Un dossier du menu Démarrer d'au moins deux applications devient une tuile ; une application seule
        // reste à l'accueil. La recherche trouve aussi par dossier.
        static void DossiersDuLanceur()
        {
            Func<string, string, string, EntreeLanceur> app = (id, nom, d) => new EntreeLanceur(id, nom, d ?? "") { Dossier = d };
            var toutes = new List<EntreeLanceur>
            {
                app("git-bash", "Git Bash", "Git"), app("calc", "Calculatrice", null), app("git-gui", "Git GUI", "Git"),
                app("aida", "AIDA64 Extreme", "FinalWire"), app("zz", "Zoom", null), app("loupe", "Loupe", "Accessibilité"),
                app("narr", "Narrateur", "Accessibilité"), app("git-cmd", "Git CMD", "git"), app("bash2", "Git Bash (ancien)", "Git"),
            };
            var acc = Recherche.Accueil(toutes);
            Egal("dossier:Accessibilité,aida,calc,dossier:Git,zz", string.Join(",", acc.ConvertAll(e => e.Id)), "accueil : dossiers et applications de A à Z, un dossier seul garde son application");
            var git = acc.Find(e => e.Id == "dossier:Git");
            Verifier(git != null && git.EstDossier && git.Nom == "Git", "accueil : tuile dossier au nom du dossier");
            Egal("git-bash,bash2,git-cmd,git-gui", git == null ? "" : string.Join(",", git.Membres.ConvertAll(e => e.Id)), "dossier : ses applications de A à Z, casse du nom de dossier ignorée");
            Verifier(!acc.Exists(e => e.Id == "git-bash" || e.Id == "loupe"), "accueil : une application rangée en dossier n'y paraît plus seule");
            Verifier(!acc.Find(e => e.Id == "aida").EstDossier && acc.Find(e => e.Id == "aida").Membres == null, "dossier d'une seule application : pas de tuile dossier");
            var doublon = new List<EntreeLanceur> { app("x", "Outil", "Seul"), app("x", "Outil", "Seul") };
            Egal("x", string.Join(",", Recherche.Accueil(doublon).ConvertAll(e => e.Id)), "une même application lue deux fois ne fait pas un dossier");
            Egal("", string.Join(",", Recherche.Accueil(new List<EntreeLanceur>()).ConvertAll(e => e.Id)), "accueil d'un catalogue vide : vide");
            Egal("git-bash", Recherche.Filtrer(toutes, "git b")[0].Id, "recherche : les applications d'un dossier restent trouvables une à une");
            Verifier(Recherche.Filtrer(toutes, "accessibilite").Exists(e => e.Id == "narr"), "recherche : une application trouvée par le nom de son dossier");
            Verifier(!Recherche.Filtrer(toutes, "accessibilite").Exists(e => e.EstDossier), "recherche : jamais de tuile dossier dans les résultats");
            var page = PanneauLanceur.PremierePage(acc, 4);
            Egal("loupe,narr,aida,calc,git-bash,bash2,git-cmd,git-gui", string.Join(",", page), "première page : l'icône de chaque tuile, les quatre premières applications d'un dossier");
            Egal("loupe,narr,aida", string.Join(",", PanneauLanceur.PremierePage(acc, 2)), "première page bornée au nombre de tuiles");
        }

        // Réglages par synonymes, fichiers, déplacement au clavier, requête échappée, index réel.
        static void RechercheUnifiee()
        {
            // Le catalogue en cache n'est remplacé que si une application apparaît, disparaît ou change de
            // nom.
            var cat = new List<EntreeLanceur> { new EntreeLanceur("a", "Alpha"), new EntreeLanceur("b", "Bêta") };
            Verifier(PanneauLanceur.MemeCatalogue(cat, new List<EntreeLanceur> { new EntreeLanceur("a", "Alpha"), new EntreeLanceur("b", "Bêta") }), "catalogue relu identique : gardé");
            Verifier(!PanneauLanceur.MemeCatalogue(cat, new List<EntreeLanceur> { new EntreeLanceur("a", "Alpha") }), "application retirée : catalogue changé");
            Verifier(!PanneauLanceur.MemeCatalogue(cat, new List<EntreeLanceur> { new EntreeLanceur("a", "Alpha"), new EntreeLanceur("c", "Bêta") }), "autre application au même nom : catalogue changé");
            Verifier(!PanneauLanceur.MemeCatalogue(cat, new List<EntreeLanceur> { new EntreeLanceur("a", "Alpha"), new EntreeLanceur("b", "Bêta 2") }), "application renommée : catalogue changé");
            var aff = new EntreeLanceur("ms-settings:display", "Affichage", "écran résolution luminosité");
            Egal(3, Recherche.Rang(aff, Recherche.Cle("ecran")), "réglage trouvé par un autre mot : rang 3, après tout nom");
            Egal(0, Recherche.Rang(aff, Recherche.Cle("affi")), "réglage trouvé par son nom : rang du nom");
            Egal(-1, Recherche.Rang(aff, Recherche.Cle("clavier")), "réglage sans le mot : absent");
            Egal(4, Recherche.Rang(aff, Recherche.Cle("resol")), "autre mot qui commence par la recherche, au milieu : rang 4");
            Egal(-1, Recherche.Rang(aff, Recherche.Cle("olution")), "autre mot qui la contient seulement : absent");
            Verifier(!Recherche.Filtrer(PagesReglages.Entrees(), "son").Exists(e => e.Id == "ms-settings:personalization-background"), "« son » ne mène pas à Arrière-plan (« personnalisation »)");
            Egal(0, Recherche.Rang("bloc-notes", "blocnotes"), "sans tiret : « blocnotes » trouve « Bloc-notes » en tête");
            Egal(1, Recherche.Rang("reseau wi-fi", "wifi"), "sans tiret, au début d'un mot : rang 1");
            Egal(-1, Recherche.Rang("do all tests once (-q onecheck)", "son"), "sans espaces mais à cheval sur deux mots : absent");
            Egal(-1, Recherche.Rang("wi-fi", "wifo"), "sans tiret mais autre mot : absent");
            var reg = Recherche.Filtrer(PagesReglages.Entrees(), "luminosite");
            Verifier(reg.Count > 0 && reg[0].Id == "ms-settings:display", "« luminosité » mène à la page Affichage");
            Verifier(Recherche.Filtrer(PagesReglages.Entrees(), "wifi").Exists(e => e.Id == "ms-settings:network-wifi"), "« wifi » sans tiret trouve Wi-Fi");
            var adresses = new HashSet<string>();
            foreach (var p in PagesReglages.Toutes)
            {
                Verifier(adresses.Add(p.Adresse), "réglages : adresse unique (" + p.Adresse + ")");
                Verifier(p.Adresse.EndsWith(":") || p.Adresse.StartsWith("ms-settings:"), "réglages : adresse de Windows (" + p.Adresse + ")");
                Verifier(p.Glyphe.Length == 1 && p.Glyphe[0] >= '\uE700' && p.Glyphe[0] <= '\uF8FF', "réglages : pictogramme de la police d'icônes (" + p.Libelle + ")");
            }
            Egal("\uE713", PagesReglages.Glyphe("ms-settings:inconnue"), "adresse inconnue : roue des réglages");

            var t0 = new DateTime(2026, 12, 18, 10, 0, 0);
            var docs = new List<Document>
            {
                new Document { Nom = "Vieux rapport.docx", Chemin = @"C:\U\a\Vieux rapport.docx", Quand = t0.AddDays(-30) },
                new Document { Nom = "Rapport annuel.xlsx", Chemin = @"C:\U\b\Rapport annuel.xlsx", Quand = t0.AddDays(-2) },
                new Document { Nom = "Rapport final.pdf", Chemin = @"C:\U\c\Rapport final.pdf", Quand = t0 },
                new Document { Nom = "Rapport final.pdf", Chemin = @"C:\U\c\Rapport final.pdf", Quand = t0 },
                new Document { Nom = "Notes.txt", Chemin = @"C:\U\d\Notes.txt", Quand = t0 },
            };
            var c = PanneauLanceur.Classer(docs, "rapport", 5);
            Egal("Rapport final.pdf,Rapport annuel.xlsx,Vieux rapport.docx", string.Join(",", c.ConvertAll(d => d.Nom)), "fichiers : nom qui commence par la recherche, puis le plus récent ; sans doublon ni intrus");
            Egal(1, PanneauLanceur.Classer(docs, "rapport", 1).Count, "fichiers : au plus le nombre demandé");
            string profil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            Egal("Documents \u203A Factures", PanneauLanceur.Dossier(System.IO.Path.Combine(profil, @"Documents\Factures\f.pdf"), null), "dossier d'un fichier : depuis le dossier personnel, en chemin lisible");
            Egal("Dossier personnel", PanneauLanceur.Dossier(System.IO.Path.Combine(profil, "f.pdf"), null), "fichier à la racine du dossier personnel");
            string traduit = @"C:\Utilisateurs\" + System.IO.Path.GetFileName(profil) + @"\Images\Captures";
            Egal("Images \u203A Captures", PanneauLanceur.Dossier(System.IO.Path.Combine(profil, @"Pictures\Captures\c.png"), traduit), "dossier sous le nom que montre l'Explorateur");
            Egal("Pictures \u203A Captures", PanneauLanceur.Dossier(System.IO.Path.Combine(profil, @"Pictures\Captures\c.png"), @"C:\Autre"), "nom traduit d'une autre profondeur : noms réels");
            Egal("D: \u203A Photos", PanneauLanceur.Dossier(@"D:\Photos\p.jpg", null), "hors du dossier personnel : chemin entier");
            Egal(@"C:\Users\Moi\a b.txt", IndexWindows.Chemin("file:C:/Users/Moi/a b.txt"), "adresse de l'index en chemin");
            Egal(null, IndexWindows.Chemin("mapi://x"), "adresse qui n'est pas un fichier : écartée");

            var regs = Recherche.Filtrer(PagesReglages.Entrees(), "e");
            Verifier(regs.Count > PanneauLanceur.REGLAGES_MAX, "« e » : plus de réglages que la liste n'en montre (" + regs.Count + ")");
            var l = PanneauLanceur.Resultats(regs, docs, "rapport");
            Verifier(l.Count > 0 && l[l.Count - 1].Windows && l[l.Count - 1].Id == "rapport", "résultats : la recherche de Windows toujours offerte, en dernier");
            Egal(PanneauLanceur.REGLAGES_MAX, l.FindAll(x => !x.Fichier && !x.Windows).Count, "résultats : réglages bornés");
            Egal(3, l.FindAll(x => x.Fichier).Count, "résultats : les fichiers qui correspondent");
            Verifier(l.FindIndex(x => x.Fichier) > l.FindLastIndex(x => !x.Fichier && !x.Windows), "résultats : réglages avant fichiers");
            Egal(0, PanneauLanceur.Resultats(new List<EntreeLanceur>(), new List<Document>(), "").Count, "sans recherche : aucune liste");

            // Grille de 10 applications sur 7 colonnes, puis 3 lignes.
            Egal(1, Recherche.Deplacer(0, 10, 3, 7, Recherche.VK_DROITE), "droite : suivante");
            Egal(0, Recherche.Deplacer(0, 10, 3, 7, Recherche.VK_GAUCHE), "gauche au début : reste");
            Egal(9, Recherche.Deplacer(2, 10, 3, 7, Recherche.VK_BAS), "bas : rangée suivante");
            Egal(10, Recherche.Deplacer(5, 10, 3, 7, Recherche.VK_BAS), "bas sans rangée dessous : première ligne de la liste");
            Egal(11, Recherche.Deplacer(10, 10, 3, 7, Recherche.VK_BAS), "bas dans la liste : ligne suivante");
            Egal(12, Recherche.Deplacer(12, 10, 3, 7, Recherche.VK_BAS), "bas sur la dernière ligne : reste");
            Egal(7, Recherche.Deplacer(10, 10, 3, 7, Recherche.VK_HAUT), "haut depuis la liste : début de la dernière rangée");
            Egal(2, Recherche.Deplacer(9, 10, 3, 7, Recherche.VK_HAUT), "haut dans la grille : rangée précédente");
            Egal(0, Recherche.Deplacer(0, 0, 3, 7, Recherche.VK_HAUT), "liste seule : haut au début reste");
            Egal(5, Recherche.Deplacer(5, 10, 0, 7, Recherche.VK_BAS), "grille seule, bas sans rangée dessous : reste");

            string q = IndexWindows.Requete("l'été 50%_[x]", @"C:\Users\Moi", 8);
            Verifier(q.Contains("LIKE '%l''été 50[%][_][[]x]%'"), "index : apostrophe doublée, jokers neutralisés (" + q + ")");
            Verifier(q.Contains("SCOPE='file:C:/Users/Moi'") && q.StartsWith("SELECT TOP 8 "), "index : portée du dossier et nombre");
            // On vérifie le texte de la requête : l'index réel ne montrerait un fichier d'AppData que s'il
            // était parmi les plus récents.
            Verifier(q.Contains("AND NOT System.ItemUrl LIKE 'file:C:/Users/Moi/AppData/%'") && q.Contains("AND NOT System.ItemNameDisplay LIKE '.%'"),
                "index : données d'applications et fichiers cachés en point écartés par la requête (" + q + ")");
            Verifier(q.Contains("System.FileExtension <> '.lnk'") && q.Contains("System.FileExtension <> '.exe'") && q.Contains("System.FileExtension <> '.url'"),
                "index : raccourcis, programmes et liens écartés par la requête");
            // Une machine peut ne pas avoir d'index (serveur, indexation coupée). L'essai le vérifie par une
            // requête à part, puis le dit sans échouer.
            if (!IndexRempli(profil)) { Console.WriteLine("Non vérifié : index réel (aucun fichier du dossier personnel indexé par Windows)"); Egal(0, IndexWindows.Chercher("  ", 5).Count, "index : texte vide, aucune requête"); AlimentationUneFois(); return; }
            var t = System.Diagnostics.Stopwatch.StartNew();
            var trouves = IndexWindows.Chercher("a", 10);
            Verifier(trouves.Count > 0, "index réel : des fichiers du dossier personnel contiennent « a » (" + trouves.Count + ", " + t.ElapsedMilliseconds + " ms)");
            Verifier(trouves.TrueForAll(d => d.Chemin.StartsWith(profil, StringComparison.OrdinalIgnoreCase) && Recherche.Cle(d.Nom).Contains("a")), "index réel : dans le dossier personnel, nom qui contient le texte");
            Verifier(trouves.TrueForAll(d => !d.Chemin.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)), "index réel : aucun raccourci");
            string appdata = System.IO.Path.Combine(profil, "AppData") + "\\";
            Verifier(trouves.TrueForAll(d => !d.Chemin.StartsWith(appdata, StringComparison.OrdinalIgnoreCase) && !d.Nom.StartsWith(".")), "index réel : ni données d'applications ni fichiers cachés en point");
            Verifier(trouves.Exists(d => System.IO.File.Exists(d.Chemin) || System.IO.Directory.Exists(d.Chemin)), "index réel : chemins réels qui existent");
            var f = trouves.Find(d => System.IO.File.Exists(d.Chemin));
            if (f != null) Verifier(Math.Abs((System.IO.File.GetLastWriteTime(f.Chemin) - f.Quand).TotalMinutes) < 2, "index réel : date de modification à l'heure locale (" + f.Quand + ")");
            Egal(0, IndexWindows.Chercher("  ", 5).Count, "index : texte vide, aucune requête");

            AlimentationUneFois();
        }

        // Vrai si l'index contient un document du dossier personnel dont le nom contient « a ».
        static bool IndexRempli(string profil)
        {
            try
            {
                using (var c = new System.Data.OleDb.OleDbConnection("Provider=Search.CollatorDSO;Extended Properties='Application=Windows';"))
                {
                    c.Open();
                    string sql = "SELECT TOP 1 System.ItemUrl FROM SystemIndex WHERE SCOPE='file:" + profil.Replace('\\', '/') + "' AND System.ItemNameDisplay LIKE '%a%' AND NOT System.ItemUrl LIKE 'file:"
                        + profil.Replace('\\', '/') + "/AppData/%' AND System.FileExtension <> '.lnk' AND System.FileExtension <> '.exe' AND System.FileExtension <> '.url'";
                    using (var q = new System.Data.OleDb.OleDbCommand(sql, c)) using (var l = q.ExecuteReader()) return l.Read();
                }
            }
            catch (System.Data.OleDb.OleDbException) { return false; }
            catch (InvalidOperationException) { return false; }
        }

        // Veille, arrêt et verrouillage n'existent que dans le menu système.
        static void AlimentationUneFois()
        {
            string racine = System.IO.Path.GetFullPath(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".."));
            string src = System.IO.Path.Combine(racine, "src");
            if (!System.IO.Directory.Exists(src)) { Console.WriteLine("Non vérifié : alimentation (sources absentes)"); return; }
            var motifs = new[] { "SetSuspendState(", "LockWorkStation(", "ExitWindowsEx(", "InitiateShutdown", "shutdown.exe", "ShutdownWindows" };
            int vus = 0;
            foreach (var f in System.IO.Directory.GetFiles(src, "*.cs", System.IO.SearchOption.AllDirectories))
            {
                string nom = System.IO.Path.GetFileName(f);
                foreach (var ligne in System.IO.File.ReadAllLines(f))
                {
                    string code = ligne.Trim();
                    if (code.StartsWith("//") || code.Contains("extern ")) continue;
                    foreach (var m in motifs)
                        if (code.Contains(m)) { vus++; Verifier(nom == "Alimentation.cs", "alimentation définie dans le seul module Alimentation : « " + m + " » trouvé dans " + nom); }
                }
            }
            Verifier(vus >= 4, "alimentation : veille, arrêt, session et verrou trouvés dans le module Alimentation (" + vus + ")");
        }

        static void TeteDuDock()
        {
            var m = DockFlottant.Mesurer(48, 3, -1);
            var sans = MesuresDock.Pour(48, 3, 0);
            Egal(sans.Largeur + 48, m.Largeur, "corbeille en tête : une case de plus, aucun séparateur de plus");
            float sep, fin;
            var x = DockFlottant.Cases(3, -1, m, out sep, out fin);
            Egal((float)(m.Marge + m.Case), x[0], "première épingle juste après la corbeille, sans séparateur");
            Verifier(sep < 0, "une seule section : pas de séparateur");
            Egal(m.Largeur, (int)(fin + m.Marge), "la dernière case finit à la largeur du dock");
            var m2 = DockFlottant.Mesurer(48, 4, 3);
            var x2 = DockFlottant.Cases(4, 3, m2, out sep, out fin);
            Verifier(sep > x2[2] + m2.Case - 1 && x2[3] == x2[2] + m2.Case + m2.Separateur, "deux sections : le séparateur entre la troisième et la quatrième case");
            Egal(m2.Largeur, (int)(x2[3] + m2.Case + m2.Marge), "deux sections : la dernière case finit à la largeur du dock");
            // Pendant un glisser, le séparateur paraît même si une section est vide.
            var m3 = DockFlottant.Mesurer(48, 3, 0);
            var x3 = DockFlottant.Cases(3, 0, m3, out sep);
            Verifier(sep > m3.Marge + m3.Case && sep < x3[0] && x3[0] == m3.Marge + m3.Case + m3.Separateur, "section de gauche vide : séparateur entre la corbeille et la première case");
            var x4 = DockFlottant.Cases(3, 3, m3, out sep, out fin);
            Verifier(sep > x4[2] + m3.Case - 1 && Math.Abs(fin + m3.Marge - m3.Largeur) < 1,
                     "section principale vide : séparateur au bout, dans la largeur (" + sep + ", fin " + fin + ")");
        }

        static void CatalogueReel()
        {
            var t = System.Diagnostics.Stopwatch.StartNew();
            var toutes = Applications.Toutes();
            long ms = t.ElapsedMilliseconds;
            // D'autres essais lisent le menu Démarrer au même moment : la meilleure de trois lectures compte.
            for (int i = 0; i < 2 && ms >= 1500; i++) { t.Restart(); Applications.Toutes(); ms = Math.Min(ms, t.ElapsedMilliseconds); }
            Verifier(toutes.Count > 20, "catalogue de Windows : des applications (" + toutes.Count + ")");
            Verifier(toutes.Exists(a => a.Id == Applications.EXPLORATEUR), "catalogue : l'Explorateur y est, sous son identifiant");
            Verifier(toutes.TrueForAll(a => !string.IsNullOrEmpty(a.Id) && !string.IsNullOrEmpty(a.Nom)), "catalogue : chaque application a un identifiant et un nom");
            Verifier(ms < 1500, "catalogue lu en moins de 1,5 s (" + ms + " ms)");
            Verifier(!toutes.Exists(a => a.Id.Contains("://")), "catalogue : aucun lien web");
            // Dossiers réels du menu Démarrer : au moins un en contient plusieurs, et l'Explorateur est hors
            // dossier.
            var explorateur = toutes.Find(a => a.Id == Applications.EXPLORATEUR);
            Verifier(explorateur != null && explorateur.Dossier == null, "catalogue : l'Explorateur n'est rangé dans aucun dossier");
            var dossiers = new Dictionary<string, int>();
            foreach (var a in toutes) if (a.Dossier != null) dossiers[a.Dossier] = (dossiers.ContainsKey(a.Dossier) ? dossiers[a.Dossier] : 0) + 1;
            Verifier(new List<int>(dossiers.Values).Exists(n => n >= Recherche.DOSSIER_MIN), "catalogue : des dossiers du menu Démarrer qui rangent plusieurs applications (" + dossiers.Count + " dossiers)");
            Verifier(toutes.TrueForAll(a => a.Dossier == null || (a.Dossier.Length > 0 && a.Dossier == a.Dossier.Trim())), "catalogue : nom de dossier non vide et sans espace autour");
            Egal(null, Applications.NomDeDossier("   "), "dossier fait d'espaces : aucun dossier");
            Egal("Git", Applications.NomDeDossier(" Git "), "nom de dossier : espaces ôtés");
            // Catalogue réel : une application rangée se trouve aussi par son dossier, et n'est pas répétée à
            // l'accueil.
            var cat = PanneauLanceur.Charger();
            var rangee = cat.Find(e => e.Dossier != null && Recherche.Rang(e.Cle, Recherche.Cle(e.Dossier)) < 0);
            Verifier(rangee != null && Recherche.Filtrer(cat, rangee.Dossier).Exists(e => e.Id == rangee.Id), "lanceur : « " + (rangee == null ? "?" : rangee.Nom) + " » trouvée par son dossier « " + (rangee == null ? "?" : rangee.Dossier) + " »");
            var accReel = Recherche.Accueil(cat);
            var enDossier = new HashSet<string>();
            foreach (var d in accReel) if (d.EstDossier) foreach (var m in d.Membres) enDossier.Add(m.Id);
            Verifier(accReel.Exists(e => e.EstDossier) && !accReel.Exists(e => !e.EstDossier && enDossier.Contains(e.Id)), "lanceur : accueil réel en dossiers, aucune application à la fois seule et dans un dossier (" + accReel.Count + " tuiles)");
            Verifier(Applications.EstLogiciel("Microsoft.WindowsCalculator_8wekyb3d8bbwe!App", null), "application du Store : logiciel");
            Verifier(Applications.EstLogiciel("Microsoft.AutoGenerated.{0A6E}", @"C:\Program Files\outil\bin\outil.exe"), "raccourci vers un programme : logiciel");
            Verifier(Applications.EstLogiciel("{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\\mmc.exe", null), "chemin d'un dossier connu vers un programme : logiciel");
            Verifier(Applications.EstLogiciel("Microsoft.AutoGenerated.{55FB}", null), "raccourci sans cible lisible : gardé");
            Verifier(!Applications.EstLogiciel("https://nodejs.org/", null), "lien web : écarté");
            Verifier(Applications.EstLogiciel("Microsoft.Windows.ControlPanel", "::{5399E694-6CE5-4D6C-8FCE-1D8870FDCBA0}"), "objet du Shell (Panneau de configuration) : logiciel");
            Verifier(!Applications.EstLogiciel("Microsoft.AutoGenerated.{3290}", @"C:\Program Files\outil\doc\ChangeLog.txt"), "raccourci vers un document : écarté");
            Verifier(!Applications.EstLogiciel("Microsoft.AutoGenerated.{3291}", @"C:\Program Files\outil\doc\COPYING"), "raccourci vers un fichier sans extension : écarté");
            Verifier(!Applications.EstLogiciel(@"C:\Users\Moi\AppData\Local\Pandoc\Guide.html", null), "chemin d'un document : écarté");
            Verifier(!Applications.EstLogiciel("Microsoft.AutoGenerated.{9999}", "https://exemple.org/aide"), "raccourci vers une adresse web : écarté");
            Console.WriteLine("Catalogue : " + toutes.Count + " applications en " + ms + " ms");
        }
    }
}
