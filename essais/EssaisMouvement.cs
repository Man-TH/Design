using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Design.Interface;
using Design.Natif;

namespace Design.Essais
{
    // Mouvement : courbes, rattrapage, calques, entrée et sortie d'un volet, et gestes propres aux menus.
    public static partial class Lanceur
    {
        static void Mouvements()
        {
            Egal(0f, Mouvement.Entree(0), "entrée : part de 0");
            Egal(1f, Mouvement.Entree(1), "entrée : arrive à 1");
            Verifier(Mouvement.Entree(.2f) > .6f, "entrée : départ vif (" + Mouvement.Entree(.2f) + " au cinquième du temps)");
            bool monte = true;
            for (int i = 1; i <= 100; i++) monte &= Mouvement.Entree(i / 100f) >= Mouvement.Entree((i - 1) / 100f);
            Verifier(monte, "entrée : jamais de recul");

            // Même chemin quelle que soit la cadence, sans dépasser la cible.
            var lent = new Rattrapage(); var vif = new Rattrapage();
            lent.Decaler(100); vif.Decaler(100);
            lent.Avancer(32, 55);
            for (int i = 0; i < 8; i++) vif.Avancer(4, 55);
            Verifier(Math.Abs(lent.Ecart - vif.Ecart) < .01f, "rattrapage : même place en 1 pas ou en 8 (" + lent.Ecart + " et " + vif.Ecart + ")");
            bool depasse = false; int pas = 0;
            while (vif.Avancer(7, 55) && pas < 1000) { pas++; depasse |= vif.Ecart < 0; }
            Verifier(!depasse && pas > 5 && pas < 60, "rattrapage : arrive sans dépasser, en " + pas + " images");
            Verifier(vif.AuRepos, "rattrapage : au repos une fois arrivé");
            var repris = new Rattrapage();
            repris.Decaler(100); repris.Avancer(10, 55);
            float vitesse = repris.Vitesse;
            repris.Decaler(50);
            Verifier(vitesse < 0 && repris.Vitesse == vitesse, "rattrapage : la vitesse survit à un changement de cible");

            // La dernière ligne d'un long menu arrive à temps, après la première.
            Verifier(Menu.Cascade(60, 0, 40) > Menu.Cascade(60, 10, 40), "cascade : les lignes se suivent");
            Egal(1f, Menu.Cascade(260, 39, 40), "cascade : tout est en place en 260 ms, même à 40 lignes");

            CheminDuSousMenu();
            DockATaille();
            NotificationsAuClavier();
            FileDeLecture();
            Lettres();
            Calques();
            var piste = new RectF(50, 0, 150, 4);
            Egal(.5f, LignesMenu.ValeurEn(piste, 100), "curseur : milieu de la piste");
            Egal(0f, LignesMenu.ValeurEn(piste, 10), "curseur : borné à gauche");
            Egal(1f, LignesMenu.ValeurEn(piste, 900), "curseur : borné à droite");
            using (var tour = new Mutex(false, "Design.Essai.Verre"))
            {
                try { tour.WaitOne(); } catch (AbandonedMutexException) { }
                try { PresenceDuVolet(); CurseurDuMenu(); MenuTropLong(); NomDuDock(); }
                finally { Mouvement.Forcer(null); tour.ReleaseMutex(); }
            }
        }

        static Win32.POINT Pt(int x, int y) { return new Win32.POINT { X = x, Y = y }; }

        static void CheminDuSousMenu()
        {
            var a = new Win32.RECT(300, 100, 500, 300);   // sous-menu à droite
            Verifier(Menu.VersSousMenu(Pt(100, 110), Pt(150, 130), a), "sous-menu : la diagonale vers son bas le garde ouvert");
            Verifier(!Menu.VersSousMenu(Pt(100, 110), Pt(102, 160), a), "sous-menu : descendre dans le menu en change");
            Verifier(!Menu.VersSousMenu(Pt(150, 110), Pt(100, 120), a), "sous-menu : s'éloigner en change");
            Verifier(!Menu.VersSousMenu(Pt(100, 110), Pt(100, 110), a), "sous-menu : souris immobile, pas de chemin");
            var b = new Win32.RECT(0, 100, 90, 300);      // à gauche, faute de place
            Verifier(Menu.VersSousMenu(Pt(200, 110), Pt(150, 130), b), "sous-menu à gauche : la diagonale le garde ouvert");
            Verifier(Menu.VersSousMenu(Pt(200, 110), Pt(100, 285), b), "sous-menu à gauche : son bord droit fait foi");
            Verifier(!Menu.VersSousMenu(Pt(200, 110), Pt(230, 130), b), "sous-menu à gauche : s'éloigner en change");
        }

        static void DockATaille()
        {
            Egal(48, Design.Dock.MesuresDock.QuiTient(48, 20, 1, 1908).Case, "dock : garde sa taille quand il tient");
            var m = Design.Dock.MesuresDock.QuiTient(64, 40, 2, 1908);
            Verifier(m.Largeur <= 1908 && m.Case < 64, "dock : réduit pour tenir (" + m.Case + " px, largeur " + m.Largeur + ")");
            Verifier(Design.Dock.MesuresDock.Pour(m.Case + 1, 40, 2).Largeur > 1908, "dock : réduit juste ce qu'il faut");
            Verifier(Design.Dock.MesuresDock.QuiTient(48, 90, 2, 1908).Case < Theme.DockCaseMin, "dock : passe sous la taille minimale plutôt que de sortir de l'écran");
            bool juste = true;
            for (int n = 20; n <= 60; n++)
            {
                int c = Design.Dock.MesuresDock.QuiTient(96, n, 2, 1908).Case;
                juste &= Design.Dock.MesuresDock.Pour(c, n, 2).Largeur <= 1908 && (c == 96 || Design.Dock.MesuresDock.Pour(c + 1, n, 2).Largeur > 1908);
            }
            Verifier(juste, "dock : la plus grande taille qui tient, de 20 à 60 icônes");
            Egal(Theme.DockAgrandissement, Design.Dock.DockFlottant.BasculerTaux(100, true), "agrandissement coché : taux d'origine si aucun n'est gardé");
            Egal(100, Design.Dock.DockFlottant.BasculerTaux(220, false), "agrandissement décoché : aucun");
            Egal(220, Design.Dock.DockFlottant.BasculerTaux(100, true), "agrandissement recoché : le taux de l'utilisateur revient");
            Reglages.Ecrire("dock.agrandissement.garde", 900);
            Egal(Theme.DockAgrandissement, Design.Dock.DockFlottant.BasculerTaux(100, true), "agrandissement recoché : taux hors bornes ignoré");
            var ouverte = Design.Dock.DockFlottant.PlaceRepere(100, 50, 4, 0); var active = Design.Dock.DockFlottant.PlaceRepere(100, 50, 4, 1);
            Verifier(ouverte.D - ouverte.G == 4 && ouverte.B - ouverte.H == 4, "dock : un point sous une application ouverte");
            Verifier(active.D - active.G >= 12 && active.B - active.H == 4 && active.G + active.D == 200, "dock : une barrette centrée sous l'application active");
            Verifier(!Design.Dock.DockFlottant.EstGlisser(40, 0, 90), "dock : une souris qui passe en cliquant ne prend pas l'icône");
            Verifier(!Design.Dock.DockFlottant.EstGlisser(3, 2, 900), "dock : une main qui tremble ne prend pas l'icône");
            Verifier(Design.Dock.DockFlottant.EstGlisser(4, -4, 400), "dock : tirer une icône la prend");
            Egal(16, Design.Dock.MesuresDock.QuiTient(48, 900, 2, 1908).Case, "dock : jamais moins de 16 px");
        }

        static void NotificationsAuClavier()
        {
            const int GAUCHE = 0x25, HAUT = 0x26, DROITE = 0x27, BAS = 0x28, TAB = 0x09, FIN = 0x23;
            Egal(-1, Barre.PanneauNotification.Voisine(-1, BAS, false, 0), "notifications au clavier : panneau vide");
            Egal(0, Barre.PanneauNotification.Voisine(-1, DROITE, false, 10), "notifications au clavier : la première touche vise la première icône");
            Egal(9, Barre.PanneauNotification.Voisine(1, BAS, false, 10), "notifications au clavier : ↓ descend d'une ligne");
            Egal(1, Barre.PanneauNotification.Voisine(9, HAUT, false, 10), "notifications au clavier : ↑ remonte");
            Egal(5, Barre.PanneauNotification.Voisine(5, BAS, false, 10), "notifications au clavier : ↓ sans icône dessous ne bouge pas");
            Egal(0, Barre.PanneauNotification.Voisine(0, GAUCHE, false, 10), "notifications au clavier : ← s'arrête au début");
            Egal(9, Barre.PanneauNotification.Voisine(0, TAB, true, 10), "notifications au clavier : Maj+Tab fait le tour");
            Egal(9, Barre.PanneauNotification.Voisine(2, FIN, false, 10), "notifications au clavier : Fin va à la dernière");
            Egal(3, Barre.PanneauNotification.Voisine(3, 0x41, false, 10), "notifications au clavier : une autre touche ne déplace rien");
        }

        // L'Explorateur peut mettre longtemps à répondre sur une barre réservée : l'interface ne l'attend jamais.
        static void BandeSansAttente()
        {
            var place = new Win32.RECT(0, 0, 1920, 1080);
            IntPtr h = Win32.CreateWindowEx(0, "STATIC", "Essai bande", 0x80000000, -3000, -3000, 10, 10, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            var ecarter = BarreReservee.Ecarter; var revenir = BarreReservee.Revenir; var annoncer = BarreReservee.Annoncer; var appeler = BarreReservee.Appeler; var interceptee = BarreReservee.Interceptee;
            var suite = new List<string>();
            int ici = Thread.CurrentThread.ManagedThreadId, ailleurs = 0, hauteur = 0, repondues = 0;
            var reponse = new ManualResetEvent(false);
            Action<string> noter = s => { lock (suite) suite.Add(s); };
            try
            {
                BarreReservee.Ecarter = delegate { noter("<"); };
                BarreReservee.Revenir = delegate { noter(">"); };
                BarreReservee.Annoncer = delegate { noter("!"); };
                BarreReservee.Appeler = delegate(int message, ref Win32.APPBARDATA d)
                {
                    noter(message.ToString());
                    if (Thread.CurrentThread.ManagedThreadId != ici) ailleurs++;
                    if (message == Win32.ABM_QUERYPOS) { reponse.WaitOne(1000); Interlocked.Increment(ref repondues); }
                    if (message == Win32.ABM_SETPOS) hauteur = d.rc.Bottom - d.rc.Top;
                    return new IntPtr(1);
                };
                Win32.RECT vue = new Win32.RECT(); int placees = 0, avis = 0;
                var b = new BarreReservee(h, Win32.ABE_BOTTOM, 70);
                b.Placee += r => { vue = r; placees++; }; b.Avis += delegate { avis++; };
                Action pomper = delegate
                {
                    Win32.MSG m;
                    while (PeekMessage(out m, h, 0, 0, 1)) if (m.message == BarreReservee.MessageRappel) b.Rappel(m.wParam, m.lParam); else Win32.DispatchMessage(ref m);
                };
                // La réponse est retenue jusqu'ici : une durée jugerait la charge de la machine.
                b.Inscrire();
                for (int i = 0; i < 20; i++) b.Changer(71 + i);
                Egal(0, Thread.VolatileRead(ref repondues), "bande : l'interface reprend la main avant la réponse");
                Egal(0, placees, "bande : rien n'est placé avant la réponse");
                reponse.Set(); BarreReservee.Attendre(); pomper();
                Egal(90, hauteur, "bande : la dernière épaisseur demandée l'emporte");
                Verifier(placees >= 1 && vue.Bottom - vue.Top == 90 && avis == placees, "bande : la place prise revient à l'interface (" + placees + " fois, " + vue + ")");
                string l = string.Join("", suite);
                Verifier(ailleurs > 0 && suite.FindAll(s => s == "2").Count <= 3, "bande : vingt demandes groupées en deux ou trois questions, sur un autre fil (" + l + ")");
                Verifier(l.StartsWith("<0>!<2>"), "bande : s'écarter, demander, revenir ; annonce après un changement, pas après une question (" + l + ")");
                lock (suite) suite.Clear();
                b.Rappel(new IntPtr(Win32.ABN_POSCHANGED), IntPtr.Zero); BarreReservee.Attendre();
                Egal("<2>", string.Join("", suite), "bande : place inchangée, une question et rien d'autre");
                b.Retirer(); b.Positionner(); BarreReservee.Attendre();
                Egal("<2><1>!", string.Join("", suite), "bande : retirée, elle ne se replace plus");

                // Demande interceptée par notre fausse barre : on s'écarte de nouveau et on la refait, sans tourner sans fin.
                int refus = 2;
                BarreReservee.Interceptee = delegate { return refus-- > 0; };
                lock (suite) suite.Clear();
                BarreReservee.Demander(Win32.ABM_SETPOS, new Win32.APPBARDATA());
                Egal("<3<3<3>!", string.Join("", suite), "bande : une demande interceptée est refaite jusqu'à passer");
                refus = int.MaxValue; lock (suite) suite.Clear();
                BarreReservee.Demander(Win32.ABM_SETPOS, new Win32.APPBARDATA());
                Egal(5, suite.FindAll(s => s == "3").Count, "bande : toujours interceptée, elle abandonne");
                BarreReservee.Interceptee = null;
                IntPtr demande = Marshal.AllocHGlobal(8);
                try
                {
                    Marshal.WriteInt32(demande, 0, 40); Marshal.WriteInt32(demande, 4, h.ToInt32());
                    Verifier(ZoneNotification.DeNous(demande, 8), "bande : notre demande est reconnue par sa fenêtre");
                    Verifier(!ZoneNotification.DeNous(demande, 4), "bande : demande tronquée, pas la nôtre");
                    Marshal.WriteInt32(demande, 4, Win32.FindWindow("Progman", null).ToInt32());
                    Verifier(!ZoneNotification.DeNous(demande, 8), "bande : la demande d'un autre programme est relayée");
                }
                finally { Marshal.FreeHGlobal(demande); }
                // Attendre laisse passer les messages envoyés à nos fenêtres : sans cela, chacun attendrait l'autre.
                var t = Stopwatch.StartNew();
                bool fini = FilBarres.Attendre(delegate { Win32.SetWindowPos(h, IntPtr.Zero, -3000, -3000, 20, 20, Win32.SWP_NOACTIVATE); }, 1500);
                Verifier(fini && t.ElapsedMilliseconds < 700, "bande : attendre ne bloque pas le fil qui déplace nos fenêtres (" + t.ElapsedMilliseconds + " ms)");
                Verifier(!FilBarres.Attendre(delegate { Thread.Sleep(300); }, 60), "bande : attente bornée");
                FilBarres.Attendre(delegate { }, 1000);
            }
            finally
            {
                BarreReservee.Ecarter = ecarter; BarreReservee.Revenir = revenir; BarreReservee.Annoncer = annoncer; BarreReservee.Appeler = appeler; BarreReservee.Interceptee = interceptee;
                Win32.DestroyWindow(h);
            }
        }

        sealed class BarreVisitee : Surface
        {
            public string Suite = ""; public bool VersLeBas;
            public string Visee { get { return CleVisee; } }
            public BarreVisitee() : base("Essai visite", false, false) { }
            protected override string PremiereVisee { get { return "b"; } }
            protected override bool OuvreVersLeBas { get { return VersLeBas; } }
            protected override string NomDeZone(string cle) { return cle == "a" ? "Écran" : cle == "b" ? "Bureau" : cle == "c" ? "Bougie" : ""; }
            protected override void Dessiner(Pinceau p)
            {
                foreach (var cle in new[] { "c", "a", "muette", "b" })   // déclarées dans le désordre
                {
                    string k = cle; float x = cle == "a" ? 0 : cle == "b" ? 20 : cle == "c" ? 40 : 10;
                    DeclarerZone(k, new RectF(x, 0, x + 10, 10), delegate { Suite += k + (ParClavier ? "!" : "?"); }, delegate { Suite += k + "m"; });
                }
            }
        }

        // Retour à l'origine : les choix de l'utilisateur sont gardés, puis rendus.
        static void RetourAuxOrigines()
        {
            int taille = 71, poses = 0, fins = 0; bool coche = false;
            var r = new RetourOrigine("essai",
                new RetourOrigine.Choix { Lire = () => taille.ToString(), Poser = v => { taille = int.Parse(v); poses++; }, Origine = "48" },
                RetourOrigine.Choix.Case(() => coche, v => { coche = v; poses++; }, true)) { Pose = delegate { fins++; } };
            Verifier(r.Possible && !r.Reprise && !r.Ligne().Inactif, "origine : proposée quand un réglage a changé");
            Verifier(r.Basculer() && taille == 48 && coche, "origine : tous les réglages y reviennent");
            string libelle = r.Ligne().Libelle;
            Verifier(r.Reprise && libelle == Langue.T("Reprendre mes réglages", "Restore my settings"), "origine : la même ligne propose ensuite de reprendre (" + libelle + ")");
            Verifier(r.Basculer() && taille == 71 && !coche, "origine : choix de l'utilisateur rendus tels quels");
            Verifier(!r.Reprise && r.Possible, "origine : de nouveau proposée");
            r.Basculer(); poses = 0; fins = 0; taille = 60;
            r.Basculer();
            Verifier(taille == 48 && poses == 1 && fins == 1, "origine : seul le réglage qui diffère est posé (" + poses + ")");
            r.Basculer(); Egal(60, taille, "origine : le dernier choix est rendu, pas un plus ancien");
            taille = 48; coche = true;
            var neuf = new RetourOrigine("essai.neuf", RetourOrigine.Choix.Case(() => coche, v => coche = v, true));
            Verifier(!neuf.Possible && neuf.Ligne().Inactif && !neuf.Basculer() && coche, "origine : rien à changer, ligne grisée");
        }

        static void PastilleEtEtiquette()
        {
            Egal(Etiquette.DELAI, Etiquette.Attente(false, false, 0), "étiquette : la première attend");
            Egal(0, Etiquette.Attente(true, false, 9000), "étiquette : déjà montrée, la suivante est immédiate");
            Egal(0, Etiquette.Attente(false, true, 100), "étiquette : partie à l'instant, la suivante est immédiate");
            Egal(Etiquette.DELAI, Etiquette.Attente(false, true, 2000), "étiquette : partie depuis longtemps, on attend de nouveau");
            int dessins = 0;
            var p = new Design.Interface.Pastille(delegate { dessins++; });
            Mouvement.Forcer(false);
            try
            {
                p.Viser(new RectF(10, 0, 30, 20));
                Verifier(p.Opacite == 1 && p.Place.G == 10 && dessins == 1, "pastille : sans animations, posée d'un coup");
                p.Viser(null); Egal(0f, p.Opacite, "pastille : sans animations, retirée d'un coup");
            }
            finally { Mouvement.Forcer(null); }
            Mouvement.Forcer(true);
            try
            {
                p.Viser(new RectF(10, 0, 30, 20)); p.Avancer(55);
                Verifier(p.Opacite > .4f && p.Opacite < .6f && p.Place.G == 10, "pastille : paraît en fondu, à sa place");
                p.Avancer(200); p.Viser(new RectF(100, 0, 150, 20));
                Verifier(p.Place.G == 10 && p.Place.D == 30, "pastille : part de l'outil quitté");
                p.Avancer(30);
                Verifier(p.Place.G > 10 && p.Place.G < 100 && p.Place.D > 30 && p.Place.D < 150, "pastille : glisse et change de largeur (" + p.Place.G + "-" + p.Place.D + ")");
                p.Avancer(2000); p.Avancer(1); Verifier(p.Place.G == 100 && p.Place.D == 150, "pastille : arrive exactement");
                p.Viser(new RectF(100, 40, 150, 70)); p.Avancer(30);
                Verifier(p.Place.H > 0 && p.Place.H < 40 && p.Place.B > 20 && p.Place.B < 70, "pastille : glisse aussi en hauteur (" + p.Place.H + "-" + p.Place.B + ")");
                int avant = dessins; p.Poser(new RectF(10, 200, 30, 220));
                Verifier(p.Opacite == 1 && p.Place.H == 200 && p.Place.G == 10 && dessins == avant, "pastille : posée d'un coup, sans glisser ni redemander d'image");
                Verifier(p.Vise(new RectF(10, 200, 30, 220)) && !p.Vise(new RectF(10, 201, 30, 220)), "pastille : reconnaît sa place");
                p.Poser(null); Verifier(p.Opacite == 0 && !p.Vise(new RectF(10, 200, 30, 220)), "pastille : retirée d'un coup");
                p.Viser(new RectF(100, 0, 150, 20)); p.Avancer(200);
                p.Viser(null); while (p.Avancer(20)) { }
                p.Viser(new RectF(500, 0, 520, 20)); Egal(500f, p.Place.G, "pastille : effacée, elle reparaît sur place, sans traverser la barre");
            }
            finally { Mouvement.Oublier(p); Mouvement.Forcer(null); }
            Verifier(Design.Barre.BarreDuHaut.EtatReseau(Liaison.SansFil, 40).Contains("40 %") && !Design.Barre.BarreDuHaut.EtatReseau(Liaison.SansFil, -1).Contains("-1"), "étiquette du réseau : signal seulement s'il est connu");
        }

        // Une fenêtre immobile : le dessin s'y déplace, les clics tombent juste, et le repos rend la taille exacte.
        sealed class SurfaceCarree : Surface
        {
            public int Clics;
            public SurfaceCarree() : base("Design.EssaiCarre", false, false) { }
            protected override void Dessiner(Pinceau p) { p.Remplir(new RectF(0, 0, Largeur, Hauteur), new Couleur(255, 0, 0, 1f)); DeclarerZone("z", new RectF(0, 0, Largeur, Hauteur), delegate { Clics++; }, null); }
        }

        static void FenetreImmobile()
        {
            var c = Surface.Cadrer(new Win32.RECT(), 100, 50, 80, 20, 0, 0);
            Egal("100,50,180,70", c.ToString(), "fenêtre immobile : sans marge, la taille exacte");
            c = Surface.Cadrer(new Win32.RECT(), 100, 50, 80, 20, 30, 10);
            Egal("70,40,210,80", c.ToString(), "fenêtre immobile : la marge de chaque côté");
            Egal(c.ToString(), Surface.Cadrer(c, 125, 45, 80, 20, 30, 10).ToString(), "fenêtre immobile : un déplacement dans la marge ne la bouge pas");
            Egal("101,40,241,80", Surface.Cadrer(c, 131, 50, 80, 20, 30, 10).ToString(), "fenêtre immobile : sortie de la marge, elle se recentre");
            var s = new SurfaceCarree();
            try
            {
                s.Placer(40, 40, 30, 20); s.Afficher(false);
                Func<string> place = delegate { Win32.RECT r; Win32.GetWindowRect(s.Hwnd, out r); return r.ToString(); };
                Egal("40,40,70,60", place(), "fenêtre immobile : au départ, la surface même");
                s.Immobiliser(100, 10);
                string large = place();
                Egal("-60,30,170,70", large, "fenêtre immobile : agrandie de sa marge");
                s.Deplacer(75, 44); s.Placer(80, 44, 24, 16);
                Egal(large, place(), "fenêtre immobile : la surface bouge et change de taille, pas la fenêtre");
                Verifier(s.X == 80 && s.Largeur == 24, "fenêtre immobile : la surface sait sa place");
                var dc = (IntPtr)typeof(Surface).GetField("dcMemoire", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(s);
                Verifier(GetPixel(dc, 140, 14) == 255 && GetPixel(dc, 163, 29) == 255 && GetPixel(dc, 139, 14) == 0 && GetPixel(dc, 164, 14) == 0 && GetPixel(dc, 110, 20) == 0,
                         "fenêtre immobile : le dessin est à sa place, l'ancien est effacé");
                // Clic au milieu de la surface, puis à son ancienne place, dans le repère de la fenêtre.
                foreach (var x in new[] { 80 + 12 + 60, 45 + 60 })
                    foreach (int m in new[] { Win32.WM_LBUTTONDOWN, Win32.WM_LBUTTONUP }) Win32.SendMessage(s.Hwnd, m, IntPtr.Zero, new IntPtr((52 - 30) << 16 | x));
                Egal(1, s.Clics, "fenêtre immobile : le clic suit le dessin, et rien ne reste à l'ancienne place");
                s.Immobiliser(0, 0);
                Egal("80,44,104,60", place(), "fenêtre immobile : au repos, la taille exacte");
            }
            finally { s.Dispose(); }
        }

        sealed class VoletPret : Volet
        {
            public VoletPret() : base("Essai prêt", false) { }
            public void Preparer() { Preparer(300, 300, 80, 40); }
            public void Ouvrir(int x) { OuvrirVolet(x, 300, 80, 40, null); }
            protected override void DessinerContenu(Pinceau p) { p.Remplir(Cadre, new Couleur(255, 255, 255, 1f)); }
        }
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Win32.POINT p);

        static void SurfacePrete()
        {
            var v = new VoletPret(); var gene = new SurfaceCarree();
            Func<int, IntPtr> sous = x => WindowFromPoint(new Win32.POINT { X = x, Y = 320 });
            Mouvement.Forcer(false);
            try
            {
                v.Preparer();
                Verifier(!v.Visible && Win32.IsWindowVisible(v.Hwnd) && sous(340) != v.Hwnd, "surface prête : montrée à Windows, invisible et traversée par la souris");
                v.Ouvrir(500);
                Verifier(v.Visible && sous(540) == v.Hwnd && sous(340) != v.Hwnd, "surface prête : paraît à la place voulue");
                v.Fermer();
                Verifier(!v.Visible && Win32.IsWindowVisible(v.Hwnd) && sous(540) != v.Hwnd, "surface prête : fermée, elle dort sans rien retenir");
                gene.Placer(480, 290, 140, 70); gene.Afficher(false);
                Verifier(sous(540) == gene.Hwnd, "surface prête : une autre fenêtre passe devant (condition)");
                v.Ouvrir(500);
                Verifier(sous(540) == v.Hwnd, "surface prête : elle se réveille devant tout");
                v.Fermer(); v.QuitterEcran();
                Verifier(!Win32.IsWindowVisible(v.Hwnd), "surface prête : retirée pour de bon devant un plein écran");
                v.Ouvrir(500);
                Verifier(sous(540) == v.Hwnd, "surface prête : rouverte après son retrait");
            }
            finally { Mouvement.Forcer(null); v.Dispose(); gene.Dispose(); }
        }

        sealed class SurfaceAppuis : Surface
        {
            public SurfaceAppuis() : base("Essai appuis", false, false) { }
            protected override void Dessiner(Pinceau p) { }
            public bool Appui(int x, int y) { return DoubleAppui(x, y); }
        }

        static void DoublesAppuis()
        {
            using (var s = new SurfaceAppuis())
            {
                Verifier(!s.Appui(100, 100) && s.Appui(102, 99), "double-clic : deux appuis au même endroit");
                Verifier(!s.Appui(102, 99), "double-clic : le troisième appui recommence le compte");
                Verifier(!s.Appui(140, 99), "double-clic : deux appuis éloignés n'en font pas un");
                Thread.Sleep(System.Windows.Forms.SystemInformation.DoubleClickTime + 60);
                Verifier(!s.Appui(140, 99), "double-clic : deux appuis espacés n'en font pas un");
            }
        }

        // Win+T et Win+B : parcours du dock et de la barre au clavier.
        static void ParcoursAuClavier()
        {
            const int G = 0x25, H = 0x26, D = 0x27, B = 0x28;
            Egal(VisiteClavier.Barre.Dock, VisiteClavier.Demandee(0x8001, 0x8001, 1), "clavier : Win+T vise le dock, malgré un B ancien");
            Egal(VisiteClavier.Barre.Haut, VisiteClavier.Demandee(0x8001, 1, 0x8001), "clavier : Win+B vise la barre, malgré un T ancien");
            Egal(VisiteClavier.Barre.Haut, VisiteClavier.Demandee(0x8000, 0, 1), "clavier : lettre déjà relâchée, encore reconnue");
            Egal(VisiteClavier.Barre.Aucune, VisiteClavier.Demandee(1, 0x8001, 0), "clavier : sans la touche Windows, rien");
            Egal(VisiteClavier.Barre.Aucune, VisiteClavier.Demandee(0x8000, 0, 0), "clavier : touche Windows seule, rien");
            var s = new BarreVisitee();
            try
            {
                s.Placer(-3000, -3000, 60, 10);
                Verifier(!s.ToucheVisite(D) && s.Visee == null, "clavier : hors visite, les touches ne sont pas prises");
                s.CommencerVisite(IntPtr.Zero);
                Egal("b", s.Visee, "clavier : entrée par la zone choisie");
                s.ToucheVisite(D); Egal("c", s.Visee, "clavier : flèche droite");
                s.ToucheVisite(D); Egal("a", s.Visee, "clavier : en boucle");
                s.ToucheVisite(G); Egal("c", s.Visee, "clavier : flèche gauche, en boucle");
                s.ToucheVisite(VisiteClavier.VK_DEBUT); Egal("a", s.Visee, "clavier : Début");
                s.ToucheVisite(D); Egal("b", s.Visee, "clavier : zone sans nom sautée");
                s.ToucheVisite(VisiteClavier.VK_FIN); Egal("c", s.Visee, "clavier : Fin");
                s.ToucheVisite('E'); Egal("a", s.Visee, "clavier : lettre, accent ignoré");
                s.ToucheVisite('B'); Egal("b", s.Visee, "clavier : lettre, premier nom suivant");
                s.ToucheVisite('B'); Egal("c", s.Visee, "clavier : même lettre, nom suivant");
                s.ToucheVisite('Z'); Egal("c", s.Visee, "clavier : lettre sans nom, visée gardée");
                s.ToucheVisite(B); Egal("", s.Suite, "clavier : bas sans effet au dock");
                s.ToucheVisite(VisiteClavier.VK_RETURN);
                Verifier(s.Suite == "c!" && s.Visee == null, "clavier : Entrée actionne et finit la visite (" + s.Suite + ")");
                s.CommencerVisite(IntPtr.Zero); s.ToucheVisite(H);
                Egal("c!bm", s.Suite, "clavier : haut ouvre le menu au dock");
                s.VersLeBas = true; s.CommencerVisite(IntPtr.Zero); s.ToucheVisite(H); s.ToucheVisite(B);
                Egal("c!bmb!", s.Suite, "clavier : bas ouvre l'élément dans la barre du haut");
                s.CommencerVisite(IntPtr.Zero); Verifier(s.MenuVisite(), "clavier : touche Menu prise pendant la visite");
                Verifier(s.Suite == "c!bmb!bm" && !s.MenuVisite(), "clavier : touche Menu, menu de la zone, puis plus rien (" + s.Suite + ")");
                s.CommencerVisite(IntPtr.Zero); s.ToucheVisite(VisiteClavier.VK_ESCAPE);
                Egal(null, s.Visee, "clavier : Échap finit la visite");
                s.CommencerVisite(IntPtr.Zero); Win32.SendMessage(s.Hwnd, Win32.WM_ACTIVATE, IntPtr.Zero, IntPtr.Zero);
                Egal(null, s.Visee, "clavier : une autre fenêtre active finit la visite");
                s.CommencerVisite(IntPtr.Zero); Egal("c", s.Visee, "clavier : le raccourci frappé de nouveau avance d'un cran");
            }
            finally { s.Dispose(); }
        }

        // Une carte n'est repeinte que si elle change ; une nouvelle disposition identique ne coûte aucun dessin.
        sealed class WidgetCompteur : Widgets.Widget
        {
            public int Peintures;
            public override string Cle { get { return "essai"; } }
            public override string Nom { get { return "Essai"; } }
            public override void Relire(DateTime t) { }
            public override void Peindre(Widgets.Scene s) { Peintures++; }
        }

        static void CarteSansRepeint()
        {
            var w = new WidgetCompteur();
            var c = new Design.Widgets.Carte("essai");
            try
            {
                c.Disposer(w, Design.Widgets.Format.Petit, -4000, -4000);
                int n = w.Peintures;
                Verifier(n > 0 && c.Visible, "carte : peinte à sa pose (condition)");
                c.Disposer(w, Design.Widgets.Format.Petit, -4000, -4000);
                Egal(n, w.Peintures, "carte : même place, aucun dessin");
                c.Disposer(w, Design.Widgets.Format.Petit, -4100, -4050);
                Verifier(w.Peintures == n && c.X == -4100 && c.Y == -4050, "carte : déplacée sans être repeinte");
                c.Disposer(w, Design.Widgets.Format.Moyen, -4100, -4050);
                Verifier(w.Peintures > n, "carte : autre taille, repeinte");
                n = w.Peintures;
                var lot = new List<KeyValuePair<Design.Widgets.Carte, Win32.POINT>>();
                c.Disposer(w, Design.Widgets.Format.Moyen, -4100, -4050, lot);
                Egal(0, lot.Count, "cartes en lot : une carte à sa place n'y entre pas");
                c.Disposer(w, Design.Widgets.Format.Moyen, -4200, -4080, lot);
                Verifier(lot.Count == 1 && c.X == -4100, "cartes en lot : la carte attend le lot");
                Design.Widgets.Carte.DeplacerLot(lot);
                var fenetres = new List<IntPtr>(); c.Fenetres(fenetres);
                Win32.RECT r, o; Win32.GetWindowRect(c.Hwnd, out r); Win32.GetWindowRect(fenetres[fenetres.Count - 1], out o);
                Verifier(r.Left == -4200 && r.Top == -4080 && c.X == -4200 && w.Peintures == n, "cartes en lot : déplacée sans être repeinte (" + r + ")");
                Verifier(o.Left < r.Left && o.Right > r.Right && o.Left + o.Right == r.Left + r.Right, "cartes en lot : l'ombre suit sa carte (" + o + ")");
            }
            finally { c.Dispose(); }
            double depuis = -1;
            Verifier(!Design.Widgets.Tableau.Reporter(false, 0, ref depuis), "repeinture : tout de suite hors animation");
            Verifier(Design.Widgets.Tableau.Reporter(true, 1000, ref depuis) && Design.Widgets.Tableau.Reporter(true, 1400, ref depuis), "repeinture : une animation passe devant");
            Verifier(!Design.Widgets.Tableau.Reporter(true, 1600, ref depuis), "repeinture : jamais retardée plus d'une demi-seconde");
            Verifier(!Design.Widgets.Tableau.Reporter(false, 1700, ref depuis) && Design.Widgets.Tableau.Reporter(true, 1800, ref depuis), "repeinture : le délai repart à l'animation suivante");
        }

        // Ordre gardé, échec isolé, un avis par réponse.
        static void FileDeLecture()
        {
            int avis = 0;
            var f = new LectureEnFile<int>(delegate { Interlocked.Increment(ref avis); });
            for (int i = 0; i < 20; i++) { int n = i; f.Ajouter(() => { if (n == 5) throw new InvalidOperationException("essai"); if (n == 0) Thread.Sleep(50); return n; }); }
            var fin = DateTime.Now.AddSeconds(3);
            while (Thread.VolatileRead(ref avis) < 19 && DateTime.Now < fin) Thread.Sleep(5);
            var lus = new List<int>(); int r;
            while (f.Prendre(out r)) lus.Add(r);
            bool ordre = lus.Count == 19 && !lus.Contains(5);
            for (int i = 1; i < lus.Count; i++) ordre &= lus[i] > lus[i - 1];
            Verifier(ordre && avis == 19, "lecture en file : dans l'ordre, un échec n'arrête pas les autres (" + lus.Count + " réponses)");
            int lectures = 0, recues = 0; bool avisIcone = false;
            var icones = new IconesApart(delegate { avisIcone = true; }, id => { Interlocked.Increment(ref lectures); Thread.Sleep(30); if (id == "panne") throw new InvalidOperationException("essai"); return id == "vide" ? null : new ImagePixels(1, 1, new byte[4]); });
            Action<Func<bool>> patienter = c => { var limite = DateTime.Now.AddSeconds(3); while (!c() && DateTime.Now < limite) Thread.Sleep(5); };
            icones.Demander("a", i => recues++); icones.Demander("a", i => recues++);
            Egal(0, recues, "icône à part : rien avant la lecture");
            patienter(() => avisIcone);
            Verifier(icones.Recevoir() && recues == 2 && lectures == 1, "icône à part : une lecture sert tous les demandeurs (" + recues + ", " + lectures + ")");
            icones.Demander("a", i => recues++);
            Verifier(recues == 3 && lectures == 1, "icône à part : ensuite donnée sans relire");
            foreach (string id in new[] { "vide", "panne" })
            {
                avisIcone = false; icones.Demander(id, i => recues++); patienter(() => avisIcone);
                bool rendue = icones.Recevoir();
                avisIcone = false; int avant = lectures; icones.Demander(id, i => recues++); patienter(() => avisIcone); icones.Recevoir();
                Verifier(!rendue && recues == 3 && lectures == avant + 1, "icône à part : lecture sans résultat (" + id + "), retentée à la demande suivante");
            }
            icones.Demander(null, i => recues++);
            Egal(3, recues, "icône à part : sans identifiant, rien");

            f.Ajouter(() => 42);
            fin = DateTime.Now.AddSeconds(3); bool repris = false;
            while (!repris && DateTime.Now < fin) { repris = f.Prendre(out r) && r == 42; Thread.Sleep(5); }
            Verifier(repris, "lecture en file : repart après s'être vidée");

            // Le nom d'un programme se lit une seule fois dans son fichier.
            string copie = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "design_nom_" + Guid.NewGuid().ToString("N") + ".exe");
            System.IO.File.Copy(System.IO.Path.Combine(Environment.SystemDirectory, "where.exe"), copie);
            string lu = ApplicationActive.NomConnu(copie, "essai.exe");
            System.IO.File.Delete(copie);
            Verifier(lu != "Essai" && ApplicationActive.NomConnu(copie, "essai.exe") == lu, "nom d'application : gardé après la première lecture (« " + lu + " »)");
        }

        static void Lettres()
        {
            var l = new List<ElementMenu> { ElementMenu.Ligne("Éteindre", null, Rien), ElementMenu.Entete("Rien"), ElementMenu.Ligne("Redémarrer", null, Rien),
                new ElementMenu { Libelle = "Renommer", Inactif = true }, ElementMenu.Ligne("Régler", null, Rien) };
            Egal(0, Menu.ParLettre(l, -1, 'e'), "lettre : sans accent ni casse");
            Egal(2, Menu.ParLettre(l, -1, 'r'), "lettre : titre sauté");
            Egal(4, Menu.ParLettre(l, 2, 'r'), "lettre répétée : ligne suivante, inactive sautée");
            Egal(2, Menu.ParLettre(l, 4, 'R'), "lettre répétée : retour au début");
            Egal(-1, Menu.ParLettre(l, 0, 'z'), "lettre absente : rien ne change");
        }

        // Une vue décalée dans une image plus grande s'efface sans toucher au reste de l'image, ni à ce qui la suit.
        static unsafe void VueEffacee()
        {
            const int L = 24, H = 6, X = 5, l = 13;
            var image = new uint[L * H + L];
            for (int i = 0; i < image.Length; i++) image[i] = 0xAAAAAAAA;
            fixed (uint* p = image) new Toile((IntPtr)(p + X), l, H, L).Effacer();
            int restes = 0, debords = 0;
            for (int i = 0; i < image.Length; i++)
            {
                bool dedans = i / L < H && i % L >= X && i % L < X + l;
                if (dedans && image[i] != 0) restes++;
                if (!dedans && image[i] != 0xAAAAAAAA) debords++;
            }
            Egal(0, restes, "vue effacée : entièrement vide");
            Egal(0, debords, "vue effacée : aucun pixel touché hors de la vue");
        }

        // Icône posée au point près : identique à la pose ordinaire quand elle tombe sur les pixels, et déplacée d'autant
        // que demandé, sans palier, quand elle tombe entre deux.
        static void IconesAuPoint()
        {
            const int C = 48;
            var source = new byte[C * C * 4];
            for (int y = 0; y < C; y++) for (int x = 0; x < C; x++)
                { int o = (y * C + x) * 4; source[o + 3] = 255; source[o] = (byte)(x * 5); source[o + 1] = (byte)(y * 5); source[o + 2] = 90; }
            var icone = new ImagePixels(C, C, source);
            var pose = Pixels(64, 64, t => new Pinceau(t).ImageAuPoint(icone, new RectF(8, 8, 56, 56), 0));
            var ordinaire = Pixels(64, 64, t => new Pinceau(t).Image(icone, new RectF(8, 8, 56, 56), 1f));
            int ecart = 0;
            for (int i = 0; i < pose.Length; i++) ecart = Math.Max(ecart, Math.Abs(pose[i] - ordinaire[i]));
            Egal(0, ecart, "icône au point près, sur les pixels : la même que d'ordinaire");
            var sombre = Pixels(64, 64, t => new Pinceau(t).ImageAuPoint(icone, new RectF(8, 8, 56, 56), .5f));
            Verifier(Math.Abs(sombre[Index(64, 40, 40)] - ordinaire[Index(64, 40, 40)] / 2) <= 1 && sombre[Index(64, 40, 40) + 3] == 255, "icône pressée au point près : assombrie, toujours pleine");

            var debord = Pixels(64, 64, t => new Pinceau(t).ImageAuPoint(icone, new RectF(-20.3f, 40.6f, 41.9f, 102.8f), 0));
            Verifier(debord[Index(64, 5, 60) + 3] == 255 && debord[Index(64, 60, 60) + 3] == 0, "icône au point près : coupée au bord de la toile");

            // Centre de gravité de l'opacité : il doit suivre la place demandée à un vingtième de pixel.
            float pireX = 0, pireL = 0;
            for (int k = 0; k <= 20; k++)
            {
                float g = 6 + k * .05f, cote = 48 + k * .13f;
                var px = Pixels(80, 80, t => new Pinceau(t).ImageAuPoint(icone, new RectF(g, 10, g + cote, 10 + cote), 0));
                double somme = 0, moment = 0;
                for (int x = 0; x < 80; x++) { int a = px[Index(80, x, 34) + 3]; somme += a; moment += a * (x + .5); }
                pireX = Math.Max(pireX, (float)Math.Abs(moment / somme - (g + cote / 2)));
                pireL = Math.Max(pireL, (float)Math.Abs(somme / 255 - cote));
            }
            Verifier(pireX < .05f, "icône au point près : à sa place (écart " + pireX + " px)");
            Verifier(pireL < .1f, "icône au point près : à sa taille (écart " + pireL + " px)");
        }

        static void Calques()
        {
            VueEffacee();
            IconesAuPoint();
            const int C = 40;
            using (var source = Calque.Creer(C, C))
            {
                new Pinceau(source.Toile).Remplir(new RectF(0, 0, C, C), new Couleur(255, 255, 255, 1f));
                var px = Pixels(C, C, t => t.Reduire(source.Toile, .5f, C / 2f, C / 2f));
                Verifier(px[Index(C, 20, 20) + 3] == 255 && px[Index(C, 12, 20) + 3] == 255, "image réduite : pleine en son centre");
                Verifier(px[Index(C, 5, 20) + 3] == 0 && px[Index(C, 20, 35) + 3] == 0, "image réduite : vide autour");
                var coin = Pixels(C, C, t => t.Reduire(source.Toile, .5f, 0, 0));
                Verifier(coin[Index(C, 2, 2) + 3] == 255 && coin[Index(C, 30, 30) + 3] == 0, "image réduite : tenue par son point fixe");
                var pose = Pixels(C, C, t => t.Superposer(source.Toile, 10, 20, 5, .5f));
                Verifier(Math.Abs(pose[Index(C, 20, 15) + 3] - 128) <= 1, "calque posé à demi : moitié d'opacité (" + pose[Index(C, 20, 15) + 3] + ")");
                Verifier(pose[Index(C, 20, 9) + 3] == 0 && pose[Index(C, 20, 20) + 3] == 0 && pose[Index(C, 4, 15) + 3] == 0, "calque posé : seulement ses lignes, décalées");
                var chrono = Stopwatch.StartNew();
                const int L = 900, H = 640;
                using (var grand = Calque.Creer(L, H))
                {
                    // Fond en dégradé : aucun aplat, le cas le plus lent.
                    new Pinceau(grand.Toile).ArrondiDegrade(new RectF(0, 0, L, H), 8, 0, 0, L, H, new[] { new Couleur(20, 30, 200, 1f), new Couleur(250, 220, 10, .3f) }, new[] { 0f, 1f });
                    Pixels(L, H, t => { chrono.Restart(); for (int i = 0; i < 20; i++) t.Reduire(grand.Toile, .96f, L / 2f, 0); chrono.Stop(); });
                    Console.WriteLine("Réduction d'une image de " + L + " × " + H + " : " + (chrono.Elapsed.TotalMilliseconds / 20).ToString("0.0") + " ms");
                }
            }
        }

        sealed class Temoin : IAnimee
        {
            public float Recu;
            public bool Avancer(float ms) { Recu += ms; return false; }
        }

        static bool FantomeVisible()
        {
            bool vu = false;
            uint moi = (uint)Process.GetCurrentProcess().Id;
            EnumWindows((h, p) =>
            {
                uint pid; GetWindowThreadProcessId(h, out pid);
                if (pid == moi && Win32.Titre(h) == "Design.Fantome" && IsWindowVisible(h)) { vu = true; return false; }
                return true;
            }, IntPtr.Zero);
            return vu;
        }

        static void PresenceDuVolet()
        {
            var v = new VoletEssai();
            try
            {
                Mouvement.Forcer(true);
                v.Ouvrir(200, 200, 300, 200);
                Verifier(v.OpaciteEntiere < .2f && v.Echelle < 1, "volet : naît transparent et plus petit (" + v.OpaciteEntiere + ", " + v.Echelle + ")");
                Verifier(Attendre(() => v.OpaciteEntiere == 1 && v.Echelle == 1), "volet : entier à la fin de son entrée");
                v.Fermer();
                Verifier(!v.Visible && !v.Ouvert, "volet fermé : sa fenêtre disparaît tout de suite");
                Verifier(FantomeVisible(), "volet fermé : son image s'efface à sa place");
                Verifier(Attendre(() => !FantomeVisible()), "volet fermé : l'image finit par partir");
                Verifier(v.OpaciteEntiere == 1 && v.Echelle == 1, "volet fermé : prêt à rouvrir");

                // Rouvert pendant sa sortie : il ne repart pas de rien.
                v.Ouvrir(200, 200, 300, 200);
                Attendre(() => v.OpaciteEntiere == 1 && v.Echelle == 1);
                v.Fermer(); v.Ouvrir(240, 200, 300, 200);
                Verifier(v.OpaciteEntiere > .5f && v.Echelle == 1 && !FantomeVisible(), "volet rouvert aussitôt : il reprend sans clignoter (" + v.OpaciteEntiere + ")");
                Attendre(() => v.OpaciteEntiere == 1);
                v.Fermer();
                Attendre(() => !FantomeVisible());

                v.Ouvrir(200, 100, 700, 500);
                Verifier(v.OpaciteEntiere < .2f && v.Echelle == 1, "grand volet : en fondu seulement");
                v.Fermer();
                Attendre(() => !FantomeVisible());

                Mouvement.Forcer(false);
                var temoin = new Temoin();
                Mouvement.Suivre(temoin);
                Verifier(temoin.Recu > 1000, "animations de Windows coupées : tout mouvement arrive aussitôt");
                v.Ouvrir(200, 200, 300, 200);
                Verifier(v.OpaciteEntiere == 1 && v.Echelle == 1, "animations de Windows coupées : volet entier d'emblée");
                v.Fermer();
                Verifier(!FantomeVisible(), "animations de Windows coupées : il part d'un coup");
            }
            finally { v.Dispose(); }
        }

        static void NomDuDock()
        {
            Mouvement.Forcer(true);
            var b = new Dock.BulleDock();
            try
            {
                b.MontrerNom("Un", 500, 300);
                int milieu = b.X + b.Largeur / 2;
                Verifier(Math.Abs(milieu - 500) <= 1, "nom du dock : paraît au-dessus de son icône (" + milieu + ")");
                Pomper(300);
                b.MontrerNom("Deux", 700, 300);
                milieu = b.X + b.Largeur / 2;
                Verifier(Math.Abs(milieu - 500) <= 2, "nom du dock : part de l'icône précédente (" + milieu + ")");
                // C'est le dock qui fait avancer sa bulle, image par image, et la pose une fois par image.
                bool recule = false; int images = 0, avant = milieu;
                while (b.Avancer(7) && images < 200)
                {
                    Egal(avant, b.X + b.Largeur / 2, "nom du dock : ne bouge qu'à la pose");
                    b.Reposer(); milieu = b.X + b.Largeur / 2;
                    if (milieu < avant) recule = true;
                    avant = milieu; images++;
                }
                b.Reposer(); milieu = b.X + b.Largeur / 2;
                Verifier(Math.Abs(milieu - 700) <= 1 && !recule && images > 5, "nom du dock : glisse jusqu'à la suivante (" + milieu + " en " + images + " images)");
                // Une fenêtre passée devant entre-temps y reste d'un nom à l'autre ; une fois refermée, la bulle repasse devant.
                using (var autre = new SurfaceCarree())
                {
                    Func<bool> dessous = delegate { for (IntPtr h = GetWindow(autre.Hwnd, GW_HWNDNEXT); h != IntPtr.Zero; h = GetWindow(h, GW_HWNDNEXT)) if (h == b.Hwnd) return true; return false; };
                    autre.Placer(20, 20, 10, 10); autre.Afficher(false);
                    b.MontrerNom("Trois", 720, 300);
                    Verifier(dessous(), "nom du dock : d'une icône à l'autre, aucun changement de rang");
                    b.Cacher();
                    b.MontrerNom("Quatre", 720, 300);
                    Verifier(!dessous(), "nom du dock : rouvert, il passe devant");
                    b.MontrerApercu("essai", "Quatre", null, new List<FenetreApp> { new FenetreApp() }, 720, 300);
                    autre.Masquer(); autre.Afficher(false);
                    Verifier(dessous(), "nom du dock : une fenêtre passe devant l'aperçu (condition)");
                    b.MontrerNom("Quatre", 720, 300);
                    Verifier(!dessous(), "nom du dock : après l'aperçu, il repasse devant");
                }
                b.Cacher();
                Attendre(() => !FantomeVisible());
                b.MontrerNom("Un", 500, 300);
                Verifier(Math.Abs(b.X + b.Largeur / 2 - 500) <= 1, "nom du dock : rouvert, il ne glisse pas depuis l'ancienne icône");
                b.Cacher();
            }
            finally { b.Dispose(); Pomper(150); }
        }

        // Menu plus long que l'écran : clavier, molette et bandes le font défiler, et ce qu'on clique est ce qu'on voit.
        static void MenuTropLong()
        {
            Egal(300, Menu.HauteurVisible(300, 700), "menu long : un menu qui tient garde sa hauteur");
            Egal(700, Menu.HauteurVisible(1500, 700), "menu long : sinon il prend toute la place");
            Egal(0f, Menu.Devoiler(200, new RectF(0, 5, 100, 32), 400, 1000), "menu long : la première ligne ramène tout en haut");
            Egal(0f, Menu.Devoiler(200, new RectF(0, 30, 100, 57), 400, 1000), "menu long : pas de bande pour quelques points cachés");
            Egal(600f, Menu.Devoiler(0, new RectF(0, 968, 100, 995), 400, 1000), "menu long : la dernière ligne va tout en bas");
            Egal(200f, Menu.Devoiler(200, new RectF(0, 300, 100, 327), 400, 1000), "menu long : une ligne déjà vue ne fait rien bouger");
            Egal(247f, Menu.Devoiler(200, new RectF(0, 600, 100, 627), 400, 1000), "menu long : une ligne plus bas se montre au-dessus de la bande");
            Egal(80f, Menu.Devoiler(200, new RectF(0, 100, 100, 127), 400, 1000), "menu long : une ligne plus haut se montre sous la bande");

            Mouvement.Forcer(false);
            var menu = new MenuTenu(); int choisi = -1; var l = new List<ElementMenu>();
            for (int i = 0; i < 90; i++) { int n = i; l.Add(ElementMenu.Ligne("Ligne " + i, null, delegate { choisi = n; })); }
            try
            {
                var ecran = Win32.EcranPrincipal();
                menu.Ouvrir(l, 300, 200, 200, null); Pomper(30);
                Verifier(menu.Hauteur <= ecran.Hauteur - 8 && menu.Y >= ecran.Top, "menu long : tient dans l'écran (" + menu.Y + ", " + menu.Hauteur + " px)");
                float ligne = (LignesMenu.HauteurListe(l) - 2 * Theme.MenuMarge) / 90;
                Action<int> cliquer = y => { foreach (int m in new[] { Win32.WM_LBUTTONDOWN, Win32.WM_LBUTTONUP }) Win32.SendMessage(menu.Hwnd, m, IntPtr.Zero, new IntPtr(y << 16 | 60)); };
                // Bande du bas : une page. La ligne cliquée ensuite se lit sur l'image, par sa place.
                cliquer(menu.Hauteur - 5); Verifier(menu.Ouvert && choisi < 0, "menu long : la bande fait défiler, elle ne choisit rien");
                float defile = menu.Hauteur - 60;
                cliquer(200); int attendue = (int)((200 + defile - Theme.MenuMarge) / ligne);
                Egal(attendue, choisi, "menu long : après défilement, le clic prend la ligne montrée");
                menu.Ouvrir(l, 300, 200, 200, null); Pomper(30);
                Win32.SendMessage(menu.Hwnd, Win32.WM_MOUSEWHEEL, new IntPtr(-240 << 16), new IntPtr((menu.Y + 200) << 16 | (menu.X + 60)));
                cliquer(200); Egal((int)((200 + 6 * ligne - Theme.MenuMarge) / ligne), choisi, "menu long : la molette avance de trois lignes par cran");
                menu.Ouvrir(l, 300, 200, 200, null); Pomper(30);
                Win32.SendMessage(menu.Hwnd, Win32.WM_KEYDOWN, new IntPtr(0x23), IntPtr.Zero);
                cliquer(menu.Hauteur - 15); Egal(89, choisi, "menu long : Fin montre la dernière ligne");
                menu.Ouvrir(l, 300, 200, 200, null); Pomper(30); choisi = -1;
                cliquer(15); Egal(0, choisi, "menu long : rouvert, il repart du haut");
            }
            finally { menu.Dispose(); Mouvement.Forcer(true); Pomper(100); }
        }

        static void CurseurDuMenu()
        {
            Mouvement.Forcer(true);
            var menu = new MenuTenu();
            float valeur = .2f; int voisin = 0;
            menu.Voisin = delegate(int p) { voisin = p; };
            var ligne = ElementMenu.Curseur("Volume", new Reglette { Lire = () => valeur, Ecrire = v => valeur = v, Dire = v => (int)Math.Round(v * 100) + " %" });
            var l = new List<ElementMenu> { ElementMenu.Ligne("Couper", null, Rien), ligne };
            try
            {
                menu.Ouvrir(l, 300, 200, 200, null);
                Pomper(60);
                var r = LignesMenu.Lignes(new RectF(0, 0, menu.Largeur, menu.Hauteur), l)[1];
                var piste = LignesMenu.Piste(r, ligne, false);
                Verifier(piste.D - piste.G > 80, "curseur : piste assez longue pour viser (" + (piste.D - piste.G) + " px)");
                int x = (int)(piste.G + (piste.D - piste.G) * .75f), y = (int)((r.H + r.B) / 2);
                Win32.SendMessage(menu.Hwnd, Win32.WM_LBUTTONDOWN, IntPtr.Zero, new IntPtr(y << 16 | x));
                Verifier(Math.Abs(valeur - .75f) < .02f, "curseur : un clic sur la piste pose la valeur (" + valeur + ")");
                Win32.SendMessage(menu.Hwnd, Win32.WM_MOUSEMOVE, IntPtr.Zero, new IntPtr(y << 16 | (int)piste.G));
                Verifier(valeur < .02f, "curseur : tiré, il suit la souris (" + valeur + ")");
                Win32.SendMessage(menu.Hwnd, Win32.WM_LBUTTONUP, IntPtr.Zero, new IntPtr(y << 16 | (int)piste.G));
                Verifier(menu.Ouvert, "curseur : le menu reste ouvert");
                valeur = .5f;
                Action<int> touche = vk => Win32.SendMessage(menu.Hwnd, Win32.WM_KEYDOWN, new IntPtr(vk), IntPtr.Zero);
                touche(VK_BAS); touche(VK_DROITE);
                Egal(1, voisin, "menu : → sur une ligne simple passe au titre voisin");
                touche(VK_BAS); touche(VK_GAUCHE);
                Verifier(Math.Abs(valeur - .45f) < .001f && voisin == 1, "curseur : ← le baisse d'un pas, sans quitter le menu (" + valeur + ")");
            }
            finally { menu.Dispose(); Pomper(200); }
        }
    }
}
