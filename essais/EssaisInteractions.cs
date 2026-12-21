using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Design.Interface;
using Design.Lanceur;
using Design.Natif;
using Design.Widgets;

namespace Design.Essais
{
    public static partial class Lanceur
    {
        sealed class CibleMobile : Surface
        {
            public int Choix;
            public string Id = "A";
            public CibleMobile() : base("Design.Essai.Cible", false, false) { }
            protected override void Dessiner(Pinceau p)
            {
                DeclarerZone("case", new RectF(0, 0, 40, 40), delegate { Choix++; }, null, Id);
            }
        }

        static void EnvoyerTouche(Surface s, int vk)
        {
            Win32.SendMessage(s.Hwnd, Win32.WM_KEYDOWN, new IntPtr(vk), IntPtr.Zero);
        }

        static void Frapper(Surface s, string texte)
        {
            foreach (char c in texte) Win32.SendMessage(s.Hwnd, 0x0102, new IntPtr(c), IntPtr.Zero);
        }

        static void Interactions()
        {
            foreach (var caractere in new[] { "a", "e\u0301", "\U0001F680", "\U0001F469\u200D\U0001F4BB", "\U0001F44D\U0001F3FD", "\U0001F1EB\U0001F1F7" })
            {
                Egal("A", Texte.SansDernier("A" + caractere), "effacement entier " + caractere);
                Egal(caractere, Texte.Initiale(caractere + "B"), "initiale entière " + caractere);
                for (int n = 1; n < caractere.Length; n++)
                {
                    var debut = new string('a', 59 - n);
                    Egal(debut + "…", PressePapiers.Resumer(debut + caractere + " fin"), "aperçu sans couper " + caractere + " à " + n);
                }
            }
            var frappe = new Saisie();
            Egal(null, frappe.Recevoir('\uD83D'), "demi-caractère en attente");
            Egal("\U0001F680", frappe.Recevoir('\uDE80'), "paire réunie");
            Egal(null, frappe.Recevoir('\uDE80'), "seconde moitié isolée");
            frappe.Recevoir('\uD83D'); frappe.Reinitialiser();
            Egal(null, frappe.Recevoir('\uDE80'), "pas de paire entre ouvertures");
            Egal("a", frappe.Recevoir('a'), "saisie rétablie");
            Egal("", Pinceau.Tronquer("texte", Theme.Menu, 1), "aucun débordement même sans place pour les points");
            string longNom = "A\U0001F680e\u0301BCD";
            string fin = "…\U0001F680e\u0301";
            Egal(fin, Pinceau.Tronquer("Début très long" + fin.Substring(1), Theme.Menu, Pinceau.Largeur(fin, Theme.Menu), true), "fin de la saisie au curseur");
            for (int l = 2; l <= 80; l++)
            {
                string t = Pinceau.Tronquer(longNom, Theme.Menu, l);
                Verifier(Pinceau.Largeur(t, Theme.Menu) <= l && !t.EndsWith("e…", StringComparison.Ordinal)
                    && t.Normalize() != null, "texte entier dans " + l + " pixels");
            }

            using (var s = new CibleMobile())
            {
                s.Placer(-32000, -32000, 40, 40);
                Action<int> clic = msg => Win32.SendMessage(s.Hwnd, msg, IntPtr.Zero, new IntPtr(0x000A000A));
                clic(Win32.WM_LBUTTONUP);
                Egal(0, s.Choix, "aucun clic sans appui");
                clic(Win32.WM_LBUTTONDOWN); s.Id = "B"; s.Redessiner(); clic(Win32.WM_LBUTTONUP);
                Egal(0, s.Choix, "autre cible à la même place");
                clic(Win32.WM_LBUTTONDOWN); s.Redessiner(); clic(Win32.WM_LBUTTONUP);
                Egal(1, s.Choix, "cible inchangée malgré le dessin");
                clic(Win32.WM_LBUTTONDOWN); clic(Win32.WM_CAPTURECHANGED); clic(Win32.WM_LBUTTONUP);
                Egal(1, s.Choix, "capture perdue");
            }

            foreach (int hauteur in new[] { 102, 126 })
            {
                var boite = new RectF(4, 10, 180, 10 + hauteur);
                var c = MeteoDuJour.ZoneCourbe(boite);
                var heure = MeteoDuJour.ZoneHeure(boite, 50);
                Verifier(heure.H > c.B + 17 && heure.B <= boite.B, "heure au-dessous du minimum " + hauteur);
                Verifier(c.H - 18 >= 30 && c.B + 17 <= 10 + hauteur - 16 && c.B - c.H >= 30,
                    "températures hors de la courbe, des pictogrammes et des heures " + hauteur);
            }
            var tous = Catalogue.Tous(null);
            var familles = Catalogue.ParFamille(tous);
            int total = 0;
            foreach (var famille in familles)
            {
                var parNom = GalerieWidgets.Filtrer(familles, famille.Key);
                Verifier(parNom.Exists(f => f.Key == famille.Key && f.Value.Count == famille.Value.Count), "famille entière " + famille.Key);
                foreach (var w in famille.Value)
                {
                    var trouve = GalerieWidgets.Filtrer(familles, w.Nom);
                    Verifier(trouve.Exists(f => f.Value.Contains(w)), "widget trouvable " + w.Cle);
                    foreach (var format in w.Formats)
                    {
                        float largeur = Grille.Largeur(format);
                        var tuile = new GalerieWidgets.Tuile { Widget = w, Format = format, Apercu = new RectF(30, 0, 30 + largeur, 152) };
                        var boutons = GalerieWidgets.Tailles(tuile);
                        float finBouton = 30;
                        bool tient = boutons.Count == (w.Formats.Length > 1 ? w.Formats.Length : 0);
                        foreach (var z in boutons)
                        {
                            tient &= z.G >= finBouton && z.D - z.G >= 30 && z.D <= 30 + largeur + .01f;
                            finBouton = z.D;
                        }
                        Verifier(tient, "tailles sans chevauchement " + w.Cle + " " + format);
                    }
                    total++;
                }
            }
            Egal(tous.Count, total, "tout le catalogue éprouvé");
            Egal(0, GalerieWidgets.Filtrer(familles, "zzzzzz").Count, "filtre sans réponse");
            using (var g = new GalerieWidgets())
            {
                string ajoute = null, retire = null;
                g.Familles = () => familles;
                g.SurLeBureau = w => w.Cle == ajoute;
                g.FormatDe = w => w.Formats[0];
                g.Ajouter = w => ajoute = w.Cle;
                g.Retirer = w => retire = w.Cle;
                Appeler(g, "PreparerHorsEcran", 780, 490);
                EnvoyerTouche(g, 36); EnvoyerTouche(g, 40); EnvoyerTouche(g, 13);
                Verifier(ajoute != null && ajoute != familles[0].Value[0].Cle, "descente sur la rangée suivante");
                EnvoyerTouche(g, 38); EnvoyerTouche(g, 13);
                Egal(familles[0].Value[0].Cle, ajoute, "remontée vers la première carte");
                Frapper(g, "meTeo"); EnvoyerTouche(g, 13);
                Egal("meteo", ajoute, "ajout au clavier sans accent");
                EnvoyerTouche(g, 46);
                Egal("meteo", retire, "retrait ciblé");
                EnvoyerTouche(g, 27); EnvoyerTouche(g, 35);
                EnvoyerTouche(g, 13);
                var derniere = familles[familles.Count - 1].Value;
                Egal(derniere[derniere.Count - 1].Cle, ajoute, "fin sur la dernière carte du catalogue");
                Verifier((float)Champ(g, "defile").GetValue(g) > 0, "la galerie suit le choix");
            }
            using (var dock = new global::Design.Dock.DockFlottant())
            {
                var cadence = new Cadence(dock.Hwnd, 0x8002);
                Champ(dock, "cadence").SetValue(dock, cadence);
                Appeler(dock, "Animer");
                Verifier(cadence.Active, "cadence demandée");
                dock.Escamoter();
                Verifier(!cadence.Active, "cadence suspendue en plein écran");
                Appeler(dock, "Animer");
                Verifier(!cadence.Active, "un avis ne réveille pas le dock masqué");
            }
            // À l'arrêt, la zone de travail change et le dock se replace alors que sa cadence est déjà
            // libérée.
            using (var dock = new global::Design.Dock.DockFlottant())
            {
                var cadence = new Cadence(dock.Hwnd, 0x8002);
                Champ(dock, "cadence").SetValue(dock, cadence);
                dock.Arreter();
                try { Appeler(dock, "Animer"); Verifier(!cadence.Active, "cadence libérée restée arrêtée"); }
                catch (TargetInvocationException e) { Verifier(false, "avis après l'arrêt du dock : " + e.InnerException.GetType().Name); }
            }
            ParcoursLanceur();
        }

        // Messages et zones cliquables de vraies fenêtres, posées hors de l'écran.
        const BindingFlags Prive = BindingFlags.NonPublic | BindingFlags.Instance;
        static FieldInfo Champ(object o, string nom) { return o.GetType().GetField(nom, Prive); }
        static object Appeler(object o, string nom, params object[] args) { return o.GetType().GetMethod(nom, Prive).Invoke(o, args); }

        static void ParcoursLanceur()
        {
            var a = new EntreeLanceur("a", "A") { Dossier = "Images" };
            var b = new EntreeLanceur("a", "A") { Dossier = "Outils" };
            Verifier(!PanneauLanceur.MemeCatalogue(new List<EntreeLanceur> { a }, new List<EntreeLanceur> { b }), "application déplacée");
            using (var p = new PanneauLanceur())
            {
                var l = new List<EntreeLanceur>();
                for (int i = 0; i < 85; i++) l.Add(new EntreeLanceur("tuile" + i, "Objet " + i));
                l[84].Membres = new List<EntreeLanceur> { a, b };
                Champ(p, "accueil").SetValue(p, l);
                Appeler(p, "Saisir", "");
                Appeler(p, "PreparerHorsEcran", 780, 620);
                EnvoyerTouche(p, 35);
                Func<int> choix = () => (int)Champ(p, "selection").GetValue(p);
                Egal(84, choix(), "fin de grille incomplète");
                var zone = (RectF?)Appeler(p, "RectDeZone", "a:tuile84");
                Verifier(zone.HasValue && zone.Value.H >= 60 && zone.Value.B <= 602, "dernière tuile visible et cliquable");
                if (choix() == 84) EnvoyerTouche(p, 13);
                Verifier(Champ(p, "dossier").GetValue(p) == l[84], "Entrée sur un dossier");
                EnvoyerTouche(p, 27);
                Egal(84, choix(), "retour au même dossier");
                EnvoyerTouche(p, 36);
                Egal(0, choix(), "début de grille");
                Frapper(p, "\U0001F680");
                Egal("\U0001F680", (string)Champ(p, "recherche").GetValue(p), "WM_CHAR en deux messages");
                EnvoyerTouche(p, 8);
                Egal("", (string)Champ(p, "recherche").GetValue(p), "retour arrière sur une paire");
                Frapper(p, "e"); EnvoyerTouche(p, 35);
                var docs = new List<Document>();
                for (int i = 0; i < 5; i++) docs.Add(new Document { Nom = "Essai " + i, Chemin = @"C:\Essai" + i + ".txt" });
                Champ(p, "fichiers").SetValue(p, docs);
                Appeler(p, "Recalculer"); p.Redessiner();
                Egal("w:e", (string)Appeler(p, "Identite", choix()), "retour tardif : la recherche Windows reste choisie");
                Verifier(Appeler(p, "RectDeZone", "w:e") != null, "la dernière ligne a une cible");
                EnvoyerTouche(p, 0x26);
                docs.Clear(); Appeler(p, "Recalculer"); p.Redessiner();
                Egal(-1, choix(), "fichier disparu : aucun remplaçant activé");
            }
        }

        static IEnumerable<string> Interrompre()
        {
            yield return new string('X', 8192);
            throw new IOException("écriture interrompue");
        }

        static void Enregistrements()
        {
            var d = Path.Combine(Journal.Dossier, "sauvegarde");
            Directory.CreateDirectory(d);
            string f = Path.Combine(d, "rappels.txt");
            Sauvegarde.Texte(f, "original", false, true);
            try { Sauvegarde.Lignes(f, Interrompre()); Verifier(false, "interruption non remontée"); }
            catch (IOException) { Egal("original", File.ReadAllText(f), "interruption sans écrasement"); }
            try { Sauvegarde.Texte(f, "second", false, true); Verifier(false, "création sur original"); }
            catch (IOException) { Egal("original", File.ReadAllText(f), "création concurrente préservée"); }
            try { Sauvegarde.Texte(f, "a\uD83D", true); Verifier(false, "texte invalide accepté"); }
            catch (IOException) { Egal("original", File.ReadAllText(f), "caractère incomplet sans perte"); }
            using (File.Open(f, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                try { Sauvegarde.Texte(f, "échec", false); Verifier(false, "refus de remplacement ignoré"); }
                catch (IOException) { Egal("original", File.ReadAllText(f), "refus sans perte"); }
            }
            Egal(1, Directory.GetFiles(d).Length, "aucun brouillon résiduel");
            var w = new Rappels(d);
            Sauvegarde.Lignes(f, new[] { "[ ] Départ", "[ ] Retour" }, true);
            w.Relire(DateTime.Now);
            File.WriteAllLines(f, new[] { "[ ] Arrivée", "[ ] Retour" });
            w.Cocher(0, "[ ] Départ");
            Egal("[ ] Arrivée", File.ReadAllLines(f)[0], "un autre rappel occupe la ligne");
            w.Cocher(0, "[ ] Arrivée");
            Egal("[x] Arrivée", File.ReadAllLines(f)[0], "le bon rappel est coché");
            Egal("[ ] Retour", File.ReadAllLines(f)[1], "la ligne voisine est intacte");
            var octets = File.ReadAllBytes(f);
            Verifier(octets.Length > 3 && octets[0] == 239 && octets[1] == 187 && octets[2] == 191, "signature UTF-8 préservée");
            // Un autre programme tient le fichier quelques millisecondes : le remplacement réessaie et
            // aboutit.
            var tenu = File.Open(f, FileMode.Open, FileAccess.Read, FileShare.Read);
            var fil = new System.Threading.Thread(delegate() { System.Threading.Thread.Sleep(40); tenu.Dispose(); });
            fil.Start();
            try { Sauvegarde.Texte(f, "repris", false); }
            catch (IOException e) { Verifier(false, "détenteur passager : " + e.Message); }
            fil.Join();
            Egal("repris", File.ReadAllText(f), "remplacement repris après un détenteur passager");
            // 1175 vient d'un vrai logiciel qui tenait le fichier, difficile à reproduire autrement. Un refus
            // durable ne doit pas faire attendre.
            foreach (int c in new[] { 2, 32, 33, 1175, 1176, 1177 })
                Verifier(Sauvegarde.Passager(new IOException("", unchecked((int)0x80070000) | c)), "refus passager repris : " + c);
            foreach (int c in new[] { 3, 5, 80, 112, 183 })
                Verifier(!Sauvegarde.Passager(new IOException("", unchecked((int)0x80070000) | c)), "refus durable rendu aussitôt : " + c);
            // L'ancien fichier disparaît et sa place est prise : le contenu est gardé, et son nom donné.
            var d2 = Path.Combine(Journal.Dossier, "sauvegarde_inachevee");
            Directory.CreateDirectory(d2);
            string g = Path.Combine(d2, "epingles.txt");
            File.WriteAllText(g, "ancien");
            try { Sauvegarde.Lignes(g, Supplanter(g)); Verifier(false, "publication impossible non remontée"); }
            catch (IOException e) { Verifier(e.Message.Contains("contenu gardé dans " + d2), "brouillon nommé : " + e.Message); }
            var restes = Directory.GetFiles(d2);
            Verifier(restes.Length == 1 && File.ReadAllText(restes[0]) == "seule copie\r\n", "seule copie gardée");
        }

        static IEnumerable<string> Supplanter(string chemin)
        {
            File.Delete(chemin);
            Directory.CreateDirectory(chemin);
            yield return "seule copie";
        }
    }
}
