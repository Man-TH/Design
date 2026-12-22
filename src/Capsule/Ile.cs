using System;
using System.Collections.Generic;
using Design.Interface;
using Design.Natif;

namespace Design.Capsule
{
    // L'île, au centre de la barre. Elle montre l'activité la plus utile du moment et les annonces brèves de
    // Windows, puis se replie. Un clic l'ouvre, ou ouvre ce qu'annonce
    // l'alerte. Elle disparaît en plein écran. Les changements de forme suivent un ressort.
    public sealed partial class Ile : Surface
    {
        public static readonly int MessageImage = Win32.RegisterWindowMessage("Design.Capsule.Image");
        static readonly int MessageEchec = Win32.RegisterWindowMessage("Design.Capsule.Echec");
        readonly Queue<KeyValuePair<string, string>> echecs = new Queue<KeyValuePair<string, string>>();
        static readonly int MessageIcone = Win32.RegisterWindowMessage("Design.Capsule.Icone");
        static readonly int MessageMedia = Win32.RegisterWindowMessage("Design.Capsule.Media");
        const int MINUTERIE_SECONDE = 1, MINUTERIE_EGALISEUR = 2, MINUTERIE_PRESENTATION = 4;
        public const int EGALISEUR_MS = 80, LIGNES_MAX = 3;
        const int VK_ESCAPE = 0x1B;

        internal enum Onglet { Musique, Activites }

        readonly Media media;
        readonly SourcesIle sources;
        Cadence cadence;
        bool animations = Cadence.AnimationsPermises();
        int resteMolette;
        Ressort l, h, haut, rayon;
        float reponse = FormesCapsule.OUVRIR_REPONSE, amorti = FormesCapsule.OUVRIR_AMORTI;
        float depart;                    // largeur au début du changement de forme, pour le fondu
        EtatCapsule etat = EtatCapsule.Cachee;
        FormeCapsule visee;
        Presentation pres = new Presentation();
        bool pleinEcran, ouverte, active, enLecture, affichee = Reglages.Entier("ile.affichee", 1) != 0;
        readonly Menu menu = new Menu();
        Onglet onglet = Onglet.Musique;
        DateTime dernierTic = DateTime.MinValue, lectureDepuis = DateTime.MinValue, pauseDepuis = DateTime.MinValue;
        int defile;                      // première ligne montrée de la liste des activités (molette)
        float phase;
        ImagePixels pochetteSource, pochetteGrande, pochetteMini, iconeSource;
        string sourceIcone;
        Couleur? teinte;   // teinte de la pochette ou, sans elle, l'accent
        int centre, hautEcran;

        internal override string NomLu { get { return Langue.T("Île active", "Live island"); } }

        protected override string NomDeZone(string cle)
        {
            if (cle.StartsWith("source:", StringComparison.Ordinal)) { var s = media.Etat.Sources.Find(x => "source:" + x.Cle == cle); return s == null ? "" : global::Design.Natif.Applications.Nom(s.Source); }
            switch (cle)
            {
                case "dehors": return "";
                case "piste": return Langue.T("Position de lecture", "Playback position");
                case "precedent": return Langue.T("Morceau précédent", "Previous track");
                case "suivant": return Langue.T("Morceau suivant", "Next track");
                case "lecture": return media.Etat.EnLecture ? "Pause" : Langue.T("Lecture", "Play");
                default: return null;
            }
        }

        public Ile() : base("Design.Capsule", true, false)
        {
            IntPtr fenetre = Hwnd;
            media = new Media(delegate { Win32.PostMessage(fenetre, MessageMedia, IntPtr.Zero, IntPtr.Zero); });
            iconesSources = new IconesApart(delegate { Win32.PostMessage(fenetre, MessageIcone, IntPtr.Zero, IntPtr.Zero); }, id => Applications.IconeApart(id, Media.POCHETTE));
            sources = new SourcesIle(fenetre);
            sources.Change += delegate { Appliquer(); Redessiner(); };
            sources.Recue += n => { bannieres.Assurer(n.Identifiant); if (NotificationVue != null) NotificationVue(n); };
        }

        // Les bannières de Windows ne sont coupées que si l'île les remplace vraiment : affichée, et capable
        // de lire chaque notification.
        readonly BannieresWindows bannieres = new BannieresWindows(Journal.Dossier);
        void AccorderBannieres()
        {
            if (affichee && sources.NotificationsAnnoncees) bannieres.Couper(); else bannieres.Rendre();
        }

        public EtatCapsule Etat { get { return etat; } }

        // Pour les widgets : lecture en cours, commandes et notifications.
        public event Action MediaVue;
        public event Action<NotificationRecue> NotificationVue;
        public EtatMedia MediaEtat { get { return media.Etat; } }
        public void MediaBasculer() { media.Basculer(); }
        public void MediaPrecedent() { media.Precedent(); }
        public void MediaSuivant() { media.Suivant(); }

        // Progressions et pastilles reçues par la barre, partagées avec le dock.
        public BoutonsTaches Boutons { set { sources.Boutons = value; } }

        public void Demarrer()
        {
            cadence = new Cadence(Hwnd, MessageImage);
            LireEcran();
            visee = FormesCapsule.Forme(EtatCapsule.Vide);
            l = new Ressort(visee.L); h = new Ressort(visee.H); haut = new Ressort(visee.Haut); rayon = new Ressort(visee.Rayon);
            depart = visee.L;
            media.Demarrer();
            sources.Demarrer();
            AccorderBannieres();
            Appliquer();
        }

        // L'île s'efface avec la barre devant un plein écran, et revient au-dessus d'elle.
        public void Suivre(bool plein)
        {
            if (plein == pleinEcran) return;
            pleinEcran = plein;
            Appliquer();
            RemettreDevant();
        }


        // Montre ou masque l'île, au choix de l'utilisateur ; gardé dans les réglages.
        public bool Affichee
        {
            get { return affichee; }
            set
            {
                if (value == affichee) return;
                affichee = value;
                Reglages.Ecrire("ile.affichee", value ? 1 : 0);
                Journal.Info("Île : " + (value ? "affichée" : "masquée"));
                if (!value) ouverte = false;
                AccorderBannieres();
                Appliquer();
            }
        }

        // Notifications et texte copié, réglés depuis le menu de la barre. Sans l'île, Windows retrouve ses
        // bannières.
        public bool NotificationsAnnoncees
        {
            get { return sources.NotificationsAnnoncees; }
            set { sources.AnnoncerNotifications(value); AccorderBannieres(); }
        }
        public bool CopieAnnoncee { get { return sources.CopieAnnoncee; } set { sources.CopieAnnoncee = value; } }

        // Abonné à Journal.Echec, appelé de tout fil : montre un refus de Windows en bannière. Si l'île est
        // masquée, une boîte de Windows la remplace.
        public void Echec(string titre, string detail)
        {
            lock (echecs) echecs.Enqueue(new KeyValuePair<string, string>(titre, detail));
            Win32.PostMessage(Hwnd, MessageEchec, IntPtr.Zero, IntPtr.Zero);
        }

        void MontrerEchecs()
        {
            while (true)
            {
                KeyValuePair<string, string> e;
                lock (echecs) { if (echecs.Count == 0) return; e = echecs.Dequeue(); }
                if (affichee && !pleinEcran) { sources.Echec(e.Key, e.Value); continue; }
                var t = e;
                System.Threading.ThreadPool.QueueUserWorkItem(delegate { Win32.MessageBoxW(IntPtr.Zero, t.Value, t.Key, Win32.MB_ICONWARNING | Win32.MB_SETFOREGROUND | Win32.MB_TOPMOST); });
            }
        }

        // Réseau perdu ou retrouvé, signalé par la barre.
        public void Reseau(Liaison avant, Liaison apres) { sources.Reseau(avant, apres); }

        void OuvrirMenuIle()
        {
            var m = media.Etat;
            var l = ElementsMenu(m, sources.Recents.Count,
                delegate { if (!string.IsNullOrEmpty(m.Source)) Fenetres.MontrerOuLancer(m.Source); }, MediaBasculer, MediaSuivant,
                delegate { OuvrirSur(Onglet.Activites); }, delegate { sources.OublierTout(); }, delegate { Affichee = false; }, media.Choisir);
            menu.Ouvrir(l, centre - 120, hautEcran + Theme.BarreHauteur + 4, 240, null);
        }

        // Menu du clic droit : la lecture et ses sessions, les activités récentes, puis « Masquer ».
        public static List<ElementMenu> ElementsMenu(EtatMedia m, int recents, Action ouvrirMedia, Action basculerMedia,
            Action suivant, Action voirRecents, Action oublierRecents, Action masquer, Action<string> choisir)
        {
            var l = new List<ElementMenu>();
            if (m != null && m.Sources.Count > 1 && choisir != null)
            {
                var sources = new List<ElementMenu>();
                foreach (var s in m.Sources)
                {
                    string cle = s.Cle;
                    string titre = s.Titre.Length > 0 ? " · " + s.Titre : "";
                    sources.Add(ElementMenu.Case(global::Design.Natif.Applications.Nom(s.Source) + titre + (s.EnLecture ? Langue.T(" · en lecture", " · playing") : ""), s.Cle == m.Cle, delegate { choisir(cle); }));
                }
                var sur = ElementMenu.Sous(Langue.T("Lecture sur", "Playing on"), "\uE8D6", sources);
                if (!string.IsNullOrEmpty(m.Source)) sur.Detail = Pinceau.Tronquer(global::Design.Natif.Applications.Nom(m.Source), Theme.Raccourci, 120);
                l.Add(sur);
            }
            if (m != null && m.Present)
            {
                if (!string.IsNullOrEmpty(m.Source)) l.Add(ElementMenu.Ligne(Langue.T("Ouvrir ", "Open ") + global::Design.Natif.Applications.Nom(m.Source), null, "\uE8A7", ouvrirMedia));
                if (m.PeutBasculer) l.Add(ElementMenu.Ligne(m.EnLecture ? "Pause" : Langue.T("Lecture", "Play"), null, m.EnLecture ? "\uE769" : "\uE768", basculerMedia));
                if (m.PeutSuivant) l.Add(ElementMenu.Ligne(Langue.T("Morceau suivant", "Next track"), null, "\uE893", suivant));
                l.Add(ElementMenu.Separation());
            }
            if (recents > 0)
            {
                var voir = ElementMenu.Ligne(Langue.T("Activités récentes", "Recent activity"), null, "\uE81C", voirRecents);
                voir.Detail = recents.ToString();   // un nombre, pas une touche
                l.Add(voir);
                l.Add(ElementMenu.Ligne(Langue.T("Oublier les activités récentes", "Clear recent activity"), null, "\uE894", oublierRecents));
                l.Add(ElementMenu.Separation());
            }
            l.Add(ElementMenu.Ligne(Langue.T("Masquer l’île active", "Hide live island"), null, "\uED1A", masquer));
            return l;
        }

        // ---------- activités, état et forme ----------

        // Activités durables du moment, lecture comprise.
        List<Activite> Durables(DateTime maintenant)
        {
            var d = new List<Activite>(sources.Durables);
            var m = media.Etat;
            if (m.Present && (m.EnLecture || Activites.PauseVisible(pauseDepuis, maintenant)))
                d.Add(new Activite { Genre = Genre.Lecture, Cle = "lecture", Titre = m.Titre, Detail = m.Artiste, Image = pochetteMini ?? iconeSource, Pause = !m.EnLecture, Debut = m.EnLecture ? lectureDepuis : pauseDepuis });
            return d;
        }

        // Activités de l'île ouverte : celles en cours, puis les récentes.
        List<Activite> Listees() { return Activites.Lister(sources.Durables, sources.Recents); }

        void Appliquer()
        {
            var maintenant = DateTime.Now;
            var d = Durables(maintenant);
            pres = Activites.Presenter(d, sources.Alerte, maintenant, pleinEcran || !affichee, ouverte);
            // L'activité ouverte vient de finir : on passe à ce qui reste.
            if (ouverte && onglet == Onglet.Musique && !media.Etat.Present) onglet = Montree();
            var e = pres.Etat;
            int listees = Listees().Count;
            defile = Activites.Defilement(defile, listees, LIGNES_MAX);
            int lignes = e == EtatCapsule.Ouverte && onglet == Onglet.Activites ? Math.Max(1, Math.Min(LIGNES_MAX, listees)) : 0;
            var f = FormesCapsule.Forme(e, lignes);
            if (e != etat || f.L != visee.L || f.H != visee.H || f.Haut != visee.Haut)
            {
                if (e != etat) Journal.Info("Capsule : " + Nom(e, pres.Principale));
                var precedent = etat;
                etat = e;
                if (e == EtatCapsule.Cachee) { cadence.Arreter(); if (Visible) Masquer(); visee = f; ArmerTics(); return; }
                bool grandit = FormesCapsule.Grandit(visee, f);
                reponse = grandit ? FormesCapsule.OUVRIR_REPONSE : FormesCapsule.FERMER_REPONSE;
                amorti = grandit ? FormesCapsule.OUVRIR_AMORTI : FormesCapsule.FERMER_AMORTI;
                if (precedent == EtatCapsule.Cachee) { l = new Ressort(f.L); h = new Ressort(f.H); haut = new Ressort(f.Haut); rayon = new Ressort(f.Rayon); depart = f.L; }
                else { depart = l.Valeur; l.Cible = f.L; h.Cible = f.H; haut.Cible = f.Haut; rayon.Cible = f.Rayon; }
                visee = f;
                if (!cadence.Active) dernierTic = DateTime.Now;
                if (animations) cadence.Demarrer();
            }
            if (e == EtatCapsule.Cachee) return;
            ArmerTics();
            var t = Activites.ProchainChangement(d, sources.Alerte, maintenant);
            if (t != DateTime.MaxValue) Armer(MINUTERIE_PRESENTATION, (int)Math.Min(int.MaxValue - 1, Math.Ceiling((t - maintenant).TotalMilliseconds)) + 1);
            else Desarmer(MINUTERIE_PRESENTATION);
            Image();
        }

        string Nom(EtatCapsule e, Activite a)
        {
            switch (e)
            {
                case EtatCapsule.Cachee: return affichee ? "cachée (plein écran)" : "cachée (masquée)";
                case EtatCapsule.Vide: return "vide";
                case EtatCapsule.Lecture: return "lecture";
                case EtatCapsule.Compacte: return "compacte (" + (a == null ? "?" : SourcesIle.Nom(a.Genre)) + ")";
                case EtatCapsule.Alerte: return "alerte (" + (a == null ? "?" : SourcesIle.Nom(a.Genre)) + ")";
                default:
                    if (onglet == Onglet.Musique) return "ouverte sur la lecture";
                    // On note les genres, jamais un titre ni un texte, qui peuvent être privés.
                    var noms = new List<string>();
                    foreach (var x in Listees()) { if (noms.Count == 6) { noms.Add("…"); break; } noms.Add(SourcesIle.Nom(x.Genre)); }
                    return "ouverte sur les activités (" + (noms.Count == 0 ? "rien" : string.Join(", ", noms)) + ")";
            }
        }

        void LireEcran() { var e = Win32.EcranPrincipal(); centre = (e.Left + e.Right) / 2; hautEcran = e.Top; }

        // Écran changé : l'île se recentre.
        public void Replacer() { LireEcran(); Image(); }

        // Une image : avance les ressorts et place la fenêtre, agrandie pendant le mouvement, ajustée au
        // repos.
        void Image()
        {
            if (etat == EtatCapsule.Cachee) return;
            var maintenant = DateTime.Now;
            float dt = dernierTic == DateTime.MinValue ? 0 : (float)Math.Min(.05, Math.Max(0, (maintenant - dernierTic).TotalSeconds));
            dernierTic = maintenant;
            if (!animations)
            {
                l = new Ressort(visee.L); h = new Ressort(visee.H);
                haut = new Ressort(visee.Haut); rayon = new Ressort(visee.Rayon);
            }
            l.Avancer(dt, reponse, amorti); h.Avancer(dt, reponse, amorti);
            haut.Avancer(dt, reponse, amorti); rayon.Avancer(dt, reponse, amorti);
            bool repos = l.AuRepos && h.AuRepos && haut.AuRepos && rayon.AuRepos;
            bool grand = etat == EtatCapsule.Ouverte || etat == EtatCapsule.Alerte;
            int marge = repos && !grand ? Theme.CapsuleOmbreFlou * 3 / 2 + 2 : Theme.CapsuleOmbreOuverteFlou * 3 / 2 + 4;
            int bas = repos && !grand ? Theme.CapsuleOmbreDecalage : Theme.CapsuleOmbreOuverteDecalage;
            float cote = Cote();
            float largeur = repos ? l.Valeur + 2 * cote : Math.Max(Theme.CapsuleOuverteL, l.Valeur + 2 * cote) + 24;
            float hauteur = repos ? haut.Valeur + h.Valeur : Theme.CapsuleRentreeHaut + Theme.CapsuleOuverteHMax + 8;
            // Place des puces de sessions sous l'île.
            if (repos && etat == EtatCapsule.Ouverte && onglet == Onglet.Musique && media.Etat.Sources.Count > 1) hauteur = Math.Max(hauteur, haut.Valeur + h.Valeur + Theme.CapsuleOngletsBas);
            int wl = (int)Math.Ceiling(largeur) + marge * 2, wh = (int)Math.Ceiling(hauteur) + marge + bas;
            Placer(centre - wl / 2, hautEcran, wl, wh);
            if (!Visible) Afficher(false);
            if (repos) cadence.Arreter();
        }

        // Place prise de chaque côté par les bulles et le point du micro.
        float Cote()
        {
            float c = 0;
            bool compacte = etat == EtatCapsule.Lecture || etat == EtatCapsule.Compacte;
            if (compacte && pres.Secondaires.Count > 0) c += Theme.CapsuleBulleEcart + Theme.CapsuleRentreeH;
            if (sources.Micro.Count > 0 || sources.Camera.Count > 0) c += Theme.CapsulePoint + 8;
            return c;
        }

        // ---------- minuteries : temps affiché, égaliseur, fin d'une alerte ----------

        void ArmerTics()
        {
            var maintenant = DateTime.Now;
            var m = media.Etat;
            if (etat == EtatCapsule.Ouverte && onglet == Onglet.Musique && m.EnLecture && m.Duree > TimeSpan.Zero)
                Armer(MINUTERIE_SECONDE, 1000 - (int)(m.PositionA(maintenant).TotalMilliseconds % 1000) + 1);
            else Desarmer(MINUTERIE_SECONDE);
            if (animations && etat == EtatCapsule.Lecture && m.EnLecture) Armer(MINUTERIE_EGALISEUR, EGALISEUR_MS); else Desarmer(MINUTERIE_EGALISEUR);
        }

        void Armer(int minuterie, int delai) { Win32.SetTimer(Hwnd, new IntPtr(minuterie), (uint)Math.Max(1, delai), IntPtr.Zero); }
        void Desarmer(int minuterie) { Win32.KillTimer(Hwnd, new IntPtr(minuterie)); }

        protected override IntPtr Message(int msg, IntPtr w, IntPtr lp, ref bool traite)
        {
            if (msg == Win32.WM_SETTINGCHANGE && cadence != null && animations != Cadence.AnimationsPermises())
            {
                animations = !animations;
                ArmerTics(); Image();
            }
            if (msg == MessageImage) { cadence.Recu(); Image(); traite = true; return IntPtr.Zero; }
            if (msg == MessageMedia) { traite = true; MediaChange(); return IntPtr.Zero; }
            if (msg == MessageIcone) { traite = true; if (iconesSources.Recevoir()) { Appliquer(); Redessiner(); } return IntPtr.Zero; }
            if (msg == MessageEchec) { traite = true; MontrerEchecs(); return IntPtr.Zero; }
            if (sources.Message(msg, w, lp)) { traite = true; return IntPtr.Zero; }
            if (msg == Win32.WM_TIMER)
            {
                traite = true;
                int id = (int)w;
                if (id == MINUTERIE_SECONDE)
                {
                    Desarmer(MINUTERIE_SECONDE);
                    Appliquer();
                    Redessiner();
                }
                else if (id == MINUTERIE_EGALISEUR) { phase += EGALISEUR_MS / 1000f; Redessiner(); }
                else if (id == MINUTERIE_PRESENTATION) { Desarmer(MINUTERIE_PRESENTATION); Appliquer(); Redessiner(); }
                return IntPtr.Zero;
            }
            if (msg == Win32.WM_ACTIVATE) active = ((long)w & 0xFFFF) != Win32.WA_INACTIVE;
            return IntPtr.Zero;
        }

        void MediaChange()
        {
            if (MediaVue != null) MediaVue();
            var m = media.Etat;
            var maintenant = DateTime.Now;
            if (m.EnLecture && !enLecture) lectureDepuis = maintenant;
            if (!m.EnLecture && enLecture) pauseDepuis = maintenant;
            enLecture = m.EnLecture;
            if (!ReferenceEquals(m.Pochette, pochetteSource))
            {
                pochetteSource = m.Pochette;
                pochetteGrande = m.Pochette == null ? null : m.Pochette.Arrondie(Theme.CapsulePochetteRayon);
                pochetteMini = m.Pochette == null ? null : m.Pochette.Reduite(Theme.CapsuleMini).Arrondie(Theme.CapsuleMiniRayon);
                teinte = FormesCapsule.Teinte(m.Pochette);
            }
            // Sans pochette, l'icône de l'application.
            if (m.Source != sourceIcone)
            {
                sourceIcone = m.Source;
                iconeSource = null;
                string source = m.Source;
                iconesSources.Demander(source, i => { if (source == sourceIcone) iconeSource = i.Reduite(Theme.CapsuleMini).Arrondie(Theme.CapsuleMiniRayon); });
            }
            Appliquer();
            Redessiner();
        }

        // ---------- gestes ----------

        void Ouvrir() { OuvrirSur(null); }

        // L'île s'ouvre sur l'activité qu'elle montre, une bulle sur la sienne ; sans rien en cours, sur les
        // activités récentes.
        void OuvrirSur(Onglet? choisi)
        {
            if (ouverte) { if (choisi.HasValue) Choisir(choisi.Value); return; }
            ouverte = true;
            defile = 0;
            sources.Effacer();
            onglet = choisi.HasValue ? choisi.Value : Montree();
            PrendreClavier();
            Appliquer();
        }

        Onglet Montree() { return VueDOuverture(etat == EtatCapsule.Lecture, media.Etat.Present); }

        // Vue d'ouverture : la lecture si une session existe, sinon les activités.
        internal static Onglet VueDOuverture(bool lectureMontree, bool sessionPresente)
        {
            return lectureMontree || sessionPresente ? Onglet.Musique : Onglet.Activites;
        }

        void Fermer()
        {
            if (!ouverte) return;
            ouverte = false; resteMolette = 0;
            Appliquer();
        }

        // Clic sur l'île : une alerte ouvre ce qu'elle annonce, une demande d'attention montre la fenêtre,
        // une progression ouvre la liste. Sinon l'île s'ouvre.
        void ClicCorps()
        {
            var a = pres.Principale;
            if (a != null && a.EstAlerte && (etat == EtatCapsule.Alerte || etat == EtatCapsule.Compacte))
            {
                sources.Effacer();
                if (a.Ouvrir != null) { a.Ouvrir(); return; }
            }
            else if (etat == EtatCapsule.Compacte && a != null && a.Genre == Genre.Attention && a.Ouvrir != null) { a.Ouvrir(); return; }
            else if (etat == EtatCapsule.Compacte && a != null && a.Genre == Genre.Progression) { OuvrirSur(Onglet.Activites); return; }
            Ouvrir();
        }

        void ClicBulle(Activite a)
        {
            if (a.Genre == Genre.Lecture) OuvrirSur(Onglet.Musique);
            else if (a.Genre == Genre.Attention && a.Ouvrir != null) a.Ouvrir();
            else OuvrirSur(Onglet.Activites);
        }

        protected override void Desactivee() { active = false; Fermer(); }
        protected override void Touche(int vk)
        {
            if (!ouverte) return;
            if (vk == VK_ESCAPE) { Fermer(); return; }
            if (onglet == Onglet.Activites)
            {
                if (vk == 0x24 || vk == 0x23) Defiler(vk == 0x24 ? 0 : Listees().Count);
                if (vk == 0x26 || vk == 0x28) Defiler(defile + (vk == 0x26 ? -1 : 1));
                return;
            }
            var m = media.Etat;
            if (vk == 0x20 && m.PeutBasculer) media.Basculer();
            if (vk == 0x25 && m.PeutPrecedent) media.Precedent();
            if (vk == 0x27 && m.PeutSuivant) media.Suivant();
        }

        void Choisir(Onglet o) { onglet = o; defile = 0; Appliquer(); Redessiner(); }

        // Molette : une ligne par cran. Clic du milieu : oublie l'activité.
        protected override void Molette(string cle, int delta)
        {
            if (!ouverte || onglet != Onglet.Activites) return;
            int crans = Crans(ref resteMolette, delta);
            if (crans != 0) Defiler(defile - crans);
        }

        void Defiler(int position)
        {
            int d = Activites.Defilement(position, Listees().Count, LIGNES_MAX);
            if (d != defile) { defile = d; Redessiner(); }
        }

        protected override void ClicMilieu(string cle)
        {
            if (!ouverte || onglet != Onglet.Activites || cle == null || !cle.StartsWith("activite")) return;
            int i;
            if (!int.TryParse(cle.Substring("activite".Length), out i)) return;
            var liste = Listees();
            if (defile + i < liste.Count && sources.Oublier(liste[defile + i])) { Appliquer(); Redessiner(); }
        }

        public override void Dispose()
        {
            bannieres.Dispose();
            media.Dispose();
            sources.Dispose();
            if (cadence != null) cadence.Dispose();
            base.Dispose();
        }
    }
}
