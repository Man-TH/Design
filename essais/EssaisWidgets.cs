using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using Design.Dock;
using Design.Interface;
using Design.Natif;
using Design.Widgets;

namespace Design.Essais
{
    // Widgets, caméra, notifications et aperçu du dock.
    public static partial class Lanceur
    {
        sealed class WidgetSansFamille : Widget
        {
            public override string Cle { get { return "essai.sansfamille"; } }
            public override string Nom { get { return "Sans famille"; } }
            public override void Relire(DateTime maintenant) { }
            public override void Peindre(Scene s) { }
        }

        // Galerie : une famille par widget, aperçus à leur vraie taille et sans chevauchement, défilement
        // borné, dépôt sur le bureau seulement.
        static void GalerieDesWidgets()
        {
            var tous = Catalogue.Tous(null);
            var familles = Catalogue.ParFamille(tous);
            var vus = new List<string>();
            foreach (var f in familles) foreach (var w in f.Value) vus.Add(w.Cle);
            Egal(tous.Count, vus.Count, "galerie : chaque widget une fois");
            Egal(tous.Count, new HashSet<string>(vus).Count, "galerie : aucun widget en double");
            Verifier(!familles.Exists(f => f.Key == "Autres"), "galerie : chaque widget du catalogue a sa famille");
            var plus = new List<Widget>(tous); plus.Add(new WidgetSansFamille());
            var f2 = Catalogue.ParFamille(plus);
            Verifier(f2[f2.Count - 1].Key == "Autres" && f2[f2.Count - 1].Value.Count == 1, "galerie : un widget sans famille paraît sous « Autres »");

            var rub = new List<GalerieWidgets.Rubrique>(); var tu = new List<GalerieWidgets.Tuile>();
            float largeur = GalerieWidgets.LargeurContenu;
            float h = GalerieWidgets.Disposer(familles, w => w.Formats[w.Formats.Length - 1], largeur, rub, tu);
            Egal(tous.Count, tu.Count, "aperçus : un par widget");
            Egal(familles.Count, rub.Count, "aperçus : un titre par famille");
            bool dedans = true, separes = true, tailles = true;
            for (int i = 0; i < tu.Count; i++)
            {
                var a = tu[i].Apercu;
                if (a.G < 0 || a.D > largeur + .01f || a.B > h) dedans = false;
                if (Math.Abs(a.D - a.G - Grille.Largeur(tu[i].Format)) > .01f || Math.Abs(a.B - a.H - Grille.Hauteur(tu[i].Format)) > .01f) tailles = false;
                for (int j = 0; j < i; j++) { var b = tu[j].Apercu; if (a.G < b.D && b.G < a.D && a.H < b.B + 50 && b.H < a.B + 50) separes = false; }
            }
            Verifier(dedans, "aperçus dans la largeur et la hauteur");
            Verifier(separes, "aperçus sans chevauchement, nom et tailles compris");
            Verifier(tailles, "aperçus à la vraie taille de leur format");
            bool ordre = true; int k = 0;
            for (int f = 0; f < familles.Count; f++)
                for (int m = 0; m < familles[f].Value.Count; m++, k++)
                    if (tu[k].Apercu.H < rub[f].Haut + 1 || (f + 1 < rub.Count && tu[k].Apercu.B > rub[f + 1].Haut)) ordre = false;
            Verifier(ordre, "chaque famille sous son titre, avant la suivante");
            GalerieWidgets.Disposer(familles, w => Format.Moyen, largeur, rub, tu);
            Verifier(tu[2].Apercu.H == tu[0].Apercu.H && tu[3].Apercu.H > tu[0].Apercu.H, "trois aperçus moyens par rangée, le quatrième à la ligne");

            Egal(0f, GalerieWidgets.Borner(-50, 1000, 600), "défilement : pas au-dessus du haut");
            Egal(400f, GalerieWidgets.Borner(900, 1000, 600), "défilement : pas au-delà du bas");
            Egal(120f, GalerieWidgets.Borner(120, 1000, 600), "défilement : gardé entre les deux");
            Egal(0f, GalerieWidgets.Borner(50, 500, 600), "contenu plus court que la vue : aucun défilement");

            var zone = new Win32.RECT(0, 30, 1920, 1000); var gal = new Win32.RECT(400, 300, 1500, 1000);
            Verifier(GalerieWidgets.Deposable(100, 100, gal, zone), "dépôt sur le bureau : posé");
            Verifier(!GalerieWidgets.Deposable(800, 500, gal, zone), "dépôt sur la galerie : annulé");
            Verifier(!GalerieWidgets.Deposable(100, 10, gal, zone), "dépôt sur la barre du haut : annulé");
            Verifier(!GalerieWidgets.Deposable(100, 1040, gal, zone), "dépôt sur le dock : annulé");
            Verifier(GalerieWidgets.Deposable(1499, 299, gal, zone) && !GalerieWidgets.Deposable(1499, 300, gal, zone), "bord de la galerie exact");

            IntPtr mem = Marshal.AllocHGlobal(10 * 10 * 4);
            try
            {
                var t = new Toile(mem, 10, 10); t.Effacer();
                var v = t.Fenetre(2, 3, 4, 4);
                v.Rectangle(new RectF(-5, -5, 50, 50), new Couleur(255, 255, 255, 1f));
                int peints = 0; bool horsVue = false;
                for (int y = 0; y < 10; y++) for (int x = 0; x < 10; x++)
                        if (t.Lire(x, y, 3) > 0) { peints++; if (x < 2 || x >= 6 || y < 3 || y >= 7) horsVue = true; }
                Verifier(peints == 16 && !horsVue, "vue de toile : peinture bornée à la vue (" + peints + " pixels)");
                var coin = t.Fenetre(8, 8, 5, 5);
                Verifier(coin != null && coin.Largeur == 2 && coin.Hauteur == 2, "vue de toile coupée au bord");
                Verifier(t.Fenetre(20, 0, 3, 3) == null && t.Fenetre(-5, 0, 3, 3) == null, "vue hors de la toile : aucune");
            }
            finally { Marshal.FreeHGlobal(mem); }
        }

        static void Widgets()
        {
            // Calendrier : Pâques, fériés de la France et de l'utilisateur, semaine ISO 8601.
            Egal(new DateTime(2024, 3, 31), Calendrier.Paques(2024), "Pâques 2024");
            Egal(new DateTime(2026, 4, 5), Calendrier.Paques(2026), "Pâques 2026");
            Egal(new DateTime(2027, 3, 28), Calendrier.Paques(2027), "Pâques 2027");
            var fr = Calendrier.Feries("FR", 2026);
            Egal(11, fr.Count, "onze jours fériés en France métropolitaine");
            Egal(0, Calendrier.Feries("US", 2026).Count, "pays non tenu : aucun férié inventé");
            // « feries.txt » : date fixe, jour compté depuis Pâques, lignes illisibles ignorées.
            var propres = new[] { "# mes jours", "", "06-24 Fête du village", "paques-2 Vendredi saint", "paques+60 Kermesse", "02-29 Jour bissextile", "13-40 Impossible", "06-24", "24 juin" };
            var avec = Calendrier.Feries("FR", 2026, propres);
            Verifier(avec.Exists(f => f.Date == new DateTime(2026, 6, 24) && f.Nom == "Fête du village") && avec.Exists(f => f.Date == new DateTime(2026, 4, 3) && f.Nom == "Vendredi saint")
                     && avec.Exists(f => f.Date == new DateTime(2026, 6, 4) && f.Nom == "Kermesse"), "jours propres : date fixe, avant et après Pâques");
            Egal(14, avec.Count, "jours propres : ajoutés à ceux du pays, lignes illisibles et 29 février absent écartés");
            Verifier(Calendrier.Feries("US", 2028, propres).Exists(f => f.Date == new DateTime(2028, 2, 29)), "jours propres : sans pays tenu, 29 février d'une année bissextile");
            for (int i = 1; i < avec.Count; i++) Verifier(avec[i - 1].Date < avec[i].Date, "fériés rangés par date (" + avec[i].Nom + ")");
            Egal(new DateTime(2026, 6, 24), Calendrier.Prochain("FR", new DateTime(2026, 6, 5), propres).Date, "prochain férié : un jour propre compte");
            Egal(new DateTime(2026, 12, 25), Calendrier.Prochain("FR", new DateTime(2026, 12, 16)).Date, "prochain férié du 16/12/2026 : Noël");
            Egal(new DateTime(2027, 1, 1), Calendrier.Prochain("FR", new DateTime(2026, 12, 26)).Date, "prochain férié passe à l'année suivante");
            Egal(new DateTime(2026, 12, 25), Calendrier.Prochain("FR", new DateTime(2026, 12, 25)).Date, "un férié aujourd'hui est le prochain");
            Egal(1, Calendrier.Semaine(new DateTime(2026, 1, 1)), "semaine du jeudi 1er janvier 2026");
            Egal(53, Calendrier.Semaine(new DateTime(2027, 1, 1)), "le vendredi 1er janvier 2027 est en semaine 53 de 2026");
            Egal(1, Calendrier.Semaine(new DateTime(2024, 12, 30)), "le lundi 30 décembre 2024 est en semaine 1 de 2025");
            Egal(51, Calendrier.Semaine(new DateTime(2026, 12, 16)), "semaine du 16 décembre 2026");
            // Grille du mois : lundi en tête, chaque jour une fois.
            foreach (var m in new[] { new DateTime(2026, 2, 10), new DateTime(2026, 12, 16), new DateTime(2027, 2, 1), new DateTime(2026, 3, 31) })
            {
                var g = Calendrier.Grille(m);
                var vus = new List<int>();
                bool places = true;
                foreach (var rangee in g)
                    for (int c = 0; c < 7; c++)
                    {
                        if (rangee[c] == 0) continue;
                        vus.Add(rangee[c]);
                        if (((int)new DateTime(m.Year, m.Month, rangee[c]).DayOfWeek + 6) % 7 != c) places = false;
                    }
                bool suite = vus.Count == DateTime.DaysInMonth(m.Year, m.Month);
                for (int k = 0; k < vus.Count && suite; k++) suite = vus[k] == k + 1;
                Verifier(suite && places && g.Count >= 4 && g.Count <= 6, "grille de " + m.ToString("MM/yyyy") + " : chaque jour une fois, à sa colonne (" + g.Count + " rangées)");
            }
            Egal(4, Calendrier.Grille(new DateTime(2027, 2, 1)).Count, "février 2027, du lundi 1er au dimanche 28 : 4 rangées");
            Egal(6, Calendrier.Grille(new DateTime(2026, 3, 1)).Count, "mars 2026, du dimanche 1er au mardi 31 : 6 rangées");
            Egal("aujourd\u2019hui", Calendrier.Dans(new DateTime(2026, 12, 16, 23, 0, 0), new DateTime(2026, 12, 16, 1, 0, 0)), "même jour, heures quelconques");
            Egal("dans 9 j", Calendrier.Dans(new DateTime(2026, 12, 25), new DateTime(2026, 12, 16, 22, 0, 0)), "compte en jours entiers");

            // Notes : lignes non vides, sans puces, en nombre limité.
            var n = Notes.Premieres(new[] { "", "  - acheter du pain ", "* appeler", "\u2022 rendre le livre", "   ", "quatrième", "cinquième" }, 3);
            Egal(3, n.Count, "notes bornées au maximum");
            Egal("acheter du pain|appeler|rendre le livre", string.Join("|", n), "puces et blancs retirés, lignes vides sautées");

            // Mémoire en unités binaires (Gestionnaire des tâches), disque en unités décimales (Explorateur).
            Egal("64\u202FGo", EtatPoste.Go(64UL << 30), "mémoire ronde");
            Egal("18,6\u202FGo", EtatPoste.Go((ulong)(18.6 * (1UL << 30))), "mémoire avec une décimale, virgule française");
            Egal("512\u202FGo", EtatPoste.Octets(512000000000UL), "disque en Go décimaux");
            Egal("1,32\u202FTo", EtatPoste.Octets(1320000000000UL), "disque en To au-delà de 1000 Go");
            Egal("512\u202FGo libres sur 1,02\u202FTo", EtatPoste.EspaceLibre(512000000000UL, 1020000000000UL), "disque : espace libre sur espace total");
            Egal("0\u202F%", EtatPoste.Pourcent(-0.2f), "pourcentage borné à 0");
            Egal("100\u202F%", EtatPoste.Pourcent(1.7f), "pourcentage borné à 100");
            Egal(0f, EtatPoste.Part(5, 0), "part d'un total nul : zéro, jamais une division par zéro");
            Egal(0.25f, EtatPoste.Part(1, 4), "part");

            // Caméra : en usage tant qu'il n'y a pas de fin ; nom lisible de l'application.
            Verifier(Capacites.EnUsage(133000000000000000L, 0L), "caméra : début sans fin, en usage");
            Verifier(!Capacites.EnUsage(133000000000000000L, 133000000000000100L), "caméra : fin notée, libre");
            Verifier(!Capacites.EnUsage(null, null), "caméra : rien de noté, libre");
            Verifier(!Capacites.EnUsage(5, 0L), "caméra : valeur d'un autre type ignorée");
            Egal("Zoom", Capacites.NomLisible("C:#Program Files#Zoom#bin#Zoom.exe"), "exécutable : nom du fichier");
            Egal("WindowsCamera", Capacites.NomLisible("Microsoft.WindowsCamera_8wekyb3d8bbwe"), "application empaquetée : nom sans éditeur");

            // Une application inconnue de Windows reste autorisée.
            Verifier(Design.Natif.Notifications.Permises(null) && Design.Natif.Notifications.Permises("Design.Essai.Inexistant"), "notifications permises par défaut");
            // États WNF du Shell : deux noms de la famille « SHEL », publiés avec un compteur de 4 octets.
            // L'étiquette se lit en défaisant le masque des noms.
            var avis = Design.Natif.Notifications.AvisDuShell;
            Verifier(avis.Length == 2 && avis[0] != avis[1], "notifications : deux avis du Shell distincts");
            foreach (ulong nom in avis)
            {
                Egal(0x4C454853UL, (nom ^ 0x41C64E6DA3BC0074UL) >> 32, "avis " + nom.ToString("X16") + " : famille SHEL");
                ulong k = nom; uint tampon, taille = 8; var donnees = new byte[8];
                int statut = NtQueryWnfStateData(ref k, IntPtr.Zero, IntPtr.Zero, out tampon, donnees, ref taille);
                Verifier(statut == 0 && taille == 4 && tampon > 0, "avis " + nom.ToString("X16") + " publié par Windows (statut 0x" + statut.ToString("X8") + ", " + taille + " octets, tampon " + tampon + ")");
            }

            // Aperçu : légende en haut, vignette dessous, croix hors de la vignette.
            for (int i = 0; i < 3; i++)
            {
                var b = BulleDock.Boite(i);
                var c = BulleDock.Croix(i);
                Egal(Theme.ApercuMarge + Theme.ApercuLegende, b.Top, "vignette " + i + " sous la légende");
                Egal(Theme.ApercuLargeur, b.Right - b.Left, "largeur de la vignette " + i);
                Verifier(Math.Abs(c.D - b.Right) < .01f && c.B <= b.Top && c.H > 0, "croix " + i + " en haut à droite, dans le volet, au-dessus de la vignette");
                Egal((float)Theme.ApercuFermer, c.D - c.G, "croix " + i + " carrée à sa taille");
                Egal((float)Theme.ApercuFermer, c.B - c.H, "croix " + i + " carrée à sa taille (hauteur)");
                if (i > 0) Verifier(BulleDock.Boite(i - 1).Right + Theme.ApercuEcart == b.Left, "cartes " + (i - 1) + " et " + i + " espacées");
            }

            // Durées des animations du dock : lisibles, sans se faire attendre.
            var t = typeof(DockFlottant);
            float agrandir = Constante(t, "DUREE_AGRANDIR"), masquer = Constante(t, "DUREE_MASQUER"), glisser = Constante(t, "TAU_GLISSEMENT");
            Verifier(agrandir >= 100 && agrandir <= 200 && masquer >= 150 && masquer <= 250 && glisser >= 50 && glisser <= 100,
                     "animations du dock : vives et lisibles (" + agrandir + ", " + masquer + ", " + glisser + ")");
            DessinWidgets();
            VerreEtJournees();
        }

        // Verre, lueur du dock, temps d'écran par heure, et widgets de l'île peints sans elle.
        static unsafe void VerreEtJournees()
        {
            var heures = new double[24];
            TempsEcran.Repartir(heures, new DateTime(2026, 12, 17, 9, 40, 0), new DateTime(2026, 12, 17, 11, 15, 0));
            Verifier(heures[9] == 1200 && heures[10] == 3600 && heures[11] == 900 && heures[8] == 0 && heures[12] == 0, "temps d'écran : 9 h 40 → 11 h 15 réparti 20, 60 et 15 minutes");
            TempsEcran.Repartir(heures, new DateTime(2026, 12, 17, 14, 5, 0), new DateTime(2026, 12, 17, 14, 6, 0));
            TempsEcran.Repartir(heures, new DateTime(2026, 12, 17, 15, 0, 0), new DateTime(2026, 12, 17, 15, 0, 0));
            Verifier(heures[14] == 60 && heures[15] == 0, "temps d'écran : une minute dans son heure, intervalle vide sans effet");

            const int L = 200, H = 70;
            IntPtr m = Marshal.AllocHGlobal(L * H * 4);
            try
            {
                var toile = new Toile(m, L, H); toile.Effacer();
                var p = new Pinceau(toile);
                var forme = new RectF(10, 10, 190, 60);
                Volet.PeindreVerre(p, forme, 18, new Couleur(0, 0, 0, 0f), Theme.DockBord, null);
                Func<int, int, int> A = (x, y) => toile.Lire(x, y, 3);
                Verifier(A(100, 10) > A(100, 59) + 20, "verre : bord du haut plus éclairé que celui du bas (" + A(100, 10) + " contre " + A(100, 59) + ")");
                Verifier(A(100, 59) > 0, "verre : contre-reflet présent au bord du bas");
                Verifier(A(100, 13) > 0 && A(100, 13) < A(100, 10), "verre : bande de lumière sous le bord, plus faible que le bord (" + A(100, 13) + ")");
                Verifier(A(100, 35) == 0 && A(2, 35) == 0 && A(100, 3) == 0, "verre : rien au centre ni hors de la forme");
                toile.Effacer();
                DockFlottant.PeindreLueur(p, forme, MesuresDock.Pour(48, 3, 0), 60);
                Verifier(A(60, 35) > A(150, 35) && A(150, 35) == 0, "dock : lueur sous la souris, éteinte loin d'elle (" + A(60, 35) + ", " + A(150, 35) + ")");
                Verifier(A(60, 5) == 0, "dock : lueur découpée au verre");
            }
            finally { Marshal.FreeHGlobal(m); }

            // Sans île, ces widgets démarrent, se relisent et s'arrêtent sans erreur.
            foreach (var w in new Widget[] { new LectureEnCours(null), new NotificationsDuJour(null) })
            {
                string erreur = null;
                try { w.Demarrer(); w.Relire(DateTime.Now); w.Arreter(); } catch (Exception e) { erreur = e.GetType().Name; }
                Verifier(erreur == null, "widget " + w.Cle + " sans île : " + (erreur ?? "aucune erreur"));
            }
        }

        // Dessin des widgets : grille, graphiques, états vides, cibles des raccourcis.
        static void DessinWidgets()
        {
            // Un petit occupe une demi-rangée, un moyen ou un grand une rangée entière.
            var places = new List<RectF>(); var rangs = new List<int>();
            float u = Theme.WidgetUnite, e = Theme.WidgetEcart, l = Theme.WidgetLargeur;
            Grille.Poser(new[] { Format.Moyen, Format.Petit, Format.Petit, Format.Grand, Format.Petit }, 10000, places, rangs);
            Verifier(Egaux(places[0], 0, 0, l, u) && Egaux(places[1], 0, u + e, u, 2 * u + e) && Egaux(places[2], u + e, u + e, l, 2 * u + e)
                     && Egaux(places[3], 0, 2 * (u + e), l, 4 * u + 3 * e) && Egaux(places[4], 0, 4 * (u + e), u, 5 * u + 4 * e),
                     "grille : moyen, deux petits côte à côte, grand, petit à la ligne");
            Grille.Poser(new[] { Format.Petit, Format.Moyen, Format.Petit }, 10000, places, rangs);
            Verifier(Egaux(places[2], 0, 2 * (u + e), u, 3 * u + 2 * e), "grille : un petit après un moyen ouvre une rangée neuve, à gauche");
            Grille.Poser(new[] { Format.Grand, Format.Grand, Format.Moyen }, 2 * Grille.Hauteur(Format.Grand) + e + 10, places, rangs);
            Verifier(rangs[0] == 0 && rangs[1] == 0 && rangs[2] == 1 && places[2].H == 0, "grille : la rangée qui dépasse ouvre la colonne suivante, en haut");
            // Les colonnes évitent deux colonnes d'icônes de 96 px.
            var ecranR = new Win32.RECT(0, 0, 1920, 1080);
            var iconesG = new List<Win32.RECT> { new Win32.RECT(0, 35, 96, 105), new Win32.RECT(96, 133, 192, 203), new Win32.RECT(0, 917, 96, 1002) };
            Egal(0, Tableau.Retrait(new List<Win32.RECT>(), ecranR, 320, 92, 1080, false), "retrait : sans icône, la colonne reste au bord");
            Egal(192, Tableau.Retrait(iconesG, ecranR, 320, 92, 1080, false), "retrait : la colonne de gauche passe à droite des icônes qu'elle recouvrait");
            Egal(0, Tableau.Retrait(iconesG, ecranR, 320, 92, 1080, true), "retrait : les icônes de gauche ne déplacent pas la colonne de droite");
            Egal(96, Tableau.Retrait(new List<Win32.RECT> { new Win32.RECT(1824, 300, 1920, 370) }, ecranR, 320, 92, 1080, true), "retrait : à droite, vers la gauche");
            Egal(0, Tableau.Retrait(new List<Win32.RECT> { new Win32.RECT(0, 0, 96, 80) }, ecranR, 320, 92, 1080, false), "retrait : une icône au-dessus des colonnes ne les déplace pas");
            Egal(296, Tableau.Retrait(new List<Win32.RECT> { new Win32.RECT(0, 300, 96, 370), new Win32.RECT(200, 600, 296, 670) }, ecranR, 320, 92, 1080, false),
                 "retrait : la colonne écartée d'une icône en évite aussi une seconde plus loin");
            var partout = new List<Win32.RECT>();
            for (int x = 0; x < 1920; x += 96) partout.Add(new Win32.RECT(x, 500, x + 96, 570));
            Egal(0, Tableau.Retrait(partout, ecranR, 320, 92, 1080, false), "retrait : icônes sur toute la largeur, la colonne garde son bord plutôt que le centre");
            Egal(192, Tableau.Retrait(new List<Win32.RECT> { new Win32.RECT(1920, 300, 2112, 370) }, new Win32.RECT(1920, 0, 3840, 1080), 320, 92, 1080, false),
                 "retrait : écran qui ne commence pas à 0, retrait compté depuis son bord");
            Verifier(Tableau.MemesIcones(iconesG, new List<Win32.RECT>(iconesG)) && !Tableau.MemesIcones(iconesG, partout) && !Tableau.MemesIcones(iconesG.GetRange(0, 2), iconesG) && !Tableau.MemesIcones(iconesG, new List<Win32.RECT> { iconesG[0], iconesG[1], new Win32.RECT(0, 819, 96, 889) }),
                     "icônes : même liste reconnue, nombre ou place changés reconnus");
            Grille.Poser(new[] { Format.Grand }, 50, places, rangs);
            Verifier(rangs[0] == 0 && places[0].H == 0, "grille : la première rangée reste dans la première colonne même trop haute");
            var horloge = new Horloge();
            Egal(Format.Moyen, Grille.Choisie("meteo=G, horloge = M ", horloge), "taille choisie lue, blancs ignorés");
            Egal(Format.Petit, Grille.Choisie("horloge=G", horloge), "taille non offerte : la taille par défaut");
            Egal(Format.Petit, Grille.Choisie("horloge=X", horloge), "taille inconnue ignorée");
            Egal(Format.Petit, Grille.Choisie(null, horloge), "sans réglage : la première taille offerte");
            Egal("meteo=G,horloge=M", Grille.Ecrire("meteo=G,horloge=P", "horloge", Format.Moyen), "taille écrite : l'ancienne remplacée, les autres gardées");
            Egal("b=M,a=G", Grille.Ecrire("a=P,,b=M", "a", Format.Grand), "taille écrite : vides ignorés");

            // Soleil : hauteur nulle au lever et au coucher, négative la nuit.
            Verifier(Math.Abs(SoleilEtLune.Hauteur(5.32, 5.32, 18.5)) < 1e-4 && Math.Abs(SoleilEtLune.Hauteur(18.5, 5.32, 18.5)) < 1e-4, "hauteur du Soleil nulle au lever et au coucher");
            Verifier(SoleilEtLune.Hauteur(11.91, 5.32, 18.5) > SoleilEtLune.Hauteur(9, 5.32, 18.5) && SoleilEtLune.Hauteur(9, 5.32, 18.5) > 0, "Soleil plus haut à mi-journée");
            Verifier(SoleilEtLune.Hauteur(0, 5.32, 18.5) < 0 && SoleilEtLune.Hauteur(22, 5.32, 18.5) < 0, "Soleil sous l'horizon la nuit");
            Verifier(Math.Abs(SoleilEtLune.Hauteur(9, 6, 18) - SoleilEtLune.Hauteur(15, 6, 18)) < 1e-5, "course du Soleil symétrique autour de midi");
            DateTime lv = new DateTime(2026, 12, 17, 6, 0, 0), cc = new DateTime(2026, 12, 17, 18, 0, 0);
            Verifier(SoleilEtLune.Course(lv, lv, cc) == 0 && SoleilEtLune.Course(cc, lv, cc) == 1 && Math.Abs(SoleilEtLune.Course(lv.AddHours(6), lv, cc) - .5f) < 1e-5,
                     "course : 0 au lever, 0,5 à midi, 1 au coucher");
            Verifier(SoleilEtLune.Course(lv.AddHours(-1), lv, cc) == -1 && SoleilEtLune.Course(lv, cc, lv) == -1 && SoleilEtLune.Course(lv, lv, lv) == -1,
                     "course : -1 la nuit, pour un coucher avant le lever et pour un jour nul (jamais une division par zéro)");

            // Météo : jours suivants, heures passées ignorées, champs absents tolérés.
            string json = "{\"current\":{\"time\":\"2026-12-17T17:00\",\"temperature_2m\":26.4,\"weather_code\":3,\"is_day\":1},"
                + "\"daily\":{\"time\":[\"2026-12-17\",\"2026-12-18\"],\"weather_code\":[3,61],\"temperature_2m_max\":[28.1,27],\"temperature_2m_min\":[25,24.2]},"
                + "\"hourly\":{\"time\":[\"2026-12-17T16:00\",\"2026-12-17T17:00\",\"2026-12-17T18:00\"],\"temperature_2m\":[26,26.4,25.8],\"weather_code\":[3,3,2],\"is_day\":[1,1,0]}}";
            var pv = Meteo.Analyser(json);
            Verifier(pv != null && pv.Jours.Count == 2 && pv.Jours[1].Date == new DateTime(2026, 12, 18) && pv.Jours[1].Code == 61 && pv.Jours[1].Min == 24.2 && pv.Jours[1].Max == 27,
                     "météo : jours suivants avec temps, minimum et maximum");
            Verifier(pv != null && pv.Heures.Count == 1 && pv.Heures[0].Value == 25.8 && !pv.JoursHeures[0] && pv.Max == 28.1 && pv.Min == 25, "météo : seules les heures à venir, extrêmes du jour");
            var sansCode = Meteo.Analyser(json.Replace("\"weather_code\":[3,61],", ""));
            Verifier(sansCode != null && sansCode.Jours.Count == 2 && sansCode.Jours[1].Code == 0, "météo : temps journalier absent toléré");
            var sansDate = Meteo.Analyser(json.Replace("\"time\":[\"2026-12-17\",\"2026-12-18\"],", ""));
            Verifier(sansDate != null && sansDate.Jours.Count == 0 && sansDate.Max == 28.1, "météo : jours sans date ignorés, extrêmes gardés");
            string adresse = Meteo.Adresse(-22.91, -43.17);
            Verifier(adresse.Contains("daily=weather_code,temperature_2m_max,temperature_2m_min") && adresse.Contains("forecast_days=6"), "météo : six jours demandés avec leur temps");
            Verifier(adresse.Contains("hourly=temperature_2m,weather_code,is_day,precipitation_probability"), "météo : probabilité de pluie demandée heure par heure");
            Verifier(pv != null && pv.PluiesHeures.Count == 1 && pv.PluiesHeures[0] == -1, "météo : pluie absente de la réponse, -1 pour chaque heure gardée");
            var avecPluie = Meteo.Analyser(json.Replace("\"is_day\":[1,1,0]}", "\"is_day\":[1,1,0],\"precipitation_probability\":[10,20,70]}"));
            Verifier(avecPluie != null && avecPluie.PluiesHeures.Count == 1 && avecPluie.PluiesHeures[0] == 70, "météo : pluie lue, alignée sur les heures à venir");
            var pluieCourte = Meteo.Analyser(json.Replace("\"is_day\":[1,1,0]}", "\"is_day\":[1,1,0],\"precipitation_probability\":[10]}"));
            Verifier(pluieCourte != null && pluieCourte.PluiesHeures.Count == 1 && pluieCourte.PluiesHeures[0] == -1, "météo : liste de pluie trop courte, -1 sans erreur");

            // Frise météo : icône quand le temps change, au moins 4 degrés d'échelle.
            var ch = MeteoDuJour.Changements(new[] { 3, 3, 61, 61, 3 });
            Verifier(ch.Count == 3 && ch[0] == 0 && ch[1] == 2 && ch[2] == 4, "frise : un pictogramme au début puis à chaque changement de temps");
            Egal(0, MeteoDuJour.Changements(new int[0]).Count, "frise : aucune heure, aucun pictogramme");
            double bas, haut;
            MeteoDuJour.Echelle(new[] { 20.0, 21 }, out bas, out haut);
            Verifier(bas == 18.5 && haut == 22.5, "frise : un degré d'écart élargi à quatre, centré");
            MeteoDuJour.Echelle(new[] { 10.0, 30, 22 }, out bas, out haut);
            Verifier(bas == 10 && haut == 30, "frise : écart large gardé tel quel");
            Func<Couleur, Couleur, bool> proche = (x, y) => Math.Abs(x.R - y.R) + Math.Abs(x.G - y.G) + Math.Abs(x.B - y.B) + Math.Abs(x.A - y.A) < 1e-3f;
            Verifier(proche(MeteoDuJour.Teinte(0), Theme.Cyan) && proche(MeteoDuJour.Teinte(15), Theme.Menthe) && proche(MeteoDuJour.Teinte(25), Theme.Jaune) && proche(MeteoDuJour.Teinte(40), Theme.Orange),
                     "frise : froid cyan, 15 degrés menthe, 25 jaune, chaleur orange");
            Verifier(!proche(MeteoDuJour.Teinte(10), Theme.Cyan) && !proche(MeteoDuJour.Teinte(10), Theme.Menthe), "frise : 10 degrés entre cyan et menthe");

            // Activité : charge entre deux relevés, couleurs et grille des cœurs.
            var charges = Coeurs.Calculer(new long[] { 100, 100, 0 }, new long[] { 1000, 1000, 0 }, new long[] { 150, 100, 300 }, new long[] { 1100, 1000, 200 });
            Verifier(charges.Length == 3 && charges[0] == .5f && charges[1] == 0 && charges[2] == 0, "cœurs : moitié inactif, mi-charge ; aucun temps écoulé ou inactif plus long que le total, zéro");
            Egal(1f, Coeurs.Calculer(new long[] { 0 }, new long[] { 0 }, new long[] { 0 }, new long[] { 10 })[0], "cœurs : jamais inactif, pleine charge");
            float lum0 = -1; bool montee = true;
            for (int i = 0; i <= 4; i++) { var k = Activite.Chaleur(i / 4f); float lum = k.R + k.G + k.B; montee &= lum > lum0; lum0 = lum; }
            Verifier(montee && proche(Activite.Chaleur(.5f), Theme.Cyan) && proche(Activite.Chaleur(3), Activite.Chaleur(1)) && proche(Activite.Chaleur(-2), Activite.Chaleur(0)),
                     "cœurs : chaleur de plus en plus claire, cyan à mi-charge, bornée hors de 0 à 1");
            int col, rg;
            Activite.Grille(24, 292, 70, 4, out col, out rg);
            Verifier(col == 12 && rg == 2, "cœurs : 24 cœurs en 12 colonnes sur 2 rangées dans une bande basse");
            Activite.Grille(8, 292, 70, 4, out col, out rg);
            Verifier(col == 8 && rg == 1, "cœurs : 8 cœurs sur une rangée");
            Activite.Grille(0, 292, 70, 4, out col, out rg);
            Verifier(col == 1 && rg == 1, "cœurs : aucun cœur lu, une case, jamais zéro colonne");

            // Agenda : de 7 h à 21 h, élargi aux rendez-vous, sans dépasser minuit.
            int deb, fin; var jour = new DateTime(2026, 12, 17);
            Agenda.Fenetre(null, jour, out deb, out fin);
            Verifier(deb == 7 && fin == 21, "agenda : sans rendez-vous, de 7 à 21 h");
            var rdv = new List<Outlook.RendezVous> {
                new Outlook.RendezVous { Debut = jour.AddHours(6.5), Fin = jour.AddHours(8) },
                new Outlook.RendezVous { Debut = jour.AddHours(20), Fin = jour.AddHours(22.5) },
                new Outlook.RendezVous { Debut = jour, Fin = jour.AddDays(1), JourneeEntiere = true } };
            Agenda.Fenetre(rdv, jour, out deb, out fin);
            Verifier(deb == 6 && fin == 23, "agenda : élargie à l'heure ronde des rendez-vous, journée entière ignorée");
            rdv.Add(new Outlook.RendezVous { Debut = jour.AddHours(-1), Fin = jour.AddHours(25) });
            Agenda.Fenetre(rdv, jour, out deb, out fin);
            Verifier(deb == 0 && fin == 24, "agenda : rendez-vous débordant sur la veille et le lendemain, borné à la journée");

            // Courriels : tous les comptes d'Outlook en une boîte.
            var principal = new Outlook.Boite { NonLus = 3 };
            principal.Derniers.Add(new Outlook.Courriel { Recu = jour.AddHours(9), Sujet = "p9" });
            principal.Derniers.Add(new Outlook.Courriel { Recu = jour.AddHours(7), Sujet = "p7" });
            var gmail = new Outlook.Boite { NonLus = 40 };
            gmail.Derniers.Add(new Outlook.Courriel { Recu = jour.AddHours(10), Sujet = "g10" });
            gmail.Derniers.Add(new Outlook.Courriel { Recu = jour.AddHours(8), Sujet = "g8" });
            var une = Outlook.Fusionner(new List<Outlook.Boite> { principal, gmail }, 3);
            Egal(43, une.NonLus, "courriels : non-lus de tous les comptes additionnés");
            Egal("g10 p9 g8", string.Join(" ", une.Derniers.ConvertAll(c => c.Sujet).ToArray()), "courriels : comptes mêlés, plus récents d'abord, trois au plus");
            Egal(0, Outlook.Fusionner(new List<Outlook.Boite>(), 3).NonLus, "courriels : aucun compte, boîte vide");

            // Corbeille lue et dossiers trouvés ; un fichier inexistant n'est pas envoyé.
            long nc, oc;
            Verifier(CorbeilleWindows.Lire(out nc, out oc) && nc >= 0 && oc >= 0, "corbeille : contenu lu (" + nc + " élément(s))");
            var dc = CorbeilleWindows.Dossiers();
            Verifier(dc.Count > 0 && dc.TrueForAll(d => d.Contains("$Recycle.Bin") && System.IO.Directory.Exists(d)), "corbeille : dossiers surveillés trouvés (" + dc.Count + ")");
            Verifier(!CorbeilleWindows.Jeter(new List<string>()) && !CorbeilleWindows.Jeter(new List<string> { @"Z:\n_existe_pas\fichier.txt" }), "corbeille : rien d'inexistant n'est jeté");

            // Réseau : débits en bits par seconde.
            Egal("0\u202Fb/s", DebitReseau.Bits(-3), "débit négatif ramené à zéro");
            Egal("999\u202Fb/s", DebitReseau.Bits(999.4), "sous 1000 bits : en bits");
            Egal("1\u202Fkb/s", DebitReseau.Bits(999.6), "l'arrondi à 1000 fait monter l'unité");
            Egal("340\u202Fkb/s", DebitReseau.Bits(340e3), "kilobits entiers");
            Egal("8,3\u202FMb/s", DebitReseau.Bits(8.3e6), "mégabits avec une décimale sous 10");
            Egal("90\u202FMb/s", DebitReseau.Bits(90e6), "mégabits entiers à partir de 10");
            Egal("1,0\u202FMb/s", DebitReseau.Bits(999.6e3), "999,6 kb/s : 1,0 Mb/s");
            Egal("2,4\u202FGb/s", DebitReseau.Bits(2.4e9), "gigabits avec une décimale");
            Egal("1,0\u202FGb/s", DebitReseau.Bits(999.7e6), "999,7 Mb/s : 1,0 Gb/s");
            Egal("8,0\u202FMb/s", DebitReseau.Debit(1e6), "un million d'octets par seconde : 8 Mb/s");
            Egal("192.168.1.2 · lien 90\u202FMb/s", DebitReseau.Tete("192.168.1.2", 90000000), "en-tête : adresse et lien");
            Verifier(DebitReseau.Tete("", 0) == "" && DebitReseau.Tete("10.0.0.1", 0) == "10.0.0.1" && DebitReseau.Tete("", 90000000) == "lien 90\u202FMb/s",
                     "en-tête : seul ce qui est connu, sans séparateur orphelin");

            // Calendrier, rappels, fichiers et courriels : calculs des graphiques.
            var lundis = Calendrier.SemaineDe(new DateTime(2027, 1, 1), DayOfWeek.Monday);
            Verifier(lundis.Length == 7 && lundis[0] == new DateTime(2026, 12, 28) && lundis[6] == new DateTime(2027, 1, 3), "calendrier : semaine à cheval sur deux années, lundi d'abord");
            Verifier(Calendrier.SemaineDe(new DateTime(2026, 12, 21), DayOfWeek.Sunday)[0] == new DateTime(2026, 12, 20), "calendrier : semaine qui commence le dimanche");
            Verifier(Calendrier.SemaineDe(new DateTime(2026, 12, 20), DayOfWeek.Monday)[6] == new DateTime(2026, 12, 20), "calendrier : dimanche en fin de semaine française");
            Verifier(CalendrierDuMois.PartDuJour(jour) == 0 && CalendrierDuMois.PartDuJour(jour.AddHours(12)) == .5f && CalendrierDuMois.PartDuJour(jour.AddHours(18)) == .75f,
                     "calendrier : anneau vide à minuit, à moitié à midi, aux trois quarts à 18 h");
            Verifier(Rappels.EnGrains(5, 200) && !Rappels.EnGrains(60, 200) && !Rappels.EnGrains(0, 200), "rappels : un grain par rappel tant qu'il reste lisible, sinon une barre");
            Verifier(Fichiers.Fraicheur(TimeSpan.Zero) == 1 && Fichiers.Fraicheur(TimeSpan.FromMinutes(-5)) == 1, "fichiers : à l'instant (ou daté du futur), fraîcheur pleine");
            Verifier(Fichiers.Fraicheur(TimeSpan.FromHours(1)) > Fichiers.Fraicheur(TimeSpan.FromDays(1)) && Fichiers.Fraicheur(TimeSpan.FromDays(1)) > Fichiers.Fraicheur(TimeSpan.FromDays(3)),
                     "fichiers : fraîcheur décroissante avec l'âge");
            Verifier(Math.Abs(Fichiers.Fraicheur(TimeSpan.FromDays(7)) - .15f) < 1e-5 && Fichiers.Fraicheur(TimeSpan.FromDays(30)) == .15f, "fichiers : plancher de fraîcheur à une semaine et au-delà");
            Verifier(Courriels.SurLeFil(jour.AddHours(6), jour.AddHours(12)) == .25f && Courriels.SurLeFil(jour.AddHours(-2), jour.AddHours(12)) == -1
                     && Courriels.SurLeFil(jour.AddHours(13), jour.AddHours(12)) == -1, "courriels : arrivée du matin au quart du fil ; veille et futur hors du fil");

            // Photo : recadrage au centre, proportions gardées.
            var src = new byte[4 * 2 * 4];
            for (int i = 0; i < 8; i++) src[i * 4] = (byte)(10 + i);   // pixel (x, y) = 10 + y * 4 + x
            var cad = PhotoDuJour.Recadrer(new ImagePixels(4, 2, src), 2, 2);
            Verifier(cad.Largeur == 2 && cad.Hauteur == 2 && cad.Pixels[0] == 11 && cad.Pixels[4] == 12 && cad.Pixels[8] == 15 && cad.Pixels[12] == 16, "photo : bandes des côtés coupées, centre gardé");
            var agr = PhotoDuJour.Recadrer(new ImagePixels(4, 2, src), 8, 4);
            Verifier(agr.Pixels[(3 * 8 + 7) * 4] == 17 && agr.Pixels[0] == 10, "photo : agrandie sans décalage, coins aux coins");

            // Courbes : d'un bord à l'autre, sans sortir de la zone.
            float[] xs, ys;
            Scene.Lisser(new RectF(0, 0, 100, 50), new float[] { 0, 1 }, out xs, out ys);
            Verifier(xs.Length == 7 && xs[0] == 0 && ys[0] == 50 && xs[6] == 100 && ys[6] == 0, "courbe : six points par intervalle, du premier au dernier point");
            Scene.Lisser(new RectF(0, 0, 100, 50), new float[] { 2, -1, 3, -2 }, out xs, out ys);
            bool dedans = true, croissant = true;
            for (int i = 0; i < ys.Length; i++) { dedans &= ys[i] >= 0 && ys[i] <= 50; if (i > 0) croissant &= xs[i] > xs[i - 1]; }
            Scene.Lisser(new RectF(0, 0, 100, 50), new float[] { 0, 1, 1, 0 }, out xs, out ys);
            foreach (var y in ys) dedans &= y >= 0 && y <= 50;
            Verifier(dedans && croissant, "courbe : valeurs hors de 0 à 1 et dépassement du lissage (0, 1, 1, 0) bornés à la zone, abscisses croissantes");
            Scene.Lisser(new RectF(0, 0, 100, 50), new float[] { .5f, .5f, .5f }, out xs, out ys);
            Verifier(Array.TrueForAll(ys, y => Math.Abs(y - 25) < 1e-4), "courbe : valeur constante, ligne droite");

            Egal("JD", Scene.Initiales("Jean Dupont"), "initiales d'un nom");
            Egal("JD", Scene.Initiales("jean.dupont@example.com"), "initiales d'une adresse");
            Egal("È", Scene.Initiales("Ève"), "initiale accentuée");
            Egal("?", Scene.Initiales(""), "sans nom : point d'interrogation");
            Egal("B", Scene.Initiales("- Bob"), "ponctuation sautée");
            var teintes = new HashSet<string>();
            for (int i = 0; i < 40; i++) { var k = Scene.CouleurDe("Expéditeur " + i); teintes.Add(k.R + "/" + k.G + "/" + k.B); }
            Verifier(Scene.CouleurDe("Alice").Equals(Scene.CouleurDe("Alice")) && Array.IndexOf(Theme.Palette, Scene.CouleurDe(null)) >= 0 && teintes.Count >= 6,
                     "couleur d'un nom : stable, tirée de la palette, variée (" + teintes.Count + " teintes)");

            // Attente et état vide, sur une vraie toile.
            IntPtr mem = Marshal.AllocHGlobal(400 * 400 * 4);
            try
            {
                var toile = new Toile(mem, 400, 400);
                var p = new Pinceau(toile);
                var zones = new Dictionary<string, RectF>();
                Action<string, RectF, Action> noter = (c, z, a) => zones[c] = z;
                var sc = new Scene(p, new RectF(0, 0, 320, 153), Format.Moyen, "essai", c => false, noter);
                toile.Effacer();
                sc.Valeur(null, new RectF(10, 10, 110, 40), Theme.WidgetGrand, Theme.Texte, DirectWrite.ALIGNE_DEBUT);
                Verifier(toile.Lire(20, 25, 3) > 0 && toile.Lire(100, 25, 3) == 0, "valeur en attente : forme grise au début de sa place, jamais un texte");
                toile.Effacer();
                sc.Valeur(null, new RectF(10, 10, 110, 40), Theme.WidgetGrand, Theme.Texte, DirectWrite.ALIGNE_FIN);
                Verifier(toile.Lire(100, 25, 3) > 0 && toile.Lire(20, 25, 3) == 0, "valeur en attente alignée à la fin : forme à droite");
                // État vide : le bouton passe sous le texte si la place manque, sans sortir de la zone.
                Reglages.Ecrire("fichiers.onglet", 0);
                var actions = new Dictionary<string, Action>();
                Func<Fichiers, bool> peindre = w => { actions.Clear(); w.Peindre(new Scene(p, new RectF(0, 0, 320, 153), Format.Moyen, "fichiers", c => false, (c, z, a) => actions[c] = a)); return true; };
                peindre(new Fichiers());
                string onglet = new List<string>(actions.Keys).Find(k => k.EndsWith("o2"));
                actions[onglet]();
                Egal("2", Reglages.Texte("fichiers.onglet", ""), "fichiers : l'onglet choisi est gardé");
                Verifier(new Fichiers().Onglet == 2, "fichiers : il revient au lancement suivant");
                Reglages.Ecrire("fichiers.onglet", 9);
                Egal(2, new Fichiers().Onglet, "fichiers : onglet hors bornes ramené");
                foreach (var f in new[] { Format.Petit, Format.Moyen, Format.Grand })
                {
                    zones.Clear(); toile.Effacer();
                    var s = new Scene(p, new RectF(0, 0, Grille.Largeur(f), Grille.Hauteur(f)), f, "essai", c => false, noter);
                    var z = s.Contenu;
                    s.Consigne(z, Theme.Bleu, "Aucun raccourci", "Lieux, réglages", "Ajouter", delegate { });
                    RectF b;
                    bool vu = zones.TryGetValue("essai:vide", out b);
                    Verifier(vu && b.G >= z.G && b.D <= z.D && b.H >= z.H && b.B <= z.B, "consigne " + f + " : bouton dans sa zone");
                    if (f == Format.Petit) Verifier(vu && b.G == z.G && b.B == z.B, "consigne étroite : bouton sous le texte, à gauche");
                    else Verifier(vu && b.D == z.D, "consigne large : bouton à droite du texte");
                    Verifier(toile.Lire((int)z.G + 3, (int)z.H + 3, 3) == 0, "consigne " + f + " : posée en bas, le haut de la zone reste au widget");
                }
                zones.Clear();
                var basse = new RectF(14, 14, 104, 64);   // la phrase disparaît, le bouton reste
                new Scene(p, new RectF(0, 0, 153, 153), Format.Petit, "essai", c => false, noter).Consigne(basse, Theme.Bleu, "Aucun raccourci", "Applications, dossiers", "Ajouter", delegate { });
                RectF bb;
                Verifier(zones.TryGetValue("essai:vide", out bb) && bb.H >= basse.H && bb.B <= basse.B, "consigne dans une zone basse : la phrase cède, le bouton tient");
                toile.Effacer();
                sc.Squelette(new RectF(10, 10, 60, 20), Theme.Jaune, .5f);
                Verifier(toile.Lire(30, 15, 3) > 100 && toile.Lire(30, 15, 2) > toile.Lire(30, 15, 0), "forme fantôme teintée : de la couleur du widget (rouge au-dessus du bleu pour le jaune)");
            }
            finally { Marshal.FreeHGlobal(mem); }

            // Adresses et commandes telles quelles, applications sous leur dossier.
            Egal("taskmgr.exe", Applications.Analyse("taskmgr.exe"), "commande nommée seule : gardée, Windows la cherche");
            Egal("ms-settings:bluetooth", Applications.Analyse("ms-settings:bluetooth"), "adresse gardée");
            Egal("shell:RecycleBinFolder", Applications.Analyse("shell:RecycleBinFolder"), "nom « shell: » gardé");
            Egal(@"C:\Windows\notepad.exe", Applications.Analyse(@"C:\Windows\notepad.exe"), "chemin gardé");
            Egal(@"shell:AppsFolder\" + Applications.EXPLORATEUR, Applications.Analyse(Applications.EXPLORATEUR), "identifiant d'application sous le dossier des applications");
            Egal("Design.Essai.Inexistant", Applications.Analyse("Design.Essai.Inexistant"), "identifiant inconnu de Windows : laissé à Windows comme commande");
            string bloc = Design.Widgets.Raccourcis.Source("notepad.exe", null);
            Verifier(bloc != null && System.IO.File.Exists(bloc) && bloc.EndsWith(@"\notepad.exe", StringComparison.OrdinalIgnoreCase), "icône d'un raccourci : programme trouvé dans Windows (" + bloc + ")");
            Verifier(Design.Widgets.Raccourcis.Source("ms-settings:", null).Contains("!") && Design.Widgets.Raccourcis.Source("shell:Downloads", null) == "shell:Downloads", "icône : Paramètres par leur application, dossier « shell: » tel quel");
            Verifier(Design.Widgets.Raccourcis.Source("https://exemple.org", null) == null && Design.Widgets.Raccourcis.Source("bureau_essai_absent.exe", null) == null && Design.Widgets.Raccourcis.Source(@"..\notepad.exe", null) == null,
                     "icône : adresse web, programme absent ou chemin relatif sans source");
            string dossier = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "bureau_essai_raccourcis");
            System.IO.Directory.CreateDirectory(dossier);
            string outil = System.IO.Path.Combine(dossier, "outil_essai.exe");
            try
            {
                System.IO.File.WriteAllBytes(outil, new byte[0]);
                Egal(outil, Design.Widgets.Raccourcis.Source("outil_essai.exe", @"C:\bureau_essai_rien;" + dossier), "icône : programme trouvé dans le PATH");
            }
            finally { System.IO.File.Delete(outil); System.IO.Directory.Delete(dossier); }
        }

        static bool Egaux(RectF r, float g, float h, float d, float b)
        {
            return Math.Abs(r.G - g) < .01f && Math.Abs(r.H - h) < .01f && Math.Abs(r.D - d) < .01f && Math.Abs(r.B - b) < .01f;
        }

        static float Constante(Type t, string nom)
        {
            var f = t.GetField(nom, BindingFlags.NonPublic | BindingFlags.Static);
            return f == null ? -1 : Convert.ToSingle(f.GetRawConstantValue());
        }

        [DllImport("ntdll.dll")] static extern int NtQueryWnfStateData(ref ulong nom, IntPtr type, IntPtr portee, out uint tampon, byte[] donnees, ref uint taille);
    }
}
