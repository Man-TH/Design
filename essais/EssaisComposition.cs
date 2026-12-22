using System;
using System.Collections.Generic;
using Design.Capsule;
using Design.Interface;
using Design.Natif;
using Design.Widgets;

namespace Design.Essais
{
    // Disposition par défaut des widgets, menus de l'île et bureau virtuel unique.
    public static partial class Lanceur
    {
        static void CompositionBureau()
        {
            // Disposition par défaut : des widgets connus, sans doublon.
            var catalogue = Catalogue.Tous(null);
            var cles = catalogue.ConvertAll(w => w.Cle);
            var origine = Tableau.Liste(null, cles);
            Egal(string.Join(",", Tableau.Origine), string.Join(",", origine), "disposition d'origine : toutes ses clés connues du catalogue");
            var doublons = new[] { new[] { "poste", "activite" }, new[] { "meteo", "astre" }, new[] { "calendrier", "horloge" }, new[] { "corbeille", "fichiers" } };
            foreach (var d in doublons)
                Verifier(!(origine.Contains(d[0]) && origine.Contains(d[1])), "disposition d'origine : « " + d[0] + " » et « " + d[1] + " » jamais ensemble");

            // Deux colonnes de même hauteur, qui tiennent sur un écran de 1080 px.
            float[] hauteur = new float[2];
            foreach (var w in catalogue)
            {
                if (!origine.Contains(w.Cle)) continue;
                int cote = w.ADroite ? 1 : 0;
                if (hauteur[cote] > 0) hauteur[cote] += Theme.WidgetEcart;
                hauteur[cote] += Grille.Hauteur(Grille.Choisie(Tableau.OrigineFormats, w));
            }
            Verifier(hauteur[0] > 0 && hauteur[0] == hauteur[1], "disposition d'origine : colonnes de même hauteur (" + hauteur[0] + " et " + hauteur[1] + ")");
            Verifier(Math.Max(hauteur[0], hauteur[1]) <= 1080 - Theme.BarreHauteur - Theme.WidgetHaut - Theme.WidgetBord, "disposition d'origine : une seule colonne de chaque côté");
            Egal(Format.Grand, Grille.Choisie(Tableau.OrigineFormats, catalogue.Find(w => w.Cle == "meteo")), "disposition d'origine : la météo en grand");

            // Sans liste écrite par Windows, le bureau unique est celui en cours.
            int courant;
            var un = BureauxVirtuels.Analyser(null, null, id => null, out courant);
            Verifier(un.Count == 1 && courant == 0 && un[0].Nom == "Bureau 1", "bureaux : un seul bureau reconnu sans liste");
            Guid a = Guid.NewGuid(), b = Guid.NewGuid();
            var ids = new byte[32]; Array.Copy(a.ToByteArray(), 0, ids, 0, 16); Array.Copy(b.ToByteArray(), 0, ids, 16, 16);
            var deux = BureauxVirtuels.Analyser(ids, b.ToByteArray(), id => id == a ? "Travail" : null, out courant);
            Verifier(deux.Count == 2 && courant == 1 && deux[0].Nom == "Travail" && deux[1].Nom == "Bureau 2", "bureaux : deux bureaux, noms et bureau en cours");

            // Le menu de l'île dépend de ce qu'elle montre.
            Action rien = delegate { };
            var repos = Ile.ElementsMenu(EtatMedia.Aucun, 0, rien, rien, rien, rien, rien, rien, null);
            Verifier(repos.Count == 1 && repos[0].Libelle == "Masquer l’île active", "île au repos, rien de récent : seulement la masquer");
            Verifier(!repos.Exists(e => e.Libelle.IndexOf("inuteur") >= 0), "île : pas de minuteur");
            int vus = 0, oublies = 0, masquee = 0;
            var r2 = Ile.ElementsMenu(EtatMedia.Aucun, 4, rien, rien, rien, delegate { vus++; }, delegate { oublies++; }, delegate { masquee++; }, null);
            var voir = r2.Find(e => e.Libelle == "Activités récentes");
            Verifier(voir != null && voir.Detail == "4" && voir.ADroite == null, "île avec des récents : les revoir, leur nombre en marge, jamais dessiné comme une touche");
            voir.Action(); r2.Find(e => e.Libelle == "Oublier les activités récentes").Action(); r2[r2.Count - 1].Action();
            Verifier(vus == 1 && oublies == 1 && masquee == 1, "île : revoir, oublier et masquer mènent chacun à leur action");
            Egal("Masquer l’île active", r2[r2.Count - 1].Libelle, "île : masquer en dernier");
            Verifier(Ile.ElementsMenu(EtatMedia.Aucun, 1, rien, rien, rien, rien, rien, rien, null).Exists(e => e.Libelle == "Activités récentes"), "île avec une seule récente : la revoir");
            var lecture = new EtatMedia { Present = true, EnLecture = true, PeutBasculer = true, PeutSuivant = true, Source = "Spotify.exe" };
            var avec = Ile.ElementsMenu(lecture, 0, rien, rien, rien, rien, rien, rien, null);
            Verifier(avec[0].Libelle.StartsWith("Ouvrir ") && avec.Exists(e => e.Libelle == "Pause") && avec.Exists(e => e.Libelle == "Morceau suivant"), "île en lecture : ouvrir la source, pause, suivant");
            PlusieursLectures();
            Instruments();
        }

        // Plusieurs sessions de lecture : clés, session montrée, menu « Lecture sur », avance dans la piste.
        static void PlusieursLectures()
        {
            Egal("chrome,spotify,chrome#2,chrome#3", string.Join(",", Media.Cles(new[] { "chrome", "spotify", "chrome", "chrome" })), "clés : l'application, puis un rang pour la même application");
            var cles = new List<string> { "chrome", "spotify", "chrome#2" };
            Egal(1, Media.Montree(cles, "spotify", 0), "session choisie : montrée même si Windows en tient une autre");
            Egal(2, Media.Montree(cles, "vlc", 2), "choix disparu : la courante de Windows");
            Egal(0, Media.Montree(cles, null, -1), "ni choix ni courante : la première");
            Egal(-1, Media.Montree(new List<string>(), "spotify", 0), "aucune session : rien");
            Egal(0, Media.Montree(cles, null, 7), "courante hors liste : la première");
            var src = new[] { "chrome", "spotify", "chrome" };
            var tit = new[] { "Vidéo", "Morceau", "Cours" };
            bool certaine;
            Egal(1, Media.IndiceCourant(src, tit, "spotify", null, out certaine), "courante : la seule session de son application");
            Verifier(certaine, "courante : seule de son application, certaine");
            Egal(2, Media.IndiceCourant(src, tit, "chrome", "Cours", out certaine), "courante : parmi plusieurs de son application, celle de son titre");
            Verifier(certaine, "courante : seule de son titre, certaine");
            Egal(0, Media.IndiceCourant(src, tit, "chrome", "Autre", out certaine), "courante : titre inconnu, la première de son application");
            Verifier(!certaine, "courante : titre inconnu, incertaine");
            Egal(0, Media.IndiceCourant(src, new string[] { null, "Morceau", null }, "chrome", "Cours", out certaine), "courante : titres pas encore lus, la première de son application");
            Verifier(!certaine, "courante : titres pas encore lus, incertaine");
            Egal(0, Media.IndiceCourant(src, new[] { "Cours", "Morceau", "Cours" }, "chrome", "Cours", out certaine), "courante : même titre deux fois, la première qui le porte");
            Verifier(!certaine, "courante : même titre deux fois, incertaine");
            Egal(-1, Media.IndiceCourant(src, tit, "vlc", "Cours", out certaine), "courante : application absente de la liste, aucune");
            Verifier(!certaine, "courante : absente de la liste (pas encore relevée), incertaine");

            Action rien = delegate { };
            string choisi = null;
            var m = new EtatMedia { Present = true, EnLecture = true, PeutBasculer = true, Source = "spotify", Cle = "spotify" };
            m.Sources.Add(new SourceMedia { Cle = "chrome", Source = "chrome", EnLecture = true });
            m.Sources.Add(new SourceMedia { Cle = "spotify", Source = "spotify", EnLecture = false });
            var l = Ile.ElementsMenu(m, 0, rien, rien, rien, rien, rien, rien, c => choisi = c);
            var sur = l[0];
            Verifier(sur.Libelle == "Lecture sur" && sur.SousMenu != null && sur.SousMenu.Count == 2, "plusieurs lectures : « Lecture sur » en tête, une ligne par session");
            Verifier(!sur.SousMenu[0].Coche && sur.SousMenu[1].Coche, "« Lecture sur » : la session montrée cochée");
            Verifier(sur.SousMenu[0].Libelle.EndsWith(" · en lecture"), "« Lecture sur » : une autre session qui joue le dit");
            sur.SousMenu[0].Action();
            Egal("chrome", choisi, "« Lecture sur » : choisir montre l'autre session");
            var seule = new EtatMedia { Present = true, Source = "spotify", Cle = "spotify" };
            seule.Sources.Add(new SourceMedia { Cle = "spotify", Source = "spotify" });
            Verifier(!Ile.ElementsMenu(seule, 0, rien, rien, rien, rien, rien, rien, c => { }).Exists(e => e.Libelle == "Lecture sur"), "une seule session : pas de choix");

            var d = TimeSpan.FromMinutes(4);
            Egal(TimeSpan.FromMinutes(1), FormesCapsule.PositionDe(150, 100, 300, d), "piste : un quart de la piste, un quart de la durée");
            Egal(TimeSpan.Zero, FormesCapsule.PositionDe(80, 100, 300, d), "piste : avant le début, le début");
            Egal(d, FormesCapsule.PositionDe(400, 100, 300, d), "piste : après la fin, la fin");
            Egal(TimeSpan.Zero, FormesCapsule.PositionDe(200, 100, 300, TimeSpan.Zero), "piste sans durée : rien");
            LecturesReelles();
        }

        // Deux lecteurs d'essai dans d'autres processus. D'autres sessions peuvent exister sur la machine :
        // on ne juge que les nôtres. La session courante est commune à toute la machine : un mutex fait passer
        // les essais lancés en parallèle l'un après l'autre.
        static void LecturesReelles()
        {
            using (var tour = new System.Threading.Mutex(false, "Design.Essais.Lecture"))
            {
                bool pris;
                try { pris = tour.WaitOne(120000); } catch (System.Threading.AbandonedMutexException) { pris = true; }
                if (!pris) { Verifier(false, "lectures réelles : verrou des essais parallèles non obtenu en 120 s"); return; }
                try { LecturesReellesSeules(); } finally { tour.ReleaseMutex(); }
            }
        }

        static void LecturesReellesSeules()
        {
            string jeton = Guid.NewGuid().ToString("N").Substring(0, 8), ta = "Essai A " + jeton, tb = "Essai B " + jeton;
            string exe = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
            var lecteurs = new List<System.Diagnostics.Process>();
            var media = new Media(null);
            try
            {
                foreach (var t in new[] { ta, tb })
                    lecteurs.Add(System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe, "/lecteur 40 musique \"" + t + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }));
                media.Demarrer();
                // Session courante lue par l'essai avec son propre gestionnaire.
                var windows = Asynchrone.Attendre(Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager.RequestAsync(), 5000);
                Func<Windows.Media.Control.GlobalSystemMediaTransportControlsSession> courante = () => windows == null ? null : windows.GetCurrentSession();
                Func<string> titreCourant = () =>
                {
                    var cs = courante();
                    var pr = cs == null ? null : Asynchrone.Attendre(cs.TryGetMediaPropertiesAsync(), 5000);
                    return pr == null ? null : pr.Title;
                };
                Func<string, SourceMedia> source = titre => media.Etat.Sources.Find(s => s.Titre == titre);
                bool deux = Attente(() => source(ta) != null && source(tb) != null, 10000);
                Verifier(deux, "lectures réelles : les deux sessions d'essai paraissent (" + media.Etat.Sources.Count + " sessions)");
                if (!deux) return;
                Verifier(source(ta).Cle != source(tb).Cle, "lectures réelles : deux clés distinctes (" + source(ta).Cle + ", " + source(tb).Cle + ")");
                foreach (var t in new[] { tb, ta })
                {
                    string cle = source(t).Cle;
                    media.Choisir(cle);
                    Verifier(Attente(() => media.Etat.Cle == cle && media.Etat.Titre == t, 5000), "lectures réelles : la session choisie est montrée (" + t + " ; montrée : " + media.Etat.Titre + ")");
                }
                // Une lecture lancée après le choix (C) l'emporte. Puis D démarre, une autre session est
                // choisie et D s'arrête : Windows revient à une session qui jouait déjà, et le choix doit
                // tenir. Windows revient parfois à la session choisie, ce qui ne prouve rien : on recommence
                // alors, trois fois au plus.
                Func<string, System.Diagnostics.Process> lancer = titre =>
                {
                    var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe, "/lecteur 40 musique \"" + titre + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true });
                    lecteurs.Add(p);
                    return p;
                };
                string tc = "Essai C " + jeton;
                lancer(tc);
                if (!Attente(() => titreCourant() == tc, 8000)) Console.WriteLine("Non vérifié : lecture lancée après le choix (Windows ne la rend pas courante : " + titreCourant() + ")");
                else Verifier(Attente(() => media.Etat.Titre == tc, 5000), "lectures réelles : une lecture lancée après le choix l'emporte (Windows : " + titreCourant() + " ; montrée : " + media.Etat.Titre + ")");
                string tx = tb, retours = "";
                bool tranche = false;
                for (int reprise = 0; reprise < 3 && !tranche; reprise++)
                {
                    tx = reprise % 2 == 0 ? tb : ta;
                    string td = "Essai D" + reprise + " " + jeton;
                    var d = lancer(td);
                    bool dCourante = Attente(() => titreCourant() == td && source(td) != null, 8000);
                    media.Choisir(source(tx).Cle);
                    Verifier(Attente(() => media.Etat.Titre == tx, 5000), "lectures réelles : session rechoisie montrée (" + media.Etat.Titre + ")");
                    d.Kill();
                    bool partie = Attente(() => source(td) == null, 10000);
                    Verifier(partie, "lectures réelles : la session arrêtée disparaît");
                    string choisie = tx;
                    tranche = partie && dCourante && Attente(() => { var t = titreCourant(); return t != null && t != td && t != choisie; }, 5000);
                    retours += (retours.Length > 0 ? ", " : "") + titreCourant();
                }
                System.Threading.Thread.Sleep(1000);
                if (!tranche) Console.WriteLine("Non vérifié : fin d'une autre session (Windows revient à la choisie : " + retours + ")");
                else Verifier(media.Etat.Titre == tx, "lectures réelles : la fin d'une autre session ne défait pas le choix (Windows : " + titreCourant() + " ; montrée : " + media.Etat.Titre + ")");
                Verifier(media.Etat.PeutAvancer, "lectures réelles : la piste du lecteur d'essai se déplace");
                media.Avancer(TimeSpan.FromSeconds(75));
                Verifier(Attente(() => media.Etat.Titre == tx && Math.Abs(media.Etat.Position.TotalSeconds - 75) < 2, 5000), "lectures réelles : la piste avance à la position demandée (" + media.Etat.Position + ")");
                media.Choisir(null);
                Verifier(Attente(() => media.Etat.Titre == titreCourant(), 3000), "lectures réelles : sans choix, la courante de Windows est montrée (Windows : " + titreCourant() + " ; montrée : " + media.Etat.Titre + ")");
            }
            finally
            {
                media.Dispose();
                foreach (var p in lecteurs) { try { if (!p.HasExited) p.Kill(); p.Dispose(); } catch (Exception) { } }
            }
        }

        static bool Attente(Func<bool> condition, int ms)
        {
            var t = System.Diagnostics.Stopwatch.StartNew();
            while (t.ElapsedMilliseconds < ms) { if (condition()) return true; System.Threading.Thread.Sleep(50); }
            return condition();
        }

        // Calculs derrière les dessins des widgets.
        static void Instruments()
        {
            int c, l;
            Progression.Case(new DateTime(2026, 1, 1), out c, out l);
            Verifier(c == 0 && l == 3, "année en points : le 1er janvier 2026 (un jeudi) en première colonne, quatrième ligne");
            Progression.Case(new DateTime(2026, 12, 18), out c, out l);
            Verifier(c == 50 && l == 4, "année en points : le vendredi 18 décembre 2026 en colonne 50, ligne du vendredi (" + c + ", " + l + ")");
            Progression.Case(new DateTime(2024, 12, 31), out c, out l);
            Verifier(c == 52 && l == 1, "année en points : année bissextile, le mardi 31 décembre 2024 en colonne 52 (" + c + ", " + l + ")");
            Progression.Case(new DateTime(2023, 1, 2), out c, out l);
            Verifier(c == 1 && l == 0, "année en points : 2023 commence un dimanche, le lundi 2 janvier ouvre la deuxième colonne (" + c + ", " + l + ")");

            var x = CompteARebours.Arrets(new[] { 7, 14, 96 }, 0, 300, 84);
            Verifier(x[0] >= 0 && x[2] <= 300 && x[1] - x[0] >= 84 - .01f && x[2] - x[1] >= 84 - .01f, "route des dates : arrêts dans la route, écart gardé");
            Verifier(Math.Abs(x[2] - 300) < .01f, "route des dates : la plus lointaine au bout");
            var serres = CompteARebours.Arrets(new[] { 1, 2, 3 }, 0, 300, 84);
            Verifier(serres[1] - serres[0] >= 84 - .01f && serres[2] - serres[1] >= 84 - .01f && serres[2] <= 300 + .01f && serres[0] >= -.01f, "route des dates : dates serrées écartées sans sortir de la route");
            Verifier(x[0] > 100 && x[0] < 150, "route des dates : échelle logarithmique, une semaine vers le milieu d'une route de trois mois (" + x[0] + ")");

            var larg = Design.Widgets.Palette.Largeurs(new List<float> { .45f, .23f, .2f, .08f, .04f }, .1f);
            float somme = 0; foreach (var v in larg) somme += v;
            Verifier(Math.Abs(somme - 1) < 1e-4 && Array.TrueForAll(larg, v => v >= .1f - 1e-5f) && larg[0] > larg[1] && larg[3] > larg[4] - 1e-5f,
                     "palette : bandes à la part de leur couleur, aucune sous le minimum, somme entière");

            var cases = AppsGourmandes.Carte(new List<double> { 3, 1 }, new RectF(0, 0, 100, 50), 0);
            Verifier(cases.Count == 2 && Math.Abs(cases[0].D - 75) < .01f && Math.Abs(cases[1].G - 75) < .01f && cases[1].D == 100, "carte de la mémoire : surfaces aux parts (3 contre 1), découpe sur le côté long");
            var trois = AppsGourmandes.Carte(new List<double> { 2, 1, 1 }, new RectF(0, 0, 100, 100), 0);
            float a0 = (trois[0].D - trois[0].G) * (trois[0].B - trois[0].H), a2 = (trois[2].D - trois[2].G) * (trois[2].B - trois[2].H);
            Verifier(Math.Abs(a0 - 5000) < 1 && Math.Abs(a2 - 2500) < 1, "carte de la mémoire : trois poids, surfaces 50 %, 25 %, 25 %");
            // Petite carte du bureau. La plus grosse application garde la place de son nom, quels que soient les poids.
            var petite = new RectF(182, 256, 320, 363); string etroite = "", tassee = ""; int essayees = 0;
            for (int m2 = 1; m2 <= 20; m2++) for (int m3 = 1; m3 <= m2; m3++) for (int m4 = 1; m4 <= m3; m4++)
            {
                var q = AppsGourmandes.Carte(new List<double> { 20, m2, m3, m4 }, petite, 3); essayees++;
                if (q.Count != 4 || !AppsGourmandes.Nommable(q[0])) etroite = m2 + ", " + m3 + ", " + m4;
                for (int i = 0; i < q.Count; i++)
                {
                    if (q[i].G < petite.G - .01f || q[i].H < petite.H - .01f || q[i].D > petite.D + .01f || q[i].B > petite.B + .01f) tassee = m2 + ", " + m3 + ", " + m4;
                    for (int k = 0; k < i; k++)
                        if (Math.Max(q[i].G - q[k].D, Math.Max(q[k].G - q[i].D, Math.Max(q[i].H - q[k].B, q[k].H - q[i].B))) < 2.9f) tassee = m2 + ", " + m3 + ", " + m4;
                }
            }
            Verifier(essayees == 1540 && etroite == "", "carte de la mémoire : la plus grosse application a la place de son nom (20, " + etroite + ")");
            Verifier(tassee == "", "carte de la mémoire : cases dans la carte, séparées de l'écart (20, " + tassee + ")");
            var egales = AppsGourmandes.Carte(new List<double> { 54, 52, 51, 50 }, petite, 3);
            Verifier(egales.TrueForAll(AppsGourmandes.Nommable), "carte de la mémoire : quatre applications voisines, quatre noms");
            var filet = AppsGourmandes.Carte(new List<double> { 9, 1 }, new RectF(0, 0, 100, 50), 0);
            Verifier(Math.Abs(filet[1].B - filet[1].H - 50) < .01f, "carte de la mémoire : bande posée le long du côté court");
            Egal(1, AppsGourmandes.Carte(new List<double> { 0, 0 }, petite, 3).Count, "carte de la mémoire : sans mesure, une seule case");

            var t0 = new DateTime(2026, 12, 18, 9, 0, 0);
            var fil = new List<KeyValuePair<DateTime, string>> { new KeyValuePair<DateTime, string>(t0, "a"), new KeyValuePair<DateTime, string>(t0.AddMinutes(5), "b"), new KeyValuePair<DateTime, string>(t0.AddMinutes(7), "a"), new KeyValuePair<DateTime, string>(t0.AddHours(3), "c") };
            Verifier(Math.Abs(NotificationsDuJour.Hauteur(fil, 3) - .4f) < 1e-4 && Math.Abs(NotificationsDuJour.Hauteur(fil, 0) - .8f) < 1e-4, "fil des notifications : trait plus haut quand elles se suivent de près");

            Egal(GenreAppareil.Souris, Peripheriques.GenreDuNom("Souris MX Master"), "appareils : souris reconnue");
            Egal(GenreAppareil.Casque, Peripheriques.GenreDuNom("Casque WH-1000"), "appareils : casque reconnu");
            Egal(GenreAppareil.Enceinte, Peripheriques.GenreDuNom("JBL Charge 5"), "appareils : enceinte reconnue");
            Egal(GenreAppareil.Clavier, Peripheriques.GenreDuNom("MX Keys"), "appareils : clavier reconnu à « Keys »");
            Egal(GenreAppareil.Autre, Peripheriques.GenreDuNom("Onduleur"), "appareils : appareil inconnu");
            Egal("\uE962", Appareils.GlypheDe(GenreAppareil.Souris), "appareils : pictogramme de la souris");
            Egal(GenreAppareil.Souris, Logitech.Genre(3), "Logitech : type 3, souris");
            Egal(GenreAppareil.Clavier, Logitech.Genre(0), "Logitech : type 0, clavier");
            Verifier(Logitech.PourcentDeTension(3400) == 0 && Logitech.PourcentDeTension(4200) == 100 && Logitech.PourcentDeTension(3716) > 15 && Logitech.PourcentDeTension(3716) < 30
                     && Logitech.PourcentDeTension(3900) > Logitech.PourcentDeTension(3800), "Logitech : charge d'après la tension, croissante et bornée (" + Logitech.PourcentDeTension(3716) + " % à 3,716 V)");
            var vuLe = new DateTime(2026, 12, 19, 21, 40, 5, DateTimeKind.Local);
            var luAvant = new Logitech.Lu { Nom = "MX Keys", Type = 0, Pourcent = 25, EnCharge = true, Vu = vuLe };
            string cleLue; Logitech.Lu relu;
            Verifier(Logitech.Relire(Logitech.Ligne(@"\\?\hid#vid_046d&pid_c548#3", luAvant), out cleLue, out relu) && cleLue == @"\\?\hid#vid_046d&pid_c548#3"
                     && relu.Nom == "MX Keys" && relu.Type == 0 && relu.Pourcent == 25 && relu.EnCharge && relu.Vu == vuLe && relu.Recepteur, "Logitech : relevé gardé puis relu à l'identique (récepteur)");
            Verifier(Logitech.Relire(Logitech.Ligne("x#255", luAvant), out cleLue, out relu) && !relu.Recepteur, "Logitech : appareil par câble (0xFF) relu comme tel");
            Verifier(!Logitech.Relire("x\tsans\tchamps", out cleLue, out relu) && !Logitech.Relire("x\t\t0\t25\t0\t" + vuLe.ToString("o"), out cleLue, out relu) && !Logitech.Relire(null, out cleLue, out relu), "Logitech : ligne abîmée ou sans nom écartée");
            Verifier(Logitech.Garde(vuLe, vuLe.AddDays(6)) && !Logitech.Garde(vuLe, vuLe.AddDays(7)), "Logitech : appareil en veille montré sept jours, pas plus");
            string nomAudio, detailAudio; Peripheriques.Separer("Microphone (Realtek(R) Audio)", out nomAudio, out detailAudio);
            Verifier(nomAudio == "Microphone" && detailAudio == "Realtek(R) Audio", "audio : nom et détail séparés (" + nomAudio + " | " + detailAudio + ")");
            Verifier(Peripheriques.EstEcran("NVIDIA High Definition Audio") && !Peripheriques.EstEcran("Realtek(R) Audio"), "audio : la sortie HDMI d'une carte graphique est l'écran");
            var fondus = Peripheriques.Fondre(new List<Peripherique> { new Peripherique { Nom = "MX Keys", Liaison = "Bluetooth" }, new Peripherique { Nom = "MX Keys", Pourcent = 25 }, new Peripherique { Nom = "Casque (WH-1000XM4)" }, new Peripherique { Nom = "WH-1000XM4" } });
            Verifier(fondus.Count == 2 && fondus[0].Pourcent == 25, "appareils : vu par deux voies, compté une fois, la charge connue l'emporte");
            Func<int, DateTime?, string, Peripherique> pile = (pc, vu, par) => new Peripherique { Nom = "Souris G", Pourcent = pc, Releve = vu, EnCharge = !vu.HasValue, Liaison = par };
            foreach (bool dabord in new[] { true, false })
            {
                var dort = pile(22, vuLe, "Récepteur"); var branchee = pile(100, null, "Câble");
                var une = Peripheriques.Fondre(dabord ? new List<Peripherique> { dort, branchee } : new List<Peripherique> { branchee, dort });
                Verifier(une.Count == 1 && une[0].Pourcent == 100 && une[0].Liaison == "Câble" && !une[0].Releve.HasValue, "appareils : la mesure du moment l'emporte sur la mémoire du récepteur (" + (dabord ? "après" : "avant") + ")");
            }
            Egal(40, Peripheriques.Fondre(new List<Peripherique> { pile(22, vuLe, "Récepteur"), pile(40, vuLe.AddHours(1), "Câble") })[0].Pourcent, "appareils : de deux souvenirs, le plus récent");
            Func<ushort, byte, byte, byte, Logitech.Lu> charge = (code, a4, a5, a6) => { var lu = new Logitech.Lu(); Logitech.Charge(code, new byte[] { 0x11, 1, 6, 8, a4, a5, a6, 0 }, lu); return lu; };
            Verifier(charge(0x1001, 0x10, 0x76, 0x81).Pourcent == 100 && !charge(0x1001, 0x10, 0x76, 0x81).EnCharge, "batterie : branchée et pleine, elle ne charge plus");
            Verifier(charge(0x1001, 0x0E, 0xD8, 0x80).EnCharge && !charge(0x1001, 0x0E, 0xD8, 0x00).EnCharge, "batterie : en charge seulement sur le secteur");
            Verifier(charge(0x1000, 15, 3, 0).Pourcent == 15 && !charge(0x1000, 15, 3, 0).EnCharge && charge(0x1000, 90, 0, 3).Pourcent == 100, "batterie : niveau annoncé, pleine à l'état 3");
            Verifier(charge(0x1000, 50, 30, 4).EnCharge && !charge(0x1004, 50, 0, 4).EnCharge, "batterie : l'état 4 est une charge lente pour l'une, une erreur pour l'autre");
            var ancienLu = new Logitech.Lu { Nom = "Souris G", Pourcent = 22, EnCharge = true, Recepteur = true, Vu = vuLe };
            var souvenir = Logitech.Souvenir(ancienLu, new[] { ancienLu, new Logitech.Lu { Nom = "Souris G", Pourcent = 100, Vu = vuLe.AddHours(3) }, new Logitech.Lu { Nom = "Clavier", Pourcent = 9, Vu = vuLe.AddHours(9) } });
            Verifier(souvenir.Pourcent == 100 && souvenir.Recepteur && !souvenir.EnCharge, "appareil muet : son dernier relevé, même par câble, sans prétendre qu'il charge");
            Verifier(DialogueLogitech.Numero(1) != DialogueLogitech.Numero(2) && DialogueLogitech.Numero(7) != DialogueLogitech.Numero(8) && DialogueLogitech.Numero(8) >= 8 && DialogueLogitech.Numero(15) <= 15, "questions : jamais deux fois de suite le même numéro");
            var tries = Peripheriques.Trier(new List<Peripherique> { new Peripherique { Nom = "Micro", Genre = GenreAppareil.Micro }, new Peripherique { Nom = "Souris", Pourcent = 80 }, new Peripherique { Nom = "Clavier", Pourcent = 12 } });
            Egal("Clavier,Souris,Micro", string.Join(",", tries.ConvertAll(app => app.Nom)), "appareils : la charge la plus basse en tête, sans charge ensuite");
            Verifier(Appareils.CouleurDe(5).Equals(Theme.Rouge) && Appareils.CouleurDe(15).Equals(Theme.Jaune) && Appareils.CouleurDe(20).Equals(Theme.Vert), "batteries : rouge sous 10 %, jaune sous 20 %, vert sinon");

            Egal("\uE7F4", Design.Widgets.Raccourcis.GlypheDe("ms-settings:display"), "raccourcis : réglage d'affichage, son pictogramme");
            Egal("\uE713", Design.Widgets.Raccourcis.GlypheDe("ms-settings:"), "raccourcis : page de réglages inconnue, l'engrenage");
            Verifier(Design.Widgets.Raccourcis.GlypheDe("notepad.exe") == null, "raccourcis : une application garde sa vraie icône");

            Egal("7,46", Calculs.Lisible("7,456454307"), "ruban : deux décimales à partir de 1");
            Egal(Calculs.Ecrire(1450), Calculs.Lisible(Calculs.Ecrire(1450)), "ruban : nombre entier gardé tel quel");
            Egal("0,0001235", Calculs.Lisible("0,000123456"), "ruban : quatre chiffres significatifs sous 1");
            Egal("abc", Calculs.Lisible("abc"), "ruban : texte illisible rendu tel quel");

            var lever = new DateTime(2026, 12, 18, 5, 19, 0); var coucher = new DateTime(2026, 12, 18, 18, 30, 0);
            Verifier(Horloge.EstJour(lever, true, lever, coucher) && !Horloge.EstJour(coucher, true, lever, coucher) && !Horloge.EstJour(lever.AddMinutes(-1), true, lever, coucher),
                     "horloge : jour du lever (compris) au coucher (exclu)");
            Verifier(Horloge.EstJour(new DateTime(2026, 12, 18, 6, 0, 0), false, lever, coucher) && !Horloge.EstJour(new DateTime(2026, 12, 18, 18, 0, 0), false, lever, coucher), "horloge : sans lieu, de 6 h à 18 h");
            Egal("Lever dans " + Veille.Duree(TimeSpan.FromMinutes(19)), Horloge.Lumiere(lever.AddMinutes(-19), lever, coucher), "horloge : avant l'aube, le lever");
            Egal(Veille.Duree(TimeSpan.FromMinutes(90)) + " de jour restant", Horloge.Lumiere(coucher.AddMinutes(-90), lever, coucher), "horloge : le jour restant");
            Egal("Nuit tombée à 18:30", Horloge.Lumiere(coucher.AddHours(1), lever, coucher), "horloge : après le coucher");

            // Une lecture en cours, peinte sans île, ne lève pas d'exception.
            IntPtr mem = System.Runtime.InteropServices.Marshal.AllocHGlobal(340 * 170 * 4);
            try
            {
                var p = new Pinceau(new Toile(mem, 340, 170));
                var lecture = new LectureEnCours(null);
                lecture.m = new EtatMedia { Present = true, EnLecture = true, PeutBasculer = true, PeutPrecedent = true, PeutSuivant = true, Titre = "Titre", Artiste = "Artiste" };
                string erreur = null;
                foreach (var f in lecture.Formats)
                    try { var s = new Scene(p, new RectF(0, 0, Grille.Largeur(f), Grille.Hauteur(f)), f, "lecture", k => false, (k, z, a) => { }); s.Commencer(); lecture.Peindre(s); s.Finir(); }
                    catch (Exception e) { erreur = f + " " + e.GetType().Name; }
                Verifier(erreur == null, "lecture en cours sans île : peinte sans erreur (" + (erreur ?? "aucune") + ")");
            }
            finally { System.Runtime.InteropServices.Marshal.FreeHGlobal(mem); }
        }
    }
}
