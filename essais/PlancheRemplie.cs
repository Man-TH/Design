using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Design.Interface;
using Design.Natif;
using Design.Widgets;

namespace Design.Essais
{
    // « Essais.exe /planche-remplie <image.bmp> » : peint avec des données d'exemple les widgets qui
    // dépendent de celles de l'utilisateur. Complète la planche du programme, qui montre leur état vide.
    public static partial class Lanceur
    {
        // « Essais.exe /planche-lanceur <dossier> » : accueil, recherche et dossier ouvert.
        static int PlancheLanceur(string dossier)
        {
            System.IO.Directory.CreateDirectory(dossier);
            // Fichiers inventés, avec les noms traduits que donnerait l'index.
            var maintenant = DateTime.Now;
            string profil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), traduit = @"C:\Utilisateurs\" + System.IO.Path.GetFileName(profil);
            var essai = new List<global::Design.Natif.Document>
            {
                new global::Design.Natif.Document { Nom = "Son du salon.m4a", Chemin = System.IO.Path.Combine(profil, @"Music\Enregistrements\Son du salon.m4a"), Affiche = traduit + @"\Musique\Enregistrements", Quand = maintenant.AddHours(-3) },
                new global::Design.Natif.Document { Nom = "Sonate pour piano.pdf", Chemin = System.IO.Path.Combine(profil, @"Documents\Partitions\Sonate pour piano.pdf"), Affiche = traduit + @"\Documents\Partitions", Quand = maintenant.AddDays(-2) },
            };
            using (var l = new global::Design.Lanceur.PanneauLanceur())
            {
                l.Diagnostic("", null, System.IO.Path.Combine(dossier, "lanceur_accueil.bmp"));
                l.Diagnostic("son", essai, System.IO.Path.Combine(dossier, "lanceur_recherche.bmp"));
                l.Commandes.AjouterDesign(null, null, null, null, null);
                string icone = System.IO.Path.Combine(Environment.SystemDirectory, "notepad.exe"), editeur = Langue.T("Bloc-notes", "Notepad");
                l.FenetresDEssai.Add(new global::Design.Lanceur.EntreeLanceur("1", Langue.T("Capture des besoins", "Capture notes"), editeur) { Application = editeur, Icone = icone });
                l.Diagnostic("capture", null, System.IO.Path.Combine(dossier, "lanceur_commandes.bmp"));
                l.Diagnostic(Langue.T("1250 * 1,2", "1250 * 1.2"), null, System.IO.Path.Combine(dossier, "lanceur_calcul.bmp"));
                if (!l.Diagnostic("", null, System.IO.Path.Combine(dossier, "lanceur_dossier.bmp"), "Outils"))
                    Console.WriteLine("Planche du lanceur : aucun dossier « Outils… » à ouvrir sur ce poste");
            }
            Console.WriteLine("Planche du lanceur écrite dans " + dossier);
            return 0;
        }

        static int PlancheRemplie(string chemin)
        {
            string dossier = Path.Combine(Path.GetTempPath(), "bureau_planche_remplie");
            Directory.CreateDirectory(dossier);
            var aujourdHui = DateTime.Today;
            File.WriteAllLines(Path.Combine(dossier, "notes.txt"), new[] { Langue.T("Relancer le fournisseur avant midi", "Call the supplier before noon"), Langue.T("- Arroser les plantes", "- Water the plants"), Langue.T("Rappeler le comptable", "Call the accountant back"), Langue.T("Réserver le restaurant", "Book the restaurant") });
            File.WriteAllLines(Path.Combine(dossier, "comptes.txt"), new[] { aujourdHui.AddDays(7).ToString("yyyy-MM-dd") + " Concert", aujourdHui.AddDays(14).ToString("yyyy-MM-dd") + Langue.T(" Exposition", " Exhibition"), aujourdHui.AddDays(96).ToString("yyyy-MM-dd") + Langue.T(" Lisbonne", " Lisbon") });
            File.WriteAllLines(Path.Combine(dossier, "rappels.txt"), new[] { Langue.T("[x] Envoyer le devis", "[x] Send the quote"), Langue.T("[ ] Payer la facture d'électricité", "[ ] Pay the electricity bill"), Langue.T("[ ] Réserver le garage", "[ ] Book the garage") });
            var te = new List<string> { aujourdHui.ToString("yyyy-MM-dd"), "Excel\t9200", "Google Chrome\t5400", "Teams\t4100", Langue.T("Explorateur\t1300", "File Explorer\t1300"), "Word\t900" };
            for (int h = 8; h <= Math.Min(DateTime.Now.Hour, 17); h++) te.Add("@" + h.ToString("00") + "\t" + (1200 + (h * 937) % 2300));
            File.WriteAllLines(Path.Combine(dossier, "temps_ecran.txt"), te);

            var notes = new Notes(dossier); var comptes = new CompteARebours(dossier); var rappels = new Rappels(dossier); var temps = new TempsEcran(dossier);
            var notifications = new NotificationsDuJour(null);
            string[] apps = { "Outlook", "Teams", "Outlook", "Slack", "Outlook", "Teams", "Windows Update", "Outlook" };
            for (int i = 0; i < apps.Length; i++) notifications.Recue(new NotificationRecue { Application = apps[i], Quand = aujourdHui.AddHours(7.5 + i * .9 + (i % 3 == 0 ? .05 : 0)) });
            var batteries = new Appareils();
            batteries.charges = new List<Peripherique> { new Peripherique { Nom = Langue.T("Clavier", "Keyboard"), Genre = GenreAppareil.Clavier, Pourcent = 17, Liaison = Langue.T("Récepteur", "Receiver") }, new Peripherique { Nom = Langue.T("Souris", "Mouse"), Genre = GenreAppareil.Souris, Pourcent = 55, EnCharge = true, Liaison = Langue.T("Récepteur", "Receiver") }, new Peripherique { Nom = Langue.T("Enceinte", "Speaker"), Genre = GenreAppareil.Enceinte, Liaison = "Bluetooth" }, new Peripherique { Nom = "Microphone", Genre = GenreAppareil.Micro, Liaison = Langue.T("Câble", "Cable") }, new Peripherique { Nom = Langue.T("Écran", "Display"), Genre = GenreAppareil.Ecran, Liaison = Langue.T("Écran", "Display") } };
            var calculs = new Calculatrice();
            calculs.historique.Clear();
            calculs.historique.AddRange(new[] { new KeyValuePair<string, string>(Langue.T("1250 * 1,2", "1250 * 1.2"), Langue.T("1 500", "1,500")), new KeyValuePair<string, string>(Langue.T("12 km en mi", "12 km to mi"), Langue.T("7,456454307", "7.456454307")), new KeyValuePair<string, string>(Langue.T("15 % de 240", "15% of 240"), "36") });
            var lecture = new LectureEnCours(null);
            lecture.m = new EtatMedia { Present = true, EnLecture = true, PeutBasculer = true, PeutPrecedent = true, PeutSuivant = true, Titre = Langue.T("Gymnopédie n° 1", "Gymnopédie No. 1"), Artiste = "Erik Satie", Source = "Spotify.exe", Duree = TimeSpan.FromMinutes(5.2), Position = TimeSpan.FromMinutes(2), Releve = DateTime.Now };
            var photo = new PhotoDuJour();
            photo.image = Degrade(320, 200); photo.jour = aujourdHui; photo.date = new DateTime(2025, 8, 14);
            var agenda = new Agenda();
            var debut = aujourdHui.AddHours(Math.Max(8, DateTime.Now.Hour - 1));
            agenda.rdv = new List<Outlook.RendezVous> {
                new Outlook.RendezVous { Sujet = Langue.T("Point fournisseur", "Supplier call"), Debut = debut, Fin = debut.AddMinutes(45), Lieu = Langue.T("Salle 2", "Room 2") },
                new Outlook.RendezVous { Sujet = Langue.T("Revue du budget", "Budget review"), Debut = debut.AddHours(2), Fin = debut.AddHours(3), Lieu = "Teams" },
                new Outlook.RendezVous { Sujet = Langue.T("Appel client", "Client call"), Debut = debut.AddHours(4), Fin = debut.AddHours(4.5) } };
            agenda.lu = true;

            var horloge = new Horloge(); horloge.Relire(DateTime.Now);   // lieu lu dans les réglages, en lecture seule
            var widgets = new List<Widget> { notes, comptes, rappels, temps, notifications, batteries, calculs, lecture, photo, agenda, new Progression(), horloge };
            var fichiers = new Widget[] { notes, comptes, rappels, temps };
            foreach (var w in fichiers) { w.Demarrer(); w.Relire(DateTime.Now); }

            const int LARGEUR = 1400, MARGE = 32, ECART = 26, LEGENDE = 22;
            var places = new List<KeyValuePair<Widget, KeyValuePair<Format, RectF>>>();
            float x = MARGE, y = MARGE + LEGENDE, hr = 0;
            foreach (var w in widgets)
                foreach (var f in w.Formats)
                {
                    float l = Grille.Largeur(f), h = Grille.Hauteur(f);
                    if (x + l > LARGEUR - MARGE) { x = MARGE; y += hr + ECART + LEGENDE; hr = 0; }
                    places.Add(new KeyValuePair<Widget, KeyValuePair<Format, RectF>>(w, new KeyValuePair<Format, RectF>(f, new RectF(x, y, x + l, y + h))));
                    x += l + ECART; hr = Math.Max(hr, h);
                }
            int hauteur = (int)(y + hr + MARGE);
            IntPtr m = Marshal.AllocHGlobal(LARGEUR * hauteur * 4);
            int erreurs = 0;
            try
            {
                var toile = new Toile(m, LARGEUR, hauteur);
                toile.Effacer();
                toile.Degrade(new RectF(0, 0, LARGEUR, hauteur), 0, 0, LARGEUR * .4f, hauteur, new[] { new Couleur(0x0B, 0x10, 0x2A, 1f), new Couleur(0x1D, 0x1F, 0x5C, 1f), new Couleur(0x3A, 0x13, 0x4A, 1f) }, new[] { 0f, .55f, 1f });
                var p = new Pinceau(toile);
                foreach (var e in places)
                {
                    var w = e.Key; var f = e.Value.Key; var r = e.Value.Value;
                    p.Ecrire(w.Nom + " · " + (f == Format.Petit ? "petit" : f == Format.Moyen ? "moyen" : "grand") + " · rempli", new RectF(r.G + 4, r.H - LEGENDE, r.D, r.H - 4), Theme.WidgetLegende, Theme.Texte2);
                    p.Ombre(r, Theme.WidgetRayon, Theme.WidgetOmbreDecalage, Theme.WidgetOmbreFlou, Theme.WidgetOmbre);
                    var s = new Scene(p, r, f, w.Cle, c => false, (c, z, a) => { });
                    s.Commencer();
                    try { w.Peindre(s); } catch (Exception ex) { erreurs++; Console.WriteLine("ÉCHEC : planche remplie, " + w.Cle + " " + f + " : " + ex.GetType().Name + " " + ex.Message); }
                    s.Finir();
                }
                Planche.EcrireBmp(chemin, toile, LARGEUR, hauteur);
            }
            finally { Marshal.FreeHGlobal(m); foreach (var w in fichiers) w.Arreter(); Directory.Delete(dossier, true); }
            Console.WriteLine("Planche remplie : " + places.Count + " vues, " + erreurs + " erreur(s)");
            return erreurs == 0 ? 0 : 1;
        }

        // Ciel de fin de journée en dégradé, pour la photo du jour.
        static ImagePixels Degrade(int l, int h)
        {
            var px = new byte[l * h * 4];
            for (int j = 0; j < h; j++)
                for (int i = 0; i < l; i++)
                {
                    float t = j / (float)h, sol = j > h * .7f + 10 * (float)Math.Sin(i * .05) ? 1 : 0;
                    int k = (j * l + i) * 4;
                    px[k + 2] = (byte)(sol > 0 ? 30 : 250 - 120 * t); px[k + 1] = (byte)(sol > 0 ? 40 : 140 - 60 * t); px[k] = (byte)(sol > 0 ? 60 : 90 + 100 * t); px[k + 3] = 255;
                }
            return new ImagePixels(l, h, px);
        }
    }
}
