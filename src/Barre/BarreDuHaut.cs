using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using Design.Interface;
using Design.Natif;

namespace Design.Barre
{
    // La barre du haut : menu système et application active à gauche ; icônes de notification, réseau,
    // volume, réglages et heure à droite. Redessinée seulement quand l'un d'eux change.
    public sealed class BarreDuHaut : Surface
    {
        const int MINUTERIE_HEURE = 1;
        public static readonly int MessageEtat = Win32.RegisterWindowMessage("Design.Etat");
        public static readonly int MessageReseauLu = Win32.RegisterWindowMessage("Design.ReseauLu");

        readonly ApplicationActive app;
        readonly ZoneNotification zone;
        readonly Menu menu = new Menu();
        readonly BoiteArret boiteArret = new BoiteArret();
        public Action ModifierWidgets;   // galerie des widgets (menu système > Design)
        public Func<MenusBarre.Options> Options;   // réglages proposés dans menu système > Design
        public Action RaccourciAppele;   // raccourci du lanceur frappé, dans n'importe quelle application
        public Action RegionChangee;     // heure ou calendrier de Windows changés
        readonly PanneauNotification panneau;
        readonly Son son;
        readonly Reseau reseau;
        readonly LectureAPart<Reseau.Lu> lectureReseau;
        int resteMolette;
        public BarreReservee Reserve;
        public Action Quitter;
        public Func<bool> IleAffichee;
        public Action<bool> AfficherIle;
        public Func<bool> WidgetsAffiches;
        // Ouvre le lanceur de Design. Celui de Windows se placerait pour sa propre barre, par-dessus le dock.
        public Action Rechercher;
        public Action PreparerRecherche;   // survol de « rechercher » : le lanceur se prépare
        public Action<bool> AfficherWidgets;
        public Action AffichageChange;   // écran ou zone de travail changés
        public Action BarreCreee;   // message « TaskbarCreated » reçu (Explorateur relancé, ou notre propre annonce)
        public Action<Liaison, Liaison> LiaisonChangee;   // réseau perdu ou retrouvé (avant, après), pour l'île
        string ouvert;          // clé de l'élément dont le menu est ouvert
        IntPtr cibleMenu;       // fenêtre active à l'ouverture du menu

        public BarreDuHaut(ApplicationActive app, ZoneNotification zone) : base("Design.Barre", false, true)
        {
            this.app = app; this.zone = zone;
            panneau = new PanneauNotification(zone);
            // Les avis de Windows arrivent sur d'autres fils : on poste un message pour relire ici.
            Action signaler = delegate { Win32.PostMessage(Hwnd, MessageEtat, IntPtr.Zero, IntPtr.Zero); };
            son = new Son(signaler); son.Demarrer();
            reseau = new Reseau(signaler); reseau.Demarrer();
            lectureReseau = new LectureAPart<Reseau.Lu>(Hwnd, MessageReseauLu, reseau.Lire, 0);
            lectureReseau.Demander();
            Journal.Info(EtatTexte());
        }

        string EtatTexte()
        {
            return "État : son " + (son.Disponible ? (int)Math.Round(son.Niveau * 100) + " %" + (son.Muet ? " coupé" : "") : "absent") + ", réseau " + reseau.Etat + (reseau.Signal >= 0 ? " " + reseau.Signal + " %" : "");
        }

        public static string TexteHeure(DateTime t)
        {
            return t.ToString("ddd d MMM", Langue.Culture) + "\u00A0\u00A0" + Langue.HeureMinute(t);
        }

        public void OuvrirArret() { boiteArret.Ouvrir(); }

        // ---------- dessin ----------

        sealed class Element
        {
            public string Cle, Texte, Glyphe, GlypheEteint; public bool Gras, Logo, Sep, Heure; public Action<RectF> Action;
        }

        float LargeurContenu(Element e)
        {
            if (e.Sep) return 1;
            if (e.Logo) return Theme.LogoTaille;
            if (e.Glyphe != null) return Pinceau.Largeur(e.Glyphe, Theme.Glyphe);
            return Pinceau.Largeur(e.Texte, e.Gras ? Theme.BarreApp : Theme.Barre, e.Heure);
        }

        float LargeurBoite(Element e)
        {
            if (e.Sep) return 1 + Theme.SepMarge * 2;
            float c = LargeurContenu(e);
            return e.Heure ? Theme.HeureMargeGauche + c + Theme.HeureMargeDroite : Theme.BmMarge * 2 + c;
        }

        List<Element> Gauche()
        {
            var l = new List<Element>
            {
                new Element { Cle = "systeme", Logo = true, Action = r => OuvrirMenu("systeme", r, MenusBarre.Systeme(Quitter, IleAffichee, AfficherIle, WidgetsAffiches, AfficherWidgets, boiteArret.Ouvrir, ModifierWidgets, Options == null ? null : Options())) },
                new Element { Cle = "app", Texte = app.Nom, Gras = true, Action = r => OuvrirMenuApplication("app", r, MenusBarre.PourApplication(app.Exe)) },
            };
            return l;
        }

        // De droite à gauche : l'heure, la recherche, les réglages, le volume, le réseau, puis les icônes de
        // notification. L'heure ouvre les notifications.
        List<Element> Droite()
        {
            return new List<Element>
            {
                new Element { Cle = "notification", Glyphe = "\uE70D", Action = OuvrirPanneau },
                new Element { Sep = true },
                new Element { Cle = "reseau", Glyphe = Reseau.GlypheAllume(reseau.Etat, reseau.Signal),
                    GlypheEteint = reseau.Etat == Liaison.SansFil ? Reseau.Glyphe(Liaison.SansFil) : null, Action = r => MenusBarre.Ouvrir("ms-availablenetworks:") },
                new Element { Cle = "volume", Glyphe = Son.Glyphe(son.Disponible, son.Niveau, son.Muet), Action = r => Win32.Touches(Raccourci.Touches("Win+Ctrl+V")) },
                new Element { Sep = true },
                new Element { Cle = "reglages", Glyphe = "\uE9E9", Action = r => Win32.Touches(Raccourci.Touches("Win+A")) },
                new Element { Cle = "rechercher", Glyphe = "\uE721", Action = r => { if (Rechercher != null) Rechercher(); } },
                new Element { Cle = "heure", Texte = TexteHeure(DateTime.Now), Heure = true, Action = r => Win32.Touches(Raccourci.Touches("Win+N")) },
            };
        }

        protected override void Dessiner(Pinceau p)
        {
            p.Remplir(new RectF(0, 0, Largeur, Hauteur), Theme.Verre);
            p.Remplir(new RectF(0, Hauteur - 1, Largeur, Hauteur), Theme.VerreBord);
            float haut = (Theme.BarreHauteur - Theme.BmHauteur) / 2f;
            float x = Theme.BarreMarge;
            foreach (var e in Gauche())
            {
                if (e.Gras)
                {
                    float libre = Largeur / 2f - Theme.CapsuleOuverteL / 2f - x - Theme.BmMarge * 2 - Theme.EcartGauche;
                    e.Texte = Pinceau.Tronquer(e.Texte, Theme.BarreApp, libre);
                }
                float l = LargeurBoite(e);
                DessinerElement(p, e, x, haut, l);
                x += l + Theme.EcartGauche;
            }
            x = Largeur - Theme.BarreMarge;
            var d = Droite(); d.Reverse();
            var disposition = new System.Text.StringBuilder();
            foreach (var e in d)
            {
                float l = LargeurBoite(e); x -= l; DessinerElement(p, e, x, haut, l);
                if (e.Cle != null && !e.Heure) disposition.Insert(0, " " + e.Cle + " " + (int)x + "-" + (int)(x + l));
                x -= Theme.EcartDroite;
            }
            // La partie droite ne change qu'avec la largeur de l'écran : notée une fois au journal, pour le
            // diagnostic et les essais.
            string dispo = disposition.ToString();
            if (dispo != derniereDisposition) { derniereDisposition = dispo; Journal.Info("Disposition :" + dispo); }
        }

        string derniereDisposition;

        void DessinerElement(Pinceau p, Element e, float x, float haut, float l)
        {
            var boite = new RectF(x, haut, x + l, haut + Theme.BmHauteur);
            if (e.Sep)
            {
                float y = (Theme.BarreHauteur - Theme.SepHauteur) / 2f;
                p.Remplir(new RectF(x + Theme.SepMarge, y, x + Theme.SepMarge + 1, y + Theme.SepHauteur), Theme.Separateur);
                return;
            }
            if (e.Cle == ouvert) p.RemplirArrondi(boite, Theme.BmRayon, Theme.Ouvert);
            else if (EstSurvolee(e.Cle)) p.RemplirArrondi(boite, Theme.BmRayon, Theme.Survol);
            if (e.Logo) DessinerLogo(p, x + Theme.BmMarge, haut + (Theme.BmHauteur - Theme.LogoTaille) / 2f);
            else if (e.Glyphe != null)
            {
                if (e.GlypheEteint != null) p.Ecrire(e.GlypheEteint, boite, Theme.Glyphe, Theme.GlypheEteint, DirectWrite.ALIGNE_CENTRE, false);
                p.Ecrire(e.Glyphe, boite, Theme.Glyphe, Theme.Texte, DirectWrite.ALIGNE_CENTRE, false);
            }
            else
            {
                float g = e.Heure ? Theme.HeureMargeGauche : Theme.BmMarge;
                p.Ecrire(e.Texte, new RectF(x + g, boite.H, boite.D, boite.B), e.Gras ? Theme.BarreApp : Theme.Barre, Theme.Texte, DirectWrite.ALIGNE_DEBUT, e.Heure);
            }
            var action = e.Action;
            string cle = e.Cle;
            if (action != null)
                DeclarerZone(cle, boite, delegate { action(boite); }, delegate
                {
                    var liste = MenusBarre.ClicDroit(cle, son.Muet);
                    if (liste != null) OuvrirMenu(cle, boite, liste);
                }, e.Gras ? app.Fenetre : IntPtr.Zero);
        }

        static void DessinerLogo(Pinceau p, float x, float y)
        {
            float c = (Theme.LogoTaille - Theme.LogoEcart) / 2f;
            for (int i = 0; i < 4; i++)
            {
                float gx = x + (i % 2) * (c + Theme.LogoEcart), gy = y + (i / 2) * (c + Theme.LogoEcart);
                p.RemplirArrondi(new RectF(gx, gy, gx + c, gy + c), Theme.LogoRayon, Theme.Texte);
            }
        }

        // ---------- menus ----------

        void OuvrirMenuApplication(string cle, RectF r, IEnumerable<MenusBarre.Commande> commandes)
        {
            OuvrirMenu(cle, r, MenusBarre.Construire(commandes, app.Fenetre));
        }

        void OuvrirMenu(string cle, RectF r, List<ElementMenu> elements)
        {
            if (ouvert == cle) { menu.Fermer(); return; }
            FermerTout();
            ouvert = cle; cibleMenu = app.Fenetre;
            Redessiner();
            menu.Ouvrir(elements, X + (int)r.G, Y + Theme.BarreHauteur, Theme.MenuLargeurMin, Ferme);
        }

        void OuvrirPanneau(RectF r)
        {
            if (ouvert == "notification") { panneau.Fermer(); return; }
            FermerTout();
            ouvert = "notification";
            Redessiner();
            panneau.Ouvrir(X + (int)r.D, Y + Theme.BarreHauteur, Ferme);
        }

        void Ferme() { ouvert = null; Redessiner(); }

        void FermerTout() { menu.Fermer(); panneau.Fermer(); }

        // Un menu est ouvert : survoler un autre titre l'ouvre à sa place.
        protected override void SurvolChange(string cle)
        {
            if (cle == "rechercher" && PreparerRecherche != null) PreparerRecherche();
            if (ouvert == null || cle == null || cle == ouvert || !menu.Ouvert) return;
            if (cle != "systeme" && cle != "app") return;
            var r = RectDeZone(cle);
            if (!r.HasValue) return;
            foreach (var e in Gauche()) if (e.Cle == cle) { ouvert = null; e.Action(r.Value); return; }
            foreach (var e in Droite()) if (e.Cle == cle) { ouvert = null; e.Action(r.Value); return; }
        }

        internal override string NomLu { get { return Langue.T("Barre du haut", "Top bar"); } }
        internal override int RoleLu { get { return SurfaceLue.BARRE; } }

        protected override string NomDeZone(string cle)
        {
            switch (cle)
            {
                case "systeme": return Langue.T("Menu système", "System menu");
                case "notification": return Langue.T("Icônes de notification", "Notification icons");
                case "reseau": return Langue.T("Réseau", "Network");
                case "volume": return Langue.T("Volume", "Volume") + (!son.Disponible ? "" : son.Muet ? Langue.T(" : coupé", ": muted") : Langue.T(" : ", ": ") + (int)Math.Round(son.Niveau * 100f) + " %");
                case "reglages": return Langue.T("Réglages rapides", "Quick settings");
                case "rechercher": return Langue.T("Rechercher", "Search");
                default: return null;
            }
        }

        // Molette : règle le volume. Clic du milieu : coupe le son.
        protected override void Molette(string cle, int delta)
        {
            if (cle != "volume") { resteMolette = 0; return; }
            int n = Crans(ref resteMolette, delta);
            for (int i = 0; i < Math.Abs(n); i++) Win32.Touches(n > 0 ? Win32.VK_VOLUME_PLUS : Win32.VK_VOLUME_MOINS);
        }

        protected override void ClicMilieu(string cle)
        {
            if (cle == "volume") Win32.Touches(Win32.VK_VOLUME_MUET);
        }

        // ---------- messages : heure, état du son et du réseau, place réservée, fermeture ----------

        public void ArmerHeure()
        {
            var maintenant = DateTime.Now;
            uint ms = (uint)((60 - maintenant.Second) * 1000 - maintenant.Millisecond + 20);
            Win32.SetTimer(Hwnd, new IntPtr(MINUTERIE_HEURE), ms, IntPtr.Zero);
        }

        protected override IntPtr Message(int msg, IntPtr w, IntPtr l, ref bool traite)
        {
            if (msg == Win32.WM_TIMER && (long)w == MINUTERIE_HEURE) { traite = true; Redessiner(); ArmerHeure(); }
            else if (msg == ZoneNotification.MessageBarreCreee && BarreCreee != null) BarreCreee();
            else if (msg == MessageEtat)
            {
                // Le son se lit tout de suite, le réseau à part (MessageReseauLu).
                traite = true;
                lectureReseau.Demander();
                if (son.Relire()) { Journal.Info(EtatTexte()); Redessiner(); }
            }
            else if (msg == MessageReseauLu)
            {
                traite = true;
                Reseau.Lu lu;
                if (!lectureReseau.Prendre(out lu)) return IntPtr.Zero;
                var avant = reseau.Etat; bool connu = reseau.Connu;
                if (!reseau.Appliquer(lu)) return IntPtr.Zero;
                if (Reseau.Annoncer(connu, avant, reseau.Etat) && LiaisonChangee != null) LiaisonChangee(avant, reseau.Etat);
                Journal.Info(EtatTexte()); Redessiner();
            }
            else if (msg == BarreReservee.MessageRappel && Reserve != null) { traite = true; Reserve.Rappel(w, l); }
            else if (msg == Win32.WM_CLOSE) { traite = true; Win32.PostQuitMessage(0); }
            else if (msg == RaccourciLanceur.WM_HOTKEY) { traite = true; if (RaccourciAppele != null) RaccourciAppele(); }
            else if (msg == Win32.WM_SETTINGCHANGE || msg == Win32.WM_DISPLAYCHANGE)
            {
                if (msg == Win32.WM_SETTINGCHANGE && l != IntPtr.Zero && Marshal.PtrToStringUni(l) == "intl")
                {
                    Langue.RelireRegion();
                    Redessiner();
                    if (RegionChangee != null) RegionChangee();
                }
                if (Reserve != null) Reserve.Positionner();
                if (ChangeAffichage(msg, w) && AffichageChange != null) AffichageChange();
            }
            return IntPtr.Zero;
        }

        // Vrai si la géométrie de l'écran a pu changer : résolution, écran branché, zone de travail.
        public static bool ChangeAffichage(int msg, IntPtr w)
        {
            return msg == Win32.WM_DISPLAYCHANGE || (msg == Win32.WM_SETTINGCHANGE && (long)w == Win32.SPI_SETWORKAREA);
        }

        public override void Dispose()
        {
            menu.Dispose(); boiteArret.Dispose(); panneau.Dispose(); son.Dispose(); lectureReseau.Dispose(); reseau.Dispose();
            base.Dispose();
        }
    }
}
