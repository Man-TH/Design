using System;
using System.Runtime.InteropServices;
using System.Threading;
using Design.Barre;
using Design.Capsule;
using Design.Dock;
using Design.Interface;
using Design.Lanceur;
using Design.Natif;
using Design.Widgets;

// Bibliothèques de Windows prises dans System32 seulement : par défaut, une DLL du même nom posée à côté de
// l'exécutable passerait avant.
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace Design
{
    // Point d'entrée. Sans argument, lance Design. « /quitter » arrête celui qui tourne. « /restaurer »
    // l'arrête aussi et rend la barre de Windows dans tous les cas. « /planche <fichier> » peint tous les
    // widgets sur une image.
    public static class Programme
    {
        const string INSTANCE = "Local\\Design.Instance", SIGNAL_QUITTER = "Local\\Design.Quitter";
        const int RESTART_NO_PATCH = 4, RESTART_NO_REBOOT = 8;
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int RegisterApplicationRestart(string arguments, int options);
        static BarreWindows barreWindows;

        [STAThread]
        public static int Main(string[] args)
        {
            string ordre = args.Length > 0 ? args[0].ToLowerInvariant() : "";
            if (ordre == "/planche" && args.Length == 2) return Widgets.Planche.Ecrire(args[1]);
            if (ordre != "" && ordre != "/quitter" && ordre != "/restaurer")
            {
                Journal.Erreur("Argument inconnu : " + args[0]);
                return 2;
            }
            if (ordre == "" && !VersionSuffisante(Environment.OSVersion.Version))
            {
                string texte = Langue.T("Design demande Windows 10 version 1809 (build " + BUILD_MINIMAL + ") ou plus récent ; ce poste a Windows " + Environment.OSVersion.Version + ".",
                    "Design needs Windows 10 version 1809 (build " + BUILD_MINIMAL + ") or later; this PC runs Windows " + Environment.OSVersion.Version + ".");
                Journal.Erreur(texte);
                Win32.MessageBoxW(IntPtr.Zero, texte, "Design", Win32.MB_ICONWARNING | Win32.MB_SETFOREGROUND | Win32.MB_TOPMOST);
                return 3;
            }
            bool seul;
            int code;
            using (var instance = new Mutex(true, INSTANCE, out seul))
            {
                if (ordre != "") return Arreter(seul, ordre == "/restaurer");
                if (!seul) return 1;
                AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
                {
                    Journal.Erreur("Arrêt imprévu : " + e.ExceptionObject);
                    if (barreWindows != null) barreWindows.Rendre();
                    BannieresWindows.RendreDepuis(Journal.Dossier);
                };
                code = Lancer();
            }
            // Tout est rendu et noté : on termine le processus d'un coup. Laisser le runtime s'arrêter seul
            // permettrait à un avis de Windows encore en route d'y entrer et de le faire planter (c0020001).
            if (!Sauvegarde.Vider(5000)) Journal.Erreur("Réglages encore en écriture à l'arrêt");
            Journal.Info("Arrêt achevé (code " + code + ")");
            Win32.ExitProcess((uint)code);
            return code;
        }

        // Windows 10 1809 (build 17763) apporte UniversalApiContract 7, le contrat le plus récent utilisé
        // ici. L'essai « VersionsDeWindows » le vérifie.
        public const int BUILD_MINIMAL = 17763;
        public static bool VersionSuffisante(Version v)
        {
            return v.Major > 10 || (v.Major == 10 && v.Build >= BUILD_MINIMAL);
        }

        static int Arreter(bool seul, bool restaurer)
        {
            if (!seul)
            {
                EventWaitHandle signal;
                if (EventWaitHandle.TryOpenExisting(SIGNAL_QUITTER, out signal)) { signal.Set(); signal.Dispose(); }
                using (var attente = new Mutex(false, INSTANCE))
                {
                    try { if (attente.WaitOne(10000)) attente.ReleaseMutex(); }
                    catch (AbandonedMutexException) { }
                }
            }
            if (restaurer) { new BarreWindows(Journal.Dossier, null).Rendre(); BannieresWindows.RendreDepuis(Journal.Dossier); }
            return 0;
        }

        static int Lancer()
        {
            Journal.Info("Démarrage");
            // La barre et le dock doivent répondre même quand un calcul occupe toute la machine. Seuls le dessin et la
            // souris passent devant : les lectures de fond gardent la priorité ordinaire.
            Thread.CurrentThread.Priority = ThreadPriority.AboveNormal;
            Sauvegarde.Balayer(Journal.Dossier);
            // Après un plantage, Windows relance Design : sans lui, il n'y a plus de barre du haut ni de dock. Pas de
            // relance après une mise à jour ou un redémarrage, que règle « Lancer à l'ouverture de session ».
            RegisterApplicationRestart(null, RESTART_NO_PATCH | RESTART_NO_REBOOT);
            // Version de Windows et polices retenues, en première ligne du journal.
            Journal.Info("Windows " + Environment.OSVersion.Version + " ; polices : " + Theme.TEXTE + ", " + Theme.TITRE + ", " + Theme.ICONES);
            var app = new ApplicationActive();
            var zone = new ZoneNotification(ImagePixels.DepuisIcone);
            var barre = new BarreDuHaut(app, zone);
            barreWindows = new BarreWindows(Journal.Dossier, () => zone.Fenetre);
            var ecran = Win32.EcranPrincipal();
            var reserve = new BarreReservee(barre.Hwnd, Win32.ABE_TOP, Theme.BarreHauteur);
            barre.Reserve = reserve;
            barre.Quitter = delegate { Win32.PostQuitMessage(0); };
            reserve.Placee += r => barre.Placer(r.Left, r.Top, r.Largeur, r.Hauteur);
            barre.Placer(ecran.Left, ecran.Top, ecran.Largeur, Theme.BarreHauteur);
            barre.Afficher();

            // Une demande de place écarte un instant notre zone de notification. Elle redemande les icônes
            // une fois le calme revenu (ZoneNotification.AnnoncerBientot).
            BarreReservee.Ecarter = zone.Ecarter;
            BarreReservee.Revenir = zone.Revenir;
            BarreReservee.Annoncer = zone.AnnoncerBientot;
            BarreReservee.Interceptee = zone.Interceptee;
            barreWindows.Masquer();
            reserve.Inscrire();
            zone.Demarrer(new Win32.RECT(ecran.Left, ecran.Top, ecran.Right, ecran.Top + Theme.BarreHauteur));
            var boutons = new BoutonsTaches(ImagePixels.DepuisIcone);
            boutons.Demarrer(zone.Fenetre);
            var dock = new DockFlottant();
            dock.Boutons = boutons;
            dock.Demarrer();
            BarreReservee.Attendre();   // les widgets se placent dans la zone de travail qui reste
            var lanceur = new PanneauLanceur();
            barre.Rechercher = lanceur.Basculer;
            barre.PreparerRecherche = lanceur.Anticiper;
            var capsule = new Ile();
            Journal.Echec += capsule.Echec;
            capsule.Boutons = boutons;
            capsule.Demarrer();
            barre.IleAffichee = () => capsule.Affichee;
            barre.AfficherIle = v => capsule.Affichee = v;
            var widgets = new Tableau(capsule);
            widgets.Demarrer();
            barre.RegionChangee = widgets.Repeindre;
            barre.WidgetsAffiches = () => widgets.Affiches;
            barre.AfficherWidgets = widgets.Basculer;
            barre.ModifierWidgets = widgets.Galerie;
            barre.LiaisonChangee = capsule.Reseau;
            lanceur.Commandes.AjouterDesign(barre.OuvrirArret, delegate { capsule.Affichee = !capsule.Affichee; }, delegate { widgets.Basculer(!widgets.Affiches); }, widgets.Galerie, barre.Quitter);
            var raccourci = new RaccourciLanceur(barre.Hwnd);
            barre.RaccourciAppele = delegate { if (!app.PleinEcran) lanceur.Basculer(); };
            raccourci.Demarrer();
            var session = new Demarrage();
            // Ni les épingles, ni les notes, ni l'ouverture de session, qui appartient à Windows. La disposition des widgets a
            // sa propre commande.
            var reglables = new System.Collections.Generic.List<RetourOrigine.Choix>(dock.Reglables)
            {
                RetourOrigine.Choix.Case(() => capsule.Affichee, v => capsule.Affichee = v, true),
                RetourOrigine.Choix.Case(() => capsule.NotificationsAnnoncees, v => capsule.NotificationsAnnoncees = v, true),
                RetourOrigine.Choix.Case(() => capsule.CopieAnnoncee, v => capsule.CopieAnnoncee = v, true),
                RetourOrigine.Choix.Case(() => widgets.Affiches, widgets.Basculer, true),
                RetourOrigine.Choix.Case(() => raccourci.Actif, raccourci.Activer, true),
                RetourOrigine.Choix.Case(() => BoiteArret.Rouvrir, v => BoiteArret.Rouvrir = v, true),
            };
            var origine = new RetourOrigine("design", reglables.ToArray());
            barre.Options = () => new MenusBarre.Options
            {
                Notifications = new MenusBarre.Interrupteur { Lire = () => capsule.NotificationsAnnoncees, Ecrire = v => capsule.NotificationsAnnoncees = v },
                Copie = new MenusBarre.Interrupteur { Lire = () => capsule.CopieAnnoncee, Ecrire = v => capsule.CopieAnnoncee = v },
                Raccourci = new MenusBarre.Interrupteur { Lire = () => raccourci.Actif, Ecrire = raccourci.Activer },
                Demarrage = new MenusBarre.Interrupteur { Lire = () => session.Actif, Ecrire = session.Activer },
                Touches = raccourci.Choisi, Origine = origine,
            };

            barre.PasseeDevant = capsule.RemettreDevant;   // l'île est posée sur la barre
            // La barre s'efface devant un plein écran. Hors de ce cas, on ne la relève pas à chaque
            // changement de premier plan : elle passerait devant le voile de l'outil de capture.
            Action suivre = delegate
            {
                double t0 = Chrono.Ms;
                if (app.PleinEcran) { if (barre.Visible) barre.Masquer(); dock.Escamoter(); }
                else { if (!barre.Visible) barre.Afficher(); barre.Redessiner(); dock.Montrer(); }
                double t1 = Chrono.Ms; capsule.Suivre(app.PleinEcran);
                double t2 = Chrono.Ms; widgets.Suivre(app.Nom);
                double t3 = Chrono.Ms; zone.Reaffirmer();
                // L'application active passe devant les autres, et la barre, le dock et l'île devant elle,
                // même si elle est marquée « toujours au-dessus » (AuDessus).
                if (AuDessus.Suivre(app.Fenetre, app.PleinEcran)) { barre.RemettreDevant(); capsule.RemettreDevant(); dock.RemettreDevant(); }
                double t4 = Chrono.Ms;
                if (t4 - t0 >= 60) Journal.Info(string.Format("Application active : barre et dock {0:0} ms, île {1:0} ms, cartes {2:0} ms, rang {3:0} ms", t1 - t0, t2 - t1, t3 - t2, t4 - t3));
            };
            app.Change += suivre;
            app.BureauReordonne += widgets.OrdreChange;
            // Relit l'écran à chaque avis qui peut le changer. Les surfaces ne se replacent que si l'écran ou
            // la zone de travail ont vraiment changé.
            var ecranVu = Win32.EcranPrincipal(); var zoneVue = Win32.ZoneDeTravail();
            Action relireEcran = delegate
            {
                var e = Win32.EcranPrincipal(); var z = Win32.ZoneDeTravail();
                if (e.Equals(ecranVu) && z.Equals(zoneVue)) return;
                ecranVu = e; zoneVue = z;
                Journal.Info("Affichage changé : écran " + e + ", zone de travail " + z);
                double t0 = Chrono.Ms; capsule.Replacer();
                double t1 = Chrono.Ms; dock.Replacer();
                double t2 = Chrono.Ms; widgets.Replacer();
                double t3 = Chrono.Ms;
                if (t3 - t0 >= 30) Journal.Info(string.Format("Replacement : île {0:0} ms, dock {1:0} ms, cartes {2:0} ms", t1 - t0, t2 - t1, t3 - t2));
            };
            barre.AffichageChange = relireEcran;
            reserve.Avis += relireEcran;
            dock.Reserve.Avis += relireEcran;
            reserve.PleinEcran += plein => suivre();
            dock.Reserve.PleinEcran += plein => suivre();
            // Win+T et Win+B activent la barre cachée de Windows, où l'on ne verrait rien : le dock et la barre du
            // haut prennent sa place.
            Surface.Relier(barre, dock);
            app.BarreCachee = delegate
            {
                if (app.PleinEcran) return false;
                var b = VisiteClavier.Demandee(GetAsyncKeyState(0x5B) | GetAsyncKeyState(0x5C), GetAsyncKeyState('T'), GetAsyncKeyState('B'));
                if (b == VisiteClavier.Barre.Aucune) return false;
                if (b == VisiteClavier.Barre.Dock) dock.Visiter(app.Fenetre); else barre.Visiter(app.Fenetre);
                return true;
            };
            app.Demarrer();
            barre.ArmerHeure();

            // Explorateur relancé, reconnu au fait que sa barre a changé. Notre propre annonce, elle, ne
            // change rien.
            IntPtr barreExplorateur = barreWindows.Principale();
            barre.BarreCreee = delegate
            {
                IntPtr nouvelle = barreWindows.Principale();
                if (nouvelle == IntPtr.Zero || nouvelle == barreExplorateur) return;
                barreExplorateur = nouvelle;
                barreWindows.Relancer();
                reserve.Reinscrire();
                dock.Reserve.Reinscrire();
                BarreReservee.Attendre();
                zone.Annoncer();
                boutons.Designer();
                Journal.Info("Explorateur relancé : barre de Windows remasquée, places réinscrites (zone de travail " + Win32.ZoneDeTravail() + "), icônes redemandées");
            };

            var signal = new EventWaitHandle(false, EventResetMode.AutoReset, SIGNAL_QUITTER);
            ThreadPool.RegisterWaitForSingleObject(signal, delegate { Win32.PostMessage(barre.Hwnd, Win32.WM_CLOSE, IntPtr.Zero, IntPtr.Zero); }, null, -1, true);

            Win32.MSG m;
            while (Win32.GetMessage(out m, IntPtr.Zero, 0, 0) > 0) { Win32.TranslateMessage(ref m); Win32.DispatchMessage(ref m); }

            Journal.Info("Arrêt");
            Journal.Echec -= capsule.Echec;
            app.Arreter();
            boutons.Dispose();
            zone.Dispose();
            dock.Dispose();
            capsule.Dispose();
            widgets.Dispose();
            lanceur.Dispose();
            raccourci.Dispose();
            reserve.Retirer();
            barreWindows.Rendre();
            barre.Dispose();
            return 0;
        }
    }
}
