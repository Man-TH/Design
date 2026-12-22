using System;
using System.Collections.Generic;
using System.Globalization;
using Design.Natif;

namespace Design.Interface
{
    // Menu déroulant de la barre, du dock, des widgets et de l'île, avec ses sous-menus ouverts au survol. La
    // marque de la ligne choisie glisse d'une ligne à l'autre.
    public class Menu : Volet, IAnimee
    {
        const int MINUTERIE_BASCULE = 7, WM_CHAR = 0x0102;
        // Délai avant de changer de sous-menu, quand la souris quitte sa ligne.
        public const int DELAI_BASCULE = 260;
        const float RAIDEUR = 55f, DUREE_MARQUE = 90f, DUREE_CHALEUR = 130f;
        const float DUREE_LIGNE = 170f, ECART_LIGNES = 9f, CASCADE_MAX = 90f, RECUL = 8f;
        const int FLECHE = 20;             // bande « il y a une suite », en haut et en bas d'un menu trop long
        const float VITESSE = .55f;        // px par ms, la souris posée sur cette bande
        const string VERS_HAUT = "\uE70E", VERS_BAS = "\uE70D";

        List<ElementMenu> elements = new List<ElementMenu>();
        int selection = -1, sousSouris = -1;
        Menu enfant, parent;
        int enfantDe = -1;                       // ligne dont le sous-menu est ouvert
        bool clavierDansEnfant;
        List<RectF> lignes = new List<RectF>(), entieres = new List<RectF>();
        bool[] colonnes = new bool[0];

        // Flèche gauche ou droite que ce menu n'emploie pas : la barre passe au titre voisin.
        public Action<int> Voisin;

        public Menu() : this(false) { }
        Menu(bool sous) : base(sous ? "Design.SousMenu" : "Design.Menu", !sous) { }

        protected override float EchelleDepart { get { return .93f; } }

        // ---------- ouverture ----------

        // x, y : coin haut gauche du menu à l'écran.
        public void Ouvrir(List<ElementMenu> liste, int x, int y, int largeurMinimale, Action quandFerme)
        {
            Ouvrir(liste, x, y, largeurMinimale, quandFerme, false);
        }

        // auDessus : y est le bas du menu (menu ouvert depuis le dock).
        public void Ouvrir(List<ElementMenu> liste, int x, int y, int largeurMinimale, Action quandFerme, bool auDessus)
        {
            FermerEnfant();
            LibererCalques();
            if (parent == null) Ancre = new Win32.POINT { X = x + Theme.MenuRayon * 2, Y = y };
            elements = liste; selection = sousSouris = -1;
            marque = 0; chaleur = 1; glisseY.Arreter(); glisseH.Arreter(); depuisOuverture = 0; tiree = -1; trace.Clear();
            total = (int)Math.Ceiling(LignesMenu.HauteurListe(elements)); defile = 0; sens = 0; crans = 0;
            var ecran = Win32.EcranPrincipal();
            int l = (int)Math.Ceiling(LignesMenu.LargeurListe(elements, largeurMinimale)), hauteur = HauteurVisible(total, ecran.Bottom - ecran.Top - 8);
            if (auDessus) y = Math.Max(ecran.Top + 4, y - hauteur);
            if (y + hauteur > ecran.Bottom - 4) y = Math.Max(ecran.Top + 4, ecran.Bottom - 4 - hauteur);
            entieres = new List<RectF>();
            lignes = LignesMenu.Lignes(new RectF(0, 0, l, total), elements, entieres);
            colonnes = LignesMenu.Colonnes(elements);
            OuvrirVolet(x, y, l, hauteur, quandFerme);
            Mouvement.Suivre(this);
        }

        // ---------- menu plus long que l'écran ----------

        int total;       // hauteur de toutes les lignes
        float defile;    // lignes passées au-dessus du bord
        int sens;        // -1 ou 1 : la souris est sur la bande du haut ou du bas

        int HautVue { get { return defile > 0 ? FLECHE : 0; } }
        int BasVue { get { return defile < total - Hauteur ? Hauteur - FLECHE : Hauteur; } }

        // Le menu entier s'il tient, sinon toute la place.
        public static int HauteurVisible(int total, int place) { return Math.Min(total, Math.Max(place, FLECHE * 4)); }

        // Défilement qui montre la ligne r en entier, hors des deux bandes, en bougeant le moins possible.
        public static float Devoiler(float defile, RectF r, int hauteur, int total)
        {
            if (r.H - FLECHE < defile) defile = r.H - FLECHE;
            else if (r.B + FLECHE > defile + hauteur) defile = r.B + FLECHE - hauteur;
            // Près d'un bout, on y va : la bande n'y cacherait qu'une marge.
            if (defile < FLECHE) defile = 0; else if (defile > total - hauteur - FLECHE) defile = total - hauteur;
            return Math.Max(0, Math.Min(total - hauteur, defile));
        }

        // Rend faux une fois au bout. Une autre ligne passe sous la souris immobile : Windows ne le dira pas.
        bool Defiler(float vers)
        {
            vers = Math.Max(0, Math.Min(total - Hauteur, vers));
            if (vers == defile) return false;
            defile = vers;
            FermerEnfant();
            Win32.POINT c; Win32.GetCursorPos(out c);
            if (c.X >= X && c.X < X + Largeur && c.Y >= Y && c.Y < Y + Hauteur) Win32.PostMessage(Hwnd, Win32.WM_MOUSEMOVE, IntPtr.Zero, new IntPtr((c.Y - Y) << 16 | (c.X - X)));
            Redessiner();
            return true;
        }

        void Page(int vers) { Defiler(defile + vers * (Hauteur - FLECHE * 3)); }

        // ---------- mouvement ----------

        Rattrapage glisseY, glisseH;     // écart de la marque à sa ligne
        float marque;                    // 0 à 1 : la marque paraît et s'efface
        float chaleur = 1;               // 1 : accent ; 0 : gris, le sous-menu a la main
        RectF derniere;                  // ligne marquée en dernier, où la marque s'efface
        bool derniereDanger;
        float depuisOuverture;

        bool EnfantActif { get { return enfant != null && enfant.Ouvert && enfant.selection >= 0 && selection == enfantDe; } }

        void Choix(int i)
        {
            if (i == selection) return;
            if (i >= 0)
            {
                var r = lignes[i];
                if (marque > 0) { glisseY.Decaler(derniere.H - r.H); glisseH.Decaler(derniere.B - derniere.H - (r.B - r.H)); }
                else { glisseY.Arreter(); glisseH.Arreter(); chaleur = 1; }
                derniere = r; derniereDanger = elements[i].Danger;
            }
            selection = i;
            if (Ouvert) Mouvement.Suivre(this);
        }

        static float Vers(float v, float cible, float pas) { return v < cible ? Math.Min(cible, v + pas) : Math.Max(cible, v - pas); }

        public bool Avancer(float ms)
        {
            if (!Ouvert) return false;
            depuisOuverture += ms;
            bool encore = glisseY.Avancer(ms, RAIDEUR) | glisseH.Avancer(ms, RAIDEUR);
            float m = selection >= 0 ? 1 : 0, c = EnfantActif ? 0 : 1;
            marque = Vers(marque, m, ms / DUREE_MARQUE);
            chaleur = Vers(chaleur, c, ms / DUREE_CHALEUR);
            encore |= marque != m || chaleur != c || depuisOuverture < DUREE_LIGNE + CASCADE_MAX;
            // Sans animations, un seul pas : une page.
            if (sens != 0 && Defiler(defile + sens * Math.Min(ms * VITESSE, Hauteur - FLECHE * 3))) return true;
            Redessiner();
            return encore;
        }

        // Les lignes arrivent l'une après l'autre, vite : part de 0 à 1 de la ligne i.
        public static float Cascade(float depuis, int i, int nombre)
        {
            float ecart = Math.Min(ECART_LIGNES, CASCADE_MAX / Math.Max(1, nombre));
            return Mouvement.Entree((depuis - i * ecart) / DUREE_LIGNE);
        }

        // ---------- dessin ----------

        // Lignes peintes une fois par ouverture, en encre ordinaire et en encre pour la marque. Une image n'est plus
        // qu'une pose de ces deux calques.
        Calque encre, encreChoisie;
        string calquesSigne;
        List<KeyValuePair<RectF, string>> textes;

        void LibererCalques() { Calque.Liberer(ref encre); Calque.Liberer(ref encreChoisie); calquesSigne = null; textes = null; }

        bool PreparerCalques(Pinceau p)
        {
            int l = p.Toile.Largeur, h = total;
            var a = Theme.Accent;
            string signe = l + "|" + h + "|" + a.R + "," + a.G + "," + a.B + "|" + (p.Textes != null);
            if (encre != null && signe == calquesSigne) return true;
            Calque.Ajuster(ref encre, l, h); Calque.Ajuster(ref encreChoisie, l, h);
            if (encre == null || encreChoisie == null) { LibererCalques(); return false; }
            textes = p.Textes == null ? null : new List<KeyValuePair<RectF, string>>();
            Peindre(encre, false, textes); Peindre(encreChoisie, true, null);
            calquesSigne = signe;
            return true;
        }

        void Peindre(Calque c, bool sel, List<KeyValuePair<RectF, string>> notes)
        {
            c.Toile.Effacer();
            var q = new Pinceau(c.Toile) { Textes = notes };
            for (int i = 0; i < elements.Count; i++) LignesMenu.PeindreLigne(q, entieres[i], elements[i], colonnes[i], sel);
        }

        protected override void DessinerContenu(Pinceau p)
        {
            if (entieres.Count != elements.Count) return;
            bool enfantOuvert = enfant != null && enfant.Ouvert;
            // « q » dessine entre les deux bandes ; « dy » amène les lignes à leur place.
            int hautVue = HautVue, basVue = BasVue, dy = -(int)Math.Round(defile) - hautVue;
            var q = total <= Hauteur ? p : new Pinceau(p.Toile.Fenetre(0, hautVue, Largeur, basVue - hautVue), p, 0, hautVue);
            if (!PreparerCalques(p)) LignesMenu.Peindre(q, new RectF(0, dy, Largeur, total + dy), elements, selection, enfantOuvert ? enfantDe : -1);
            else
            {
                // Ligne du sous-menu ouvert, quand la marque est ailleurs.
                if (enfantOuvert && enfantDe >= 0 && selection != enfantDe) LignesMenu.PeindreChoix(q, Decalee(entieres[enfantDe], dy), false, 1, 0);
                float mh = derniere.H + glisseY.Ecart, mb = mh + derniere.B - derniere.H + glisseH.Ecart;
                if (marque > 0) LignesMenu.PeindreChoix(q, Decalee(new RectF(derniere.G, mh, derniere.D, mb), dy), derniereDanger, marque, chaleur);
                int haut = marque > .5f ? (int)Math.Round(mh) : 0, bas = marque > .5f ? (int)Math.Round(mb) : 0;
                for (int i = 0; i < elements.Count; i++)
                {
                    float part = Cascade(depuisOuverture, i, elements.Count);
                    int y0 = (int)Math.Floor(entieres[i].H), y1 = (int)Math.Floor(entieres[i].B), dx = -(int)Math.Round((1 - part) * RECUL);
                    // Sous la marque, l'encre change : la coupe suit son bord.
                    int c0 = Math.Max(y0, Math.Min(y1, haut)), c1 = Math.Max(c0, Math.Min(y1, bas));
                    q.Toile.Superposer(encre.Toile, y0, c0, dx, part, dy);
                    q.Toile.Superposer(encreChoisie.Toile, c0, c1, dx, part, dy);
                    q.Toile.Superposer(encre.Toile, c1, y1, dx, part, dy);
                    if (elements[i].Reglette != null) LignesMenu.PeindreReglette(q, Decalee(entieres[i], dy), elements[i], colonnes[i], part);
                }
                if (p.Textes != null && textes != null) foreach (var t in textes) p.Textes.Add(new KeyValuePair<RectF, string>(Decalee(t.Key, dy + hautVue), t.Value));
            }
            if (hautVue > 0) Bande(p, "haut", new RectF(0, 0, Largeur, hautVue), VERS_HAUT, -1);
            if (basVue < Hauteur) Bande(p, "bas", new RectF(0, basVue, Largeur, Hauteur), VERS_BAS, 1);
            for (int i = 0; i < elements.Count; i++)
            {
                if (!elements[i].Choisissable) continue;
                int index = i;
                var r = Decalee(lignes[i], dy + hautVue);
                r = new RectF(r.G, Math.Max(r.H, hautVue), r.D, Math.Min(r.B, basVue));
                if (r.B > r.H) DeclarerZone("m" + i, r, delegate { Choisir(index); }, null);
            }
        }

        static RectF Decalee(RectF r, float dy) { return new RectF(r.G, r.H + dy, r.D, r.B + dy); }

        void Bande(Pinceau p, string cle, RectF r, string glyphe, int vers)
        {
            p.Ecrire(glyphe, r, Theme.MenuChevron, EstSurvolee(cle) ? Theme.Texte : Theme.Texte2, DirectWrite.ALIGNE_CENTRE, false);
            DeclarerZone(cle, r, delegate { Page(vers); }, null);
        }

        // ---------- souris ----------

        struct Passage { public double Quand; public Win32.POINT Ou; }
        readonly Queue<Passage> trace = new Queue<Passage>();   // où était la souris, sur MEMOIRE ms
        const double MEMOIRE = 140, ARRET = 90;
        const int TOLERANCE = 12;
        double dernierMouvement;

        void NoterSouris()
        {
            Win32.POINT c; Win32.GetCursorPos(out c);
            double t = Chrono.Ms;
            dernierMouvement = t;
            trace.Enqueue(new Passage { Quand = t, Ou = c });
            while (trace.Count > 1 && t - trace.Peek().Quand > MEMOIRE) trace.Dequeue();
        }

        // Vrai si la souris, partie d'« avant », avance vers le sous-menu : elle est dans le triangle que forment ce
        // point et le bord du sous-menu. Les lignes traversées en chemin ne doivent rien changer.
        public static bool VersSousMenu(Win32.POINT avant, Win32.POINT ici, Win32.RECT sousMenu)
        {
            bool aDroite = sousMenu.Left >= avant.X;
            if (!aDroite && sousMenu.Right > avant.X) return false;
            double bord = aDroite ? sousMenu.Left : sousMenu.Right, chemin = bord - avant.X, fait = ici.X - avant.X;
            if (chemin == 0 || fait == 0 || Math.Sign(fait) != Math.Sign(chemin)) return false;
            double part = Math.Min(1, fait / chemin);
            double haut = avant.Y + (sousMenu.Top - TOLERANCE - avant.Y) * part, bas = avant.Y + (sousMenu.Bottom + TOLERANCE - avant.Y) * part;
            return ici.Y >= haut && ici.Y <= bas;
        }

        bool EnChemin()
        {
            if (trace.Count < 2 || enfant == null || Chrono.Ms - dernierMouvement > ARRET) return false;
            Win32.POINT c; Win32.GetCursorPos(out c);
            return VersSousMenu(trace.Peek().Ou, c, new Win32.RECT(enfant.X, enfant.Y, enfant.X + enfant.Largeur, enfant.Y + enfant.Hauteur));
        }

        protected override void SurvolChange(string cle)
        {
            sousSouris = cle != null && cle.StartsWith("m") ? int.Parse(cle.Substring(1)) : -1;
            sens = cle == "haut" ? -1 : cle == "bas" ? 1 : 0;
            if (sens != 0) Mouvement.Suivre(this);
            if (parent != null && sousSouris >= 0) parent.EnfantSurvole();
            clavierDansEnfant = false;
            if (enfant != null && enfant.Ouvert && sousSouris != enfantDe && EnChemin()) { Armer(); return; }
            Viser(sousSouris);
        }

        void Viser(int i)
        {
            Choix(i);
            if (i >= 0 && elements[i].SousMenu != null) { Desarmer(); OuvrirEnfant(i); }
            else if (enfant != null && enfant.Ouvert && i != enfantDe && i >= 0) Armer();
        }

        internal override string NomLu { get { return "Menu"; } }
        internal override int RoleLu { get { return SurfaceLue.MENU; } }
        protected override string CleVisee { get { return selection < 0 ? null : "m" + selection; } }
        protected override int EtatDeZone(string cle) { var e = De(cle); return e != null && e.ACocher && e.Coche ? SurfaceLue.COCHE : 0; }
        protected override string NomDeZone(string cle)
        {
            if (cle == "haut") return Langue.T("Lignes précédentes", "Previous items");
            if (cle == "bas") return Langue.T("Lignes suivantes", "More items");
            var e = De(cle);
            return e == null || e.Reglette == null ? null : (e.Libelle ?? "") + (e.Reglette.Dire == null ? "" : " " + e.Reglette.Dire(e.Reglette.Lire()));
        }

        ElementMenu De(string cle) { int i; return int.TryParse(cle.Substring(1), out i) && i < elements.Count ? elements[i] : null; }

        void Armer() { Win32.SetTimer(Hwnd, new IntPtr(MINUTERIE_BASCULE), DELAI_BASCULE, IntPtr.Zero); }
        void Desarmer() { Win32.KillTimer(Hwnd, new IntPtr(MINUTERIE_BASCULE)); }
        void EnfantSurvole() { Desarmer(); if (selection != enfantDe) { Choix(enfantDe); Redessiner(); } else if (chaleur > 0) Mouvement.Suivre(this); if (parent != null) parent.EnfantSurvole(); }

        // La souris s'est arrêtée, ou s'est détournée du sous-menu : la ligne sous elle prend la suite.
        void Basculer()
        {
            Desarmer();
            if (EnChemin()) { Armer(); return; }
            if (sousSouris < 0 || sousSouris == enfantDe) return;
            FermerEnfant();
            Viser(sousSouris);
            Redessiner();
        }

        protected override IntPtr Message(int msg, IntPtr w, IntPtr l, ref bool traite)
        {
            if (msg == Win32.WM_TIMER && (int)w == MINUTERIE_BASCULE) { Basculer(); traite = true; return IntPtr.Zero; }
            if (msg == Win32.WM_MOUSEMOVE)
            {
                NoterSouris();
                if (tiree >= 0) { Tirer(Win32.BasMot(l)); traite = true; }
                return IntPtr.Zero;
            }
            if (msg == Win32.WM_LBUTTONDOWN)
            {
                int yl = Win32.HautMot(l);
                int i = yl < HautVue || yl >= BasVue ? -1 : lignes.FindIndex(r => yl + defile >= r.H && yl + defile < r.B);
                if (i < 0 || elements[i].Reglette == null) return IntPtr.Zero;
                if (DoubleAppui(X + Win32.BasMot(l), Y + Win32.HautMot(l)) && elements[i].Reglette.Origine.HasValue)
                {
                    Regler(elements[i], elements[i].Reglette.Origine.Value);
                    traite = true;
                    return IntPtr.Zero;
                }
                tiree = i;
                Win32.SetCapture(Hwnd);
                Tirer(Win32.BasMot(l));
                traite = true;
            }
            else if (msg == Win32.WM_LBUTTONUP && tiree >= 0) { tiree = -1; Win32.ReleaseCapture(); traite = true; }
            else if (msg == Win32.WM_CAPTURECHANGED) tiree = -1;
            else if (msg == WM_CHAR) { Lettre((char)(long)w); traite = true; }
            return IntPtr.Zero;
        }

        // ---------- curseurs ----------

        int tiree = -1;   // ligne dont on tire le curseur

        void Tirer(int x)
        {
            var e = elements[tiree];
            Regler(e, LignesMenu.ValeurEn(LignesMenu.Piste(entieres[tiree], e, colonnes[tiree]), x));
        }

        void Regler(ElementMenu e, float v)
        {
            e.Reglette.Ecrire(Math.Max(0, Math.Min(1, v)));
            Redessiner();
        }

        int crans;
        protected override void Molette(string cle, int delta)
        {
            var e = cle == null ? null : De(cle);
            int n = Crans(ref crans, delta);
            if (n == 0) return;
            // Le curseur prend la molette, sauf si le menu défile : elle ne doit pas changer le volume en passant dessus.
            if (total > Hauteur) Defiler(defile - n * 3 * LignesMenu.HauteurItem);
            else if (e != null && e.Reglette != null) Regler(e, e.Reglette.Lire() + n * e.Reglette.Pas);
        }

        // ---------- sous-menu ----------

        void OuvrirEnfant(int i)
        {
            if (enfant != null && enfant.Ouvert && enfantDe == i) return;
            var e = elements[i];
            if (e.SousMenu == null || e.Inactif || i >= lignes.Count) return;
            if (enfant == null) enfant = new Menu(true) { parent = this };
            enfantDe = i;
            var ligne = lignes[i];
            int l = (int)Math.Ceiling(LignesMenu.LargeurListe(e.SousMenu, Theme.SousMenuLargeurMin));
            int x = X + Largeur - Theme.SousMenuChevauchement;
            bool aGauche = x + l > Win32.EcranPrincipal().Right - 4;
            if (aGauche) x = X - l + Theme.SousMenuChevauchement;
            enfant.Ancre = new Win32.POINT { X = aGauche ? x + l : x, Y = Y + (int)Math.Round((ligne.H + ligne.B) / 2 - defile) };
            enfant.Ouvrir(e.SousMenu, x, Y + (int)Math.Round(ligne.H - defile) - Theme.MenuMarge, l, null);
            Redessiner();
        }

        void FermerEnfant()
        {
            Desarmer();
            if (enfant != null && enfant.Ouvert) enfant.Fermer();
            enfantDe = -1; clavierDansEnfant = false;
            if (Ouvert && chaleur < 1) Mouvement.Suivre(this);
        }

        protected override void AvantFermeture() { FermerEnfant(); Mouvement.Oublier(this); LibererCalques(); }

        void Choisir(int i)
        {
            if (i < 0 || i >= elements.Count || !elements[i].Choisissable) return;
            if (elements[i].SousMenu != null) { OuvrirEnfant(i); return; }
            if (elements[i].Action == null) return;
            var a = elements[i].Action;
            var racine = this;
            while (racine.parent != null) racine = racine.parent;
            racine.Fermer();
            a();
        }

        // ---------- clavier ----------

        protected override void Touche(int vk)
        {
            const int ECHAP = 0x1B, ENTREE = 0x0D, HAUT = 0x26, BAS = 0x28, GAUCHE = 0x25, DROITE = 0x27;
            if (!Ouvert) return;    // menu déjà refermé : il n'agit plus
            if (clavierDansEnfant && enfant != null && enfant.Ouvert)
            {
                if ((vk == GAUCHE || vk == ECHAP) && !enfant.clavierDansEnfant && !enfant.SurReglette) { FermerEnfant(); Redessiner(); return; }
                enfant.Touche(vk);
                return;
            }
            if (vk == ECHAP) { Fermer(); return; }
            bool valider = vk == ENTREE || vk == 0x20;
            if ((vk == DROITE || valider) && selection >= 0 && elements[selection].SousMenu != null)
            {
                OuvrirEnfant(selection);
                if (enfant != null && enfant.Ouvert) { clavierDansEnfant = true; enfant.Choix(Suivant(enfant.elements, -1, 1)); enfant.Redessiner(); Mouvement.Suivre(this); }
                return;
            }
            if ((vk == GAUCHE || vk == DROITE) && SurReglette) { var r = elements[selection]; Regler(r, r.Reglette.Lire() + (vk == DROITE ? 1 : -1) * r.Reglette.Pas); return; }
            if (vk == GAUCHE || vk == DROITE) { if (parent == null && Voisin != null) Voisin(vk == DROITE ? 1 : -1); return; }
            if (valider) { Choisir(selection); return; }
            bool debut = vk == 0x24, fin = vk == 0x23;
            if (vk != HAUT && vk != BAS && !debut && !fin) return;
            Atteindre(Suivant(elements, debut || fin ? -1 : selection, vk == BAS || debut ? 1 : -1));
        }

        bool SurReglette { get { return selection >= 0 && elements[selection].Reglette != null; } }

        // Choisit la ligne au clavier ; un sous-menu ouvert ailleurs se referme.
        void Atteindre(int i)
        {
            if (i < 0) return;
            Choix(i);
            if (enfant != null && enfant.Ouvert && i != enfantDe) FermerEnfant();
            if (total > Hauteur) defile = Devoiler(defile, entieres[i], Hauteur, total);
            Redessiner();
        }

        public void ChoisirPremiere() { Atteindre(Suivant(elements, -1, 1)); }

        void Lettre(char c)
        {
            if (clavierDansEnfant && enfant != null && enfant.Ouvert) { enfant.Lettre(c); return; }
            if (c > ' ') Atteindre(ParLettre(elements, selection, c));
        }

        // Ligne suivante qui commence par cette lettre, sans tenir compte de la casse ni des accents ; -1 sinon.
        public static int ParLettre(List<ElementMenu> elements, int selection, char c)
        {
            for (int k = 1; k <= elements.Count; k++)
            {
                int i = (Math.Max(-1, selection) + k) % elements.Count;
                var e = elements[i];
                if (e.Choisissable && !string.IsNullOrEmpty(e.Libelle) && CultureInfo.InvariantCulture.CompareInfo.IsPrefix(e.Libelle, c.ToString(), CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace)) return i;
            }
            return -1;
        }

        // Ligne suivante (pas = 1) ou précédente (pas = -1), en boucle ; -1 si aucune ne se choisit.
        public static int Suivant(List<ElementMenu> elements, int selection, int pas)
        {
            int n = elements.Count;
            int i = selection < 0 ? (pas > 0 ? -1 : n) : selection;
            for (int k = 0; k < n; k++)
            {
                i = ((i + pas) % n + n) % n;
                if (elements[i].Choisissable) return i;
            }
            return -1;
        }

        public override void Dispose() { if (enfant != null) enfant.Dispose(); Mouvement.Oublier(this); LibererCalques(); base.Dispose(); }
    }
}
