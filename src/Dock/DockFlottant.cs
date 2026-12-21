using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Design.Interface;
using Design.Natif;

namespace Design.Dock
{
    // Le dock. Il tient en deux fenêtres : le fond en verre (FondDock) et, au-dessus, celle-ci, qui dessine
    // les icônes et reçoit la souris. Au repos, elle couvre exactement le fond ; pendant un mouvement elle
    // s'étend vers le haut et les côtés pour laisser la place aux icônes agrandies ou qui rebondissent.
    // L'ordre des icônes est défini dans ContenuDock.
    public sealed class DockFlottant : Surface
    {
        const int MINUTERIE_APERCU = 1, MINUTERIE_BULLE = 2, MINUTERIE_RESSORT = 3, MINUTERIE_MASQUE = 5, MINUTERIE_QUITTE = 6, MINUTERIE_BASCULE = 7, MINUTERIE_SIGNAL = 8;
        const int DELAI_APERCU = 500, DELAI_BULLE = 200, DELAI_RESSORT = 1000, DELAI_MASQUE = 400, DELAI_QUITTE = 300;
        const int BORD_ETIREMENT = 6, SEUIL_GLISSER = 5, MK_LBUTTON = 1;
        static readonly IntPtr IDC_SIZENS = new IntPtr(32645);
        static readonly Couleur PresqueRien = new Couleur(0, 0, 0, 2 / 255f);   // reçoit la souris sans se voir

        // Durées des animations, assez longues pour que le mouvement se lise.
        const float DUREE_AGRANDIR = 300f, DUREE_MASQUER = 375f, TAU_GLISSEMENT = 135f;
        const float DUREE_BOND = 750f, HAUTEUR_LANCEMENT = .625f, HAUTEUR_ALERTE = 1f;
        const int DUREE_LANCEMENT_MAX = 8000, BONDS_ALERTE = 3;
        public const float PORTEE_CASES = 3f;   // portée de l'agrandissement de chaque côté, en cases
        public static readonly int MessageImage = Win32.RegisterWindowMessage("Design.Dock.Image");

        // La Corbeille est la première case. FIN : bord droit des cases, animé comme elles.
        const string CORBEILLE = "\u0001corbeille", FIN = "\u0001fin";
        static readonly string NOM_CORBEILLE = Langue.T("Corbeille", "Recycle Bin");
        const int CASES_FIXES = 1, SEPARATEURS_FIXES = 0;
        public static readonly int MessageCorbeille = Win32.RegisterWindowMessage("Design.Dock.Corbeille");
        // Diagnostic : écrit la durée des dernières images dans « dock_images.txt ».
        public static readonly int MessageReleves = Win32.RegisterWindowMessage("Design.Diagnostic.Images");
        readonly RelevesImages releves = new RelevesImages();
        public static readonly int MessageCorbeilleLue = Win32.RegisterWindowMessage("Design.Dock.CorbeilleLue");
        // Windows compte la corbeille en parcourant ses éléments et envoie plusieurs avis par suppression :
        // on lit à part, une fois par rafale.
        LectureAPart<long> lectureCorbeille;
        RectF corbeilleVue;
        bool survolCorbeille, appuyeCorbeille, depotCorbeille, corbeillePleine;
        readonly List<System.IO.FileSystemWatcher> veillesCorbeille = new List<System.IO.FileSystemWatcher>();
        // Diagnostic : note au journal la place et l'opacité du dock à ce point de l'écran.
        public static readonly int MessageDiagnostic = Win32.RegisterWindowMessage("Design.Dock.Diagnostic");

        readonly FondDock fond = new FondDock();
        readonly Fenetres fenetres = new Fenetres();
        readonly BulleDock bulle = new BulleDock();
        readonly IconeVolante volante = new IconeVolante();
        readonly Interface.Menu menu = new Interface.Menu();
        readonly Depot depot = new Depot();
        readonly DeclencheurDock declencheur = new DeclencheurDock();
        readonly Dictionary<string, ImagePixels> icones = new Dictionary<string, ImagePixels>();
        readonly Dictionary<string, string> noms = new Dictionary<string, string>();
        Cadence cadence;
        bool animations = Cadence.AnimationsPermises();
        List<string> ids;
        List<ElementDock> epingles = new List<ElementDock>(), elements = new List<ElementDock>();
        string signature = "";
        int taille, survol = -1, agrandissement;
        bool cache;             // effacé devant un plein écran
        bool masquageAuto;      // réglage « dock.masquage »
        bool revele;            // en masquage automatique : montré pour l'instant
        MesuresDock m;

        // Étirement : par un bord (largeur) ou par le séparateur (hauteur).
        enum Etirement { Aucun, Bord, Separateur }
        Etirement etirement;
        bool etirementDroite;
        int etirementDepart, etirementLargeur, etirementTaille;

        // Glisser une icône du dock, ou recevoir un dépôt venu de Windows.
        int presse = -1, presseX, presseY;
        bool appuye;
        ElementDock glisse;
        bool horsDock;
        int rangVide = -1, surIcone = -1, sectionVide = ContenuDock.PRINCIPALE;
        string ressort;

        // Mouvement : survol et agrandissement, glissement des cases, rebonds, sortie par le bas.
        bool survole, surBulle;
        int curseurX;
        CentreAgrandi centre;           // le curseur, ou un point qui le rejoint après un saut
        bool horsDuDock = true;         // la souris a quitté la fenêtre depuis son dernier mouvement
        float progresAgrandir;          // 0 à 1, linéaire ; l'ampleur en est la courbe
        float sortie;                   // 0 : montré ; 1 : glissé hors de l'écran
        bool sortieVisee;
        int dernierTic;
        readonly Dictionary<string, float> xCase = new Dictionary<string, float>();      // gauche de chaque case, à l'écran
        readonly Dictionary<string, float> apparition = new Dictionary<string, float>(); // 0 à 1 pour une case neuve
        float fondG = float.NaN, fondD = float.NaN;
        string lance; int lanceDepuis;
        readonly Dictionary<string, int> alertes = new Dictionary<string, int>();
        int messageShell;

        // Dernière image : place de chaque case visible, pour la souris.
        readonly List<RectF> casesVues = new List<RectF>();
        readonly List<int> indexVus = new List<int>();
        float sepVu = -1, hautIcones;

        public BarreReservee Reserve { get; private set; }
        public BoutonsTaches Boutons;   // null si la barre ne les reçoit pas

        internal override string NomLu { get { return "Dock"; } }
        internal override int RoleLu { get { return SurfaceLue.BARRE; } }

        protected override string NomDeZone(string cle)
        {
            if (cle == "corbeille") return Langue.T("Corbeille", "Recycle Bin");
            int i;
            if (cle[0] != 'e' || !int.TryParse(cle.Substring(1), out i)) return null;
            int n = elements[i].Fenetres.Count;
            return Applications.Nom(elements[i].Id) + (n == 0 ? "" : n == 1 ? Langue.T(", ouverte", ", open") : Langue.T(", " + n + " fenêtres", ", " + n + " windows"));
        }

        public DockFlottant() : base("Design.Dock", false, false)
        {
            // La souris passée sur la bulle compte encore comme sur le dock : l'icône reste agrandie.
            bulle.Entree += delegate { Desarmer(MINUTERIE_BULLE); Desarmer(MINUTERIE_QUITTE); surBulle = true; };
            bulle.Sortie += delegate { surBulle = false; Armer(MINUTERIE_BULLE, DELAI_BULLE); Armer(MINUTERIE_QUITTE, DELAI_QUITTE); ArmerMasque(); };
            bulle.Choisie = f => Fenetres.Montrer(new List<FenetreApp> { f });
            bulle.Fermee = f => Fenetres.Fermer(new List<FenetreApp> { f });
            depot.Survol = SurvolDepot;
            depot.Sortie = delegate { Win32.KillTimer(Hwnd, new IntPtr(MINUTERIE_RESSORT)); ressort = null; depotCorbeille = false; ChangerVide(-1, -1, sectionVide); ArmerMasque(); };
            depot.Deposer = Deposer;
            declencheur.Toucher = Reveler;
            fond.SousFenetre = Hwnd;
        }

        public void Demarrer()
        {
            taille = Math.Max(Theme.DockCaseMin, Math.Min(Theme.DockCaseMax, Reglages.Entier("dock.taille", Theme.DockCaseBase)));
            masquageAuto = Reglages.Entier("dock.masquage", 0) == 1;
            sortie = masquageAuto ? 1 : 0; sortieVisee = masquageAuto;
            agrandissement = Math.Max(100, Math.Min(300, Reglages.Entier("dock.agrandissement", Theme.DockAgrandissement)));
            cadence = new Cadence(Hwnd, MessageImage);
            ids = ContenuDock.LireEpingles();
            RefaireEpingles();
            fenetres.Change += Recomposer;
            if (Boutons != null) Boutons.Change += delegate { Boutons.Nettoyer(); if (Visible) Redessiner(); };
            fenetres.Demarrer();
            Recomposer();
            Depot.Inscrire(Hwnd, depot);
            VeillerCorbeille();
            messageShell = Win32.RegisterWindowMessage("SHELLHOOK");
            Win32.RegisterShellHookWindow(Hwnd);
            Reserve = new BarreReservee(Hwnd, Win32.ABE_BOTTOM, m.Reserve);
            Reserve.Placee += r => Journal.Info("Dock : bande réservée " + r + ", zone de travail " + Win32.ZoneDeTravail());
            if (masquageAuto) declencheur.Poser(); else Reserve.Inscrire();
        }

        public void Arreter()
        {
            fenetres.Arreter();
            foreach (var v in veillesCorbeille) v.Dispose();
            veillesCorbeille.Clear();
            if (lectureCorbeille != null) { lectureCorbeille.Dispose(); lectureCorbeille = null; }
            Win32.DeregisterShellHookWindow(Hwnd);
            Depot.Retirer(Hwnd);
            if (Reserve != null) Reserve.Retirer();
            if (cadence != null) cadence.Dispose();
        }

        // Plein écran : le dock s'efface d'un coup, puis revient.
        public void Escamoter() { if (cache) return; cache = true; if (cadence != null) cadence.Arreter(); revele = false; bulle.Cacher(); volante.Cacher(); Cacher(); declencheur.Masquer(); }
        public void Montrer()
        {
            if (!cache) return;
            cache = false;
            if (masquageAuto) declencheur.Poser();
            sortie = masquageAuto && !revele ? 1 : 0; sortieVisee = sortie > 0;
            Disposer();
        }

        // Écran changé : le dock et son bord sensible se replacent. La bande réservée suit l'avis de Windows.
        public void Replacer()
        {
            if (cache) return;
            if (masquageAuto && !revele) declencheur.Poser();
            Disposer();
        }

        void Cacher() { if (Visible) Masquer(); fond.Fermer(); }

        // Les icônes d'abord, puis le fond et son ombre dessous : le fond ne doit jamais passer devant.
        public new void RemettreDevant() { base.RemettreDevant(); if (fond.Ouvert) fond.PoserVoletSous(Hwnd); }

        // ---------- masquage automatique ----------

        // La souris peut toucher le bord puis repartir sans entrer dans le dock : la minuterie s'arme donc
        // dès le premier contact.
        void Reveler()
        {
            if (!masquageAuto || cache) return;
            bool deja = revele;
            revele = true;
            ArmerMasque();
            // Le bord sensible se retire quand le dock est là. Sinon il prendrait la souris qui bute en bas
            // de l'écran, et l'agrandissement retomberait.
            declencheur.Masquer();
            if (!deja) { sortieVisee = false; Disposer(); }
        }

        void ArmerMasque() { if (masquageAuto && revele) Armer(MINUTERIE_MASQUE, DELAI_MASQUE); }

        static bool Dans(Win32.POINT c, int x, int y, int l, int h) { return c.X >= x && c.X < x + l && c.Y >= y && c.Y < y + h; }

        // Cache le dock quand la souris l'a quitté. Un menu, un glisser ou un étirement en cours réarment la
        // minuterie quand ils finissent.
        void PeutEtreCacher()
        {
            if (!masquageAuto || !revele || cache) return;
            if (menu.Ouvert || glisse != null || etirement != Etirement.Aucun || rangVide >= 0 || surIcone >= 0) return;
            Win32.POINT c; Win32.GetCursorPos(out c);
            if (Visible && Dans(c, X, Y, Largeur, Hauteur)) return;
            if (bulle.Visible && Dans(c, bulle.X, bulle.Y, bulle.Largeur, bulle.Hauteur)) return;
            if (Dans(c, BaseG, BaseH, m.Largeur, Win32.EcranPrincipal().Bottom - BaseH)) { ArmerMasque(); return; }
            revele = false;
            bulle.Cacher();
            sortieVisee = true;
            Animer();
        }

        void ChangerMasquage(bool actif)
        {
            masquageAuto = actif;
            Reglages.Ecrire("dock.masquage", actif ? 1 : 0);
            if (actif) { Reserve.Retirer(); revele = true; ArmerMasque(); }   // le bord sensible revient quand le dock part
            else { declencheur.Masquer(); Reserve.Inscrire(); revele = false; sortieVisee = false; sortie = 0; Disposer(); }
            Journal.Info("Dock : masquage automatique " + (actif ? "activé" : "désactivé") + ", zone de travail " + Win32.ZoneDeTravail());
        }

        void ChangerAgrandissement(bool actif)
        {
            agrandissement = actif ? Theme.DockAgrandissement : 100;
            Reglages.Ecrire("dock.agrandissement", agrandissement);
            Journal.Info("Dock : agrandissement " + (actif ? agrandissement + " %" : "désactivé"));
        }

        void OuvrirMenuDock(int xEcran)
        {
            bulle.Cacher();
            var l = new List<ElementMenu>
            {
                ElementMenu.Case(Langue.T("Masquage automatique", "Auto-hide"), masquageAuto, delegate { ChangerMasquage(!masquageAuto); }),
                ElementMenu.Case(Langue.T("Agrandissement", "Magnification"), agrandissement > 100, delegate { ChangerAgrandissement(agrandissement <= 100); }),
            };
            menu.Ouvrir(l, xEcran, BaseH - Theme.BulleEcart, 220, ArmerMasque, true);
        }

        void Armer(int minuterie, int delai) { Win32.SetTimer(Hwnd, new IntPtr(minuterie), (uint)delai, IntPtr.Zero); }
        void Desarmer(int minuterie) { Win32.KillTimer(Hwnd, new IntPtr(minuterie)); }

        // ---------- contenu ----------

        void RefaireEpingles()
        {
            epingles = ContenuDock.Epingles(ids, epingles, Applications.Cible);
            signature = null;
        }

        void Recomposer()
        {
            string touchee = presse >= 0 && presse < elements.Count ? elements[presse].Id : null;
            elements = ContenuDock.Composer(epingles, fenetres.Toutes);
            if (touchee != null && (presse >= elements.Count || elements[presse].Id != touchee))
            { appuye = false; presse = -1; }
            if (lance != null && elements.Exists(e => e.Id == lance && e.Fenetres.Count > 0)) FinirRebond();
            string s = ContenuDock.Signature(elements);
            if (s == signature) return;
            signature = s;
            string apercu = bulle.Apercu ? bulle.ApercuDe : null;
            bool garder = apercu != null && (surBulle || survole);
            if (apercu != null) bulle.Cacher();
            Disposer();
            // Une fenêtre s'est ouverte ou fermée : on refait l'aperçu si la souris y est encore.
            if (garder)
            {
                int i = elements.FindIndex(e => e.Id == apercu);
                if (i >= 0 && elements[i].Fenetres.Count > 0)
                {
                    MontrerApercu(i);
                    Win32.POINT c; Win32.GetCursorPos(out c);
                    if (Dans(c, bulle.X, bulle.Y, bulle.Largeur, bulle.Hauteur)) { surBulle = true; Desarmer(MINUTERIE_BULLE); Desarmer(MINUTERIE_QUITTE); }
                }
            }
        }

        void Enregistrer(List<string> nouveaux)
        {
            ids = nouveaux;
            ContenuDock.Enregistrer(ids);
            RefaireEpingles();
            Recomposer();
        }

        // Éléments à dessiner : sans l'icône glissée, avec une case vide là où elle tomberait. « sep » est le
        // rang du séparateur, -1 s'il n'y en a pas ; il paraît quand les deux sections sont remplies, et
        // pendant tout glisser.
        List<ElementDock> Affichage(out int sep)
        {
            var l = new List<ElementDock>();
            foreach (var e in elements) if (e != glisse) l.Add(e);
            int n = ContenuDock.NombreAGauche(l);
            if (rangVide >= 0)
            {
                bool reste;
                l.Insert(ContenuDock.RangDuDepot(l, glisse, rangVide, sectionVide, out reste), null);
                if (sectionVide == ContenuDock.GAUCHE) n++;
                sep = n;
                return l;
            }
            sep = glisse != null ? n : SeparateurAuRepos(n, l.Count);
            return l;
        }

        static int SeparateurAuRepos(int aGauche, int total) { return aGauche > 0 && aGauche < total ? aGauche : -1; }

        // La Corbeille compte pour une case, plus le séparateur s'il paraît.
        public static MesuresDock Mesurer(int taille, int cases, int sep)
        {
            return MesuresDock.Pour(taille, cases + CASES_FIXES, (sep >= 0 ? 1 : 0) + SEPARATEURS_FIXES);
        }

        // Position de chaque case au repos depuis le bord gauche du dock, et du séparateur placé avant la
        // case « sep ».
        public static float[] Cases(int n, int sep, MesuresDock mesures, out float separateur)
        {
            float fin;
            return Cases(n, sep, mesures, out separateur, out fin);
        }

        // « fin » : bord droit de la dernière case, ou du séparateur s'il est au bout.
        public static float[] Cases(int n, int sep, MesuresDock mesures, out float separateur, out float fin)
        {
            var x = new float[n];
            float c = mesures.Marge + mesures.Case; separateur = -1;
            for (int i = 0; i <= n; i++)
            {
                if (i == sep) { separateur = c + mesures.Separateur / 2f; c += mesures.Separateur; }
                if (i < n) { x[i] = c; c += mesures.Case; }
            }
            fin = c;
            return x;
        }

        // Position au repos, centrée en bas de l'écran principal.
        int BaseG { get { return Win32.EcranPrincipal().Left + (Win32.EcranPrincipal().Largeur - m.Largeur) / 2; } }
        int BaseH { get { return Win32.EcranPrincipal().Bottom - Theme.DockEcartEcran - m.Hauteur; } }

        // Recalcule les mesures ; le mouvement vers la nouvelle place est animé.
        void Disposer()
        {
            if (cache) return;
            int debut;
            var l = Affichage(out debut);
            m = Mesurer(taille, l.Count, debut);
            if (masquageAuto && !revele && !Visible) return;
            if (masquageAuto && !revele) sortieVisee = true;
            Animer();
            Image();
        }

        // ---------- image : agrandissement, glissement, rebonds, sortie ----------

        float Ampleur { get { return Agrandissement.Sortante(progresAgrandir); } }

        bool AgrandissementPermis
        {
            get { return agrandissement > 100 && glisse == null && etirement == Etirement.Aucun && rangVide < 0 && surIcone < 0 && !menu.Ouvert; }
        }

        void Animer()
        {
            if (cache || cadence == null || cadence.Active) return;
            dernierTic = Environment.TickCount;
            cadence.Demarrer();
        }

        // Une image : avance les animations, place les fenêtres et dessine. Arrête la cadence au repos.
        void Image()
        {
            if (cache) return;
            int maintenant = Environment.TickCount;
            float dt = Math.Max(0, Math.Min(100, maintenant - dernierTic));
            dernierTic = maintenant;
            bool bouge = false;

            // Agrandissement : monte tant que la souris est sur le dock, redescend ensuite.
            float vise = survole && AgrandissementPermis ? 1 : 0;
            if (!animations) progresAgrandir = vise;
            if (progresAgrandir != vise)
            {
                progresAgrandir = vise > progresAgrandir ? Math.Min(1, progresAgrandir + dt / DUREE_AGRANDIR) : Math.Max(0, progresAgrandir - dt / DUREE_AGRANDIR);
                bouge |= progresAgrandir != vise;
            }

            // Sortie par le bas (masquage automatique).
            float sortieCible = sortieVisee ? 1 : 0;
            if (!animations) sortie = sortieCible;
            if (sortie != sortieCible)
            {
                sortie = sortieCible > sortie ? Math.Min(1, sortie + dt / DUREE_MASQUER) : Math.Max(0, sortie - dt / DUREE_MASQUER);
                bouge |= sortie != sortieCible;
            }
            if (sortieVisee && sortie >= 1)
            {
                Cacher(); casesVues.Clear(); indexVus.Clear();
                if (masquageAuto && !declencheur.Visible) declencheur.Poser();   // le dock parti, le bord le rappelle
                if (cadence != null && !bouge) cadence.Arreter();
                return;
            }

            // Glissement exponentiel des cases vers leur place, 450 ms environ.
            int debut;
            var l = Affichage(out debut);
            float sep, finRepos;
            var x = Cases(l.Count, debut, m, out sep, out finRepos);
            int bg = BaseG;
            float k = animations ? 1 - (float)Math.Exp(-dt / TAU_GLISSEMENT) : 1;
            var vus = new HashSet<string>();
            float corbeilleX = Glisser(CORBEILLE, bg + m.Marge, k, vus, ref bouge);
            float finX = Glisser(FIN, bg + finRepos, k, vus, ref bouge);
            var gauches = new float[l.Count];
            for (int i = 0; i < l.Count; i++)
            {
                float cible = bg + x[i];
                string cle = l[i] == null ? "\u0000vide" : l[i].Id;
                vus.Add(cle);
                float actuel;
                if (!xCase.TryGetValue(cle, out actuel) || !Visible) { actuel = cible; if (Visible && l[i] != null && xCase.Count > 0) apparition[cle] = 0; }
                else actuel += (cible - actuel) * k;
                if (Math.Abs(cible - actuel) < .3f) actuel = cible; else bouge = true;
                xCase[cle] = actuel; gauches[i] = actuel;
                float a;
                if (apparition.TryGetValue(cle, out a))
                {
                    a += (1 - a) * k;
                    if (a > .995f) apparition.Remove(cle); else { apparition[cle] = a; bouge = true; }
                }
            }
            foreach (var cle in new List<string>(xCase.Keys)) if (!vus.Contains(cle)) { xCase.Remove(cle); apparition.Remove(cle); }
            float sepEcran = sep >= 0 ? bg + sep : -1;
            // Le séparateur suit les cases qui glissent.
            if (sepEcran >= 0 && debut < l.Count) sepEcran = gauches[debut] - m.Separateur / 2f;
            else if (sepEcran >= 0 && debut > 0) sepEcran = gauches[debut - 1] + m.Case + m.Separateur / 2f;
            float fondCibleG = corbeilleX - m.Marge, fondCibleD = finX + m.Marge;

            // Agrandit autour du centre, en coordonnées d'écran.
            float ampleur = Ampleur;
            var ag = new Agrandissement(m.Case, m.Case + (Agrandissement.Hauteur(m.Case, agrandissement) - m.Case) * ampleur, m.Case * PORTEE_CASES);
            if (!animations) centre = new CentreAgrandi();
            bouge |= centre.Avancer(curseurX, dt);
            float c = centre.X;
            float fondG2 = ag.Position(fondCibleG, c), fondD2 = ag.Position(fondCibleD, c);
            float bas = BaseH + m.Hauteur + sortie * (m.Hauteur + Theme.DockEcartEcran);   // bas du dock à l'écran
            float decalageIcone = (m.Case - m.Icone) / 2f;

            // Rebonds en cours (lancement, alerte).
            float plusHaut = 0;
            var rebonds = new float[l.Count];
            for (int i = 0; i < l.Count; i++)
            {
                if (l[i] == null) continue;
                float r = Rebond(l[i].Id, maintenant);
                if (animations && (r > 0 || EnRebond(l[i].Id))) bouge = true;
                rebonds[i] = animations ? r : 0;
            }

            // Cases agrandies, à l'écran : la corbeille, puis les applications.
            float qg = ag.Position(corbeilleX, c), qe = ag.Position(corbeilleX + m.Case, c) - qg;
            plusHaut = Math.Max(plusHaut, m.Marge + decalageIcone * qe / m.Case + m.Icone * qe / m.Case);
            var g2 = new float[l.Count]; var e2 = new float[l.Count];
            for (int i = 0; i < l.Count; i++)
            {
                float g = ag.Position(gauches[i], c), d = ag.Position(gauches[i] + m.Case, c);
                float a, part = 1;
                if (l[i] != null && apparition.TryGetValue(l[i].Id, out a)) part = a;
                g2[i] = g; e2[i] = (d - g) * part;
                float hautIcone = bas - m.Marge - decalageIcone * e2[i] / m.Case - m.Icone * e2[i] / m.Case - rebonds[i];
                plusHaut = Math.Max(plusHaut, bas - hautIcone);
            }

            // Au repos, la fenêtre des icônes couvre le fond ; sinon elle s'agrandit pour tout ce qui
            // dépasse. Elle descend toujours jusqu'au bord de l'écran : on peut viser une icône en butant en
            // bas.
            bool repos = !bouge && ampleur <= 0 && (!survole || !AgrandissementPermis) && sortie <= 0;
            float tete = Math.Max(m.Hauteur, plusHaut);
            if (survole && ag.S > 0) tete = Math.Max(tete, m.Marge + decalageIcone * 2 + Agrandissement.Hauteur(m.Case, agrandissement) * m.Icone / m.Case);
            int basFenetre = BasFenetre(bas, Win32.EcranPrincipal().Bottom), dessous = basFenetre - (int)Math.Round(bas);
            int wx, wy, wl, wh;
            int fg = (int)Math.Floor(fondG2), fd = (int)Math.Ceiling(fondD2);
            if (repos) { wx = fg; wy = (int)Math.Round(bas) - m.Hauteur; wl = fd - fg; wh = m.Hauteur + dessous; }
            else
            {
                int g0 = Math.Min(fg, (int)Math.Floor(qg)), d0 = fd;
                for (int i = 0; i < l.Count; i++) { g0 = Math.Min(g0, (int)Math.Floor(g2[i])); d0 = Math.Max(d0, (int)Math.Ceiling(g2[i] + e2[i])); }
                int h0 = (int)Math.Ceiling(tete) + 2 + dessous;
                // Grandit par paliers, pour ne pas recréer l'image à chaque déplacement.
                wx = Visible && X <= g0 && X + Largeur >= d0 && Hauteur >= h0 ? X : g0 - 48;
                wl = Visible && X <= g0 && X + Largeur >= d0 && Hauteur >= h0 ? Largeur : d0 - g0 + 96;
                wh = Visible && Hauteur >= h0 && X <= g0 && X + Largeur >= d0 ? Hauteur : h0 + 32;
                wy = basFenetre - wh;
            }

            // Fond, puis fenêtre des icônes devant lui.
            int fy = (int)Math.Round(bas) - m.Hauteur;
            releves.Marquer();
            bool fondParu = fond.Poser(fg, fy, fd - fg, m.Hauteur, m.Rayon);
            releves.EtapeA();
            fondG = fondG2; fondD = fondD2;
            imageCourante = new ImageDock
            {
                Liste = l, Gauches = g2, Echelles = e2, Rebonds = rebonds, Separateur = sepEcran >= 0 ? ag.Position(sepEcran, c) : -1,
                CorbeilleG = qg, CorbeilleE = qe,
                Bas = bas, FondG = fondG2, FondD = fondD2, Tete = survole && ag.S > 0 ? tete : 0,
            };
            releves.Marquer();
            Placer(wx, wy, wl, wh);
            releves.EtapeB();
            releves.Marquer();
            if (!Visible) { Afficher(); fond.PoserVoletSous(Hwnd); } else if (fondParu) fond.PoserVoletSous(Hwnd);
            PlacerBulle();
            releves.EtapeC();
            if (glisse == null && rangVide < 0 && etirement == Etirement.Aucun && ampleur <= 0 && !bouge) NoterDisposition(l, gauches, sepEcran, corbeilleX);
            if (cadence != null) { if (bouge || progresAgrandir != vise) cadence.Demarrer(); else cadence.Arreter(); }
            // Au repos, on libère les réductions d'icônes calculées pour l'animation.
            if (repos) foreach (var img in icones.Values) if (img != null) img.OublierReductions();
        }

        // Bas de la fenêtre : le bord de l'écran, ou celui du dock quand il glisse dehors.
        public static int BasFenetre(float basDock, int basEcran) { return Math.Max((int)Math.Round(basDock), basEcran); }

        // Glissement exponentiel d'une case fixe (corbeille, bord droit) vers sa cible.
        float Glisser(string cle, float cible, float k, HashSet<string> vus, ref bool bouge)
        {
            float x;
            if (!xCase.TryGetValue(cle, out x) || !Visible) x = cible;
            else x += (cible - x) * k;
            if (Math.Abs(cible - x) < .3f) x = cible; else bouge = true;
            xCase[cle] = x; vus.Add(cle);
            return x;
        }

        sealed class ImageDock
        {
            public List<ElementDock> Liste; public float[] Gauches, Echelles, Rebonds; public float Separateur, Bas, FondG, FondD, Tete, CorbeilleG, CorbeilleE;
        }
        ImageDock imageCourante;

        protected override void Dessiner(Pinceau p)
        {
            casesVues.Clear(); indexVus.Clear(); sepVu = -1;
            var im = imageCourante;
            if (im == null) return;
            float ox = X, oy = Y;
            float bas = im.Bas - oy, haut = bas - m.Hauteur;
            // Zone sensible : le fond prolongé jusqu'au bord de l'écran et, au survol, la hauteur des icônes
            // agrandies.
            p.RemplirArrondi(new RectF(im.FondG - ox, haut, im.FondD - ox, Hauteur > bas + .5f ? Hauteur + m.Rayon : bas), m.Rayon, PresqueRien);
            if (im.Tete > m.Hauteur) p.Remplir(new RectF(im.FondG - ox, bas - im.Tete, im.FondD - ox, haut), PresqueRien);
            // Le verre s'éclaire sous la souris, sauf pendant un glisser ou un étirement.
            if (survole && glisse == null && etirement == Etirement.Aucun)
                PeindreLueur(p, new RectF(im.FondG - ox, haut, im.FondD - ox, bas), m, curseurX - ox);
            if (im.Separateur >= 0)
            {
                float h = m.Case * Theme.DockSepHauteur, y0 = haut + (m.Hauteur - h) / 2;
                float sx = (float)Math.Floor(im.Separateur - ox);
                p.Remplir(new RectF(sx, y0, sx + 1, y0 + h), Theme.DockSeparateur);
                sepVu = sx;
            }
            float decalage = (m.Case - m.Icone) / 2f;
            hautIcones = bas;
            {
                // Icône de Windows, vide ou pleine ; éclairée quand un dépôt la vise.
                float echelle = im.CorbeilleE / m.Case, cg = im.CorbeilleG - ox, cd = cg + im.CorbeilleE;
                float cote = m.Icone * echelle, ix = cg + decalage * echelle, iy = bas - m.Marge - decalage * echelle - cote;
                if (depotCorbeille) p.RemplirArrondi(new RectF(cg + 1, haut + m.Marge - 1, cd - 1, haut + m.Marge + m.Case + 1), m.Case * .22f, Theme.Survol);
                var icone = Icone(CorbeilleWindows.Element);
                if (icone != null) p.Image(icone, new RectF((float)Math.Round(ix), (float)Math.Round(iy), (float)Math.Round(ix) + (float)Math.Round(cote), (float)Math.Round(iy) + (float)Math.Round(cote)), 1f, appuyeCorbeille && survolCorbeille ? .5f : 0f);
                corbeilleVue = new RectF(cg, Math.Min(iy, haut), cd, Math.Max(bas, Hauteur));
                hautIcones = Math.Min(hautIcones, iy);
                DeclarerZone("corbeille", corbeilleVue, delegate { appuyeCorbeille = false; bulle.Cacher(); CorbeilleWindows.Ouvrir(); }, null);
            }
            for (int i = 0; i < im.Liste.Count; i++)
            {
                var e = im.Liste[i];
                if (e == null) continue;
                int index = elements.IndexOf(e);
                float echelle = im.Echelles[i] / m.Case;
                float cg = im.Gauches[i] - ox, cd = cg + im.Echelles[i];
                float cote = m.Icone * echelle;
                float ix = cg + decalage * echelle, iy = bas - m.Marge - decalage * echelle - cote - im.Rebonds[i];
                hautIcones = Math.Min(hautIcones, iy);
                if (index == surIcone) p.RemplirArrondi(new RectF(cg + 1, haut + m.Marge - 1, cd - 1, haut + m.Marge + m.Case + 1), m.Case * .22f, Theme.Survol);
                var icone = Icone(e.Id);
                bool presseIci = appuye && index == presse && index == survol;
                if (icone != null) p.Image(icone, new RectF((float)Math.Round(ix), (float)Math.Round(iy), (float)Math.Round(ix) + (float)Math.Round(cote), (float)Math.Round(iy) + (float)Math.Round(cote)), 1f, presseIci ? .5f : 0f);
                if (!animations && EnRebond(e.Id))
                    p.ContourArrondi(new RectF(cg + 1, iy - 2, cd - 1, iy + cote + 2), m.Case * .18f, Theme.Accent, 2);
                var bouton = EtatDe(e);
                if (bouton != null) DessinerBouton(p, bouton, (float)Math.Round(ix), (float)Math.Round(iy), (float)Math.Round(cote));
                float espaceBas = m.Marge + decalage;
                if (e.Fenetres.Count > 0) p.Disque((cg + cd) / 2f, bas - espaceBas / 2f, m.Point / 2f, Theme.DockPoint);
                // La case agrandie est cliquable sur toute sa hauteur, et jusqu'au bord de l'écran.
                var zone = new RectF(cg, Math.Min(iy, haut), cd, Math.Max(bas, Hauteur));
                casesVues.Add(zone); indexVus.Add(index);
                DeclarerZone("e" + index, zone, delegate { Cliquer(index); }, delegate { OuvrirMenu(index); }, e.Id);
            }
        }

        // Lueur du verre à l'abscisse x, découpée à la forme du fond.
        public static void PeindreLueur(Pinceau p, RectF fond, MesuresDock m, float x)
        {
            p.Decouper(fond, m.Rayon);
            p.Halo(x, fond.H + m.Hauteur * .55f, m.Case * 1.7f, m.Hauteur * .9f, Theme.DockLueur);
            p.Halo(x, fond.H + .5f, m.Case * 1.5f, 2.2f, Theme.DockLueurBord);
            p.LibererDecoupe();
        }

        // Note au journal la place des icônes au repos, quand elle change. Les essais à l'écran s'en servent
        // pour viser.
        void NoterDisposition(List<ElementDock> l, float[] gauches, float sepEcran, float corbeilleX)
        {
            var d = new System.Text.StringBuilder();
            if (sepEcran >= 0) d.Append(" | séparateur ").Append((int)Math.Floor(sepEcran));
            for (int i = 0; i < l.Count; i++)
                if (l[i] != null) d.Append(" | ").Append(l[i].Id).Append(' ').Append((int)Math.Round(gauches[i])).Append('-').Append((int)Math.Round(gauches[i] + m.Case)).Append(' ').Append(l[i].Fenetres.Count);
            d.Append(" | corbeille ").Append((int)Math.Round(corbeilleX)).Append('-').Append((int)Math.Round(corbeilleX + m.Case));
            string s = d.ToString();
            if (s != derniereDisposition) { derniereDisposition = s; Journal.Info("Dock : disposition" + s); }
        }
        string derniereDisposition;

        // Progression et pastille de la première fenêtre qui en a.
        EtatBouton EtatDe(ElementDock e)
        {
            if (Boutons == null) return null;
            EtatBouton r = null;
            foreach (var f in e.Fenetres)
            {
                EtatBouton b;
                if (!Boutons.Etats.TryGetValue(f.Hwnd, out b)) continue;
                if (r == null) r = new EtatBouton();
                if (r.Etat == BoutonsTaches.SANS && b.Etat != BoutonsTaches.SANS) { r.Etat = b.Etat; r.Valeur = b.Valeur; }
                if (r.Pastille == null) r.Pastille = b.Pastille;
            }
            return r;
        }

        // Barre de progression en bas de l'icône, pastille en haut à droite.
        static void DessinerBouton(Pinceau p, EtatBouton b, float x, float y, float cote)
        {
            if (b.Etat != BoutonsTaches.SANS)
            {
                float l = cote * Theme.ProgressionLargeur, h = Math.Max(3f, (float)Math.Round(cote * Theme.ProgressionHauteur));
                float x0 = x + (cote - l) / 2f, y0 = y + cote - h - cote * .04f;
                p.RemplirArrondi(new RectF(x0, y0, x0 + l, y0 + h), h / 2f, Theme.ProgressionPiste);
                float part = b.Etat == BoutonsTaches.INDETERMINEE ? 1f : b.Valeur / (float)BoutonsTaches.PLEIN;
                var c = b.Etat == BoutonsTaches.ERREUR ? Theme.ProgressionErreur : b.Etat == BoutonsTaches.PAUSE ? Theme.ProgressionPause
                      : b.Etat == BoutonsTaches.INDETERMINEE ? Theme.ProgressionIndeterminee : Theme.Accent;
                if (part > 0) p.RemplirArrondi(new RectF(x0, y0, x0 + Math.Max(h, l * part), y0 + h), h / 2f, c);
            }
            if (b.Pastille != null)
            {
                float t = cote * Theme.PastilleTaille;
                p.Image(b.Pastille, new RectF(x + cote - t * .8f, y - t * .2f, x + cote + t * .2f, y + t * .8f), 1f);
            }
        }

        // Vrai si l'application peut ouvrir ces documents. Un exécutable les reçoit en arguments ; une
        // application empaquetée doit déclarer chaque type. La réponse est gardée le temps du glisser.
        bool PeutOuvrir(ElementDock e, List<string> deposes)
        {
            if (e.Cible != null) return true;
            if (!Applications.EstApplication(e.Id) || Applications.EstChemin(e.Id)) return false;
            if (!ReferenceEquals(deposes, ouvrablesPour)) { ouvrables.Clear(); ouvrablesPour = deposes; }
            bool r;
            if (!ouvrables.TryGetValue(e.Id, out r))
            {
                r = deposes.Count > 0 && deposes.TrueForAll(d => Applications.OuvrePar(e.Id, d));
                ouvrables[e.Id] = r;
            }
            return r;
        }
        readonly Dictionary<string, bool> ouvrables = new Dictionary<string, bool>();
        List<string> ouvrablesPour;

        // Icônes chargées à leur plus grande taille, puis réduites au dessin.
        ImagePixels Icone(string id)
        {
            ImagePixels img;
            if (!icones.TryGetValue(id, out img)) { img = Applications.Icone(id, Theme.DockIconeSource); icones[id] = img; }
            return img;
        }

        string Nom(string id)
        {
            string n;
            if (!noms.TryGetValue(id, out n)) { n = Applications.Nom(id); noms[id] = n; }
            return n;
        }

        // Case de l'élément dans la dernière image, à l'écran ; null si elle n'est pas montrée.
        RectF? CaseEcran(int index)
        {
            for (int i = 0; i < indexVus.Count; i++)
                if (indexVus[i] == index) { var r = casesVues[i]; return new RectF(r.G + X, r.H + Y, r.D + X, r.B + Y); }
            return null;
        }

        int XEcran(int index) { var r = CaseEcran(index); return r.HasValue ? (int)r.Value.G : BaseG; }
        int CentreEcran(int index) { var r = CaseEcran(index); return r.HasValue ? (int)((r.Value.G + r.Value.D) / 2) : BaseG; }

        // ---------- clics ----------

        void Cliquer(int i)
        {
            if (i < 0 || i >= elements.Count) return;
            bulle.Cacher();
            var e = elements[i];
            if (e.Fenetres.Count == 0) { Lancer(e); return; }
            bool active = e.Fenetres.Exists(f => f.Hwnd == fenetres.Active && !Win32.IsIconic(f.Hwnd));
            if (active) Fenetres.Reduire(e.Fenetres); else Fenetres.Montrer(e.Fenetres);
        }

        void Lancer(ElementDock e)
        {
            Applications.Lancer(e.Id);
            if (!Applications.EstApplication(e.Id)) return;
            lance = e.Id; lanceDepuis = Environment.TickCount;
            if (!animations) ArmerSignal();
            Journal.Info("Dock : lancement de " + e.Id);
            Animer();
        }

        void FinirRebond()
        {
            if (lance == null) return;
            lance = null;
            Animer();
        }

        // Hauteur du rebond : petits bonds jusqu'à la première fenêtre pour un lancement ; bonds plus hauts
        // pour une alerte, arrêtés si l'application passe devant.
        float Rebond(string id, int maintenant)
        {
            float cote = m.Icone, h = 0;
            if (id == lance)
            {
                int t = maintenant - lanceDepuis;
                if (t > DUREE_LANCEMENT_MAX) lance = null;
                else h = Math.Max(h, cote * HAUTEUR_LANCEMENT * (float)Math.Abs(Math.Sin(Math.PI * t / DUREE_BOND)));
            }
            int debut;
            if (alertes.TryGetValue(id, out debut))
            {
                float t = (maintenant - debut) / (DUREE_BOND * BONDS_ALERTE);
                if (t >= 1) alertes.Remove(id);
                else h = Math.Max(h, cote * HAUTEUR_ALERTE * Agrandissement.Rebond(t, BONDS_ALERTE));
            }
            return h;
        }

        bool EnRebond(string id) { return id == lance || alertes.ContainsKey(id); }

        // Une fenêtre clignote : son icône bondit, sauf si elle est déjà au premier plan.
        void Alerter(IntPtr fenetre)
        {
            var e = elements.Find(x => x.Fenetres.Exists(f => f.Hwnd == fenetre));
            if (e == null || fenetre == Win32.GetForegroundWindow() || alertes.ContainsKey(e.Id)) return;
            alertes[e.Id] = Environment.TickCount;
            if (!animations) ArmerSignal();
            Journal.Info("Dock : alerte de " + e.Id);
            Animer();
        }

        // Case visible sous un point de la fenêtre, agrandissement compris ; -1 sinon.
        int ElementSous(int xClient, int yClient)
        {
            for (int i = 0; i < casesVues.Count; i++)
            {
                var r = casesVues[i];
                if (xClient >= r.G && xClient < r.D && yClient >= r.H && yClient < r.B) return indexVus[i];
            }
            return -1;
        }

        void OuvrirMenu(int i)
        {
            if (i < 0 || i >= elements.Count) return;
            bulle.Cacher();
            var e = elements[i];
            var l = new List<ElementMenu>();
            var triees = new List<FenetreApp>(e.Fenetres);
            triees.Sort((a, b) => b.Ordre.CompareTo(a.Ordre));
            foreach (var f in triees)
            {
                var une = f;
                string titre = Win32.Titre(f.Hwnd);
                l.Add(ElementMenu.Ligne(Pinceau.Tronquer(titre.Length == 0 ? Nom(e.Id) : titre, Theme.Menu, 360), null,
                    delegate { Fenetres.Montrer(new List<FenetreApp> { une }); }));
            }
            if (l.Count > 0) l.Add(ElementMenu.Separation());
            string id = e.Id;
            l.Add(ElementMenu.Ligne(e.Fenetres.Count > 0 ? Langue.T("Nouvelle fenêtre", "New window") : Langue.T("Ouvrir", "Open"), null, "\uE8A7", delegate { Lancer(e); }));
            if (e.Epingle) l.Add(ElementMenu.Ligne(Langue.T("Retirer du Dock", "Remove from Dock"), null, "\uE77A", delegate { var n = new List<string>(ids); n.RemoveAll(autre => autre == id); Enregistrer(n); }));
            else l.Add(ElementMenu.Ligne(Langue.T("Garder dans le Dock", "Keep in Dock"), null, "\uE718", delegate { Enregistrer(ContenuDock.Garder(elements, id)); }));

            string cible = Applications.Cible(id);
            if (cible != null && Applications.EstChemin(cible))
                l.Add(ElementMenu.Ligne(Langue.T("Afficher dans l’Explorateur", "Show in File Explorer"), null, "\uE838", delegate { Applications.MontrerDansExplorateur(id); }));
            if (e.Fenetres.Count > 0)
            {
                var toutes = new List<FenetreApp>(e.Fenetres);
                l.Add(ElementMenu.Separation());
                l.Add(ElementMenu.Ligne(toutes.Count == 1 ? Langue.T("Fermer la fenêtre", "Close window") : Langue.T("Fermer les " + toutes.Count + " fenêtres", "Close " + toutes.Count + " windows"), null, "\uE8BB", delegate { Fenetres.Fermer(toutes); }));
            }
            menu.Ouvrir(l, XEcran(i), BaseH - Theme.BulleEcart, 220, ArmerMasque, true);
            Animer();
        }

        // ---------- corbeille ----------

        // « Corbeille », avec son contenu si elle n'est pas vide.
        string NomCorbeille()
        {
            long n, o;
            if (!CorbeilleWindows.Lire(out n, out o) || n <= 0) return NOM_CORBEILLE;
            return NOM_CORBEILLE + " · " + n + (n > 1 ? Langue.T(" éléments", " items") : Langue.T(" élément", " item"));
        }

        void OuvrirMenuCorbeille()
        {
            bulle.Cacher();
            long n, o;
            bool lue = CorbeilleWindows.Lire(out n, out o);
            var l = new List<ElementMenu>();
            l.Add(ElementMenu.Ligne(Langue.T("Ouvrir", "Open"), null, "\uE8A7", CorbeilleWindows.Ouvrir));
            var vider = ElementMenu.Ligne(Langue.T("Vider la corbeille…", "Empty Recycle Bin…"), null, "\uE74D", CorbeilleWindows.Vider);
            vider.Inactif = !lue || n <= 0;
            l.Add(vider);
            menu.Ouvrir(l, (int)Math.Round(corbeilleVue.G + X), BaseH - Theme.BulleEcart, 220, ArmerMasque, true);
            Animer();
        }

        // On surveille les dossiers de la corbeille pour savoir quand la relire.
        void VeillerCorbeille()
        {
            foreach (var d in CorbeilleWindows.Dossiers())
            {
                try
                {
                    var v = new System.IO.FileSystemWatcher(d) { NotifyFilter = System.IO.NotifyFilters.FileName | System.IO.NotifyFilters.DirectoryName };
                    System.IO.FileSystemEventHandler h = delegate { Win32.PostMessage(Hwnd, MessageCorbeille, IntPtr.Zero, IntPtr.Zero); };
                    v.Created += h; v.Deleted += h; v.Renamed += delegate { Win32.PostMessage(Hwnd, MessageCorbeille, IntPtr.Zero, IntPtr.Zero); };
                    v.EnableRaisingEvents = true;
                    veillesCorbeille.Add(v);
                }
                catch (Exception e) { Journal.Erreur("Dock : corbeille non surveillée (" + d + ") : " + e.Message); }
            }
            long n, o;
            corbeillePleine = CorbeilleWindows.Lire(out n, out o) && n > 0;
            lectureCorbeille = new LectureAPart<long>(Hwnd, MessageCorbeilleLue, CompterCorbeille, 150);
        }

        static long CompterCorbeille() { long n, o; return CorbeilleWindows.Lire(out n, out o) ? n : -1; }

        void CorbeilleChangee(long n)
        {
            bool pleine = n > 0;
            Journal.Info("Dock : corbeille relue (" + n + " élément(s))");
            if (pleine == corbeillePleine) return;
            corbeillePleine = pleine;
            icones.Remove(CorbeilleWindows.Element);   // Windows choisit l'icône pleine ou vide
            if (Visible) Redessiner();
        }

        // ---------- survol : nom, puis aperçu ----------

        int HautBulle(int index)
        {
            var r = CaseEcran(index);
            float h = r.HasValue ? Math.Min(r.Value.H, BaseH) : BaseH;
            return (int)Math.Round(h) - Theme.BulleEcart;
        }

        // Le nom suit le haut de l'icône agrandie.
        int HautBulleCorbeille() { return (int)Math.Round(Math.Min(corbeilleVue.H + Y, BaseH)) - Theme.BulleEcart; }

        void PlacerBulle()
        {
            if (survolCorbeille && bulle.Visible && !bulle.Apercu)
            {
                int bq = HautBulleCorbeille(), xq = (int)Math.Round((corbeilleVue.G + corbeilleVue.D) / 2 + X);
                if (bq != bulleBas || xq != bulleX) { bulleBas = bq; bulleX = xq; bulle.MontrerNom(NomCorbeille(), xq, bq); }
                return;
            }
            if (survol < 0 || survol >= elements.Count || !bulle.Visible || bulle.Apercu) return;
            int bas = HautBulle(survol), cx = CentreEcran(survol);
            if (bas == bulleBas && cx == bulleX) return;
            bulleBas = bas; bulleX = cx;
            bulle.MontrerNom(Nom(elements[survol].Id), cx, bas);
        }
        int bulleBas, bulleX;

        protected override void SurvolChange(string cle)
        {
            Desarmer(MINUTERIE_APERCU); Desarmer(MINUTERIE_BASCULE);
            survolCorbeille = cle == "corbeille";
            survol = cle != null && cle.StartsWith("e") ? int.Parse(cle.Substring(1)) : -1;
            // Même délai que les sous-menus : en allant vers l'aperçu, la souris traverse d'autres icônes.
            var b = etirement != Etirement.Aucun || glisse != null ? ContenuDock.Bascule.Montrer
                : ContenuDock.SurvolPendantApercu(bulle.Apercu ? bulle.ApercuDe : null, survol >= 0 && survol < elements.Count ? elements[survol].Id : null, survolCorbeille);
            if (b == ContenuDock.Bascule.Garder) { Desarmer(MINUTERIE_BULLE); return; }
            if (b == ContenuDock.Bascule.Differer) { Armer(MINUTERIE_BASCULE, Menu.DELAI_BASCULE); return; }
            MontrerSurvol();
        }

        // Montre le nom, puis l'aperçu. Hors de toute case, la bulle se cache après un court délai.
        void MontrerSurvol()
        {
            if (survolCorbeille && etirement == Etirement.Aucun && glisse == null)
            {
                survol = -1;
                Desarmer(MINUTERIE_BULLE);
                bulleBas = HautBulleCorbeille(); bulleX = (int)Math.Round((corbeilleVue.G + corbeilleVue.D) / 2 + X);
                bulle.MontrerNom(NomCorbeille(), bulleX, bulleBas);
                return;
            }
            if (survol < 0 || etirement != Etirement.Aucun || glisse != null || survol >= elements.Count) { Armer(MINUTERIE_BULLE, DELAI_BULLE); return; }
            Desarmer(MINUTERIE_BULLE);
            bulleBas = HautBulle(survol); bulleX = CentreEcran(survol);
            bulle.MontrerNom(Nom(elements[survol].Id), bulleX, bulleBas);
            if (elements[survol].Fenetres.Count > 0) Armer(MINUTERIE_APERCU, DELAI_APERCU);
        }

        // Animations désactivées : un repère fixe remplace les bonds. Un seul réveil, à la prochaine
        // extinction.
        void ArmerSignal()
        {
            int t = Environment.TickCount, attente = int.MaxValue;
            if (lance != null)
            {
                attente = DUREE_LANCEMENT_MAX - (t - lanceDepuis);
                if (attente <= 0) { lance = null; attente = int.MaxValue; }
            }
            foreach (string cle in new List<string>(alertes.Keys))
            {
                int reste = (int)(DUREE_BOND * BONDS_ALERTE) - (t - alertes[cle]);
                if (reste <= 0) alertes.Remove(cle); else attente = Math.Min(attente, reste);
            }
            if (attente != int.MaxValue) Armer(MINUTERIE_SIGNAL, attente);
        }

        void Minuterie(int id)
        {
            Desarmer(id);
            if (id == MINUTERIE_SIGNAL) { if (!animations) { ArmerSignal(); if (Visible) Redessiner(); } return; }
            if (id == MINUTERIE_BULLE) { if (survol < 0) bulle.Cacher(); return; }
            if (id == MINUTERIE_BASCULE) { MontrerSurvol(); return; }
            if (id == MINUTERIE_MASQUE) { PeutEtreCacher(); return; }
            if (id == MINUTERIE_RESSORT)
            {
                var cible = elements.Find(e => e.Id == ressort);
                if (cible != null && cible.Fenetres.Count > 0) Fenetres.Montrer(cible.Fenetres);
                return;
            }
            if (id == MINUTERIE_QUITTE) { Quitter(); return; }
            if (survol < 0 || survol >= elements.Count || elements[survol].Fenetres.Count == 0 || glisse != null) return;
            MontrerApercu(survol);
        }

        void MontrerApercu(int i)
        {
            var e = elements[i];
            var liste = new List<FenetreApp>(e.Fenetres);
            liste.Sort((a, b) => b.Ordre.CompareTo(a.Ordre));
            bulle.MontrerApercu(e.Id, Nom(e.Id), Icone(e.Id), liste, CentreEcran(i), HautBulle(i));
        }

        // La souris n'est ni sur le dock ni sur la bulle : l'agrandissement redescend.
        void Quitter()
        {
            if (surBulle) return;
            Win32.POINT c; Win32.GetCursorPos(out c);
            if (Visible && Dans(c, X, Y, Largeur, Hauteur) && Opacite(c.X - X, c.Y - Y) > 0) return;
            survole = false;
            Animer();
        }

        // ---------- glisser-déposer ----------

        // Rang d'insertion et section visée pour un point à l'écran, calculés sur le dock au repos ; -1 si le
        // point est trop loin.
        int RangDepuisEcran(int xEcran, int yEcran, out int section)
        {
            var sans = elements.FindAll(e => e != glisse);
            int debut = ContenuDock.NombreAGauche(sans);
            var m0 = Mesurer(taille, sans.Count, debut);
            var ecran = Win32.EcranPrincipal();
            int gauche = ecran.Left + (ecran.Largeur - m0.Largeur) / 2, haut = ecran.Bottom - Theme.DockEcartEcran - m0.Hauteur;
            section = ContenuDock.PRINCIPALE;
            if (yEcran < haut - m0.Case || xEcran < gauche - m0.Case || xEcran > gauche + m0.Largeur + m0.Case) return -1;
            float sep;
            var x = Cases(sans.Count, debut, m0, out sep);
            section = ContenuDock.SectionDuPoint(sep, xEcran - gauche);
            return ContenuDock.RangParCentres(x, m0.Case, xEcran - gauche);
        }

        // Élément sous un point de l'écran, dock au repos. « dans » : position dans la case, de 0 à 1.
        int ElementSousEcran(int xEcran, int yEcran, out float dans)
        {
            dans = 0;
            int debut = SeparateurAuRepos(ContenuDock.NombreAGauche(elements), elements.Count);
            var m0 = Mesurer(taille, elements.Count, debut);
            var ecran = Win32.EcranPrincipal();
            int gauche = ecran.Left + (ecran.Largeur - m0.Largeur) / 2, haut = ecran.Bottom - Theme.DockEcartEcran - m0.Hauteur;
            if (yEcran < haut || yEcran > haut + m0.Hauteur) return -1;
            float sep;
            var x = Cases(elements.Count, debut, m0, out sep);
            for (int i = 0; i < x.Length; i++)
            {
                float d = (xEcran - gauche - x[i]) / m0.Case;
                if (d >= 0 && d < 1) { dans = d; return i; }
            }
            return -1;
        }

        void ChangerVide(int rang, int icone, int section)
        {
            if (rang == rangVide && icone == surIcone && section == sectionVide) return;
            rangVide = rang; surIcone = icone; sectionVide = section;
            Disposer();
        }

        void CommencerGlisser()
        {
            glisse = elements[presse];
            presse = -1; appuye = false;
            Desarmer(MINUTERIE_APERCU);
            bulle.Cacher();
            Win32.SetCapture(Hwnd);
        }

        void SuivreGlisser()
        {
            Win32.POINT c; Win32.GetCursorPos(out c);
            int section;
            int rang = RangDepuisEcran(c.X, c.Y, out section);
            horsDock = rang < 0;
            bool corbeille = glisse.Epingle && SurCorbeille(c.X, c.Y);
            if (corbeille != depotCorbeille) { depotCorbeille = corbeille; Redessiner(); }
            volante.Montrer(Icone(glisse.Id), m.Icone, c.X - m.Icone / 2, c.Y - m.Icone / 2, horsDock && glisse.Epingle);
            ChangerVide(rang, -1, section);
        }

        void FinirGlisser(bool annule)
        {
            var e = glisse;
            int rang = rangVide, section = sectionVide;
            var visibles = elements.FindAll(x => x != glisse);
            glisse = null; rangVide = -1; surIcone = -1;
            bool corbeille = depotCorbeille; depotCorbeille = false;
            volante.Cacher();
            ArmerMasque();
            if (!annule && e != null)
            {
                // Glisser une épingle sur la corbeille la retire du dock ; l'application n'est pas
                // désinstallée.
                if (corbeille && e.Epingle) { var n = new List<string>(ids); n.RemoveAll(x => x == e.Id); Enregistrer(n); Journal.Info("Dock : retiré " + e.Id + " par la corbeille"); return; }
                if (horsDock && e.Epingle) { var n = new List<string>(ids); n.RemoveAll(x => x == e.Id); Enregistrer(n); Journal.Info("Dock : retiré " + e.Id); return; }
                if (!horsDock && rang >= 0)
                {
                    Enregistrer(ContenuDock.Ordonner(visibles, e.Id, rang, section));
                    Journal.Info("Dock : rangé " + e.Id + " au rang " + rang + (section == ContenuDock.GAUCHE ? ", section de gauche" : ", section principale"));
                    return;
                }
            }
            Disposer();
        }

        // Vrai si le point est sur la corbeille.
        bool SurCorbeille(int xEcran, int yEcran)
        {
            return corbeilleVue.D > corbeilleVue.G && xEcran >= corbeilleVue.G + X && xEcran < corbeilleVue.D + X && yEcran >= corbeilleVue.H + Y && yEcran < corbeilleVue.B + Y;
        }

        // Dépôt venu de Windows : sur une application, on ouvre les documents avec elle ; ailleurs, une case
        // vide montre où ils se rangeront.
        int SurvolDepot(List<string> deposes, int xEcran, int yEcran)
        {
            if (deposes.Count == 0) { ChangerVide(-1, -1, sectionVide); return Depot.AUCUN; }
            // Le dock envoie lui-même les fichiers à la corbeille et annonce une copie : la source ne doit
            // rien supprimer de son côté.
            bool corbeille = SurCorbeille(xEcran, yEcran);
            if (corbeille != depotCorbeille) { depotCorbeille = corbeille; Redessiner(); }
            if (corbeille) { ressort = null; Desarmer(MINUTERIE_RESSORT); ChangerVide(-1, -1, sectionVide); return Depot.COPIER; }
            bool documents = deposes.TrueForAll(d => !Applications.EstApplication(Applications.IdDepuisAnalyse(d)));
            float dans;
            int sous = ElementSousEcran(xEcran, yEcran, out dans);
            if (documents && sous >= 0)
            {
                if (dans > .15f && dans < .85f && PeutOuvrir(elements[sous], deposes))
                {
                    if (ressort != elements[sous].Id) { ressort = elements[sous].Id; Armer(MINUTERIE_RESSORT, DELAI_RESSORT); }
                    ChangerVide(-1, sous, sectionVide);
                    return Depot.COPIER;
                }
            }
            ressort = null; Desarmer(MINUTERIE_RESSORT);
            int section;
            int rang = RangDepuisEcran(xEcran, yEcran, out section);
            ChangerVide(rang, -1, section);
            return rang < 0 ? Depot.AUCUN : Depot.LIEN;
        }

        void Deposer(List<string> deposes, int xEcran, int yEcran)
        {
            int icone = surIcone, rang = rangVide, section = sectionVide;
            rangVide = -1; surIcone = -1;
            if (depotCorbeille)
            {
                depotCorbeille = false;
                if (CorbeilleWindows.Jeter(deposes)) Journal.Info("Dock : " + deposes.Count + " élément(s) mis à la corbeille");
                Disposer();
                return;
            }
            if (icone >= 0 && icone < elements.Count) { Applications.OuvrirAvec(elements[icone].Id, deposes); Disposer(); return; }
            if (rang < 0) { Disposer(); return; }
            var visibles = new List<ElementDock>(elements);
            List<string> n = null;
            foreach (var d in deposes)
            {
                string id = Applications.IdDepuisAnalyse(d);
                if (id == null) continue;
                n = ContenuDock.Ordonner(visibles, id, rang, section);
                // L'élément suivant se range juste après celui-ci : on repart de la liste que donnent les
                // nouvelles épingles.
                visibles = VisiblesDepuis(n);
                rang = visibles.FindIndex(x => x.Id == id) + 1;
                Journal.Info("Dock : épinglé " + id + (section == ContenuDock.GAUCHE ? ", section de gauche" : ", section principale"));
            }
            if (n != null) Enregistrer(n); else Disposer();
        }

        // Liste visible pour ces épingles, avec les applications ouvertes non épinglées.
        List<ElementDock> VisiblesDepuis(List<string> n)
        {
            List<string> gauche, principale;
            ContenuDock.Sections(n, out gauche, out principale);
            var l = new List<ElementDock>();
            foreach (var x in gauche) l.Add(new ElementDock { Id = x, Epingle = true, Section = ContenuDock.GAUCHE });
            foreach (var x in principale) l.Add(new ElementDock { Id = x, Epingle = true, Section = ContenuDock.PRINCIPALE });
            foreach (var x in elements) if (!x.Epingle && !n.Contains(x.Id)) l.Add(x);
            return ContenuDock.Ranger(l);
        }

        // ---------- souris : agrandissement, étirement, glisser, clic du milieu ----------

        bool SurBord(int xClient) { return !float.IsNaN(fondG) && (Math.Abs(xClient + X - fondG) < BORD_ETIREMENT || Math.Abs(xClient + X - fondD) < BORD_ETIREMENT); }

        bool SurSeparateur(int xClient) { return sepVu >= 0 && Math.Abs(xClient - sepVu) <= 4; }

        protected override IntPtr Message(int msg, IntPtr w, IntPtr l, ref bool traite)
        {
            if (msg == BarreReservee.MessageRappel) { if (Reserve != null) Reserve.Rappel(w, l); traite = true; return IntPtr.Zero; }
            if (msg == Win32.WM_SETTINGCHANGE && cadence != null && animations != Cadence.AnimationsPermises())
            {
                animations = !animations;
                if (!animations) ArmerSignal(); else Desarmer(MINUTERIE_SIGNAL);
                Animer();
            }
            if (msg == MessageImage) { if (cadence != null) cadence.Recu(); releves.Debut(); Image(); releves.Fin((int)curseurX); traite = true; return IntPtr.Zero; }
            if (msg == MessageReleves) { releves.Ecrire(System.IO.Path.Combine(Journal.Dossier, "dock_images.txt")); traite = true; return IntPtr.Zero; }
            if (msg == MessageCorbeille) { if (lectureCorbeille != null) lectureCorbeille.Demander(); traite = true; return IntPtr.Zero; }
            if (msg == MessageCorbeilleLue) { long n; if (lectureCorbeille != null && lectureCorbeille.Prendre(out n)) CorbeilleChangee(n); traite = true; return IntPtr.Zero; }
            if (msg == MessageDiagnostic)
            {
                int px = Win32.BasMot(l), py = Win32.HautMot(l);
                var im = imageCourante;
                Journal.Info("Diagnostic dock : fenêtre " + X + "," + Y + " " + Largeur + "x" + Hauteur + (Visible ? " visible" : " cachée") + (cache ? " escamotée" : "")
                    + ", fond " + (im == null ? "?" : im.FondG + "-" + im.FondD + " bas " + im.Bas) + ", survolé " + survole + ", sortie " + sortie + ", agrandi " + progresAgrandir
                    + ", cadence " + (cadence != null && cadence.Active) + ", opacité en (" + px + "," + py + ") : " + Opacite(px - X, py - Y));
                traite = true; return IntPtr.Zero;
            }
            if (msg == messageShell && messageShell != 0)
            {
                if ((long)w == HSHELL_FLASH) Alerter(l);
                return IntPtr.Zero;
            }
            Win32.POINT c;
            switch (msg)
            {
                case Win32.WM_TIMER:
                    Minuterie((int)(long)w); traite = true; break;
                case Win32.WM_SETCURSOR:
                    Win32.GetCursorPos(out c);
                    if (etirement == Etirement.Bord || (etirement == Etirement.Aucun && glisse == null && SurBord(c.X - X)))
                    { Win32.SetCursor(Win32.LoadCursor(IntPtr.Zero, Win32.IDC_SIZEWE)); traite = true; return new IntPtr(1); }
                    if (etirement == Etirement.Separateur || (etirement == Etirement.Aucun && glisse == null && SurSeparateur(c.X - X)))
                    { Win32.SetCursor(Win32.LoadCursor(IntPtr.Zero, IDC_SIZENS)); traite = true; return new IntPtr(1); }
                    break;
                case Win32.WM_LBUTTONDOWN:
                {
                    int x = Win32.BasMot(l), y = Win32.HautMot(l);
                    Win32.GetCursorPos(out c);
                    if (SurBord(x) || SurSeparateur(x))
                    {
                        etirement = SurBord(x) ? Etirement.Bord : Etirement.Separateur;
                        etirementDroite = c.X >= (fondG + fondD) / 2;
                        etirementDepart = etirement == Etirement.Bord ? c.X : c.Y;
                        etirementLargeur = m.Largeur; etirementTaille = taille;
                        Journal.Info("Dock : étirement " + (etirement == Etirement.Bord ? (etirementDroite ? "par le bord droit" : "par le bord gauche") : "par le séparateur")
                            + " depuis " + c.X + "," + c.Y + " (fond " + (int)fondG + "-" + (int)fondD + ", largeur " + m.Largeur + ")");
                        bulle.Cacher();
                        Win32.SetCapture(Hwnd);
                        Animer();
                        traite = true;
                        break;
                    }
                    presse = ElementSous(x, y); presseX = c.X; presseY = c.Y; appuye = presse >= 0;
                    appuyeCorbeille = presse < 0 && x >= corbeilleVue.G && x < corbeilleVue.D && y >= corbeilleVue.H && y < corbeilleVue.B;
                    if (appuye || appuyeCorbeille) Redessiner();
                    break;
                }
                case Win32.WM_MOUSEMOVE:
                    Win32.GetCursorPos(out c);
                    Desarmer(MINUTERIE_QUITTE);
                    if (masquageAuto && sortieVisee) Reveler();   // on peut le rattraper pendant qu'il glisse dehors
                    if (!survole) { survole = true; Animer(); }
                    if (c.X != curseurX || horsDuDock)
                    {
                        int avant = curseurX;
                        curseurX = c.X;
                        centre.Suivre(c.X, avant, horsDuDock, Ampleur, m.Case);
                        if (Ampleur > 0 || AgrandissementPermis) Animer(); else if (glisse == null) Redessiner();
                    }
                    horsDuDock = false;
                    if (etirement != Etirement.Aucun)
                    {
                        int t = etirement == Etirement.Bord
                            ? MesuresDock.TailleDepuisLargeur(etirementLargeur + 2 * (c.X - etirementDepart) * (etirementDroite ? 1 : -1), elements.Count + CASES_FIXES, (SeparateurAuRepos(ContenuDock.NombreAGauche(elements), elements.Count) >= 0 ? 1 : 0) + SEPARATEURS_FIXES)

                            : Math.Max(Theme.DockCaseMin, Math.Min(Theme.DockCaseMax, etirementTaille + (etirementDepart - c.Y)));
                        if (t != taille) { taille = t; Disposer(); }
                        traite = true;
                    }
                    else if (glisse != null) { SuivreGlisser(); traite = true; }
                    else if (presse >= 0 && ((long)w & MK_LBUTTON) != 0 && Math.Abs(c.X - presseX) + Math.Abs(c.Y - presseY) > SEUIL_GLISSER)
                    { CommencerGlisser(); SuivreGlisser(); traite = true; }
                    break;
                case Win32.WM_LBUTTONUP:
                    presse = -1;
                    if (appuye) { appuye = false; Redessiner(); }
                    if (appuyeCorbeille) { appuyeCorbeille = false; Redessiner(); }
                    if (etirement != Etirement.Aucun || glisse != null) { Win32.ReleaseCapture(); traite = true; }
                    break;
                case Win32.WM_CAPTURECHANGED:
                    if (etirement != Etirement.Aucun) FinirEtirement();
                    else if (glisse != null) FinirGlisser(false);
                    break;
                case Win32.WM_RBUTTONUP:
                {
                    int rx = Win32.BasMot(l), ry = Win32.HautMot(l);
                    if (rx >= corbeilleVue.G && rx < corbeilleVue.D && ry >= corbeilleVue.H && ry < corbeilleVue.B) { OuvrirMenuCorbeille(); traite = true; break; }
                }
                    if (ElementSous(Win32.BasMot(l), Win32.HautMot(l)) < 0) { Win32.GetCursorPos(out c); OuvrirMenuDock(c.X); traite = true; }
                    break;
                case Win32.WM_MOUSELEAVE:
                    appuye = false; presse = -1; horsDuDock = true;
                    // Entre l'icône et la bulle il y a un vide : le survol tient le temps de le traverser.
                    if (bulle.Visible && !surBulle) Armer(MINUTERIE_QUITTE, DELAI_QUITTE);
                    else if (!surBulle) { survole = false; Animer(); }
                    ArmerMasque();
                    break;
                case Win32.WM_MBUTTONUP:
                {
                    int i = ElementSous(Win32.BasMot(l), Win32.HautMot(l));
                    if (i >= 0) Lancer(elements[i]);
                    traite = true;
                    break;
                }
            }
            return IntPtr.Zero;
        }

        void FinirEtirement()
        {
            etirement = Etirement.Aucun;
            ArmerMasque();
            Reglages.Ecrire("dock.taille", taille);
            if (Reserve != null) Reserve.Changer(m.Reserve);
            Journal.Info("Dock : taille " + taille + " px, largeur " + m.Largeur + " px");
            Animer();
        }

        const long HSHELL_FLASH = 0x8006;   // HSHELL_REDRAW (6) avec le bit haut : clignotement d'une fenêtre

        public override void Dispose() { Arreter(); bulle.Dispose(); volante.Dispose(); menu.Dispose(); declencheur.Dispose(); fond.Dispose(); base.Dispose(); }
    }
}
