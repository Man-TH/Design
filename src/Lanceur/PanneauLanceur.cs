using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Design.Interface;
using Design.Natif;

namespace Design.Lanceur
{
    // Le lanceur : toutes les applications de A à Z, avec les dossiers du menu Démarrer, et une recherche
    // dans les applications, les fenêtres ouvertes, les commandes, les pages des Paramètres et les fichiers
    // de l'utilisateur. Lire le catalogue et les icônes prend une seconde ou deux : on le fait hors du fil de
    // l'interface, au survol de « Rechercher » ou à la première ouverture, puis on le vérifie à chaque fois.
    public sealed class PanneauLanceur : Volet
    {
        const int WM_CHAR = 0x0102, VK_BACK = 0x08, VK_RETURN = 0x0D, VK_ESCAPE = 0x1B;
        const string LOUPE = "\uE721", DOCUMENT = "\uE8A5", CHEVRON = "\u203A", RETOUR = "\uE76B";
        const int MINUTERIE_INDEX = 1;
        public const int APPS_AVEC_LISTE = 7, REGLAGES_MAX = 4, FICHIERS_MAX = 5, INDEX_DEMANDES = 24, INDEX_DELAI_MS = 120;
        static readonly int MessageFichiers = Win32.RegisterWindowMessage("Design.Lanceur.Fichiers");
        static readonly int MessageCatalogue = Win32.RegisterWindowMessage("Design.Lanceur.Catalogue");
        static readonly int MessageIcones = Win32.RegisterWindowMessage("Design.Lanceur.Icones");
        static readonly int MessageFenetres = Win32.RegisterWindowMessage("Design.Lanceur.Fenetres");
        public const int ICONES_PREPAREES = 49;   // première page de la grille (7 × 7)

        // Une ligne de résultat : page des Paramètres, fichier, recherche de Windows, ou une action de
        // Commandes (Faire, avec sa rubrique et l'application dont elle montre l'icône).
        public sealed class Ligne { public string Id, Nom, Detail, Glyphe, Rubrique, Icone; public bool Fichier, Windows; public Action Faire; }

        public readonly Commandes Commandes = new Commandes();
        List<EntreeLanceur> fenetres = new List<EntreeLanceur>(), fenetresLues;   // fenêtres ouvertes, relues à chaque ouverture
        readonly Dictionary<string, string> nomsApplications = new Dictionary<string, string>();
        Habitudes habitudes;
        bool entreeDue;   // Entrée tapée avant l'arrivée des résultats : exécutée dès qu'ils sont là

        string recherche = "";
        Saisie frappe;
        bool clavier, suivreChoix;
        int retourDefilement;
        readonly object verrouIndex = new object();
        List<EntreeLanceur> catalogue = new List<EntreeLanceur>(), accueil = new List<EntreeLanceur>(), apps = new List<EntreeLanceur>();
        EntreeLanceur dossier;   // tuile dossier ouverte, ou null
        readonly List<EntreeLanceur> reglages = PagesReglages.Entrees();
        List<Ligne> liste = new List<Ligne>();
        List<Document> fichiers = new List<Document>();
        readonly Dictionary<string, ImagePixels> icones = new Dictionary<string, ImagePixels>(), iconesLues = new Dictionary<string, ImagePixels>();
        int selection, defilement, crans, generation;
        bool indexEnCours;
        float hauteurGrille, hauteurContenu;
        Resultat recu;

        sealed class Resultat { public int Generation; public List<Document> Fichiers; }
        sealed class Prepare { public List<EntreeLanceur> Entrees; public Dictionary<string, ImagePixels> Icones; public bool Partielle; }
        Prepare prepare;
        int preparation;   // 1 tant qu'une préparation tourne
        bool chargement;   // ouvert avant que le catalogue et ses icônes soient lus
        bool sansIcones;   // noms lus, icônes de la première page encore en route

        readonly Pastille repere;     // fond de l'élément choisi, dans le repère du contenu
        bool glisser;                 // choix changé aux flèches : le repère y glisse

        public PanneauLanceur() : base("Design.Lanceur") { repere = new Pastille(delegate { if (Ouvert) Redessiner(); }); }

        internal override string NomLu { get { return Langue.T("Lanceur", "Launcher"); } }
        internal override string ValeurLue { get { return recherche; } }
        protected override string CleVisee { get { return Identite(selection); } }
        protected override string NomDeZone(string cle) { return cle == "retour" ? Langue.T("Retour", "Back") : null; }

        protected override float Rayon { get { return Theme.LanceurRayon; } }
        protected override Couleur Fond { get { return Theme.LanceurFond; } }
        protected override Couleur Bord { get { return Theme.LanceurBord; } }
        protected override Couleur CouleurOmbre { get { return Theme.LanceurOmbre; } }
        protected override int OmbreDecalage { get { return Theme.LanceurOmbreDecalage; } }
        protected override int OmbreFlou { get { return Theme.LanceurOmbreFlou; } }

        public void Basculer() { if (Ouvert) Fermer(); else Ouvrir(); }

        public void Ouvrir()
        {
            var t = Stopwatch.StartNew();
            // S'ouvre tout de suite, avec le catalogue déjà prêt ou « Chargement… », et le vérifie en
            // arrière-plan.
            bool frais = Appliquer();
            chargement = catalogue.Count == 0 || sansIcones;
            dossier = null; crans = 0; fenetres = new List<EntreeLanceur>();
            if (habitudes == null) habitudes = new Habitudes(Journal.Dossier);
            Saisir("");
            defilement = 0;
            var e = Win32.EcranPrincipal();
            int x = (e.Left + e.Right - Theme.LanceurL) / 2, y = e.Bottom - Theme.LanceurBas - Theme.LanceurH;
            OuvrirVolet(x, y, Theme.LanceurL, Theme.LanceurH, delegate { generation++; entreeDue = false; Mouvement.Oublier(repere); repere.Poser(null); Win32.KillTimer(Hwnd, new IntPtr(MINUTERIE_INDEX)); });
            Journal.Info("Lanceur : ouvert, " + catalogue.Count + " applications (" + t.ElapsedMilliseconds + " ms)");
            LireFenetres();
            if (!frais) Preparer();
        }

        // Hors de l'interface : nommer les applications ouvertes peut prendre un dixième de seconde.
        void LireFenetres()
        {
            IntPtr fenetre = Hwnd;
            ThreadPool.QueueUserWorkItem(delegate
            {
                lock (nomsApplications) Volatile.Write(ref fenetresLues, Commandes.FenetresOuvertes(nomsApplications));
                Win32.PostMessage(fenetre, MessageFenetres, IntPtr.Zero, IntPtr.Zero);
            });
        }

        // Prépare le catalogue au premier survol de « Rechercher ». Ensuite, chaque ouverture s'en charge.
        public void Anticiper() { if (catalogue.Count == 0) Preparer(); }

        // Lit le catalogue sur le pool, puis les premières icônes. Chacun revient par un message : on peut
        // chercher dès que les noms sont là. Une seule préparation à la fois.
        public void Preparer()
        {
            if (Interlocked.CompareExchange(ref preparation, 1, 0) != 0) return;
            IntPtr fenetre = Hwnd;
            bool catalogueVide = catalogue.Count == 0;
            ThreadPool.QueueUserWorkItem(delegate
            {
                var p = new Prepare { Icones = new Dictionary<string, ImagePixels>() };
                try
                {
                    var t = Stopwatch.StartNew();
                    var entrees = Charger();
                    long noms = t.ElapsedMilliseconds;
                    if (catalogueVide)
                    {
                        Interlocked.Exchange(ref prepare, new Prepare { Entrees = entrees, Icones = new Dictionary<string, ImagePixels>(), Partielle = true });
                        Win32.PostMessage(fenetre, MessageCatalogue, IntPtr.Zero, IntPtr.Zero);
                    }
                    // Windows met environ 50 ms par icône, surtout à attendre : quatre fils vont trois fois plus vite.
                    Parallel.ForEach(new HashSet<string>(PremierePage(Recherche.Accueil(entrees), ICONES_PREPAREES)), new ParallelOptions { MaxDegreeOfParallelism = 4 }, id =>
                    {
                        var i = Applications.IconeApart(id, Theme.TuileIcone);
                        lock (p.Icones) p.Icones[CleIcone(id, Theme.TuileIcone)] = i;
                    });
                    p.Entrees = entrees;
                    Journal.Info("Lanceur : catalogue préparé, " + entrees.Count + " applications (" + t.ElapsedMilliseconds + " ms, hors interface ; noms en " + noms + " ms)");
                }
                catch (Exception e) { Journal.Erreur("Lanceur : catalogue illisible : " + e.Message); }
                finally
                {
                    Interlocked.Exchange(ref prepare, p);
                    Interlocked.Exchange(ref preparation, 0);
                    Win32.PostMessage(fenetre, MessageCatalogue, IntPtr.Zero, IntPtr.Zero);
                }
            });
        }

        // Applique la dernière préparation ; vrai s'il y en avait une. Si le catalogue a changé, les icônes
        // en cache partent avec lui. En cas d'échec, on garde l'ancien.
        bool Appliquer()
        {
            var p = Interlocked.Exchange(ref prepare, null);
            if (p == null) return false;
            bool arrivee = chargement && !p.Partielle;   // l'accueil attend ses icônes, la recherche non
            chargement = sansIcones = p.Partielle;
            bool change = p.Entrees != null && !MemeCatalogue(catalogue, p.Entrees);
            if (change)
            {
                catalogue = p.Entrees; icones.Clear(); accueil = Recherche.Accueil(catalogue);
                if (dossier != null) dossier = accueil.Find(e => e.Id == dossier.Id);
                int premier = accueil.FindIndex(e => e.EstDossier);
                Journal.Info("Lanceur : accueil, " + accueil.Count + " tuiles, " + accueil.FindAll(e => e.EstDossier).Count + " dossiers"
                             + (premier < 0 ? "" : " (premier : « " + accueil[premier].Nom + " », case " + premier + ")"));
            }
            foreach (var kv in p.Icones) icones[kv.Key] = kv.Value;
            if (Ouvert)
            {
                if (change) Journal.Info("Lanceur : catalogue changé, " + catalogue.Count + " applications");
                if (change || arrivee) Recalculer();
                Redessiner();
                if (entreeDue) { entreeDue = false; Touche(VK_RETURN); }
            }
            return true;
        }

        public static bool MemeCatalogue(List<EntreeLanceur> a, List<EntreeLanceur> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
            {
                if (a[i].Id != b[i].Id || a[i].Nom != b[i].Nom) return false;
                if (a[i].Dossier != b[i].Dossier || a[i].Mots != b[i].Mots) return false;
            }
            return true;
        }

        static string CleIcone(string id, int taille) { return taille + "|" + id; }

        // Applications dont l'icône est visible sur la première page, y compris les miniatures des dossiers.
        public const int MINIATURES = 4;
        public static List<string> PremierePage(List<EntreeLanceur> accueil, int tuiles)
        {
            var l = new List<string>();
            for (int i = 0; i < accueil.Count && i < tuiles; i++)
            {
                if (!accueil[i].EstDossier) { l.Add(accueil[i].Id); continue; }
                for (int j = 0; j < accueil[i].Membres.Count && j < MINIATURES; j++) l.Add(accueil[i].Membres[j].Id);
            }
            return l;
        }

        // Chaque application, avec son dossier du menu Démarrer, qui sert aussi à la trouver.
        public static List<EntreeLanceur> Charger()
        {
            var l = new List<EntreeLanceur>();
            foreach (var a in Applications.Toutes()) l.Add(new EntreeLanceur(a.Id, a.Nom, a.Dossier ?? "") { Dossier = a.Dossier });
            return Recherche.Alphabetique(l);
        }

        // Applications et réglages tout de suite. Les fichiers attendent une pause de la frappe ; ceux déjà
        // trouvés restent s'ils conviennent encore.
        void Saisir(string texte)
        {
            frappe.Reinitialiser();
            recherche = texte;
            clavier = false; suivreChoix = false; entreeDue = false; defilement = 0;
            if (texte.Length > 0) dossier = null;   // la recherche porte sur toutes les applications
            selection = texte.Length == 0 ? -1 : 0;
            generation++;
            string cle = Recherche.Cle(texte);
            fichiers = cle.Length == 0 ? new List<Document>() : fichiers.FindAll(d => Recherche.Rang(Recherche.Cle(d.Nom), cle) >= 0);
            indexEnCours = cle.Length > 0;
            Win32.KillTimer(Hwnd, new IntPtr(MINUTERIE_INDEX));
            if (indexEnCours && Hwnd != IntPtr.Zero) Win32.SetTimer(Hwnd, new IntPtr(MINUTERIE_INDEX), (uint)INDEX_DELAI_MS, IntPtr.Zero);
            Recalculer();
        }

        // Des résultats peuvent arriver après coup et décaler les lignes : le choix suit l'élément, pas sa
        // position, même entre l'appui et le relâchement de la souris.
        string Identite(int i)
        {
            if (i < 0 || i >= apps.Count + liste.Count) return null;
            if (i < apps.Count) return "a:" + apps[i].Id;
            var l = liste[i - apps.Count];
            return (l.Faire != null ? "x:" + l.Rubrique : l.Windows ? "w:" : l.Fichier ? "f:" : "p:") + l.Id;
        }

        void Recalculer()
        {
            string choix = clavier ? Identite(selection) : null;
            if (recherche.Length == 0)
            {
                apps = dossier != null ? dossier.Membres : chargement ? new List<EntreeLanceur>() : accueil;
                liste = new List<Ligne>();
            }
            else
            {
                liste = Commandes.Lignes(recherche, fenetres, t => PressePapiers.Ecrire(Hwnd, t), Commandes.Montrer);
                liste.AddRange(Resultats(Recherche.Filtrer(reglages, recherche), fichiers, recherche));
                var maintenant = DateTime.Now;
                var a = Recherche.Filtrer(catalogue, recherche, id => habitudes == null ? 0 : habitudes.Poids(id, maintenant));
                apps = liste.Count > 1 && a.Count > APPS_AVEC_LISTE ? a.GetRange(0, APPS_AVEC_LISTE) : a;
            }
            selection = !clavier && recherche.Length > 0 ? 0 : -1;
            if (choix != null)
                for (int i = 0; i < apps.Count + liste.Count; i++)
                    if (Identite(i) == choix) { selection = i; suivreChoix = true; break; }
        }

        // Quatre réglages et cinq fichiers au plus, puis la recherche de Windows.
        public static List<Ligne> Resultats(List<EntreeLanceur> reglages, List<Document> fichiers, string recherche)
        {
            var l = new List<Ligne>();
            for (int i = 0; i < reglages.Count && i < REGLAGES_MAX; i++)
                l.Add(new Ligne { Id = reglages[i].Id, Nom = reglages[i].Nom, Detail = Langue.T("Paramètres", "Settings"), Glyphe = PagesReglages.Glyphe(reglages[i].Id) });
            foreach (var d in Classer(fichiers, recherche, FICHIERS_MAX))
                l.Add(new Ligne { Id = d.Chemin, Nom = d.Nom, Detail = Dossier(d.Chemin, d.Affiche), Fichier = true });
            if (recherche.Length > 0) l.Add(new Ligne { Id = recherche, Nom = Langue.T("Rechercher « " + recherche + " » dans l’Explorateur", "Search for “" + recherche + "” in File Explorer"), Glyphe = LOUPE, Windows = true });
            return l;
        }

        public static List<Document> Classer(List<Document> fichiers, string recherche, int nombre)
        {
            string cle = Recherche.Cle(recherche);
            var l = new List<KeyValuePair<int, Document>>();
            var vus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var d in fichiers)
            {
                int r = Recherche.Rang(Recherche.Cle(d.Nom), cle);
                if (r >= 0 && vus.Add(d.Chemin)) l.Add(new KeyValuePair<int, Document>(r, d));
            }
            l.Sort((a, b) => a.Key != b.Key ? a.Key.CompareTo(b.Key) : b.Value.Quand.CompareTo(a.Value.Quand));
            var s = l.ConvertAll(k => k.Value);
            return s.Count > nombre ? s.GetRange(0, nombre) : s;
        }

        // Dossier d'un fichier, avec les noms traduits de l'Explorateur (« Images › Captures » pour
        // Pictures\Captures) quand l'index les donne.
        public static string Dossier(string chemin, string affiche)
        {
            var reel = (Path.GetDirectoryName(chemin) ?? "").Split(new[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
            var vu = string.IsNullOrEmpty(affiche) ? null : affiche.Split(new[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
            var noms = vu != null && vu.Length == reel.Length ? vu : reel;
            string profil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile).TrimEnd('\\');
            int debut = 0;
            string parent = Path.GetDirectoryName(chemin) ?? "";
            if (parent.Equals(profil, StringComparison.OrdinalIgnoreCase) || parent.StartsWith(profil + "\\", StringComparison.OrdinalIgnoreCase))
                debut = profil.Split(new[] { '\\' }, StringSplitOptions.RemoveEmptyEntries).Length;
            if (debut >= noms.Length) return debut > 0 ? Langue.T("Dossier personnel", "Home folder") : "";
            return string.Join(" " + CHEVRON + " ", noms, debut, noms.Length - debut);
        }

        void DemanderIndex()
        {
            int g = generation;
            string texte = recherche;
            IntPtr fenetre = Hwnd;
            ThreadPool.QueueUserWorkItem(delegate
            {
                var t = Stopwatch.StartNew();
                var l = IndexWindows.Chercher(texte, INDEX_DEMANDES);
                Journal.Info("Lanceur : index, " + l.Count + " fichiers (" + t.ElapsedMilliseconds + " ms)");
                lock (verrouIndex)
                {
                    if (g != Volatile.Read(ref generation)) return;
                    recu = new Resultat { Generation = g, Fichiers = l };
                }
                Win32.PostMessage(fenetre, MessageFichiers, IntPtr.Zero, IntPtr.Zero);
            });
        }

        // ---------- clavier et messages ----------

        protected override IntPtr Message(int msg, IntPtr w, IntPtr l, ref bool traite)
        {
            if (msg == WM_CHAR)
            {
                traite = true;
                string c = frappe.Recevoir((char)(long)w);
                if (c != null) { Saisir(recherche + c); Redessiner(); }
                return IntPtr.Zero;
            }
            if (msg == Win32.WM_TIMER && (long)w == MINUTERIE_INDEX)
            {
                traite = true;
                Win32.KillTimer(Hwnd, new IntPtr(MINUTERIE_INDEX));
                if (Ouvert && indexEnCours) DemanderIndex();
                return IntPtr.Zero;
            }
            if (msg == MessageCatalogue) { traite = true; Appliquer(); return IntPtr.Zero; }
            if (msg == MessageIcones) { traite = true; PrendreIcones(); return IntPtr.Zero; }
            if (msg == MessageFenetres)
            {
                traite = true;
                var lues = Interlocked.Exchange(ref fenetresLues, null);
                if (lues != null && Ouvert) { fenetres = lues; if (recherche.Length > 0) { Recalculer(); Redessiner(); } }
                return IntPtr.Zero;
            }
            if (msg == MessageFichiers)
            {
                traite = true;
                Resultat r;
                lock (verrouIndex) { r = recu; recu = null; }
                if (r != null && r.Generation == generation && Ouvert)
                {
                    fichiers = r.Fichiers; indexEnCours = false;
                    Recalculer();
                    Redessiner();
                    if (entreeDue) { entreeDue = false; Touche(VK_RETURN); }
                }
                return IntPtr.Zero;
            }
            return IntPtr.Zero;
        }

        // Vrai si Entrée viserait un résultat par défaut alors qu'un meilleur peut encore arriver : le nom tapé
        // d'une traite passerait à la recherche de Windows, ou à un réglage à la place de l'application.
        bool TropTot()
        {
            if (clavier || recherche.Length == 0) return false;
            if (catalogue.Count == 0 && Volatile.Read(ref preparation) == 1) return true;
            return apps.Count == 0 && liste.Count > 0 && liste[0].Windows && indexEnCours;
        }

        protected override void Touche(int vk)
        {
            frappe.Reinitialiser();
            if (vk == VK_ESCAPE)
            {
                if (recherche.Length > 0) { Saisir(""); Redessiner(); return; }
                if (dossier != null) { FermerDossier(); return; }
                Fermer(); return;
            }
            if (vk == VK_BACK && recherche.Length > 0) { Saisir(Texte.SansDernier(recherche)); Redessiner(); return; }
            if (vk == VK_BACK && dossier != null) { FermerDossier(); return; }
            int total = apps.Count + liste.Count;
            if (total == 0) return;
            if (vk == VK_RETURN)
            {
                if (TropTot()) { entreeDue = true; return; }
                if (selection < 0) return;
                if (selection < apps.Count && apps[selection].EstDossier) { OuvrirDossier(apps[selection]); return; }
                if (selection < apps.Count) Lancer(apps[selection].Id);
                else if (selection < total) Ouvrir(liste[selection - apps.Count]);
                return;
            }
            int s;
            if (vk == 0x24) s = 0;
            else if (vk == 0x23) s = total - 1;
            else if (vk >= Recherche.VK_GAUCHE && vk <= Recherche.VK_BAS)
                s = selection < 0 ? 0 : Recherche.Deplacer(selection, apps.Count, liste.Count, Theme.GrilleColonnes, vk);
            else return;
            clavier = true;
            selection = s; suivreChoix = true; glisser = true; Redessiner();
        }

        protected override void Molette(string cle, int delta)
        {
            int n = Surface.Crans(ref crans, delta);
            if (n == 0) return;
            float rangee = LigneTuile();
            int max = (int)Math.Max(0, Math.Ceiling(hauteurContenu - hauteurGrille));
            int d = Math.Max(0, Math.Min(max, defilement - (int)(n * rangee)));
            if (d != defilement)
            {
                defilement = d;
                // Après un défilement, Entrée ne doit pas lancer un élément sorti de la vue.
                if (selection >= 0 && (hauts[selection] < d || basChoix[selection] > d + hauteurGrille))
                { selection = -1; clavier = true; }
                Redessiner();
            }
        }

        // Un dossier s'ouvre à la place de l'accueil ; Échap, Retour arrière ou son titre y ramènent.
        void OuvrirDossier(EntreeLanceur d)
        {
            Journal.Info("Lanceur : dossier « " + d.Nom + " » ouvert (" + d.Membres.Count + " applications)");
            retourDefilement = defilement;
            dossier = d; defilement = 0; selection = -1; Recalculer();
            if (clavier && apps.Count > 0) selection = 0;
            Redessiner();
        }

        void FermerDossier()
        {
            Journal.Info("Lanceur : dossier « " + dossier.Nom + " » refermé");
            var ancien = dossier;
            dossier = null; defilement = retourDefilement; Recalculer();
            selection = apps.FindIndex(e => e.Id == ancien.Id);
            clavier = true; suivreChoix = true; Redessiner();
        }

        void Lancer(string id)
        {
            Journal.Info("Lanceur : lancement de " + id);
            Applications.Lancer(id);
            if (habitudes != null) habitudes.Noter(id, DateTime.Now);
            Fermer();
        }

        void Ouvrir(Ligne l)
        {
            if (l.Faire != null)
            {
                // Ni le titre d'une fenêtre ni le résultat d'un calcul ne vont au journal.
                Journal.Info("Lanceur : " + l.Rubrique);
                // Fermé d'abord : les touches envoyées par une commande iraient au lanceur.
                Fermer();
                l.Faire();
                return;
            }
            if (l.Windows) { ChercherDansWindows(); return; }
            Journal.Info("Lanceur : ouverture " + (l.Fichier ? "d'un fichier" : "de « " + l.Nom + " »"));
            Applications.Lancer(l.Id);
            Fermer();
        }

        // Ouvre la recherche de l'Explorateur, pour le contenu des fichiers et les autres dossiers.
        void ChercherDansWindows()
        {
            string q = Uri.EscapeDataString(recherche);
            Lancement.Ouvrir(new ProcessStartInfo("search-ms:query=" + q) { UseShellExecute = true }, Langue.T("Recherche de Windows", "Windows search"));
            Fermer();
        }

        // ---------- dessin ----------

        static float? lhPetit, lhTitre, lhTexte;
        static float HL(ref float? cache, Police p) { if (!cache.HasValue) cache = Pinceau.HauteurLigne(p); return cache.Value; }
        static float LigneTuile() { return Theme.TuileMargeV * 2 + Theme.TuileIcone + Theme.TuileEcart + HL(ref lhPetit, Theme.LanceurPetit) + Theme.GrilleEcart; }

        ImagePixels Icone(string id, int taille)
        {
            ImagePixels i;
            string cle = CleIcone(id, taille);
            if (icones.TryGetValue(cle, out i)) return i;
            // Hors de l'écran (planche, essais), rien ne redessinerait : on attend l'icône.
            if (!Ouvert) { i = Applications.Icone(id, taille); icones[cle] = i; return i; }
            icones[cle] = null;
            IntPtr fenetre = Hwnd;
            ThreadPool.QueueUserWorkItem(delegate
            {
                var lue = Applications.IconeApart(id, taille);
                bool premiere;
                lock (iconesLues) { premiere = iconesLues.Count == 0; iconesLues[cle] = lue; }
                // Un seul message pour toutes celles arrivées entre-temps.
                if (premiere) Win32.PostMessage(fenetre, MessageIcones, IntPtr.Zero, IntPtr.Zero);
            });
            return null;
        }

        void PrendreIcones()
        {
            lock (iconesLues)
            {
                foreach (var kv in iconesLues) if (kv.Value != null) icones[kv.Key] = kv.Value;
                iconesLues.Clear();
            }
            if (Ouvert) Redessiner();
        }

        protected override void DessinerContenu(Pinceau p)
        {
            float l = Largeur, h = Hauteur;
            // Champ de recherche.
            var champ = new RectF(Theme.RechercheMarge, Theme.RechercheHaut, l - Theme.RechercheMarge, Theme.RechercheHaut + Theme.RechercheH);
            p.RemplirArrondi(champ, Theme.RechercheH / 2f, Theme.RechercheFond);
            p.ContourArrondi(champ, Theme.RechercheH / 2f, Theme.RechercheBord, 1);
            p.Remplir(new RectF(champ.G + Theme.RechercheH / 2f, champ.B - 1, champ.D - Theme.RechercheH / 2f, champ.B), Theme.Accent);
            float gx = champ.G + Theme.RechercheMargeH;
            p.Ecrire(LOUPE, new RectF(gx, champ.H, gx + 16, champ.B), Theme.LanceurGlyphe, Theme.Texte2, DirectWrite.ALIGNE_CENTRE, false);
            float tx = gx + 16 + Theme.RechercheEcart;
            if (recherche.Length == 0) p.Ecrire(Langue.T("Rechercher ou calculer", "Search or calculate"), new RectF(tx, champ.H, champ.D - 14, champ.B), Theme.LanceurTexte, Theme.Texte2);
            else
            {
                string visible = Pinceau.Tronquer(recherche, Theme.LanceurTexte, champ.D - tx - 16, true);
                float largeur = Pinceau.Largeur(visible, Theme.LanceurTexte);
                p.Ecrire(visible, new RectF(tx, champ.H, champ.D - 14, champ.B), Theme.LanceurTexte, Theme.Texte);
                float cxCurseur = Math.Min(champ.D - 14, tx + largeur + 1);
                p.Remplir(new RectF(cxCurseur, champ.H + 9, cxCurseur + 1, champ.B - 9), Theme.Texte);
            }

            int origine = (int)champ.B;
            hauteurGrille = h - Theme.LanceurMargeBas - origine;
            var vue = p.Toile.Fenetre(0, origine, Largeur, (int)hauteurGrille);
            if (vue == null) return;
            using (var q = new Pinceau(vue, p, 0, origine)) PeindreResultats(q);
            if (hauteurContenu > hauteurGrille)
            {
                float taille = Math.Max(24, hauteurGrille * hauteurGrille / hauteurContenu);
                float y = origine + defilement * (hauteurGrille - taille) / (hauteurContenu - hauteurGrille);
                p.RemplirArrondi(new RectF(l - 15, y, l - 11, y + taille), 2, Theme.Texte.Opacite(.32f));
            }
        }

        // Géométrie commune au dessin, au défilement et aux clics, dans le repère du contenu.
        float[] hauts = new float[0], basChoix = new float[0];
        const int Origine = Theme.RechercheHaut + Theme.RechercheH;

        RectF ZoneVisible(RectF r)
        {
            return new RectF(r.G, Origine + Math.Max(0, r.H), r.D, Origine + Math.Min(hauteurGrille, r.B));
        }

        static string Rubrique(Ligne e) { return e.Rubrique != null ? e.Rubrique : e.Windows ? Langue.T("Plus", "More") : e.Fichier ? Langue.T("Fichiers", "Files") : Langue.T("Réglages", "Settings"); }

        void PeindreResultats(Pinceau p)
        {
            int n = apps.Count + liste.Count;
            if (hauts.Length != n) { hauts = new float[n]; basChoix = new float[n]; }
            float titre = Theme.TitreHaut + HL(ref lhTitre, Theme.LanceurTitre) + Theme.TitreBas;
            float rangee = LigneTuile();
            bool accueilVisible = recherche.Length == 0;
            float y = apps.Count > 0 || accueilVisible ? titre : 0;
            for (int i = 0; i < apps.Count; i++)
            {
                hauts[i] = titre + (i / Theme.GrilleColonnes) * rangee;
                basChoix[i] = y = hauts[i] + rangee - Theme.GrilleEcart;
            }
            for (int i = 0; i < liste.Count; i++)
            {
                if (i == 0 || Rubrique(liste[i - 1]) != Rubrique(liste[i])) y += titre;
                hauts[apps.Count + i] = y;
                basChoix[apps.Count + i] = y += Theme.LanceurLigneH;
            }
            hauteurContenu = y;
            if (suivreChoix && selection >= 0)
            {
                if (hauts[selection] < defilement) defilement = selection == 0 ? 0 : (int)hauts[selection];
                if (basChoix[selection] > defilement + hauteurGrille) defilement = (int)Math.Ceiling(basChoix[selection] - hauteurGrille);
            }
            suivreChoix = false;
            defilement = Math.Max(0, Math.Min(defilement, (int)Math.Ceiling(y - hauteurGrille)));
            if (defilement <= Theme.TitreHaut)
            {
                if (dossier != null) TitreDossier(p, -defilement);
                else if (accueilVisible || apps.Count > 0)
                    Titre(p, -defilement, Langue.T("Applications", "Apps"), !accueilVisible ? null : chargement ? Langue.T("Chargement…", "Loading…") : catalogue.Count == 0 ? Langue.T("Indisponibles", "Unavailable") : Langue.T("De A à Z", "A to Z"));
            }
            Reperer(p);
            Grille(p, apps);
            for (int i = 0; i < liste.Count; i++)
            {
                var e = liste[i];
                float haut = hauts[apps.Count + i] - defilement;
                if (haut - titre >= hauteurGrille) break;
                if (haut >= titre - Theme.TitreHaut && (i == 0 || Rubrique(liste[i - 1]) != Rubrique(e)))
                    Titre(p, haut - titre, e.Windows && indexEnCours && fichiers.Count == 0 ? Langue.T("Fichiers", "Files") : Rubrique(e), e.Windows && indexEnCours ? Langue.T("Recherche dans l’index…", "Searching the index…") : null);
                if (haut < hauteurGrille && haut + Theme.LanceurLigneH > 0) LigneListe(p, e, apps.Count + i, haut);
            }
        }

        // Place d'un élément dans le contenu : tuile de la grille ou ligne de la liste.
        RectF Boite(int i)
        {
            if (i >= apps.Count) return new RectF(Theme.TitreMarge - 10, hauts[i], Largeur - Theme.TitreMarge + 10, basChoix[i] - 2);
            float colonne = (Largeur - Theme.GrilleMarge * 2) / (float)Theme.GrilleColonnes, x = Theme.GrilleMarge + (i % Theme.GrilleColonnes) * colonne;
            return new RectF(x + 4, hauts[i], x + colonne - 4, basChoix[i]);
        }

        // Le repère glisse quand on se déplace aux flèches. Quand les résultats changent, il est posé d'un coup : il ne doit
        // pas traverser une liste qui n'est plus la même.
        void Reperer(Pinceau p)
        {
            RectF? r = selection < 0 || selection >= hauts.Length ? (RectF?)null : Boite(selection);
            if (glisser && Ouvert && r.HasValue) repere.Viser(r);
            else if (!r.HasValue || !repere.Vise(r.Value)) repere.Poser(r);
            glisser = false;
            if (repere.Opacite <= 0) return;
            var b = repere.Place;
            b = new RectF(b.G, b.H - defilement, b.D, b.B - defilement);
            p.RemplirArrondi(b, 8, Theme.Ouvert.Opacite(repere.Opacite));
            if (clavier) p.ContourArrondi(b, 8, Theme.Accent.Opacite(repere.Opacite), 1.5f);
        }

        // Diagnostic (« Essais.exe /planche-lanceur ») : peint le lanceur hors écran avec des fichiers
        // fournis, et écrit l'image.
        public void Diagnostic(string texte, List<Document> trouves, string chemin) { Diagnostic(texte, trouves, chemin, null); }

        // Fenêtres montrées par le diagnostic, à la place des vraies, dont les titres sont privés.
        public List<EntreeLanceur> FenetresDEssai = new List<EntreeLanceur>();

        // Idem, avec le premier dossier dont le nom commence par « nomDossier » ; faux s'il n'y en a pas.
        public bool Diagnostic(string texte, List<Document> trouves, string chemin, string nomDossier)
        {
            chargement = false; fenetres = FenetresDEssai;
            catalogue = Charger();
            accueil = Recherche.Accueil(catalogue);
            dossier = nomDossier == null ? null : accueil.Find(e => e.EstDossier && e.Nom.StartsWith(nomDossier, StringComparison.OrdinalIgnoreCase));
            if (nomDossier != null && dossier == null) return false;
            Saisir(texte);
            Win32.KillTimer(Hwnd, new IntPtr(MINUTERIE_INDEX));
            fichiers = trouves ?? new List<Document>();
            indexEnCours = false;
            Recalculer();
            PreparerHorsEcran(Theme.LanceurL, Theme.LanceurH);
            EcrireImage(chemin);
            return true;
        }

        // Titre d'un dossier ouvert : retour et nom à gauche, nombre d'applications à droite.
        float TitreDossier(Pinceau p, float y)
        {
            float hl = HL(ref lhTitre, Theme.LanceurTitre), haut = y + Theme.TitreHaut;
            var boite = new RectF(Theme.TitreMarge, haut, Largeur - Theme.TitreMarge, haut + hl);
            float nx = boite.G + Theme.DossierRetour, ln = Pinceau.Largeur(dossier.Nom, Theme.LanceurTitre);
            var retour = new RectF(boite.G - 8, boite.H - 4, Math.Min(boite.D - 120, nx + ln) + 8, boite.B + 4);
            if (EstSurvolee("retour")) p.RemplirArrondi(retour, 8, Theme.Survol);
            p.Ecrire(RETOUR, new RectF(boite.G, boite.H, nx, boite.B), Theme.LanceurGlyphe, Theme.Texte2, DirectWrite.ALIGNE_DEBUT, false);
            p.Ecrire(Pinceau.Tronquer(dossier.Nom, Theme.LanceurTitre, retour.D - 8 - nx), new RectF(nx, boite.H, retour.D - 8, boite.B), Theme.LanceurTitre, Theme.Texte);
            p.Ecrire(dossier.Membres.Count + Langue.T(" applications", " apps"), boite, Theme.LanceurPetit, Theme.Texte2, DirectWrite.ALIGNE_FIN, false);
            if (retour.B > 0) DeclarerZone("retour", ZoneVisible(retour), delegate { FermerDossier(); }, null);
            return boite.B + Theme.TitreBas;
        }

        // Tuile dossier : ses premières applications en 2 × 2.
        void Miniatures(Pinceau p, EntreeLanceur d, RectF plaque)
        {
            p.RemplirArrondi(plaque, Theme.DossierRayon, Theme.DossierFond);
            p.ContourArrondi(plaque, Theme.DossierRayon, Theme.DossierBord, 1);
            float m = (plaque.D - plaque.G - 2 * Theme.DossierMarge - Theme.DossierEcart) / 2f;
            for (int j = 0; j < d.Membres.Count && j < MINIATURES; j++)
            {
                float x = plaque.G + Theme.DossierMarge + (j % 2) * (m + Theme.DossierEcart), y = plaque.H + Theme.DossierMarge + (j / 2) * (m + Theme.DossierEcart);
                p.Image(Icone(d.Membres[j].Id, Theme.TuileIcone), new RectF(x, y, x + m, y + m), 1f);
            }
        }

        // Titre de section, avec une mention à droite. Rend le haut de la suite.
        float Titre(Pinceau p, float y, string titre, string mention)
        {
            float hl = HL(ref lhTitre, Theme.LanceurTitre), haut = y + Theme.TitreHaut;
            var boite = new RectF(Theme.TitreMarge, haut, Largeur - Theme.TitreMarge, haut + hl);
            p.Ecrire(titre, boite, Theme.LanceurTitre, Theme.Texte);
            if (mention != null) p.Ecrire(mention, boite, Theme.LanceurPetit, Theme.Texte2, DirectWrite.ALIGNE_FIN, false);
            return boite.B + Theme.TitreBas;
        }

        // Une ligne : icône, nom, détail à droite.
        void LigneListe(Pinceau p, Ligne e, int indice, float y)
        {
            var r = Boite(indice);
            r = new RectF(r.G, y, r.D, y + r.B - r.H);
            string cle = Identite(indice);
            if (indice != selection && EstSurvolee(cle)) p.RemplirArrondi(r, 8, Theme.Survol);
            float t = Theme.LanceurLigneIcone, cy = (r.H + r.B) / 2, ix = r.G + 10;
            var boite = new RectF(ix, cy - t / 2, ix + t, cy + t / 2);
            var icone = e.Fichier ? Icone(e.Id, (int)t) : e.Icone != null ? Icone(e.Icone, (int)t) : null;
            if (icone != null) p.Image(icone, boite, 1f);
            else if (e.Fichier)
            {
                p.RemplirArrondi(boite, 6, Theme.RechercheFond);
                p.Ecrire(DOCUMENT, boite, Theme.LanceurGlyphe, Theme.Texte2, DirectWrite.ALIGNE_CENTRE, false);
            }
            else
            {
                p.RemplirArrondi(boite, 6, e.Windows ? Theme.RechercheFond : Theme.LanceurReglageFond);
                p.Ecrire(e.Glyphe, boite, Theme.LanceurGlyphe, Theme.Texte, DirectWrite.ALIGNE_CENTRE, false);
            }
            float nx = boite.D + 12, dl = e.Detail == null ? 0 : Math.Min(260, Pinceau.Largeur(e.Detail, Theme.LanceurPetit) + 2);
            float hl = HL(ref lhTexte, Theme.LanceurTexte);
            p.Ecrire(Pinceau.Tronquer(e.Nom, Theme.LanceurTexte, r.D - 12 - dl - 16 - nx), new RectF(nx, cy - hl / 2, r.D - 12 - dl - 16, cy + hl / 2), Theme.LanceurTexte, Theme.Texte);
            if (e.Detail != null)
                p.Ecrire(Pinceau.Tronquer(e.Detail, Theme.LanceurPetit, dl), new RectF(r.D - 12 - dl, r.H, r.D - 12, r.B), Theme.LanceurPetit, Theme.Texte2, DirectWrite.ALIGNE_FIN, false);
            var choisieLigne = e;
            DeclarerZone(cle, ZoneVisible(r), delegate { Ouvrir(choisieLigne); }, null);
        }

        void Grille(Pinceau p, List<EntreeLanceur> l)
        {
            float largeur = Largeur - Theme.GrilleMarge * 2, colonne = largeur / Theme.GrilleColonnes, rangee = LigneTuile();
            for (int i = 0; i < l.Count; i++)
            {
                float y = hauts[i] - defilement;
                if (y + rangee - Theme.GrilleEcart <= 0 || y >= hauteurGrille) continue;
                var tuile = Boite(i);
                tuile = new RectF(tuile.G, y, tuile.D, y + tuile.B - tuile.H);
                var e = l[i];
                string cle = Identite(i);
                if (i != selection && EstSurvolee(cle)) p.RemplirArrondi(tuile, 8, Theme.Survol);
                float ix = (tuile.G + tuile.D - Theme.TuileIcone) / 2, iy = y + Theme.TuileMargeV;
                // Partie visible d'une tuile coupée par le bord de la zone.
                if (iy < hauteurGrille && iy + Theme.TuileIcone > 0)
                {
                    var place = new RectF(ix, iy, ix + Theme.TuileIcone, iy + Theme.TuileIcone);
                    if (e.EstDossier) Miniatures(p, e, place);
                    else
                    {
                        var image = Icone(e.Id, Theme.TuileIcone);
                        if (image != null) p.Image(image, place, 1f);
                        else
                        {
                            p.RemplirArrondi(place, Theme.DossierRayon, Theme.LanceurReglageFond);
                            p.Ecrire(Texte.Initiale(e.Nom), place, Theme.WidgetMoyen, Theme.Texte, DirectWrite.ALIGNE_CENTRE, false);
                        }
                    }
                }
                float ty = iy + Theme.TuileIcone + Theme.TuileEcart, th = HL(ref lhPetit, Theme.LanceurPetit);
                if (ty < hauteurGrille && ty + th > 0)
                    p.Ecrire(Pinceau.Tronquer(e.Nom, Theme.LanceurPetit, colonne - 12), new RectF(tuile.G, ty, tuile.D, ty + th), Theme.LanceurPetit, Theme.Texte, DirectWrite.ALIGNE_CENTRE, false);
                var visible = ZoneVisible(tuile);
                if (visible.B > visible.H)
                {
                    var choisieTuile = e;
                    DeclarerZone(cle, visible, delegate { if (choisieTuile.EstDossier) OuvrirDossier(choisieTuile); else Lancer(choisieTuile.Id); }, null);
                }
            }
        }
    }
}
