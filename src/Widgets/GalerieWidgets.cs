using System;
using System.Collections.Generic;
using Design.Interface;
using Design.Natif;
using Design.Lanceur;

namespace Design.Widgets
{
    // Galerie des widgets, à leur vraie taille et avec leurs vraies données. On glisse un widget sur le
    // bureau, ou on clique « + » pour le poser à sa place par défaut ; « − » le retire. Les actions sur le
    // bureau sont fournies par Tableau.
    public sealed class GalerieWidgets : Volet
    {
        const int MARGE = 24, ENTETE = 78, ECART = 24, RUBRIQUE = 34, PIED = 56, FAMILLE = 16, CRAN = 72, BOUTON = 24, MK_LBUTTON = 1;
        const int SM_CXDRAG = 68, SM_CYDRAG = 69;
        public const int COLONNES = 3;
        const string PLUS = "\uE710", MOINS = "\uE738", COCHE = "\uE73E";

        public sealed class Tuile { public Widget Widget; public Format Format; public RectF Apercu; }
        public sealed class Rubrique { public string Titre; public float Haut; }

        // Fournis par Tableau.
        public Func<List<KeyValuePair<string, List<Widget>>>> Familles;
        public Func<Widget, bool> SurLeBureau;
        public Func<Widget, Format> FormatDe;
        public Action<Widget> Ajouter, Retirer;
        public Action<Widget, Format> ChoisirTaille;
        public Action<Widget, Win32.RECT> Poser;

        readonly FantomeWidget fantome = new FantomeWidget();
        readonly List<Tuile> tuiles = new List<Tuile>();
        readonly List<Rubrique> rubriques = new List<Rubrique>();
        float defile, contenu;
        int resteMolette;
        Saisie frappe;
        string filtre = "";
        int choix = -1;
        bool suivre;
        string survolee;            // clé du widget sous la souris
        Tuile saisie;               // aperçu pressé
        bool glisse;
        int ax, ay, dx, dy;         // curseur à l'appui ; prise dans l'aperçu

        public GalerieWidgets() : base("Design.GalerieWidgets") { }

        internal override string NomLu { get { return Langue.T("Ajouter des widgets", "Add widgets"); } }
        protected override string NomDeZone(string cle) { return cle == "effacer" ? Langue.T("Effacer la recherche", "Clear search") : null; }

        public static float LargeurContenu { get { return COLONNES * Theme.WidgetLargeur + (COLONNES - 1) * ECART; } }

        // En bas de l'écran, centrée : le haut du bureau reste libre pour y déposer un widget.
        public void Ouvrir(Action quandFerme)
        {
            var zone = Win32.ZoneDeTravail();
            int l = Math.Min((int)LargeurContenu + 2 * MARGE, zone.Right - zone.Left - 16);
            int h = Math.Min(700, zone.Bottom - zone.Top - 120);
            defile = 0; survolee = null; resteMolette = 0;
            filtre = ""; choix = -1; suivre = false; frappe.Reinitialiser();
            OuvrirVolet(zone.Left + (zone.Right - zone.Left - l) / 2, zone.Bottom - h - 16, l, h, quandFerme);
            Journal.Info("Galerie des widgets ouverte");
        }

        RectF Vue { get { return new RectF(MARGE, ENTETE, Cadre.D - MARGE, Cadre.B - 10); } }

        // ---------- règles ----------

        // Place des aperçus, famille par famille, à la ligne quand la largeur manque. Rend la hauteur totale.
        public static float Disposer(List<KeyValuePair<string, List<Widget>>> familles, Func<Widget, Format> format, float largeur,
                                     List<Rubrique> rubriques, List<Tuile> tuiles)
        {
            rubriques.Clear(); tuiles.Clear();
            float y = 0;
            foreach (var f in familles)
            {
                rubriques.Add(new Rubrique { Titre = f.Key, Haut = y });
                y += RUBRIQUE;
                float x = 0, rangee = 0;
                foreach (var w in f.Value)
                {
                    var fo = format(w);
                    float l = Grille.Largeur(fo), h = Grille.Hauteur(fo);
                    if (x > 0 && x + l > largeur) { x = 0; y += rangee + ECART; rangee = 0; }
                    tuiles.Add(new Tuile { Widget = w, Format = fo, Apercu = new RectF(x, y, x + l, y + h) });
                    x += l + ECART; rangee = Math.Max(rangee, h + PIED);
                }
                y += rangee + FAMILLE;
            }
            return y;
        }

        // Borne le défilement au contenu.
        public static float Borner(float defile, float contenu, float vue)
        {
            return Math.Max(0, Math.Min(defile, contenu - vue));
        }

        // Un widget se pose s'il est lâché dans la zone de travail, hors de la galerie. Sinon, rien.
        public static bool Deposable(int x, int y, Win32.RECT galerie, Win32.RECT zone)
        {
            bool dansZone = x >= zone.Left && x < zone.Right && y >= zone.Top && y < zone.Bottom;
            bool dansGalerie = x >= galerie.Left && x < galerie.Right && y >= galerie.Top && y < galerie.Bottom;
            return dansZone && !dansGalerie;
        }

        // ---------- dessin ----------

        // Passe un rectangle du contenu aux coordonnées de la fenêtre.
        RectF EnFenetre(RectF r, RectF vue) { return new RectF(r.G + vue.G, r.H + vue.H - defile, r.D + vue.G, r.B + vue.H - defile); }

        static RectF Couper(RectF r, RectF vue) { return new RectF(Math.Max(r.G, vue.G), Math.Max(r.H, vue.H), Math.Min(r.D, vue.D), Math.Min(r.B, vue.B)); }
        static bool Vide(RectF r) { return r.D <= r.G || r.B <= r.H; }

        static RectF Bouton(Tuile t) { return new RectF(t.Apercu.G + 6, t.Apercu.H + 6, t.Apercu.G + 6 + BOUTON, t.Apercu.H + 6 + BOUTON); }

        internal static List<RectF> Tailles(Tuile t)
        {
            var l = new List<RectF>();
            var formats = t.Widget.Formats;
            if (formats.Length < 2) return l;
            float x = t.Apercu.G, y = t.Apercu.B + 32;
            float libre = t.Apercu.D - x - 4 * (formats.Length - 1);
            var largeurs = new float[formats.Length];
            for (int i = 0; i < formats.Length; i++)
            {
                largeurs[i] = Pinceau.Largeur(NomTaille(formats[i]), Theme.Raccourci);
                libre -= largeurs[i];
            }
            float marge = Math.Min(20, libre / formats.Length);
            foreach (float largeur in largeurs)
            {
                float lt = largeur + marge;
                l.Add(new RectF(x, y, x + lt, y + 20));
                x += lt + 4;
            }
            return l;
        }

        static string NomTaille(Format f) { return f == Format.Petit ? Langue.T("Petit", "Small") : f == Format.Moyen ? Langue.T("Moyen", "Medium") : Langue.T("Grand", "Large"); }

        internal static List<KeyValuePair<string, List<Widget>>> Filtrer(List<KeyValuePair<string, List<Widget>>> familles, string texte)
        {
            string cle = Recherche.Cle(texte);
            if (cle.Length == 0) return familles;
            var resultat = new List<KeyValuePair<string, List<Widget>>>();
            foreach (var f in familles)
            {
                string categorie = Recherche.Cle(f.Key);
                var membres = f.Value.FindAll(w => Recherche.Rang(Recherche.Cle(w.Nom) + " " + categorie, cle) >= 0);
                if (membres.Count > 0) resultat.Add(new KeyValuePair<string, List<Widget>>(f.Key, membres));
            }
            return resultat;
        }

        void Filtre(string texte)
        {
            filtre = texte; choix = texte.Length == 0 ? -1 : 0;
            defile = 0; survolee = null; suivre = false; resteMolette = 0;
            Redessiner();
        }

        void Entete(Pinceau p)
        {
            var champ = new RectF(Math.Max(150, Cadre.D - MARGE - 408), 22, Cadre.D - MARGE - 108, 54);
            p.Ecrire("Widgets", new RectF(MARGE, champ.G > 390 ? 14 : 23, champ.G - 12, champ.G > 390 ? 44 : 53), Theme.WidgetMoyen, Theme.Texte);
            string aide = choix < 0 ? Langue.T("Glissez un widget sur le bureau ou cliquez pour l’ajouter.", "Drag a widget onto the desktop, or click to add it.")
                : SurLeBureau(tuiles[choix].Widget) ? Langue.T("Suppr pour retirer le widget du bureau", "Press Del to remove the widget from the desktop") : Langue.T("Entrée pour ajouter le widget au bureau", "Press Enter to add the widget to the desktop");
            if (champ.G > 390 && tuiles.Count > 0) p.Ecrire(aide, new RectF(MARGE, 44, champ.G - 12, 64), Theme.Raccourci, Theme.Texte2);
            p.RemplirArrondi(champ, 16, Theme.RechercheFond);
            p.ContourArrondi(champ, 16, filtre.Length == 0 ? Theme.RechercheBord : Theme.Accent, 1);
            p.Ecrire("\uE721", new RectF(champ.G + 12, champ.H, champ.G + 34, champ.B), Theme.LanceurGlyphe, Theme.Texte2);
            string libelle = filtre.Length > 0 ? filtre : champ.D - champ.G < 220 ? Langue.T("Rechercher", "Search") : Langue.T("Rechercher un widget", "Search for a widget");
            p.Ecrire(Pinceau.Tronquer(libelle, Theme.LanceurTexte, champ.D - champ.G - 72, filtre.Length > 0),
                new RectF(champ.G + 36, champ.H, champ.D - 34, champ.B), Theme.LanceurTexte, filtre.Length == 0 ? Theme.Texte2 : Theme.Texte);
            if (filtre.Length > 0)
            {
                var effacer = new RectF(champ.D - 32, champ.H, champ.D, champ.B);
                p.Ecrire("\uE711", effacer, Theme.WidgetGlyphePetit, EstSurvolee("effacer") ? Theme.Texte : Theme.Texte2, DirectWrite.ALIGNE_CENTRE, false);
                DeclarerZone("effacer", effacer, delegate { Filtre(""); }, null);
            }
        }

        protected override void DessinerContenu(Pinceau p)
        {
            var vue = Vue;
            contenu = Disposer(Filtrer(Familles(), filtre), FormatDe, vue.D - vue.G, rubriques, tuiles);
            if (choix >= tuiles.Count) choix = -1;
            if (suivre && choix >= 0)
            {
                var r = tuiles[choix].Apercu;
                if (r.H - 4 < defile) defile = choix == 0 ? 0 : r.H - 4;
                else if (r.B + PIED > defile + vue.B - vue.H) defile = r.B + PIED - (vue.B - vue.H);
            }
            suivre = false;
            Entete(p);
            if (tuiles.Count == 0)
                p.Ecrire(Langue.T("Aucun widget trouvé", "No widgets found"), vue, Theme.WidgetTitre, Theme.Texte2, DirectWrite.ALIGNE_CENTRE, false);
            var termine = new RectF(Cadre.D - MARGE - 92, 24, Cadre.D - MARGE, 52);
            p.RemplirArrondi(termine, 14, EstSurvolee("termine") ? Theme.Accent : Theme.Accent.Opacite(.82f));
            p.Ecrire(Langue.T("Terminé", "Done"), termine, Theme.Menu, Theme.Texte, DirectWrite.ALIGNE_CENTRE, false);
            DeclarerZone("termine", termine, Fermer, null);
            p.Remplir(new RectF(MARGE, ENTETE - 8, Cadre.D - MARGE, ENTETE - 7), Theme.Survol);

            defile = Borner(defile, contenu, vue.B - vue.H);
            var sous = p.Toile.Fenetre((int)vue.G, (int)vue.H, (int)(vue.D - vue.G), (int)(vue.B - vue.H));
            if (sous == null) return;
            float hv = vue.B - vue.H;
            using (var q = new Pinceau(sous, p, (int)vue.G, (int)vue.H))
            {
                foreach (var r in rubriques)
                {
                    float y = r.Haut - defile;
                    if (y < -8 || y + RUBRIQUE - 6 > hv) continue;
                    q.Ecrire(r.Titre, new RectF(0, y + 8, LargeurContenu, y + RUBRIQUE - 6), Theme.WidgetTitre, Theme.Texte2);
                }
                foreach (var t in tuiles) PeindreTuile(q, t, hv);
            }
            // Dans l'ordre : aperçu, tailles, bouton. Le dernier déclaré passe devant.
            foreach (var t in tuiles)
            {
                var tuile = t; var w = t.Widget;
                var a = Couper(EnFenetre(t.Apercu, vue), vue);
                if (!Vide(a)) DeclarerZone("w:" + w.Cle, a, delegate { if (!SurLeBureau(w)) Ajouter(w); }, null);
                var tailles = Tailles(t);
                for (int i = 0; i < tailles.Count; i++)
                {
                    var f = w.Formats[i];
                    var z = Couper(EnFenetre(tailles[i], vue), vue);
                    if (!Vide(z)) DeclarerZone("t:" + w.Cle + ":" + i, z, delegate { ChoisirTaille(w, f); }, null);
                }
                if (survolee == w.Cle)
                {
                    var b = Couper(EnFenetre(Bouton(tuile), vue), vue);
                    if (!Vide(b)) DeclarerZone("b:" + w.Cle, b, delegate { if (SurLeBureau(w)) Retirer(w); else Ajouter(w); }, null, SurLeBureau(w));
                }
            }
            // Barre de défilement, si tout ne tient pas.
            if (contenu > hv)
            {
                float hb = Math.Max(32, hv * hv / contenu), yb = vue.H + (hv - hb) * (defile / (contenu - hv));
                p.RemplirArrondi(new RectF(Cadre.D - 12, yb, Cadre.D - 7, yb + hb), 2.5f, new Couleur(255, 255, 255, .22f));
            }
        }

        void PeindreTuile(Pinceau q, Tuile t, float hv)
        {
            var w = t.Widget;
            var a = new RectF(t.Apercu.G, t.Apercu.H - defile, t.Apercu.D, t.Apercu.B - defile);
            if (a.B + PIED < 0 || a.H > hv) return;
            bool sur = SurLeBureau(w);
            var s = new Scene(q, a, t.Format, w.Cle, c => false, (c, z, act) => { });
            s.Commencer();
            try { w.Peindre(s); }
            catch (Exception e) { Journal.Erreur("Widget " + w.Cle + " : " + e.Message); }
            s.Finir();
            if (choix >= 0 && tuiles[choix] == t)
                q.ContourArrondi(new RectF(a.G + 1, a.H + 1, a.D - 1, a.B - 1), Theme.WidgetRayon, Theme.Accent, 2);
            // Nom, et une coche si le widget est sur le bureau.
            float lNom = Math.Min(Pinceau.Largeur(w.Nom, Theme.WidgetGras), a.D - a.G - 24);
            q.Ecrire(Pinceau.Tronquer(w.Nom, Theme.WidgetGras, lNom + 1), new RectF(a.G + 2, a.B + 8, a.G + 2 + lNom + 1, a.B + 28), Theme.WidgetGras, Theme.Texte);
            if (sur) q.Ecrire(COCHE, new RectF(a.G + 8 + lNom, a.B + 8, a.G + 28 + lNom, a.B + 28), Theme.MenuGlyphe, Theme.Accent, DirectWrite.ALIGNE_CENTRE, false);
            var tailles = Tailles(t);
            for (int i = 0; i < tailles.Count; i++)
            {
                var r = tailles[i]; var z = new RectF(r.G, r.H - defile, r.D, r.B - defile);
                bool choisie = w.Formats[i] == t.Format, survol = EstSurvolee("t:" + w.Cle + ":" + i);
                if (choisie || survol) q.RemplirArrondi(z, 10, choisie ? Theme.WidgetBoutonSurvol : Theme.Survol);
                q.Ecrire(NomTaille(w.Formats[i]), z, Theme.Raccourci, choisie ? Theme.Texte : Theme.Texte2, DirectWrite.ALIGNE_CENTRE, false);
            }
            // Au survol : « + » pour l'ajouter, « − » pour le retirer.
            if (survolee == w.Cle)
            {
                var b = Bouton(t); b = new RectF(b.G, b.H - defile, b.D, b.B - defile);
                bool dessus = EstSurvolee("b:" + w.Cle);
                q.Disque((b.G + b.D) / 2, (b.H + b.B) / 2, BOUTON / 2f, sur ? new Couleur(0x3A, 0x3C, 0x44, dessus ? 1f : .92f) : (dessus ? Theme.Accent : Theme.Accent.Opacite(.9f)));
                q.Ecrire(sur ? MOINS : PLUS, b, Theme.MenuGlyphe, Theme.Texte, DirectWrite.ALIGNE_CENTRE, false);
            }
        }

        protected override void SurvolChange(string cle)
        {
            string w = null;
            if (cle != null && cle.Length > 2 && cle[1] == ':')
            {
                w = cle.Substring(2);
                int i = w.IndexOf(':');
                if (i >= 0) w = w.Substring(0, i);
            }
            survolee = w;
        }

        protected override void Molette(string cle, int delta)
        {
            int n = Crans(ref resteMolette, delta);
            if (n == 0) return;
            var vue = Vue;
            float d = Borner(defile - n * CRAN, contenu, vue.B - vue.H);
            if (d == defile) return;
            defile = d; choix = -1; survolee = null;
            Redessiner();
        }

        // ---------- glisser un widget sur le bureau ----------

        Tuile TuileSous(int x, int y)
        {
            var vue = Vue;
            foreach (var t in tuiles)
            {
                var a = Couper(EnFenetre(t.Apercu, vue), vue);
                if (!Vide(a) && x >= a.G && x < a.D && y >= a.H && y < a.B) return t;
            }
            return null;
        }

        protected override IntPtr Message(int msg, IntPtr wp, IntPtr lp, ref bool traite)
        {
            switch (msg)
            {
                case 0x0102:   // WM_CHAR
                    traite = true;
                    if (glisse || saisie != null) break;
                    string saisi = frappe.Recevoir((char)(long)wp);
                    if (saisi != null) Filtre(filtre + saisi);
                    break;
                case Win32.WM_LBUTTONDOWN:
                    glisse = false;
                    saisie = TuileSous(Win32.BasMot(lp), Win32.HautMot(lp));
                    if (saisie != null)
                    {
                        Win32.POINT c; Win32.GetCursorPos(out c);
                        var a = EnFenetre(saisie.Apercu, Vue);
                        ax = c.X; ay = c.Y; dx = c.X - (X + (int)a.G); dy = c.Y - (Y + (int)a.H);
                    }
                    break;   // un clic sans déplacement reste un clic
                case Win32.WM_MOUSEMOVE:
                    if (saisie == null) break;
                    if (((long)wp & MK_LBUTTON) == 0) { if (glisse) Lacher(); saisie = null; break; }
                    {
                        Win32.POINT c; Win32.GetCursorPos(out c);
                        if (!glisse)
                        {
                            if (Math.Abs(c.X - ax) < Win32.GetSystemMetrics(SM_CXDRAG) && Math.Abs(c.Y - ay) < Win32.GetSystemMetrics(SM_CYDRAG)) break;
                            glisse = true;
                            Win32.SetCapture(Hwnd);
                            fantome.Montrer(saisie.Widget, saisie.Format, c.X - dx, c.Y - dy);
                        }
                        else fantome.Suivre(c.X - dx, c.Y - dy);
                        traite = true;
                    }
                    break;
                case Win32.WM_LBUTTONUP:
                    if (glisse) { traite = true; Lacher(); }
                    saisie = null;
                    break;
                case Win32.WM_CAPTURECHANGED:
                    if (glisse && lp != Hwnd) Annuler();
                    else if (!glisse) saisie = null;
                    break;
            }
            return IntPtr.Zero;
        }

        // Pose la carte là où on la lâche, ou annule.
        void Lacher()
        {
            var t = saisie;
            Win32.POINT c; Win32.GetCursorPos(out c);
            var carte = fantome.Carte;
            Finir();
            if (t == null) return;
            if (Deposable(c.X, c.Y, new Win32.RECT(X, Y, X + Largeur, Y + Hauteur), Win32.ZoneDeTravail())) Poser(t.Widget, carte);
            Redessiner();
        }

        void Annuler() { Finir(); }

        void Finir()
        {
            glisse = false; saisie = null;
            Win32.ReleaseCapture();
            fantome.Masquer();
            fantome.RendreImage();
        }

        protected override void Touche(int vk)
        {
            frappe.Reinitialiser();
            if (vk == 0x1B)
            {
                if (glisse) Annuler();
                else if (filtre.Length > 0) Filtre("");
                else Fermer();
                return;
            }
            if (glisse || saisie != null) return;
            if (vk == 0x08) { if (filtre.Length > 0) Filtre(Texte.SansDernier(filtre)); return; }
            if (tuiles.Count == 0) return;
            if (vk == 0x0D || vk == 0x2E)
            {
                if (choix < 0) return;
                var w = tuiles[choix].Widget;
                if (vk == 0x0D && !SurLeBureau(w)) Ajouter(w);
                else if (vk == 0x2E && SurLeBureau(w)) Retirer(w);
                return;
            }
            if (vk == 0x24) choix = 0;
            else if (vk == 0x23) choix = tuiles.Count - 1;
            else if (vk == 0x25 || vk == 0x27 || vk == 0x09)
                choix = Math.Max(0, Math.Min(tuiles.Count - 1, choix + (vk == 0x25 ? -1 : 1)));
            else if (vk == 0x26 || vk == 0x28) choix = Voisine(tuiles, choix, vk == 0x26 ? -1 : 1);
            else return;
            suivre = true;
            Redessiner();
        }

        // Les rangées n'ont pas le même nombre de widgets : on prend le centre le plus proche.
        internal static int Voisine(List<Tuile> liste, int i, int sens)
        {
            if (i < 0) return 0;
            var a = liste[i].Apercu;
            float distance = float.MaxValue, ecart = float.MaxValue;
            int meilleure = i;
            for (int j = i + sens; j >= 0 && j < liste.Count; j += sens)
            {
                var b = liste[j].Apercu;
                float dy = sens * (b.H - a.H);
                if (dy <= 0) continue;
                if (dy > distance) break;
                float dx = Math.Abs(b.G + b.D - a.G - a.D);
                if (dx < ecart) { ecart = dx; distance = dy; meilleure = j; }
            }
            return meilleure;
        }

        protected override bool RendreEnFermant { get { return true; } }

        protected override void AvantFermeture()
        {
            if (glisse) Annuler();
            survolee = null; saisie = null; filtre = ""; choix = -1;
        }

        public override void Dispose() { fantome.Dispose(); base.Dispose(); }
    }
}
