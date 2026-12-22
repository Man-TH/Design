using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Design.Interface;
using Design.Natif;

namespace Design.Widgets
{
    // « Design.exe /planche <fichier.bmp> » : peint tous les widgets, dans toutes leurs tailles, sur une
    // seule image. Pratique pour juger la galerie d'un coup ou comparer deux versions. N'agit pas sur le
    // bureau.
    public static class Planche
    {
        const int LARGEUR = 1400, MARGE = 32, ECART = 26, LEGENDE = 22;

        // Les erreurs vont dans « <image>.erreurs.txt » et non au journal. Les widgets liés à l'île ne la
        // reçoivent pas : ils montrent leur état de repos.
        static readonly List<string> erreurs = new List<string>();

        public static int Ecrire(string chemin)
        {
            erreurs.Clear();
            var widgets = Catalogue.Tous(null);
            foreach (var w in widgets) Essayer(w, delegate { w.Demarrer(); });
            foreach (var w in widgets) Essayer(w, delegate { w.Relire(DateTime.Now); });
            for (int i = 0; i < 12; i++)
            {
                Thread.Sleep(400);
                foreach (var w in widgets) if (w.Rythme > TimeSpan.Zero && w.Rythme <= TimeSpan.FromSeconds(5)) Essayer(w, delegate { w.Relire(DateTime.Now); });
            }

            // Les tailles de chaque widget à la suite, à la ligne quand la largeur manque.
            var places = new List<KeyValuePair<Widget, KeyValuePair<Format, RectF>>>();
            float x = MARGE, y = MARGE + LEGENDE, hRangee = 0;
            foreach (var w in widgets)
                foreach (var f in w.Formats)
                {
                    float l = Grille.Largeur(f), h = Grille.Hauteur(f);
                    if (x + l > LARGEUR - MARGE) { x = MARGE; y += hRangee + ECART + LEGENDE; hRangee = 0; }
                    places.Add(new KeyValuePair<Widget, KeyValuePair<Format, RectF>>(w, new KeyValuePair<Format, RectF>(f, new RectF(x, y, x + l, y + h))));
                    x += l + ECART; hRangee = Math.Max(hRangee, h);
                }
            // Verre du dock et des menus, sur fond clair puis sombre.
            float yVerre = y + hRangee + ECART + LEGENDE;
            var dock = global::Design.Dock.MesuresDock.Pour(Theme.DockCaseBase, 10, 2);
            const float MENUS = 500;   // rangée des menus de la barre et de l'île
            const float ARRET = 360;   // rangée de la boîte d'arrêt
            int largeur = LARGEUR, hauteur = (int)(yVerre + 2 * (dock.Hauteur + 250) + MENUS + ARRET + MARGE);

            IntPtr memoire = Marshal.AllocHGlobal(largeur * hauteur * 4);
            try
            {
                var toile = new Toile(memoire, largeur, hauteur);
                toile.Effacer();
                toile.Degrade(new RectF(0, 0, largeur, hauteur), 0, 0, largeur * .4f, hauteur, new[] { new Couleur(0x0B, 0x10, 0x2A, 1f), new Couleur(0x1D, 0x1F, 0x5C, 1f), new Couleur(0x3A, 0x13, 0x4A, 1f) }, new[] { 0f, .55f, 1f });
                var p = new Pinceau(toile);
                foreach (var e in places)
                {
                    var w = e.Key; var f = e.Value.Key; var r = e.Value.Value;
                    string nom = w.Nom + " · " + (f == Format.Petit ? Langue.T("petit", "small") : f == Format.Moyen ? Langue.T("moyen", "medium") : Langue.T("grand", "large"));
                    p.Ecrire(nom, new RectF(r.G + 4, r.H - LEGENDE, r.D, r.H - 4), Theme.WidgetLegende, Theme.Texte2);
                    p.Ombre(r, Theme.WidgetRayon, Theme.WidgetOmbreDecalage, Theme.WidgetOmbreFlou, Theme.WidgetOmbre);
                    var s = new Scene(p, r, f, w.Cle, c => false, (c, z, a) => { });
                    s.Commencer();
                    Essayer(w, delegate { w.Peindre(s); });
                    s.Finir();
                }
                for (int clair = 0; clair < 2; clair++)
                {
                    float yb = yVerre + clair * (dock.Hauteur + 250);
                    var bande = new RectF(0, yb - LEGENDE, largeur, yb + dock.Hauteur + 230);
                    if (clair == 0) toile.Degrade(bande, 0, bande.H, largeur, bande.B, new[] { new Couleur(0xE8, 0xC8, 0xF0, 1f), new Couleur(0x9A, 0xC8, 0xFF, 1f), new Couleur(0xF6, 0xE2, 0xB8, 1f) }, new[] { 0f, .5f, 1f });
                    p.Ecrire(clair == 0 ? Langue.T("Verre · fond clair : dock au repos, dock survolé, menu", "Glass · light background: dock at rest, dock hovered, menu") : Langue.T("Verre · fond sombre", "Glass · dark background"), new RectF(MARGE, yb - LEGENDE, largeur, yb - 4), Theme.WidgetLegende, clair == 0 ? new Couleur(0, 0, 0, .7f) : Theme.Texte2);
                    for (int k = 0; k < 2; k++)
                    {
                        var f = new RectF(MARGE + k * (dock.Largeur + 40), yb + 4, MARGE + k * (dock.Largeur + 40) + dock.Largeur, yb + 4 + dock.Hauteur);
                        p.Ombre(f, dock.Rayon, Theme.DockOmbreDecalage, Theme.DockOmbreFlou, Theme.DockOmbre);
                        Volet.PeindreVerre(p, f, dock.Rayon, Theme.DockFond, Theme.DockBord, Theme.DockBordExterieur);
                        if (k == 1) global::Design.Dock.DockFlottant.PeindreLueur(p, f, dock, f.G + dock.Marge + dock.Case * 3.5f);
                        for (int i = 0; i < 10; i++)
                        {
                            float gx = f.G + dock.Marge + i * dock.Case + (dock.Case - dock.Icone) / 2f, gy = f.H + dock.Marge + (dock.Case - dock.Icone) / 2f;
                            p.RemplirArrondi(new RectF(gx, gy, gx + dock.Icone, gy + dock.Icone), dock.Icone * .225f, Theme.Palette[i % Theme.Palette.Length].Opacite(.85f));
                        }
                    }
                    // Trois menus : avec sous-menu ouvert, avec raccourcis, avec ligne inactive.
                    var tailles = new List<ElementMenu> { ElementMenu.Case(Langue.T("Petit", "Small"), false, Rien), ElementMenu.Case(Langue.T("Moyen", "Medium"), true, Rien), ElementMenu.Case(Langue.T("Grand", "Large"), false, Rien) };
                    var widget = new List<ElementMenu> {
                        ElementMenu.Sous(Langue.T("Taille", "Size"), "", tailles), ElementMenu.Ligne(Langue.T("Supprimer le widget", "Remove widget"), null, "\uE74D", Rien), ElementMenu.Separation(),
                        ElementMenu.Ligne(Langue.T("Ajouter des widgets…", "Add widgets…"), null, "\uE710", Rien),
                        ElementMenu.Ligne(Langue.T("Disposition d’origine", "Reset layout"), null, "", Rien), ElementMenu.Ligne(Langue.T("Retirer les widgets du bureau", "Remove widgets from desktop"), null, "", Rien) };
                    widget[0].Detail = Langue.T("Moyen", "Medium"); widget[1].Danger = true;
                    var fenetre = new List<ElementMenu> {
                        ElementMenu.Entete(Langue.T("Fenêtre", "Window")), ElementMenu.Ligne(Langue.T("Réduire", "Minimize"), "Win+Bas", Rien), ElementMenu.Ligne(Langue.T("Agrandir", "Maximize"), "Win+Haut", Rien),
                        ElementMenu.Ligne(Langue.T("Fermer la fenêtre", "Close window"), "Alt+F4", Rien), ElementMenu.Separation(),
                        new ElementMenu { Libelle = Langue.T("Tout ramener au premier plan", "Bring all to front"), Inactif = true }, ElementMenu.Ligne(Langue.T("Paramètres d’affichage…", "Display settings…"), null, Rien) };
                    float ym = yb + dock.Hauteur + 24;
                    var menu = PeindreMenu(p, widget, MARGE, ym, Theme.MenuLargeurMin, -1, 0);
                    PeindreMenu(p, tailles, menu.D - Theme.SousMenuChevauchement, ym, Theme.SousMenuLargeurMin, 1, -1);
                    var autre = PeindreMenu(p, fenetre, menu.D + Theme.SousMenuLargeurMin + 60, ym, 260, 2, -1);
                    var bulle = new RectF(autre.D + 60, autre.H + 10, autre.D + 60 + 110, autre.H + 38);
                    Volet.PeindreVerre(p, bulle, Theme.BulleRayon, Theme.BulleFond, Theme.BulleBord, null);
                    p.Ecrire(Langue.T("Explorateur", "File Explorer"), bulle, Theme.Bulle, Theme.Texte, DirectWrite.ALIGNE_CENTRE, false);
                }
                // Menu système et menu de l'île, sous-menus ouverts.
                float yM = yVerre + 2 * (dock.Hauteur + 250) + LEGENDE;
                p.Ecrire(Langue.T("Menus · système (« Design » ouvert) et île en lecture (« Lecture sur » ouvert)", "Menus · system (“Design” open) and playing island (“Playing on” open)"), new RectF(MARGE, yM - LEGENDE, largeur, yM - 4), Theme.WidgetLegende, Theme.Texte2);
                var systeme = global::Design.Barre.MenusBarre.Systeme(Rien, () => true, o => { }, () => true, o => { }, Rien, Rien, Reglables());
                int iB = systeme.FindIndex(e => e.Libelle == "Design");
                var ms = PeindreMenu(p, systeme, MARGE, yM, Theme.MenuLargeurMin, iB, iB);
                PeindreMenu(p, systeme[iB].SousMenu, ms.D - Theme.SousMenuChevauchement, yM + LignesMenu.HauteurListe(systeme.GetRange(0, iB)) - 6, Theme.SousMenuLargeurMin, -1, -1);
                var lecture = new EtatMedia { Present = true, EnLecture = true, PeutBasculer = true, PeutSuivant = true, Source = "Spotify.exe" };
                lecture.Sources.Add(new SourceMedia { Cle = "a", Source = "Spotify.exe", Titre = Langue.T("Morceau", "Track"), EnLecture = true });
                lecture.Sources.Add(new SourceMedia { Cle = "b", Source = "chrome.exe", Titre = "YouTube", EnLecture = false });
                lecture.Cle = "a";
                var ile = global::Design.Capsule.Ile.ElementsMenu(lecture, 4, Rien, Rien, Rien, Rien, Rien, Rien, k => { });
                int iM = ile.FindIndex(e => e.Libelle == Langue.T("Lecture sur", "Playing on"));
                float xi = ms.D + Theme.SousMenuLargeurMin + 80;
                var mi = PeindreMenu(p, ile, xi, yM, 240, iM, iM);
                PeindreMenu(p, ile[iM].SousMenu, mi.D - Theme.SousMenuChevauchement, yM + LignesMenu.HauteurListe(ile.GetRange(0, iM)) - 6, Theme.SousMenuLargeurMin, 1, -1);
                // Boîte d'arrêt, « Redémarrer » choisi, une tuile survolée.
                float yA = yM + MENUS;
                p.Ecrire(Langue.T("Boîte « Redémarrer ou arrêter » (Redémarrer visé, Veille survolée)", "“Restart or shut down” box (Restart focused, Sleep hovered)"), new RectF(MARGE, yA - LEGENDE, largeur, yA - 4), Theme.WidgetLegende, Theme.Texte2);
                var boite = new RectF(MARGE, yA, MARGE + global::Design.Barre.BoiteArret.LargeurBoite, yA + global::Design.Barre.BoiteArret.HauteurBoite);
                p.Ombre(boite, 16, Theme.LanceurOmbreDecalage, Theme.LanceurOmbreFlou, Theme.LanceurOmbre);
                Volet.PeindreVerre(p, boite, 16, Theme.LanceurFond, Theme.LanceurBord, null);
                global::Design.Barre.BoiteArret.Peindre(p, boite, 1, true, c => c == "t0", (c, z, a, d) => { }, a => { }, Rien, Rien);
                EcrireBmp(chemin, toile, largeur, hauteur);
            }
            finally { Marshal.FreeHGlobal(memoire); }
            foreach (var w in widgets) Essayer(w, delegate { w.Arreter(); });
            string liste = chemin + ".erreurs.txt";
            if (erreurs.Count > 0) File.WriteAllLines(liste, erreurs); else if (File.Exists(liste)) File.Delete(liste);
            return 0;
        }

        static void Rien() { }

        // Réglages du menu, tous allumés sauf le lancement à l'ouverture de session.
        public static global::Design.Barre.MenusBarre.Options Reglables()
        {
            Func<bool, global::Design.Barre.MenusBarre.Interrupteur> i = v => new global::Design.Barre.MenusBarre.Interrupteur { Lire = () => v, Ecrire = o => { } };
            return new global::Design.Barre.MenusBarre.Options { Notifications = i(true), Copie = i(true), Raccourci = i(true), Demarrage = i(false), Touches = global::Design.Barre.RaccourciLanceur.DEFAUT };
        }

        static RectF PeindreMenu(Pinceau p, List<ElementMenu> l, float x, float y, float largeurMin, int selection, int sousOuvert)
        {
            var r = new RectF(x, y, x + (float)Math.Ceiling(LignesMenu.LargeurListe(l, largeurMin)), y + (float)Math.Ceiling(LignesMenu.HauteurListe(l)));
            p.Ombre(r, Theme.MenuRayon, Theme.OmbreDecalage, Theme.OmbreFlou, Theme.Ombre);
            Volet.PeindreVerre(p, r, Theme.MenuRayon, Theme.MenuFond, Theme.MenuBord, null);
            LignesMenu.Peindre(p, r, l, selection, sousOuvert);
            return r;
        }

        static void Essayer(Widget w, Action a)
        {
            try { a(); }
            catch (Exception e) { erreurs.Add(w.Cle + " : " + e.GetType().Name + " " + e.Message); }
        }

        internal static void EcrireBmp(string chemin, Toile t, int l, int h)
        {
            int taille = l * h * 4;
            using (var f = new BinaryWriter(File.Create(chemin)))
            {
                f.Write((byte)'B'); f.Write((byte)'M'); f.Write(54 + taille); f.Write(0); f.Write(54);
                f.Write(40); f.Write(l); f.Write(-h); f.Write((short)1); f.Write((short)32); f.Write(0); f.Write(taille); f.Write(2835); f.Write(2835); f.Write(0); f.Write(0);
                for (int y = 0; y < h; y++) for (int x = 0; x < l; x++) for (int c = 0; c < 4; c++) f.Write(t.Lire(x, y, c));
            }
        }
    }
}
