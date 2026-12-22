using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using Accessibility;
using Design.Interface;
using Design.Lanceur;
using Design.Natif;

namespace Design.Essais
{
    // Ce qu'un lecteur d'écran obtient de Design, les fonds sans transparence, et les programmes et bibliothèques de
    // Windows pris à leur place.
    public static partial class Lanceur
    {
        static void Accessibilite()
        {
            LectureDuMenu();
            FondsPleins();
            ProgrammesDeWindows();
            EnregistrementEnFond();
            EpinglesConnues();
            RestesDEnregistrement();
            LectureDuLanceur();
            OrdreDeLecture();
        }

        [DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(IntPtr h, int objet, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object o);

        // Une autre fenêtre qui prend la main fermerait le menu au milieu de la lecture.
        // Reste ouvert quand un autre programme passe devant pendant l'essai.
        sealed class MenuTenu : Menu { protected override void Desactivee() { } }

        static void LectureDuMenu()
        {
            int choisis = 0;
            using (var menu = new MenuTenu())
            {
                menu.Ouvrir(new List<ElementMenu>
                {
                    ElementMenu.Ligne("Alpha", "Ctrl+N", "\uE710", delegate { choisis++; }), ElementMenu.Separation(),
                    ElementMenu.Case("Bêta", true, delegate { }), ElementMenu.Case("Gamma", false, delegate { })
                }, -3000, 200, 200, null);   // hors de l'écran : la vraie souris ne change pas la ligne visée
                var iid = new Guid("618736E0-3C3D-11CF-810C-00AA00389B71");
                object o;
                Egal(0, AccessibleObjectFromWindow(menu.Hwnd, -4, ref iid, out o), "lecteur d'écran : le menu répond");
                var a = (IAccessible)o;
                Egal("Menu", a.get_accName(0), "lecteur d'écran : le menu a un nom");
                Egal(SurfaceLue.MENU, (int)a.get_accRole(0), "lecteur d'écran : rôle de menu");
                Egal(3, a.accChildCount, "lecteur d'écran : trois lignes, sans le trait");
                Verifier(a.get_accName(1).StartsWith("Alpha", StringComparison.Ordinal), "lecteur d'écran : première ligne nommée par son texte, sans le code de l'icône (" + a.get_accName(1) + ")");
                Egal("Gamma", a.get_accName(3), "lecteur d'écran : troisième ligne");
                Verifier(((int)a.get_accState(2) & SurfaceLue.COCHE) != 0 && ((int)a.get_accState(3) & SurfaceLue.COCHE) == 0, "lecteur d'écran : la coche est annoncée");
                Verifier(a.accFocus == null, "lecteur d'écran : rien de visé avant le clavier");
                Win32.PostMessage(menu.Hwnd, Win32.WM_KEYDOWN, new IntPtr(0x28), IntPtr.Zero);
                Verifier(Attendre(() => Equals(a.accFocus, 1)), "lecteur d'écran : la flèche bas vise la première ligne (" + a.accFocus + ")");
                int x, y, l, h;
                a.accLocation(out x, out y, out l, out h, 1);
                Egal(1, (int)a.accHitTest(x + l / 2, y + h / 2), "lecteur d'écran : le point au milieu de la ligne rend la ligne");
                bool refuse = false;
                try { a.get_accName(9); } catch (ArgumentException) { refuse = true; } catch (COMException) { refuse = true; }
                Verifier(refuse, "lecteur d'écran : numéro inconnu refusé");
                // Chaque image d'une animation redessine : la ligne visée ne s'annonce que si elle change.
                int annonces = 0;
                RappelAnnonce noter = (crochet, evenement, h1, objet, enfant, fil, temps) => { if (h1 == menu.Hwnd) annonces++; };
                IntPtr ecoute = SetWinEventHook(0x8005, 0x8005, IntPtr.Zero, noter, Process.GetCurrentProcess().Id, 0, 0);
                try
                {
                    for (int i = 0; i < 5; i++) menu.Redessiner();
                    Win32.PostMessage(menu.Hwnd, Win32.WM_KEYDOWN, new IntPtr(0x28), IntPtr.Zero);
                    Verifier(Attendre(() => annonces > 0), "lecteur d'écran : la ligne suivante est annoncée");
                    Attendre(() => annonces > 1, 200);
                    Egal(1, annonces, "lecteur d'écran : une annonce par changement, aucune pour cinq dessins identiques");
                }
                finally { UnhookWinEvent(ecoute); }
                GC.KeepAlive(noter);
                // Un lecteur à l'écoute ne doit pas ralentir les animations.
                var chrono = Stopwatch.StartNew();
                for (int i = 0; i < 50; i++) menu.Redessiner();
                Verifier(chrono.ElapsedMilliseconds < 1000, "lecteur d'écran : cinquante dessins du menu en " + chrono.ElapsedMilliseconds + " ms");
                a.accDoDefaultAction(1);
                Verifier(Attendre(() => choisis == 1), "lecteur d'écran : appuyer choisit la ligne, une fois (" + choisis + ")");
            }
        }

        static void FondsPleins()
        {
            Verifier(Transparence.Refusee(0, 0) && Transparence.Refusee(1, 1) && !Transparence.Refusee(1, 0) && !Transparence.Refusee(null, 0x7E), "transparence : refusée par Windows ou par le contraste élevé");
            bool avant = Theme.Verre.A == 1f;
            Theme.AppliquerPlein(true);
            try
            {
                foreach (var c in new[] { Theme.Verre, Theme.MenuFond, Theme.DockFond, Theme.BulleFond, Theme.LanceurFond, Theme.WidgetFondHaut, Theme.WidgetFondBas })
                    Egal(1f, c.A, "sans transparence : fond plein");
                Verifier(!Theme.AppliquerPlein(true), "sans transparence : rien à repeindre la seconde fois");
            }
            finally { Theme.AppliquerPlein(avant); }
        }

        static void EnregistrementEnFond()
        {
            string dossier = Path.Combine(Journal.Dossier, "fond"), f = Path.Combine(dossier, "a.txt");
            Directory.CreateDirectory(dossier);
            File.WriteAllText(f, "ancien");
            var echecs = new List<string>();
            Action<Exception> echec = e => { lock (echecs) echecs.Add(e.Message); };
            // Fichier tenu par un autre programme : la demande rend la main aussitôt, et le dernier état passe ensuite.
            var chrono = Stopwatch.StartNew();
            using (File.Open(f, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                for (int i = 0; i <= 20; i++) Sauvegarde.EnFond(f, new List<string> { "état " + i }, echec);
                long ms = chrono.ElapsedMilliseconds;
                Verifier(ms < 60, "enregistrement : la demande n'attend pas le disque (" + ms + " ms)");
                Verifier(!Sauvegarde.Vider(20), "enregistrement : l'attente bornée dit que tout n'est pas écrit");
            }
            Verifier(Sauvegarde.Vider(5000), "enregistrement : tout est écrit avant de quitter");
            Egal("état 20", File.ReadAllText(f).Trim(), "enregistrement : le dernier état reste");
            Egal(0, echecs.Count, "enregistrement : aucun refus");
            Sauvegarde.EnFond(Path.Combine(dossier, "absent", "b.txt"), new List<string> { "x" }, echec);
            Verifier(Sauvegarde.Vider(5000) && echecs.Count == 1, "enregistrement refusé : signalé une fois (" + echecs.Count + ")");

            // Réglage refusé : on relit celui qui est gardé.
            Reglages.Ecrire("essai.fond", "un");
            Verifier(Sauvegarde.Vider(5000), "réglage : écrit");
            string chemin = Path.Combine(Journal.Dossier, "reglages.txt");
            int refus = 0;
            Action<string, string> suivi = (t, d) => refus++;
            Journal.Echec += suivi;
            try
            {
                using (File.Open(chemin, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    Reglages.Ecrire("essai.fond", "deux");
                    Egal("deux", Reglages.Texte("essai.fond", ""), "réglage : appliqué aussitôt");
                    Verifier(Sauvegarde.Vider(5000), "réglage tenu : la tentative s'achève");
                }
                Verifier(refus == 1 && Reglages.Texte("essai.fond", "") == "un", "réglage refusé : signalé, et l'ancien revient (" + refus + ", " + Reglages.Texte("essai.fond", "") + ")");
            }
            finally { Journal.Echec -= suivi; }
        }

        delegate void RappelAnnonce(IntPtr crochet, int evenement, IntPtr h, int objet, int enfant, int fil, int temps);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(int debut, int fin, IntPtr module, RappelAnnonce rappel, int processus, int fil, int options);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr crochet);

        // Peints dans n'importe quel ordre, lus ligne par ligne et de gauche à droite.
        static void OrdreDeLecture()
        {
            var textes = new List<KeyValuePair<RectF, string>>
            {
                new KeyValuePair<RectF, string>(new RectF(100, 1, 150, 21), "droite"), new KeyValuePair<RectF, string>(new RectF(0, 40, 50, 60), "bas"),
                new KeyValuePair<RectF, string>(new RectF(0, 0, 50, 20), "gauche"), new KeyValuePair<RectF, string>(new RectF(0, 200, 50, 220), "dehors")
            };
            var lire = typeof(Surface).GetMethod("TextesDans", BindingFlags.NonPublic | BindingFlags.Static);
            Egal("gauche, droite, bas", (string)lire.Invoke(null, new object[] { new RectF(0, 0, 200, 100), textes }), "lecteur d'écran : textes lus dans l'ordre de lecture");
        }

        // La grille est dessinée par un second pinceau : ses noms doivent remonter jusqu'au lecteur, à leur place.
        static void LectureDuLanceur()
        {
            var present = typeof(Surface).GetField("lecteurPresent", BindingFlags.NonPublic | BindingFlags.Static);
            bool avant = (bool)present.GetValue(null);
            try
            {
                present.SetValue(null, true);
                using (var p = new PanneauLanceur())
                {
                    Champ(p, "accueil").SetValue(p, new List<EntreeLanceur> { new EntreeLanceur("essai:a", "Alpha"), new EntreeLanceur("essai:b", "Bêta") });
                    Appeler(p, "Saisir", "");
                    Appeler(p, "PreparerHorsEcran", 780, 620);
                    typeof(Surface).GetProperty("Visible").GetSetMethod(true).Invoke(p, new object[] { true });
                    p.Redessiner();
                    Egal("Alpha,Bêta", string.Join(",", p.ElementsLus().ConvertAll(e => e.Nom)), "lecteur d'écran : tuiles du lanceur nommées");
                    typeof(Surface).GetProperty("Visible").GetSetMethod(true).Invoke(p, new object[] { false });
                }
            }
            finally { present.SetValue(null, avant); }
        }

        static void RestesDEnregistrement()
        {
            string d = Path.Combine(Path.GetTempPath(), "design_restes_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(d);
            try
            {
                foreach (var n in new[] { "a.txt", "a.txt.k3x9q2mz.tmp", "a.txt~RF19c15d5.TMP", "perdu.txt.k3x9q2mz.tmp", "note.tmp", "vide.txt.k3x9q2mz.tmp" })
                    File.WriteAllText(Path.Combine(d, n), "x");
                File.WriteAllText(Path.Combine(d, "vide.txt"), "");
                Sauvegarde.Balayer(d);
                var l = new List<string>(Directory.GetFiles(d)).ConvertAll(f => Path.GetFileName(f));
                l.Sort(StringComparer.Ordinal);
                Egal("a.txt,note.tmp,perdu.txt.k3x9q2mz.tmp,vide.txt,vide.txt.k3x9q2mz.tmp", string.Join(",", l), "restes d'enregistrement : retirés, sauf la seule copie et les fichiers d'autrui");
                Sauvegarde.Balayer(Path.Combine(d, "absent"));
                string voulu = null;
                Sauvegarde.Lignes(Path.Combine(d, "b.txt"), Nommer(d, n => voulu = n));
                File.WriteAllText(voulu, "x");
                Sauvegarde.Balayer(d);
                Verifier(!File.Exists(voulu), "restes d'enregistrement : le nom que Design donne est reconnu (" + Path.GetFileName(voulu) + ")");
            }
            finally { Directory.Delete(d, true); }
        }

        // Note le fichier provisoire pendant que l'enregistrement le remplit.
        static IEnumerable<string> Nommer(string dossier, Action<string> noter)
        {
            noter(Directory.GetFiles(dossier, "b.txt*")[0]);
            yield return "x";
        }

        static void EpinglesConnues()
        {
            var demandes = new List<string>();
            Func<string, string> cible = id => { demandes.Add(id); return id == "sans" ? null : id + ".exe"; };
            var a = Design.Dock.ContenuDock.Epingles(new List<string> { "g", "|", "x", "sans" }, new List<Design.Dock.ElementDock>(), cible);
            Egal("g,x,sans", string.Join(",", demandes), "épingles : chaque cible demandée au départ");
            demandes.Clear();
            var b = Design.Dock.ContenuDock.Epingles(new List<string> { "|", "x", "g", "sans", "neuve" }, a, cible);
            Egal("neuve", string.Join(",", demandes), "épingles déplacées : seule la neuve est demandée, même quand une ancienne n'a pas de cible");
            Egal("x.exe,g.exe,,neuve.exe", string.Join(",", b.ConvertAll(e => e.Cible)), "épingles déplacées : cibles gardées, dans le nouvel ordre");
            Verifier(b.TrueForAll(e => e.Section == Design.Dock.ContenuDock.PRINCIPALE && e.Epingle), "épingles déplacées : section suivie");
        }

        static void ProgrammesDeWindows()
        {
            foreach (var n in new[] { "notepad.exe", "explorer.exe", "Taskmgr.exe" })
            {
                string c = Lancement.Complet(n);
                Verifier(Path.IsPathRooted(c) && File.Exists(c), "programme de Windows lancé par son chemin complet : " + c);
            }
            foreach (var n in new[] { "ms-settings:display", @"C:\a\b.exe", "inconnu-de-windows.exe", "document.txt" }) Egal(n, Lancement.Complet(n), "laissé tel quel : " + n);

            // Une fausse bibliothèque à côté du programme ne doit pas être chargée à la place de celle de Windows.
            var regle = (DefaultDllImportSearchPathsAttribute)Attribute.GetCustomAttribute(typeof(Programme).Assembly, typeof(DefaultDllImportSearchPathsAttribute));
            Verifier(regle != null && regle.Paths == DllImportSearchPath.System32, "bibliothèques de Windows cherchées dans System32 seulement");
        }
    }
}
