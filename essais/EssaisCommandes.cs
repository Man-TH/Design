using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Design.Barre;
using Design.Capsule;
using Design.Interface;
using Design.Lanceur;
using Design.Natif;
using Design.Widgets;
using Microsoft.Win32;

namespace Design.Essais
{
    // Ce que le lanceur fait sans rien ouvrir (calculs, fenêtres, commandes), son raccourci, et les réglages
    // du menu système.
    public static partial class Lanceur
    {
        static void CommandesDuLanceur()
        {
            CalculsDuLanceur();
            LignesDuLanceur();
            HabitudesDuLanceur();
            EntreeEnAttente();
        }

        static void CalculsDuLanceur()
        {
            Egal<double?>(5, Commandes.Resultat("10/2"), "calcul : une division courte n'est pas prise pour une date");
            Egal<double?>(80, Commandes.Resultat("100-20"), "calcul : une soustraction n'est pas prise pour une date");
            Egal<double?>(4, Commandes.Resultat("2+2="), "calcul : le signe égal final ne gêne pas");
            Egal<double?>(12, Commandes.Resultat("15 % de 80"), "calcul : pourcentage d'un nombre");
            Verifier(Commandes.Resultat("12 km en mi").HasValue, "calcul : conversion d'unités");
            foreach (var t in new[] { "", null, "7", "-5", "12,5", "1 250", "word", "2026-12", "2026-12-05", "12-05-2026", "14/07/2026", "3-" })
                Egal<double?>(null, Commandes.Resultat(t), "pas un calcul : « " + t + " »");
            Egal("1250000,5", Calculs.Brut(1250000.5), "résultat copié : sans séparateur de milliers");
        }

        static void LignesDuLanceur()
        {
            string copie = null, montree = null; int fait = 0;
            var c = new Commandes();
            c.AjouterDesign(() => fait++, () => { }, () => { }, () => { }, () => { });
            var fenetres = new List<EntreeLanceur>();
            for (int i = 0; i < 7; i++) fenetres.Add(new EntreeLanceur(i.ToString(), "Rapport " + i, "Éditeur") { Application = "Éditeur", Icone = "editeur" });
            Func<string, List<PanneauLanceur.Ligne>> lignes = t => c.Lignes(t, fenetres, x => copie = x, x => montree = x);

            var l = lignes("1000*1000");
            Verifier(l.Count == 1 && l[0].Nom == "1\u202F000\u202F000" || l[0].Nom == "1\u00A0000\u00A0000", "calcul : le résultat en première ligne (" + (l.Count == 0 ? "rien" : l[0].Nom) + ")");
            l[0].Faire();
            Egal("1000000", copie, "calcul : Entrée copie le nombre nu");

            l = lignes("rapport");
            Egal(Commandes.FENETRES_MAX, l.Count, "fenêtres : au plus le nombre prévu");
            l[2].Faire();
            Egal(l[2].Id, montree, "fenêtre : Entrée montre celle qui est choisie");
            Egal("Éditeur", l[0].Detail, "fenêtre : nom de son application");
            Egal(Commandes.FENETRES_MAX, lignes("editeur").Count, "fenêtre trouvée par le nom de son application");
            Egal(0, lignes("r").Count, "une lettre : ni fenêtre ni commande");

            l = lignes("redem");
            Verifier(l.Count == 1 && l[0].Rubrique == "Commandes", "commande trouvée par le début d'un mot");
            l[0].Faire();
            Egal(1, fait, "commande : Entrée l'exécute");
            Verifier(lignes("verrou").Exists(x => x.Id == "verrou") && lignes("eteindre").Exists(x => x.Id == "arret"), "commandes : trouvées par leur nom ou un synonyme");
            Egal(Commandes.COMMANDES_MAX, lignes("design").Count, "commandes : au plus le nombre prévu");
            foreach (var e in c.Entrees) Verifier(!string.IsNullOrEmpty(e.Nom), "commande nommée : " + e.Id);

            // Fenêtres réelles : celles que la règle de la barre des tâches retient, sans les nôtres.
            var reelles = Fenetres.Ouvertes();
            Verifier(reelles.TrueForAll(f => Win32.IsWindowVisible(f.Hwnd) && f.Exe != System.Reflection.Assembly.GetExecutingAssembly().Location), "fenêtres ouvertes : réelles, aucune des nôtres (" + reelles.Count + ")");
        }

        static void HabitudesDuLanceur()
        {
            string dossier = Path.Combine(Journal.Dossier, "habitudes");
            if (Directory.Exists(dossier)) Directory.Delete(dossier, true);
            Directory.CreateDirectory(dossier);
            var t0 = new DateTime(2026, 12, 1, 10, 0, 0);
            var h = new Habitudes(dossier);
            Egal(0.0, h.Poids("word", t0), "habitudes : rien au départ");
            h.Noter("word", t0); h.Noter("word", t0.AddDays(Habitudes.DEMI_VIE_JOURS));
            Egal(1.5, h.Poids("word", t0.AddDays(Habitudes.DEMI_VIE_JOURS)), "habitudes : un lancement perd la moitié de son poids en une demi-vie");
            Egal(1.5, h.Poids("word", t0), "habitudes : une horloge reculée ne gonfle pas le poids");
            string f = Path.Combine(dossier, "habitudes.txt");
            Verifier(Attendre(() => new Habitudes(dossier).Poids("word", t0) == 1.5, 3000) && File.ReadAllText(f).StartsWith("1.5\t2026-12-15\tword"), "habitudes : enregistrées");
            Egal(1.5, new Habitudes(dossier).Poids("WORD", t0.AddDays(Habitudes.DEMI_VIE_JOURS)), "habitudes : relues au lancement suivant");
            int perdus = 0;
            for (int serie = 1; serie <= 20 && perdus == 0; serie++)
            {
                for (int i = 0; i < 10; i++) h.Noter("rafale" + serie, t0);
                string id = "rafale" + serie;
                if (!Attendre(() => new Habitudes(dossier).Poids(id, t0) == 10, 5000)) perdus++;
            }
            Egal(0, perdus, "habitudes : dix lancements d'affilée, le dernier état reste au fichier");
            File.WriteAllLines(f, new[] { "abc", "1\t2026-99-01\tx", "-3\t2026-12-01\ty", "2\t2026-12-01\tz" });
            var relu = new Habitudes(dossier);
            Verifier(relu.Poids("z", t0) == 2 && relu.Poids("x", t0) == 0 && relu.Poids("y", t0) == 0, "habitudes : une ligne abîmée est ignorée, les autres servent");

            var l = new List<EntreeLanceur> { new EntreeLanceur("a", "Word"), new EntreeLanceur("c", "Wordpad"), new EntreeLanceur("b", "Microsoft Word") };
            Func<string, double> poids = id => id == "c" ? 2 : id == "b" ? 9 : 0;
            Egal("c,a,b", string.Join(",", Recherche.Filtrer(l, "word", poids).ConvertAll(e => e.Id)), "habitudes : départagent à rang égal, sans passer devant un meilleur rang");
        }

        // Entrée tapée avant l'arrivée du catalogue ou des fichiers : rien ne part trop tôt, rien n'est perdu.
        static void EntreeEnAttente()
        {
            using (var p = new PanneauLanceur())
            {
                int fait = 0;
                p.Commandes.Ajouter("essai", "Zorglub", "", "\uE711", () => fait++);
                typeof(Volet).GetProperty("Ouvert").GetSetMethod(true).Invoke(p, new object[] { true });
                Champ(p, "chargement").SetValue(p, true);
                Champ(p, "preparation").SetValue(p, 1);
                Appeler(p, "PreparerHorsEcran", 780, 620);
                Func<bool> due = () => (bool)Champ(p, "entreeDue").GetValue(p);
                Func<int> tuiles = () => ((List<EntreeLanceur>)Champ(p, "apps").GetValue(p)).Count;
                var noms = new List<EntreeLanceur> { new EntreeLanceur("essai:a", "Alpha"), new EntreeLanceur("essai:b", "Bêta") };

                Frapper(p, "zorglub"); EnvoyerTouche(p, 13);
                Verifier(due() && fait == 0, "Entrée avant le catalogue : mise en attente");
                Frapper(p, "x");
                Verifier(!due(), "Entrée en attente : annulée par la frappe suivante");
                EnvoyerTouche(p, 8); EnvoyerTouche(p, 13);
                Arriver(p, noms, true);
                Verifier(fait == 1 && !due(), "noms du catalogue arrivés : Entrée exécute le premier résultat, une fois");

                typeof(Volet).GetProperty("Ouvert").GetSetMethod(true).Invoke(p, new object[] { true });
                Appeler(p, "Saisir", "");
                Egal(0, tuiles(), "accueil : attend les icônes de la première page");
                Arriver(p, noms, false);
                Egal(2, tuiles(), "accueil : montré à l'arrivée des icônes, même si les noms n'ont pas changé");

                int demandes = 0;
                Verifier(Applications.Insister(() => ++demandes < 2 ? null : "icône", 1) == "icône" && demandes == 2, "icône refusée une fois par Windows : redemandée, puis gardée");
                demandes = 0;
                Verifier(Applications.Insister<string>(() => { demandes++; return null; }, 1) == null && demandes == 3, "icône introuvable : trois demandes, pas davantage");

                // Une icône jamais vue se lit à part et arrive ensuite ; l'interface n'attend pas.
                string notepad = Path.Combine(Environment.SystemDirectory, "notepad.exe");
                Verifier(Appeler(p, "Icone", notepad, 48) == null, "icône inconnue, lanceur ouvert : l'interface ne l'attend pas");
                Verifier(Attendre(() => Appeler(p, "Icone", notepad, 48) != null, 3000), "icône lue à part : montrée dès qu'elle arrive");

                Frapper(p, "qqqq");
                Champ(p, "indexEnCours").SetValue(p, true);
                EnvoyerTouche(p, 13);
                Verifier(due(), "aucun résultat et index en cours : Entrée attend les fichiers au lieu d'ouvrir la recherche de Windows");
                Frapper(p, "q");
            }
        }

        static void Arriver(PanneauLanceur p, List<EntreeLanceur> noms, bool partielle)
        {
            var t = typeof(PanneauLanceur).GetNestedType("Prepare", System.Reflection.BindingFlags.NonPublic);
            var o = Activator.CreateInstance(t, true);
            t.GetField("Entrees").SetValue(o, noms); t.GetField("Icones").SetValue(o, new Dictionary<string, ImagePixels>()); t.GetField("Partielle").SetValue(o, partielle);
            Champ(p, "prepare").SetValue(p, o);
            Champ(p, "preparation").SetValue(p, 0);
            Appeler(p, "Appliquer");
        }

        // ---------- raccourci, menu et région ----------

        static void ReglagesDuMenu()
        {
            RaccourciDuLanceur();
            MenuDesReglages();
            OuvertureDeSession();
            BarreEtWindows();
            HeureEtSemaine();
        }

        static void RaccourciDuLanceur()
        {
            uint m, t;
            Verifier(RaccourciLanceur.Lire(RaccourciLanceur.DEFAUT, out m, out t) && m == RaccourciLanceur.ALT && t == 0x20, "raccourci par défaut : Alt+Espace");
            Verifier(RaccourciLanceur.Lire("Ctrl+Shift+Space", out m, out t) && m == (RaccourciLanceur.CTRL | RaccourciLanceur.MAJ) && t == 0x20, "raccourci écrit en anglais : lu");
            foreach (var r in new[] { "", "Espace", "Maj+A", "Alt", "Alt+A+B", "Hyper+X" }) Verifier(!RaccourciLanceur.Lire(r, out m, out t), "raccourci refusé : « " + r + " »");
            using (var a = new PanneauLanceur()) using (var b = new PanneauLanceur())
            {
                Reglages.Ecrire(RaccourciLanceur.CLE, "Ctrl+Alt+Maj+F11");
                using (var un = new RaccourciLanceur(a.Hwnd)) using (var deux = new RaccourciLanceur(b.Hwnd))
                {
                    un.Demarrer(); deux.Demarrer();
                    Verifier(un.Actif && !deux.Actif, "raccourci : pris par Windows une seule fois, le second refusé");
                    un.Activer(false);
                    Verifier(!un.Actif && Reglages.Texte(RaccourciLanceur.CLE, "x") == "", "raccourci coupé : rendu, et noté");
                    using (var relance = new RaccourciLanceur(a.Hwnd)) Egal("Ctrl+Alt+Maj+F11", relance.Choisi, "raccourci coupé : le choix personnel survit au redémarrage");
                    deux.Activer(true);
                    Verifier(deux.Actif && Reglages.Texte(RaccourciLanceur.CLE, "x") == "Ctrl+Alt+Maj+F11", "raccourci rendu : libre pour un autre, qui garde le choix de l'utilisateur");
                    un.Activer(true);
                    Verifier(!un.Actif, "raccourci pris ailleurs : la case reste décochée");
                }
                using (var trois = new RaccourciLanceur(a.Hwnd)) { trois.Demarrer(); Verifier(trois.Actif, "raccourci : rendu à l'arrêt"); }
            }
        }

        static void MenuDesReglages()
        {
            var etats = new Dictionary<string, bool>();
            Func<string, bool, MenusBarre.Interrupteur> i = (k, v) => { etats[k] = v; return new MenusBarre.Interrupteur { Lire = () => etats[k], Ecrire = x => etats[k] = x }; };
            var o = new MenusBarre.Options { Notifications = i("n", true), Copie = i("c", false), Raccourci = i("r", true), Demarrage = i("d", false), Touches = "Alt+Espace" };
            var menu = MenusBarre.Systeme(() => { }, () => true, x => { }, () => true, x => { }, () => { }, () => { }, o).Find(e => e.Libelle == "Design").SousMenu;
            var cases = menu.FindAll(e => e.ACocher);
            Egal("Île active,Widgets du bureau,Notifications dans l’île,Texte copié dans l’île,Ouvrir le lanceur avec Alt+Espace,Lancer à l’ouverture de session", string.Join(",", cases.ConvertAll(e => e.Libelle)), "menu Design : ses cases, dans l'ordre");
            Egal("True,True,True,False,True,False", string.Join(",", cases.ConvertAll(e => e.Coche)), "menu Design : chaque case dit l'état réel");
            Egal("Modifier les widgets…", menu[2].Libelle, "menu Design : « Modifier les widgets… » en troisième");
            for (int k = 2; k < 6; k++) cases[k].Action();
            Verifier(!etats["n"] && etats["c"] && !etats["r"] && etats["d"], "menu Design : chaque case change son propre réglage");
            Verifier(menu[menu.Count - 1].Libelle == "Quitter Design" && menu[menu.Count - 2].Trait, "menu Design : quitter en dernier, à part");
        }

        static void OuvertureDeSession()
        {
            string racine = @"Software\DesignEssais\Session" + Guid.NewGuid().ToString("N").Substring(0, 8), run = racine + @"\Run", accord = racine + @"\Accord";
            try
            {
                var d = new Demarrage(run, accord, @"C:\Outils\Design.exe");
                Verifier(!d.Actif, "ouverture de session : non, tant que rien n'est inscrit");
                d.Activer(true);
                using (var k = Registry.CurrentUser.OpenSubKey(run)) Egal("\"C:\\Outils\\Design.exe\"", k.GetValue("Design") as string, "ouverture de session : chemin inscrit entre guillemets");
                Verifier(d.Actif, "ouverture de session : oui, une fois inscrit");
                Verifier(!new Demarrage(run, accord, @"D:\Autre\Design.exe").Actif, "ouverture de session : une copie rangée ailleurs n'est pas celle-ci");
                using (var k = Registry.CurrentUser.CreateSubKey(accord)) k.SetValue("Design", new byte[] { 3, 0, 0, 0 }, RegistryValueKind.Binary);
                Verifier(!d.Actif, "ouverture de session : coupée dans les Paramètres de Windows, la case le dit");
                d.Activer(true);
                Verifier(d.Actif, "ouverture de session : recochée ici, le refus de Windows est levé");
                d.Activer(false);
                using (var k = Registry.CurrentUser.OpenSubKey(run)) Verifier(k.GetValue("Design") == null && !d.Actif, "ouverture de session : décochée, plus rien d'inscrit");
            }
            finally { Registry.CurrentUser.DeleteSubKeyTree(racine, false); }
        }

        // Les messages de Windows que la barre transmet : raccourci frappé, réglages régionaux changés.
        static void BarreEtWindows()
        {
            using (var zone = new ZoneNotification(ImagePixels.DepuisIcone))
            using (var barre = new BarreDuHaut(new ApplicationActive(), zone))
            {
                int appels = 0, regions = 0;
                barre.RaccourciAppele = () => appels++; barre.RegionChangee = () => regions++;
                Appeler(barre, "Message", RaccourciLanceur.WM_HOTKEY, new IntPtr(1), IntPtr.Zero, false);
                Egal(1, appels, "raccourci frappé : la barre appelle le lanceur");
                IntPtr intl = Marshal.StringToHGlobalUni("intl"), autre = Marshal.StringToHGlobalUni("Policy");
                try
                {
                    Appeler(barre, "Message", Win32.WM_SETTINGCHANGE, IntPtr.Zero, autre, false);
                    Egal(0, regions, "autre réglage de Windows : la région n'est pas relue");
                    Appeler(barre, "Message", Win32.WM_SETTINGCHANGE, IntPtr.Zero, intl, false);
                    Egal(1, regions, "réglages régionaux changés : heure et semaine relues");
                }
                finally { Marshal.FreeHGlobal(intl); Marshal.FreeHGlobal(autre); Langue.Forcer("fr"); }
            }
        }

        static void HeureEtSemaine()
        {
            Verifier(Langue.SurDouze("h:mm tt") && !Langue.SurDouze("HH:mm") && !Langue.SurDouze("HH 'h' mm") && !Langue.SurDouze(null), "motif de Windows : douze heures reconnues, texte entre apostrophes ignoré");
            var soir = new DateTime(2026, 12, 13, 14, 5, 0); var minuit = new DateTime(2026, 12, 13, 0, 5, 0);
            try
            {
                Langue.Region(true, DayOfWeek.Sunday);
                Egal("2:05 PM", Langue.HeureMinute(soir), "douze heures : après-midi");
                Egal("12:05 AM", Langue.HeureMinute(minuit), "douze heures : minuit");
                Egal("2:05", Langue.HeureSeule(soir), "douze heures : grands chiffres sans PM");
                Egal("12 AM,12 PM,1 PM", Langue.Heure(0) + "," + Langue.Heure(12) + "," + Langue.Heure(13), "douze heures : heures rondes");
                Verifier(BarreDuHaut.TexteHeure(soir).EndsWith("2:05 PM"), "douze heures : la barre suit");
                // Décembre 2026 commence un mardi.
                Egal("0,0,1,2,3,4,5", string.Join(",", Calendrier.Grille(soir, Langue.PremierJour)[0]), "semaine du dimanche : le mardi en troisième colonne");
            }
            finally { Langue.Region(false, DayOfWeek.Monday); }
            Egal("14:05", Langue.HeureMinute(soir), "vingt-quatre heures");
            Egal("0,1,2,3,4,5,6", string.Join(",", Calendrier.Grille(soir)[0]), "semaine du lundi : le mardi en deuxième colonne");
        }
    }
}
