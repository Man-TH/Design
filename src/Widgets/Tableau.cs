using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using Design.Capsule;
using Design.Interface;
using Design.Natif;

namespace Design.Widgets
{
    // Place et anime les widgets du bureau, une fenêtre par carte. Par défaut, chaque widget a son côté et
    // les cartes s'empilent en colonnes depuis le bord. Une carte glissée se pose où l'on veut, sans
    // recouvrir une autre carte ni une icône ; la disposition affichée est alors enregistrée.
    // Un widget n'est relu qu'à son rythme et quand le bureau est visible, ou quand il signale lui-même un
    // changement.
    // Réglages : « widgets.affiches » (0 pour aucun), « widgets.liste » (clés dans l'ordre, absente par
    // défaut), « widgets.places » (voir Placement).
    public sealed class Tableau : IDisposable
    {
        const int MINUTERIE_BASE = 100, MINUTERIE_GALERIE = 99, AIMANT = 12;
        // Rythme des aperçus de mesures quand la galerie est ouverte. Les autres aperçus ne sont pas relus.
        static readonly TimeSpan ApercuMesure = TimeSpan.FromSeconds(5);
        static int Marge { get { return Theme.WidgetEcart; } }
        // Disposition par défaut : la journée à gauche, la machine et le travail à droite. Les tailles valent
        // tant que l'utilisateur n'en a pas choisi d'autres.
        public static readonly string[] Origine = { "calendrier", "meteo", "agenda", "poste", "reseau", "fichiers", "tempsecran" };
        public const string OrigineFormats = "meteo=G";

        static string Formats() { return Reglages.Texte("widgets.formats", OrigineFormats); }

        readonly Carte pilote = new Carte(null);
        readonly Dictionary<Widget, Carte> cartes = new Dictionary<Widget, Carte>();
        Widget dernier;   // dernière carte déplacée ou changée de taille : placée après les autres
        readonly Menu menu = new Menu();
        readonly GalerieWidgets galerie = new GalerieWidgets();
        readonly HashSet<Widget> apercus = new HashSet<Widget>();   // démarrés pour la galerie seulement
        readonly Dictionary<Widget, DateTime> prochaine = new Dictionary<Widget, DateTime>();
        readonly HashSet<Widget> aRelire = new HashSet<Widget>(), enLecture = new HashSet<Widget>();
        readonly List<Widget> tous = new List<Widget>(), montres = new List<Widget>();
        bool affiches, vus;
        List<Win32.RECT> icones = new List<Win32.RECT>();   // icônes du bureau à la dernière disposition

        public Tableau(Ile ile)
        {
            affiches = Reglages.Entier("widgets.affiches", 1) == 1;
            tous.AddRange(Catalogue.Tous(ile));
            pilote.Minuterie = delegate(int id) { if (id == MINUTERIE_GALERIE) RelireApercus(); else Echeance(id - MINUTERIE_BASE); };
            pilote.Signal = Signaux;
            foreach (var w in tous)
            {
                var widget = w;
                widget.Signaler = delegate { lock (aRelire) aRelire.Add(widget); Win32.PostMessage(pilote.Hwnd, Carte.WM_SIGNAL, IntPtr.Zero, IntPtr.Zero); };
            }
            galerie.Familles = delegate { return Catalogue.ParFamille(tous); };
            galerie.SurLeBureau = w => affiches && montres.Contains(w);
            galerie.FormatDe = w => Grille.Choisie(Formats(), w);
            galerie.Ajouter = w => Montrer(w, null);
            galerie.Retirer = Cacher;
            galerie.Poser = (w, r) => Montrer(w, r);
            galerie.ChoisirTaille = delegate(Widget w, Format f)
            {
                Reglages.Ecrire("widgets.formats", Grille.Ecrire(Formats(), w.Cle, f));
                if (affiches && montres.Contains(w)) Reposer(w);
                galerie.Redessiner();
            };
        }

        Carte CarteDe(Widget w)
        {
            Carte c;
            if (cartes.TryGetValue(w, out c)) return c;
            c = new Carte(w.Cle);
            c.Menu = OuvrirMenu;
            c.Deposee = Deposer;
            c.Rendue = Ranger;
            cartes[w] = c;
            return c;
        }

        public bool Affiches { get { return affiches; } }

        // Widgets montrés, dans l'ordre. Les clés inconnues sont ignorées.
        public static List<string> Liste(string reglage, IEnumerable<string> connues)
        {
            var c = new HashSet<string>(connues);
            var l = new List<string>();
            foreach (var k in (reglage ?? string.Join(",", Origine)).Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                if (c.Contains(k.Trim()) && !l.Contains(k.Trim())) l.Add(k.Trim());
            return l;
        }

        Widget De(string cle) { return tous.Find(w => w.Cle == cle); }

        public void Demarrer()
        {
            if (!affiches) return;
            montres.Clear();
            foreach (var k in Liste(Reglages.Texte("widgets.liste", null), tous.ConvertAll(w => w.Cle))) montres.Add(De(k));
            var maintenant = DateTime.Now;
            foreach (var w in montres) Lancer(w, maintenant);
            Redisposer();
            vus = false;
            Juger();
            Journal.Info("Widgets : " + montres.Count + " carte(s)" + (Placement.Lire(Places()).Count > 0 ? ", disposition de l'utilisateur" : ""));
        }

        // Démarre le widget, sauf si la galerie l'a déjà fait, et le relit.
        void Lancer(Widget w, DateTime maintenant)
        {
            if (!apercus.Remove(w)) w.Demarrer();
            if (w.Lent) { LireAPart(w); return; }
            try { w.Relire(maintenant); } catch (Exception e) { Journal.Erreur("Widget " + w.Cle + " : " + e.Message); }
            prochaine[w] = maintenant + w.Rythme;
        }

        public void Arreter()
        {
            foreach (var w in montres) { w.Arreter(); Win32.KillTimer(pilote.Hwnd, new IntPtr(MINUTERIE_BASE + tous.IndexOf(w))); }
            montres.Clear();
            foreach (var c in cartes.Values) c.Disposer(null, Format.Moyen, 0, 0);
            prochaine.Clear();
        }

        // Montre ou retire tous les widgets (menu système).
        public void Basculer(bool oui)
        {
            if (oui == affiches) return;
            affiches = oui;
            Reglages.Ecrire("widgets.affiches", oui ? 1 : 0);
            if (oui) Demarrer(); else Arreter();
            Journal.Info("Widgets : " + (oui ? "affichés" : "retirés"));
        }

        // Heure ou premier jour de la semaine changés dans Windows.
        public void Repeindre() { foreach (var c in cartes.Values) if (c.Visible) c.Redessiner(); }

        // Écran ou zone de travail changés : les cartes se replacent.
        public void Replacer() { if (affiches) { Redisposer(); Juger(); } }

        void Changer(List<string> liste)
        {
            Reglages.Ecrire("widgets.liste", string.Join(",", liste));
            Arreter(); Demarrer();
        }

        // Menu d'une carte.
        void OuvrirMenu(Widget w)
        {
            Win32.POINT c; Win32.GetCursorPos(out c);
            var l = new List<ElementMenu>();
            if (w != null)
            {
                var cle = w.Cle;
                if (w.Formats.Length > 1)
                {
                    var actuelle = Grille.Choisie(Formats(), w);
                    var tailles = new List<ElementMenu>();
                    foreach (var f in w.Formats)
                    {
                        var choisie = f;
                        tailles.Add(ElementMenu.Case(f == Format.Petit ? Langue.T("Petit", "Small") : f == Format.Moyen ? Langue.T("Moyen", "Medium") : Langue.T("Grand", "Large"), f == actuelle, delegate
                        {
                            Reglages.Ecrire("widgets.formats", Grille.Ecrire(Formats(), cle, choisie));
                            Reposer(w);
                        }));
                    }
                    l.Add(ElementMenu.Sous(Langue.T("Taille", "Size"), "", tailles));
                }
                l.Add(ElementMenu.Ligne(Langue.T("Supprimer le widget", "Remove widget"), null, "\uE74D", delegate { Cacher(w); }));
                l.Add(ElementMenu.Separation());
            }
            l.Add(ElementMenu.Ligne(Langue.T("Ajouter des widgets…", "Add widgets…"), null, "\uE710", Galerie));
            l.Add(ElementMenu.Ligne(Langue.T("Disposition d’origine", "Reset layout"), null, "", Origines));
            l.Add(ElementMenu.Ligne(Langue.T("Retirer les widgets du bureau", "Remove widgets from desktop"), null, "", delegate { Basculer(false); }));
            menu.Ouvrir(l, c.X, c.Y, 260, null);
        }

        // Ouvre la galerie. Les widgets absents du bureau sont démarrés pour leur aperçu, puis arrêtés à la
        // fermeture.
        public void Galerie()
        {
            if (galerie.Ouvert) return;
            var maintenant = DateTime.Now;
            foreach (var w in tous)
            {
                if ((affiches && montres.Contains(w)) || !apercus.Add(w)) continue;
                try { w.Demarrer(); } catch (Exception e) { Journal.Erreur("Widget " + w.Cle + " : " + e.Message); }
                if (w.Lent) LireAPart(w);
                else try { w.Relire(maintenant); } catch (Exception e) { Journal.Erreur("Widget " + w.Cle + " : " + e.Message); }
            }
            Win32.SetTimer(pilote.Hwnd, new IntPtr(MINUTERIE_GALERIE), 1000, IntPtr.Zero);
            galerie.Ouvrir(delegate
            {
                Win32.KillTimer(pilote.Hwnd, new IntPtr(MINUTERIE_GALERIE));
                foreach (var w in apercus) try { w.Arreter(); } catch (Exception e) { Journal.Erreur("Widget " + w.Cle + " : " + e.Message); }
                apercus.Clear();
                long avant = GC.GetTotalMemory(false), prive = System.Diagnostics.Process.GetCurrentProcess().PrivateMemorySize64;
                Journal.Info("Galerie des widgets fermée : tas " + (avant >> 20) + " Mo, mémoire privée " + (prive >> 20) + " Mo");
            });
        }

        // Relit les aperçus de mesures chaque seconde. Ceux du bureau aussi, car le bureau peut être caché.
        void RelireApercus()
        {
            if (!galerie.Ouvert) { Win32.KillTimer(pilote.Hwnd, new IntPtr(MINUTERIE_GALERIE)); return; }
            var maintenant = DateTime.Now;
            bool relu = false;
            var a = new List<Widget>(apercus);
            if (!vus) a.AddRange(montres);
            foreach (var w in a)
            {
                if (w.Rythme <= TimeSpan.Zero || w.Rythme > ApercuMesure) continue;
                relu = true;
                if (w.Lent) LireAPart(w);
                else try { w.Relire(maintenant); } catch (Exception e) { Journal.Erreur("Widget " + w.Cle + " : " + e.Message); }
            }
            if (relu) galerie.Redessiner();
        }

        // Ajoute un widget à la place voulue, ou à sa place par défaut. Les autres ne bougent pas.
        void Montrer(Widget w, Win32.RECT? voulue)
        {
            var liste = Liste(Reglages.Texte("widgets.liste", null), tous.ConvertAll(x => x.Cle));
            if (!liste.Contains(w.Cle)) liste.Add(w.Cle);
            Reglages.Ecrire("widgets.liste", string.Join(",", liste));
            if (voulue.HasValue) Placer(w, voulue.Value); else if (!montres.Contains(w)) Oublier(w.Cle);
            if (!affiches) Basculer(true);
            else
            {
                if (!montres.Contains(w)) { montres.Add(w); Lancer(w, DateTime.Now); }
                Reposer(w);
                Juger();
            }
            Journal.Info("Widgets : « " + w.Nom + " » " + (voulue.HasValue ? "posé depuis la galerie en " + voulue.Value.Left + "," + voulue.Value.Top : "ajouté depuis la galerie"));
            galerie.Redessiner();
        }

        // Retire un widget. Si la galerie est ouverte, il reste démarré pour son aperçu.
        void Cacher(Widget w)
        {
            var liste = Liste(Reglages.Texte("widgets.liste", null), tous.ConvertAll(x => x.Cle));
            liste.Remove(w.Cle);
            Reglages.Ecrire("widgets.liste", string.Join(",", liste));
            if (montres.Remove(w))
            {
                Win32.KillTimer(pilote.Hwnd, new IntPtr(MINUTERIE_BASE + tous.IndexOf(w)));
                prochaine.Remove(w);
                if (galerie.Ouvert) apercus.Add(w);
                else try { w.Arreter(); } catch (Exception e) { Journal.Erreur("Widget " + w.Cle + " : " + e.Message); }
                Carte c; if (cartes.TryGetValue(w, out c)) c.Disposer(null, Format.Moyen, 0, 0);
                Redisposer();
                if (Placement.Lire(Places()).Count > 0) Retenir();
            }
            Journal.Info("Widgets : « " + w.Nom + " » retiré du bureau");
            galerie.Redessiner();
        }

        // Remet la liste, les tailles et les places par défaut.
        void Origines()
        {
            Reglages.Ecrire("widgets.formats", OrigineFormats);
            Reglages.Ecrire("widgets.places", "");
            Changer(new List<string>(Origine));
        }

        // ---------- places posées à la main ----------

        // Place voulue pour une carte lâchée : aimantée, ramenée dans la zone de travail, puis enregistrée
        // avec toute la disposition.
        void Placer(Widget w, Win32.RECT r)
        {
            var zone = Win32.ZoneDeTravail();
            var autres = new List<Win32.RECT>();
            foreach (var k in cartes.Values) if (k.Widget != null && k.Widget != w && k.Visible) autres.Add(k.Occupee);
            var voulue = Placement.Aimanter(r, autres, zone, Marge, Theme.WidgetEcart, AIMANT);
            if (affiches && montres.Count > 0) Retenir();
            var p = Placement.Lire(Places());
            p[w.Cle] = Fractions(Placement.Ramener(voulue, zone, Marge), zone);
            Reglages.Ecrire("widgets.places", Placement.Ecrire(p));
        }

        static string Places() { return Reglages.Texte("widgets.places", ""); }

        // Un widget remis sur le bureau oublie son ancienne place, que d'autres ont pu prendre.
        static void Oublier(string cle)
        {
            var p = Placement.Lire(Places());
            if (p.Remove(cle)) Reglages.Ecrire("widgets.places", Placement.Ecrire(p));
        }

        static int[] Fractions(Win32.RECT r, Win32.RECT zone)
        {
            return new[] { Placement.Fraction(r.Left, zone.Left, zone.Right, r.Right - r.Left, Marge), Placement.Fraction(r.Top, zone.Top, zone.Bottom, r.Bottom - r.Top, Marge) };
        }

        // Enregistre la place actuelle de chaque carte.
        void Retenir()
        {
            var zone = Win32.ZoneDeTravail();
            var p = new Dictionary<string, int[]>();
            foreach (var w in montres) { Carte c; if (cartes.TryGetValue(w, out c) && c.Widget == w) p[w.Cle] = Fractions(c.Occupee, zone); }
            Reglages.Ecrire("widgets.places", Placement.Ecrire(p));
        }

        // Carte lâchée : elle prend la place libre la plus proche.
        void Deposer(Carte c)
        {
            var w = c.Widget;
            if (w == null) return;
            Placer(w, c.Occupee);
            Reposer(w);
            Journal.Info("Widgets : « " + w.Nom + " » posé en " + c.X + "," + c.Y);
        }

        // Refait la disposition en plaçant ce widget après les autres.
        void Reposer(Widget w)
        {
            dernier = w;
            try { Redisposer(); } finally { dernier = null; }
            if (Placement.Lire(Places()).Count > 0) Retenir();
        }

        // ---------- disposition ----------

        // Calcule la place de chaque carte. On part de la disposition par défaut (colonnes de chaque côté,
        // décalées des icônes du bureau) et on applique les places choisies à la main. Puis chaque carte,
        // dans l'ordre, prend la place libre la plus proche ; la dernière déplacée passe en dernier.
        void Redisposer()
        {
            var zone = Win32.ZoneDeTravail();
            var ecran = Win32.EcranPrincipal();
            icones = IconesBureau.Lire();
            var formats = new Dictionary<Widget, Format>();
            var origine = PlacesOrigine(zone, ecran, formats);
            var places = Placement.Lire(Places());
            var ordre = new List<Widget>();
            foreach (var w in montres) if (w != dernier && places.ContainsKey(w.Cle)) ordre.Add(w);
            foreach (var w in montres) if (w != dernier && !places.ContainsKey(w.Cle)) ordre.Add(w);
            if (dernier != null && montres.Contains(dernier)) ordre.Add(dernier);
            var voulues = new List<Win32.RECT>();
            foreach (var w in ordre)
            {
                var o = origine[w]; int l = o.Right - o.Left, h = o.Bottom - o.Top; int[] f;
                if (!places.TryGetValue(w.Cle, out f)) { voulues.Add(o); continue; }
                int x = Placement.Position(f[0], zone.Left, zone.Right, l, Marge), y = Placement.Position(f[1], zone.Top, zone.Bottom, h, Marge);
                voulues.Add(new Win32.RECT(x, y, x + l, y + h));
            }
            var libres = new bool[ordre.Count];
            var r = Placement.Resoudre(voulues, icones, zone, Marge, Theme.WidgetEcart, libres);
            for (int i = 0; i < ordre.Count; i++)
            {
                if (!libres[i]) Journal.Info("Widgets : aucune place libre pour « " + ordre[i].Nom + " », posé sur les autres");
                var c = CarteDe(ordre[i]);
                c.Disposer(ordre[i], formats[ordre[i]], r[i].Left, r[i].Top);
                Ranger(c);
            }
            foreach (var p in cartes) if (!montres.Contains(p.Key) && p.Value.Widget != null) p.Value.Disposer(null, Format.Moyen, 0, 0);
        }

        Dictionary<Widget, Win32.RECT> PlacesOrigine(Win32.RECT zone, Win32.RECT ecran, Dictionary<Widget, Format> formats)
        {
            var d = new Dictionary<Widget, Win32.RECT>();
            float max = zone.Bottom - zone.Top - Theme.WidgetHaut - Theme.WidgetBord;
            string reglage = Formats();
            foreach (bool droite in new[] { false, true })
            {
                var cote = montres.FindAll(w => w.ADroite == droite);
                var f = cote.ConvertAll(w => Grille.Choisie(reglage, w));
                var r = new List<RectF>(); var rangs = new List<int>();
                Grille.Poser(f, max, r, rangs);
                int n = 0;
                foreach (int k in rangs) n = Math.Max(n, k + 1);
                // Décale les colonnes qui recouvriraient des icônes du bureau.
                int retrait = n == 0 ? 0 : Retrait(icones, ecran, n * (Theme.WidgetLargeur + Theme.WidgetEcart) - Theme.WidgetEcart, ecran.Top + Theme.WidgetHaut, ecran.Bottom, droite);
                for (int i = 0; i < cote.Count; i++)
                {
                    int decale = retrait + rangs[i] * (Theme.WidgetLargeur + Theme.WidgetEcart);
                    int x = droite ? ecran.Right - Theme.WidgetBord - Theme.WidgetLargeur - decale : ecran.Left + Theme.WidgetBord + decale;
                    int y = ecran.Top + Theme.WidgetHaut;
                    d[cote[i]] = new Win32.RECT(x + (int)r[i].G, y + (int)r[i].H, x + (int)r[i].D, y + (int)r[i].B);
                    formats[cote[i]] = f[i];
                }
            }
            return d;
        }

        // Décalage d'un côté : la bande des colonnes glisse vers le centre jusqu'à ne plus toucher d'icône.
        // Si elle devait dépasser le milieu de l'écran, on renonce : mieux vaut le bord.
        public static int Retrait(List<Win32.RECT> icones, Win32.RECT ecran, int largeur, int haut, int bas, bool droite)
        {
            int r = 0, milieu = (ecran.Left + ecran.Right) / 2;
            for (int tour = 0; tour <= icones.Count; tour++)
            {
                int g = droite ? ecran.Right - Theme.WidgetBord - r - largeur : ecran.Left + Theme.WidgetBord + r, d = g + largeur;
                if (droite ? g < milieu : d > milieu) return 0;
                bool touche = false; int bord = droite ? int.MaxValue : int.MinValue;
                foreach (var i in icones)
                {
                    if (i.Right <= g || i.Left >= d || i.Bottom <= haut || i.Top >= bas) continue;
                    touche = true;
                    bord = droite ? Math.Min(bord, i.Left) : Math.Max(bord, i.Right);
                }
                if (!touche) return r;
                r = droite ? ecran.Right - bord : bord - ecran.Left;
            }
            return 0;
        }

        // ---------- rang au bureau et visibilité ----------

        // Les cartes se placent juste au-dessus de la fenêtre qui porte les icônes du bureau : sous les
        // applications, mais devant le fond d'écran, animé ou non.
        static void Ranger(Carte c)
        {
            if (!c.Visible || c.Glisse) return;
            IntPtr bureau = IconesBureau.Hote();
            IntPtr dessus = bureau == IntPtr.Zero ? IntPtr.Zero : Win32.GetWindow(bureau, GW_HWNDPREV);
            if (dessus == c.Hwnd || dessus == c.Dessous) return;
            c.Ranger(dessus == IntPtr.Zero ? HWND_BOTTOM : dessus);
        }

        // Appelé à chaque changement d'application active.
        public void Suivre(string application)
        {
            if (!affiches) return;
            foreach (var w in montres) w.PremierPlan(application);
            RangerBloc();
            Juger();
        }

        // On ne replace le bloc que si une autre fenêtre s'y est glissée ; le refaire à chaque fois coûtait
        // trois déplacements par carte.
        void RangerBloc()
        {
            var bloc = new HashSet<IntPtr>();
            var aRanger = new List<Carte>();
            foreach (var c in cartes.Values) if (c.Visible && !c.Glisse) { c.Fenetres(bloc); aRanger.Add(c); }
            if (aRanger.Count == 0) return;
            if (BlocIntact(IconesBureau.Hote(), bloc, h => Win32.GetWindow(h, GW_HWNDPREV), Win32.Montree)) return;
            foreach (var c in aRanger) Ranger(c);
            Journal.Info("Cartes : bloc reposé au-dessus du bureau (" + aRanger.Count + " carte(s))");
        }

        // Vrai si, en remontant depuis le bureau, on ne croise que les fenêtres du bloc ou des fenêtres
        // invisibles. « precedente » rend la fenêtre juste au-dessus.
        public static bool BlocIntact(IntPtr bureau, ICollection<IntPtr> bloc, Func<IntPtr, IntPtr> precedente, Func<IntPtr, bool> montree)
        {
            if (bureau == IntPtr.Zero) return false;
            var vues = new HashSet<IntPtr>();
            var croisees = new HashSet<IntPtr>();
            for (IntPtr h = precedente(bureau); h != IntPtr.Zero && vues.Count < bloc.Count && croisees.Add(h); h = precedente(h))
            {
                if (bloc.Contains(h)) vues.Add(h);
                else if (montree(h)) return false;
            }
            return vues.Count == bloc.Count;
        }

        void Juger()
        {
            bool v = false;
            foreach (var c in cartes.Values) if (Visible(c)) { v = true; break; }
            if (v == vus) return;
            vus = v;
            // Bureau montré : les icônes ont pu bouger, on les relit.
            if (v && !MemesIcones(icones, IconesBureau.Lire())) Redisposer();
            if (v) Echoir(DateTime.Now);
            else foreach (var w in montres) Win32.KillTimer(pilote.Hwnd, new IntPtr(MINUTERIE_BASE + tous.IndexOf(w)));
        }

        public static bool MemesIcones(List<Win32.RECT> a, List<Win32.RECT> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++) if (!a[i].Equals(b[i])) return false;
            return true;
        }

        static bool Visible(Carte c)
        {
            if (!c.Visible || c.Widget == null) return false;
            var o = c.Occupee;
            int[] xs = { o.Left + 24, (o.Left + o.Right) / 2, o.Right - 24 };
            for (int y = o.Top + 24; y < o.Bottom; y += 60)
                foreach (int x in xs)
                    if (WindowFromPoint(new Win32.POINT { X = x, Y = y }) == c.Hwnd) return true;
            return false;
        }

        // ---------- relectures ----------

        // Relit les widgets échus et arme leur prochaine échéance.
        void Echoir(DateTime maintenant)
        {
            bool change = false;
            foreach (var w in montres)
            {
                if (w.Rythme <= TimeSpan.Zero) continue;
                DateTime t;
                if (!prochaine.TryGetValue(w, out t) || t <= maintenant)
                {
                    if (w.Lent) LireAPart(w);
                    else { try { w.Relire(maintenant); change = true; } catch (Exception e) { Journal.Erreur("Widget " + w.Cle + " : " + e.Message); } }
                    t = maintenant + w.Rythme;
                    prochaine[w] = t;
                }
                Win32.SetTimer(pilote.Hwnd, new IntPtr(MINUTERIE_BASE + tous.IndexOf(w)), (uint)Math.Max(100, (t - maintenant).TotalMilliseconds), IntPtr.Zero);
            }
            if (change) Redisposer();
        }

        void Echeance(int index)
        {
            if (index < 0 || index >= tous.Count) return;
            var w = tous[index];
            Win32.KillTimer(pilote.Hwnd, new IntPtr(MINUTERIE_BASE + index));
            prochaine[w] = DateTime.MinValue;
            Juger();
            if (vus) Echoir(DateTime.Now);
        }

        void LireAPart(Widget w)
        {
            lock (enLecture) { if (!enLecture.Add(w)) return; }
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { w.Relire(DateTime.Now); }
                catch (Exception e) { Journal.Erreur("Widget " + w.Cle + " : " + e.Message); }
                finally { lock (enLecture) enLecture.Remove(w); }
                lock (aRelire) aRelire.Add(null);   // lecture finie : un simple redessin
                Win32.PostMessage(pilote.Hwnd, Carte.WM_SIGNAL, IntPtr.Zero, IntPtr.Zero);
            });
        }

        // Avis des widgets, ramenés sur le fil de l'interface.
        void Signaux()
        {
            List<Widget> l;
            lock (aRelire) { l = new List<Widget>(aRelire); aRelire.Clear(); }
            var maintenant = DateTime.Now;
            foreach (var w in l)
                if (w != null && (montres.Contains(w) || apercus.Contains(w)))
                {
                    if (w.Lent) LireAPart(w);
                    else try { w.Relire(maintenant); } catch (Exception e) { Journal.Erreur("Widget " + w.Cle + " : " + e.Message); }
                }
            if (l.Count > 0 && montres.Count > 0) Redisposer();
            if (l.Count > 0 && galerie.Ouvert) galerie.Redessiner();
        }

        public void Dispose()
        {
            Arreter();
            menu.Dispose();
            galerie.Dispose();
            foreach (var c in cartes.Values) c.Dispose();
            pilote.Dispose();
        }

        const uint GW_HWNDPREV = 3;
        static readonly IntPtr HWND_BOTTOM = new IntPtr(1);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Win32.POINT p);
    }
}
