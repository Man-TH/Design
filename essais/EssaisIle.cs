using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Design.Capsule;
using Design.Interface;
using Design.Natif;

namespace Design.Essais
{
    // Île : activité montrée, formes et durées, couleurs, presse-papiers, tailles de disque, micro et
    // notifications réels.
    public static partial class Lanceur
    {
        static Activite A(Genre g, DateTime debut) { return new Activite { Genre = g, Cle = g.ToString(), Debut = debut }; }

        static Activite Alerte(Genre g, DateTime debut, bool etendue)
        {
            return new Activite { Genre = g, Cle = g.ToString(), Debut = debut, Fin = debut + Activites.Duree(g), Etendue = etendue };
        }

        static void Ile2(DateTime t0)
        {
            PreseanceIle(t0);
            VueDOuvertureIle();
            RecentsIle(t0);
            AppareilsIle(t0);
            CouperMicroReel();
            AlertesIle(t0);
            FormesIle();
            TeinteIle();
            AnneauIle();
            TextesIle();
            MicroReel();
            NotificationReelle();
            MachineIle(t0);
        }

        // Annonces de la machine : fichiers provisoires ignorés, nom de la disposition du clavier, couleur et
        // priorité de chaque genre.
        static void MachineIle(DateTime t0)
        {
            foreach (var n in new[] { "Unconfirmed 812.crdownload", "rapport.pdf.part", "film.mkv.partial", "~$devis.docx", ".~lock.ods#", "x.tmp", "iso.download", "data.aria2" })
                Verifier(SourcesIle.Provisoire(n), "téléchargement provisoire jamais annoncé : " + n);
            foreach (var n in new[] { "rapport.pdf", "photo.JPG", "setup.exe", "Archive 2026.zip", "partition.txt" })
                Verifier(!SourcesIle.Provisoire(n), "téléchargement fini annoncé : " + n);
            Egal("Français (France)", SourcesIle.NomDisposition(new IntPtr(0x0409040C)), "langue française sur disposition américaine : la langue");
            Egal("English (United States)", SourcesIle.NomDisposition(new IntPtr(0x040C0409)), "langue anglaise sur disposition française : la langue");
            Verifier(Ile.TeinteDe(new Activite { Genre = Genre.Telechargement, Erreur = true }).Equals(Theme.Rouge), "une erreur est rouge, quel que soit le genre");
            Verifier(Ile.TeinteDe(new Activite { Genre = Genre.Micro, Barre = true }).Equals(Theme.Rouge) && Ile.TeinteDe(new Activite { Genre = Genre.Micro }).Equals(Theme.Orange), "micro coupé rouge, rétabli orange");
            var genres = (Genre[])Enum.GetValues(typeof(Genre));
            foreach (var g in genres) Verifier(SourcesIle.Nom(g) != "copie" || g == Genre.Copie, "genre nommé au journal : " + g);
            var install = A(Genre.Installation, t0); var attente = A(Genre.Attention, t0.AddSeconds(5)); var sys = A(Genre.Systeme, t0.AddSeconds(9));
            var tri = Activites.Trier(new[] { sys, attente, install });
            Verifier(tri[0] == install && Activites.Rang(sys) == Activites.Rang(attente), "une installation passe avant le système, le système au rang de l'attention");
        }

        static void PreseanceIle(DateTime t0)
        {
            var progression = A(Genre.Progression, t0); var attention = A(Genre.Attention, t0.AddSeconds(5));
            var pause = A(Genre.Lecture, t0.AddSeconds(9)); pause.Pause = true;
            var installation = A(Genre.Installation, t0.AddSeconds(1)); var lecture = A(Genre.Lecture, t0);
            var p = Activites.Presenter(new[] { pause, attention, progression }, null, t0.AddSeconds(10), false, false);
            Verifier(p.Etat == EtatCapsule.Compacte && p.Principale == progression, "préséance : la progression avant la demande d'attention et la pause");
            Verifier(p.Secondaires.Count == 2 && p.Secondaires[0] == attention && p.Secondaires[1] == pause, "les deux suivantes en bulles, dans l'ordre de préséance");
            p = Activites.Presenter(new[] { pause, attention, installation, lecture, progression }, null, t0, false, false);
            Verifier(p.Principale == lecture && p.Secondaires.Count == Activites.SECONDAIRES_MAX && p.Secondaires[0] == installation && p.Secondaires[1] == progression,
                     "cinq activités : la lecture, puis deux bulles au plus (installation récente, progression)");
            p = Activites.Presenter(new[] { pause }, null, t0, false, false);
            Verifier(p.Etat == EtatCapsule.Lecture && p.Principale == pause, "lecture en pause, seule : montrée en lecture (barres immobiles)");
            var recente = A(Genre.Progression, t0.AddSeconds(30));
            p = Activites.Presenter(new[] { progression, recente }, null, t0.AddSeconds(31), false, false);
            Verifier(p.Principale == recente, "à rang égal, la plus récente d'abord");
            Verifier(Activites.PauseVisible(t0, t0.AddMinutes(2)) && !Activites.PauseVisible(t0, t0.AddMinutes(3)), "une pause reste montrée trois minutes, pas plus");
        }

        static void AlertesIle(DateTime t0)
        {
            var lecture = A(Genre.Lecture, t0);
            var disque = Alerte(Genre.Disque, t0, true);
            var p = Activites.Presenter(new[] { lecture }, disque, t0.AddSeconds(1), false, false);
            Verifier(p.Etat == EtatCapsule.Alerte && p.Principale == disque, "une alerte étendue passe devant la lecture");
            var volume = Alerte(Genre.Volume, t0, false);
            p = Activites.Presenter(new[] { lecture }, volume, t0.AddSeconds(1), false, false);
            Verifier(p.Etat == EtatCapsule.Compacte && p.Principale == volume, "une alerte discrète (volume) se montre en compacte");
            p = Activites.Presenter(new[] { lecture }, volume, t0.AddSeconds(2), false, false);
            Verifier(p.Etat == EtatCapsule.Lecture && p.Alerte == null, "alerte échue : retour à la lecture");
            Verifier(Activites.Presenter(new[] { lecture }, disque, t0, false, true).Etat == EtatCapsule.Ouverte, "ouverte par l'utilisateur : l'alerte ne la referme pas");
            Egal(disque.Fin, Activites.ProchainChangement(new[] { lecture }, disque, t0), "prochain changement : fin de l'alerte");
            var pause = A(Genre.Lecture, t0); pause.Pause = true;
            Egal(t0 + Activites.PauseGardee, Activites.ProchainChangement(new[] { pause }, null, t0.AddSeconds(5)), "prochain changement : fin de la pause montrée");
            Egal(DateTime.MaxValue, Activites.ProchainChangement(new[] { lecture }, null, t0), "rien ne change de lui-même : aucune minuterie");
            var breve = A(Genre.Progression, t0); breve.Des = t0 + Activites.ProgressionInstallee;
            Egal(EtatCapsule.Vide, Activites.Presenter(new[] { breve }, null, t0.AddMilliseconds(500), false, false).Etat, "progression d'une demi-seconde : jamais montrée");
            Egal(EtatCapsule.Compacte, Activites.Presenter(new[] { breve }, null, breve.Des, false, false).Etat, "progression installée : montrée");
            Egal(breve.Des, Activites.ProchainChangement(new[] { breve }, null, t0), "prochain changement : la progression s'installe");
            Verifier(Activites.Duree(Genre.Volume) < Activites.Duree(Genre.Disque) && Activites.Duree(Genre.Capture).TotalSeconds <= 5, "durées : volume bref, disque et capture le temps de lire");
            Verifier(disque.EstAlerte && !lecture.EstAlerte, "alerte ou durable selon sa fin");
        }

        // Sans onglets : l'île s'ouvre sur la lecture s'il y en a une, sinon sur les activités.
        static void VueDOuvertureIle()
        {
            Egal(Ile.Onglet.Activites, Ile.VueDOuverture(false, false), "île vide : ouverte sur les activités (récentes)");
            Egal(Ile.Onglet.Musique, Ile.VueDOuverture(true, true), "lecture montrée : ouverte sur la lecture");
            Egal(Ile.Onglet.Musique, Ile.VueDOuverture(false, true), "session en pause : ouverte sur la lecture");
            Egal(Ile.Onglet.Musique, Ile.VueDOuverture(true, false), "lecture montrée sans session lue : sur la lecture");
        }

        // Activités récentes : pas de copie, pas de doublon, RECENTS_MAX au plus, la plus récente d'abord.
        static void RecentsIle(DateTime t0)
        {
            Action rien = delegate { };
            var capture = Alerte(Genre.Capture, t0, true); capture.Ouvrir = rien; capture.Titre = "Capture d’écran";
            var notification = Alerte(Genre.Notification, t0, true); notification.Titre = "Message";
            var echec = Alerte(Genre.Systeme, t0, true); echec.Titre = "Arrêt refusé";
            var copie = Alerte(Genre.Copie, t0, false); copie.Ouvrir = rien;
            var volume = Alerte(Genre.Volume, t0, false);
            var retire = Alerte(Genre.Disque, t0, false);
            Verifier(Activites.Memorable(capture) && Activites.Memorable(notification) && Activites.Memorable(echec), "gardées : capture, notification, avertissement");
            Verifier(!Activites.Memorable(copie) && !Activites.Memorable(volume) && !Activites.Memorable(retire) && !Activites.Memorable(null), "jamais gardés : copie (privée, même ouvrable), volume, disque retiré sans action");
            var l = new List<Activite>();
            Activites.Retenir(l, capture); Activites.Retenir(l, copie); Activites.Retenir(l, notification);
            Verifier(l.Count == 2 && l[0] == notification && l[1] == capture, "récents : la plus récente d'abord, la copie écartée");
            var encore = Alerte(Genre.Capture, t0.AddMinutes(1), true); encore.Ouvrir = rien; encore.Titre = "Capture d’écran";
            Activites.Retenir(l, encore);
            Verifier(l.Count == 2 && l[0] == encore && !l.Contains(capture), "même annonce répétée : remplace la précédente, en tête");
            for (int i = 0; i < Activites.RECENTS_MAX + 5; i++) { var n = Alerte(Genre.Notification, t0, true); n.Titre = "N" + i; Activites.Retenir(l, n); }
            Verifier(l.Count == Activites.RECENTS_MAX && l[0].Titre == "N" + (Activites.RECENTS_MAX + 4), "récents bornés, les plus anciennes sortent");
            var progression = A(Genre.Progression, t0);
            var liste = Activites.Lister(new[] { progression }, new[] { echec, notification });
            Verifier(liste.Count == 3 && liste[0] == progression && liste[1] == echec && liste[2] == notification, "liste : en cours d'abord, puis les récentes dans leur ordre");
            Verifier(Activites.Defilement(5, 4, 3) == 1 && Activites.Defilement(-2, 9, 3) == 0 && Activites.Defilement(2, 2, 3) == 0 && Activites.Defilement(3, 9, 3) == 3, "défilement borné : la fin de la liste reste au bas");
            var midi = new DateTime(2026, 12, 19, 12, 0, 0);
            Egal("maintenant", Activites.Age(midi.AddSeconds(-59), midi), "âge : moins d'une minute");
            Egal("12 min", Activites.Age(midi.AddMinutes(-12), midi), "âge : minutes");
            Egal("09:05", Activites.Age(new DateTime(2026, 12, 19, 9, 5, 0), midi), "âge : l'heure le jour même");
            Egal("hier", Activites.Age(new DateTime(2026, 12, 18, 23, 0, 0), midi), "âge : hier");
            Egal("16/12", Activites.Age(new DateTime(2026, 12, 16, 8, 0, 0), midi), "âge : la date au-delà");
        }

        static Peripherique App(string nom, GenreAppareil g, int pc, bool charge) { return new Peripherique { Nom = nom, Genre = g, Pourcent = pc, EnCharge = charge, Liaison = "Bluetooth" }; }

        // Appareils : premier relevé muet sauf batterie faible, connexions annoncées une fois, seuils de
        // batterie franchis une fois, la plus basse en dernier. Une souris qui s'endort ne dit rien.
        static void AppareilsIle(DateTime t0)
        {
            var annonces = new Dictionary<string, DateTime>();
            var souris = App("MX Master", GenreAppareil.Souris, 55, false);
            var clavier = App("MX Keys", GenreAppareil.Clavier, 18, false);
            var ecran = App("PL2470H", GenreAppareil.Ecran, -1, false);
            var l = SourcesIle.AnnoncesAppareils(null, new List<Peripherique> { souris, clavier, ecran }, annonces, t0);
            Verifier(l.Count == 1 && l[0].Titre == "MX Keys" && l[0].Detail.StartsWith("Batterie faible") && l[0].Etendue, "premier relevé : seule la batterie déjà faible est dite (" + l.Count + ")");
            Verifier(!l[0].Erreur && l[0].Genre == Genre.Appareil && l[0].Ouvrir != null && Activites.Memorable(l[0]), "batterie sous 20 % : bannière, ouvrable, gardée dans les récentes");
            var avant = new List<Peripherique> { souris, clavier, ecran };
            var jbl = App("JBL Flip", GenreAppareil.Enceinte, 80, false);
            l = SourcesIle.AnnoncesAppareils(avant, new List<Peripherique> { souris, clavier, ecran, jbl }, annonces, t0);
            Verifier(l.Count == 1 && l[0].Titre == "JBL Flip" && l[0].Detail.StartsWith("Connectée · 80") && !l[0].Etendue, "enceinte connectée : annoncée en compacte, avec sa charge (" + (l.Count > 0 ? l[0].Detail : "") + ")");
            l = SourcesIle.AnnoncesAppareils(new List<Peripherique> { souris, clavier, ecran, jbl }, new List<Peripherique> { souris, clavier, ecran }, annonces, t0.AddMinutes(1));
            Verifier(l.Count == 1 && l[0].Detail.StartsWith("Déconnectée"), "enceinte retirée : dite");
            l = SourcesIle.AnnoncesAppareils(new List<Peripherique> { souris, clavier, ecran }, new List<Peripherique> { souris, clavier, ecran, jbl }, annonces, t0.AddMinutes(2));
            Verifier(l.Count == 0, "reconnectée deux minutes après : rien (répit de 30 min)");
            l = SourcesIle.AnnoncesAppareils(new List<Peripherique> { souris, clavier, ecran }, new List<Peripherique> { souris, clavier, ecran, jbl }, annonces, t0.AddMinutes(31));
            Verifier(l.Count == 1, "reconnectée après le répit : dite");
            l = SourcesIle.AnnoncesAppareils(new List<Peripherique> { souris, clavier, ecran }, new List<Peripherique> { clavier }, annonces, t0.AddMinutes(40));
            Verifier(l.Count == 0, "souris disparue (endormie) et écran retiré : rien dit par les appareils");
            var ecran2 = App("Écran 2", GenreAppareil.Ecran, -1, false);
            Verifier(SourcesIle.AnnoncesAppareils(new List<Peripherique> { clavier }, new List<Peripherique> { clavier, ecran2 }, annonces, t0.AddMinutes(41)).Count == 0, "écran branché : laissé à l'annonce de l'écran");
            var s9 = App("MX Master", GenreAppareil.Souris, 9, false); var c4 = App("MX Keys", GenreAppareil.Clavier, 4, false);
            l = SourcesIle.AnnoncesAppareils(new List<Peripherique> { souris, App("MX Keys", GenreAppareil.Clavier, 12, false) }, new List<Peripherique> { c4, s9 }, annonces, t0.AddMinutes(42));
            Verifier(l.Count == 2 && l[1].Titre == "MX Keys" && l[1].Detail.StartsWith("Batterie faible · Presque vide") && l[1].Erreur && l[0].Titre == "MX Master" && l[0].Erreur,
                     "deux batteries franchissent un seuil : une annonce chacune, la plus basse en dernier, rouge sous 10 %");
            l = SourcesIle.AnnoncesAppareils(new List<Peripherique> { s9 }, new List<Peripherique> { App("MX Master", GenreAppareil.Souris, 8, false) }, annonces, t0.AddMinutes(43));
            Verifier(l.Count == 0, "seuil déjà franchi : rien de plus à 8 %");
            l = SourcesIle.AnnoncesAppareils(new List<Peripherique> { s9 }, new List<Peripherique> { App("MX Master", GenreAppareil.Souris, 9, true) }, annonces, t0.AddMinutes(44));
            Verifier(l.Count == 1 && l[0].Detail.StartsWith("En charge"), "câble branché : en charge");
            l = SourcesIle.AnnoncesAppareils(new List<Peripherique> { App("MX Master", GenreAppareil.Souris, 97, true) }, new List<Peripherique> { App("MX Master", GenreAppareil.Souris, 100, true) }, annonces, t0.AddMinutes(45));
            Verifier(l.Count == 1 && l[0].Detail.StartsWith("Charge terminée") && l[0].Etendue, "charge terminée : bannière");
            l = SourcesIle.AnnoncesAppareils(new List<Peripherique> { App("MX Master", GenreAppareil.Souris, 97, false) }, new List<Peripherique> { App("MX Master", GenreAppareil.Souris, 100, false) }, annonces, t0.AddMinutes(45));
            Verifier(l.Count == 0, "100 % sans être en charge (jauge recalée) : pas de « charge terminée »");
            Verifier(SourcesIle.AnnoncesAppareils(new List<Peripherique> { s9 }, new List<Peripherique> { App("MX Master", GenreAppareil.Souris, 4, true) }, annonces, t0.AddMinutes(46)).TrueForAll(a => !a.Detail.StartsWith("Batterie faible")),
                     "en charge : jamais « batterie faible »");

            // Avis des récepteurs Logitech.
            Verifier(EcouteLogitech.Avis(new byte[] { 0x10, 2, 0x41, 0x04, 0x01, 0x48, 0xC5 }, 7), "récepteur : appareil connecté (0x41, lien établi) : relire");
            Verifier(!EcouteLogitech.Avis(new byte[] { 0x10, 2, 0x41, 0x04, 0x41, 0x48, 0xC5 }, 7), "récepteur : lien perdu (appareil endormi) : rien");
            var evenement = new byte[20]; evenement[0] = 0x11; evenement[1] = 1; evenement[2] = 0x08; evenement[3] = 0x00; evenement[4] = 54;
            Verifier(EcouteLogitech.Avis(evenement, 20), "appareil : charge annoncée d'elle-même (numéro de logiciel 0) : relire");
            evenement[3] = 0x1A;
            Verifier(!EcouteLogitech.Avis(evenement, 20), "réponse à nos questions ou à un autre logiciel : rien");
            var erreur = new byte[20]; erreur[0] = 0x11; erreur[1] = 1; erreur[2] = 0xFF;
            Verifier(!EcouteLogitech.Avis(erreur, 20) && !EcouteLogitech.Avis(new byte[] { 0x10, 0xFF, 0x8F, 0x81, 0, 2, 0 }, 7) && !EcouteLogitech.Avis(null, 0), "erreurs et rapports courts : rien");

            // Micro en usage : listé, pas montré en compacte.
            var micro = new Activite { Genre = Genre.Micro, Cle = "micro:usage", Debut = t0, Discrete = true };
            var p = Activites.Presenter(new[] { micro }, null, t0, false, false);
            Verifier(p.Etat == EtatCapsule.Vide && p.Principale == null, "micro en usage seul : l'île reste vide (le point orange suffit)");
            var prog = A(Genre.Progression, t0);
            p = Activites.Presenter(new[] { micro, prog }, null, t0, false, false);
            Verifier(p.Principale == prog && p.Secondaires.Count == 0, "micro en usage : jamais en bulle");
            Verifier(Activites.Lister(new[] { micro }, new Activite[0]).Contains(micro), "micro en usage : listé dans l'île ouverte");
        }

        // Coupe vraiment le micro par défaut, relit son état par un autre objet, puis le rétablit.
        static void CouperMicroReel()
        {
            var son = new Son(delegate { }, true);
            var temoin = new Son(delegate { }, true);
            son.Demarrer(); temoin.Demarrer();
            try
            {
                if (!son.Disponible) { Console.WriteLine("Non vérifié : coupure du micro (aucun micro par défaut)"); return; }
                bool avant = son.Muet;
                try
                {
                    Verifier(son.Couper(!avant), "micro : Windows accepte la coupure demandée");
                    temoin.Relire();
                    Verifier(temoin.Muet == !avant, "micro : coupure relue par une autre voie");
                }
                finally { son.Couper(avant); temoin.Relire(); }
                Verifier(temoin.Muet == avant, "micro rendu à son état d'avant l'essai");
            }
            finally { son.Dispose(); temoin.Dispose(); }
        }

        static void FormesIle()
        {
            var al = FormesCapsule.Forme(EtatCapsule.Alerte);
            Verifier(al.L == Theme.CapsuleAlerteL && al.H == Theme.CapsuleAlerteH && al.Rayon == al.H / 2 && al.Haut == Theme.CapsuleRentreeHaut, "bannière d'alerte : pilule dépliée depuis la barre");
            Verifier(Math.Abs(al.H / al.L - 84f / 408f) < .04f, "bannière : proportions prévues (84 × 408) (" + al.H / al.L + ")");
            var c = FormesCapsule.Forme(EtatCapsule.Compacte);
            Verifier(c.L == Theme.CapsuleSousL && c.H == Theme.CapsuleRentreeH, "compacte : forme de la lecture, à la hauteur de la barre");
            Egal((float)Theme.CapsuleOuverteH, FormesCapsule.Forme(EtatCapsule.Ouverte, 1).H, "ouverte, une activité : hauteur de la maquette");
            Verifier(FormesCapsule.Forme(EtatCapsule.Ouverte, 2).H > Theme.CapsuleOuverteH && FormesCapsule.Forme(EtatCapsule.Ouverte, 9).H == Theme.CapsuleOuverteHMax, "ouverte : grandit avec la liste, bornée");
            float vl, vh;
            FormesCapsule.TailleVignette(1920, 1080, out vl, out vh);
            Verifier(Math.Abs(vl / vh - 1920f / 1080f) < .01f && vl <= Theme.CapsuleAlerteIcone * 1.5f + .01f && vh < Theme.CapsuleAlerteIcone,
                     "vignette d'une capture 16:9 : proportions gardées, largeur bornée (" + vl + " × " + vh + ")");
            FormesCapsule.TailleVignette(400, 300, out vl, out vh);
            Verifier(vh == Theme.CapsuleAlerteIcone && Math.Abs(vl / vh - 4f / 3f) < .01f, "vignette 4:3 : hauteur de l'icône (" + vl + " × " + vh + ")");
            FormesCapsule.TailleVignette(1080, 1920, out vl, out vh);
            Verifier(vh == Theme.CapsuleAlerteIcone && Math.Abs(vl / vh - 1080f / 1920f) < .01f, "vignette en hauteur : proportions gardées (" + vl + " × " + vh + ")");
        }

        static void TeinteIle()
        {
            var rouge = new byte[16 * 16 * 4];
            for (int i = 0; i < rouge.Length; i += 4) { rouge[i] = 20; rouge[i + 1] = 30; rouge[i + 2] = 200; rouge[i + 3] = 255; }
            var t = FormesCapsule.Teinte(new ImagePixels(16, 16, rouge)).Value;
            Verifier(t.R > t.G + .2f && t.R > t.B + .2f, "teinte d'une pochette rouge : rouge (" + t.R + ", " + t.G + ", " + t.B + ")");
            Verifier(FormesCapsule.Contraste(t, Theme.CapsuleMilieu) >= 3, "teinte rouge lisible sur l'île : contraste d'au moins 3:1 (" + FormesCapsule.Contraste(t, Theme.CapsuleMilieu) + ")");
            var bleu = new byte[16 * 16 * 4];
            for (int i = 0; i < bleu.Length; i += 4) { bleu[i] = 200; bleu[i + 1] = 10; bleu[i + 2] = 10; bleu[i + 3] = 255; }
            var tb = FormesCapsule.Teinte(new ImagePixels(16, 16, bleu)).Value;
            Verifier(tb.B > tb.R + .1f && FormesCapsule.Contraste(tb, Theme.CapsuleMilieu) >= 3, "teinte d'une pochette bleu foncé : bleue et lisible (" + FormesCapsule.Contraste(tb, Theme.CapsuleMilieu) + ")");
            Verifier(Math.Abs(FormesCapsule.Contraste(new Couleur(255, 255, 255, 1), new Couleur(0, 0, 0, 1)) - 21) < .01f, "contraste blanc sur noir : 21:1 (norme)");
            var gris = new byte[16 * 16 * 4];
            for (int i = 0; i < gris.Length; i += 4) { gris[i] = gris[i + 1] = gris[i + 2] = 120; gris[i + 3] = 255; }
            Verifier(!FormesCapsule.Teinte(new ImagePixels(16, 16, gris)).HasValue, "pochette grise : aucune teinte (l'égaliseur prend l'accent)");
            Verifier(!FormesCapsule.Teinte(null).HasValue, "sans pochette : aucune teinte (l'égaliseur prend l'accent)");
        }

        static unsafe void AnneauIle()
        {
            int l = 40, h = 40;
            var px = new byte[l * h * 4];
            fixed (byte* b = px)
            {
                var toile = new Toile((IntPtr)b, l, h);
                toile.Anneau(20, 20, 10, 3, .25f, new Couleur(255, 255, 255, 1));
                Verifier(toile.Lire(20, 10, 3) > 200, "anneau au quart : opaque en haut");
                Verifier(toile.Lire(29, 20, 3) > 200, "anneau au quart : opaque à droite");
                Verifier(toile.Lire(20, 29, 3) == 0 && toile.Lire(10, 20, 3) == 0, "anneau au quart : rien en bas ni à gauche");
                Verifier(toile.Lire(20, 20, 3) == 0, "anneau : centre vide");
            }
            px = new byte[l * h * 4];
            fixed (byte* b = px)
            {
                var toile = new Toile((IntPtr)b, l, h);
                toile.Anneau(20, 20, 10, 3, 1, new Couleur(255, 255, 255, 1));
                Verifier(toile.Lire(20, 29, 3) > 200 && toile.Lire(10, 20, 3) > 200, "anneau plein : tout le tour");

            }
        }

        static void TextesIle()
        {
            Egal("37\u202F%", Activites.Pourcent(.375f), "pourcentage arrondi vers le bas, espace fine insécable");
            Egal("99\u202F%", Activites.Pourcent(.999f), "jamais 100 % avant la fin");
            Egal("100\u202F%", Activites.Pourcent(1), "fin : 100 %");
            Egal("", Activites.Pourcent(-1), "progression indéterminée : rien");
            Egal("Bonjour le monde", PressePapiers.Resumer("\r\n  Bonjour   le\tmonde \r\nsuite"), "aperçu : première ligne non vide, espaces resserrés");
            Verifier(PressePapiers.Resumer(new string('a', 200)).Length == PressePapiers.APERCU_MAX && PressePapiers.Resumer(new string('a', 200)).EndsWith("…"), "aperçu coupé avec « … »");
            Verifier(PressePapiers.Resumer(" \r\n\t") == null && PressePapiers.Resumer(null) == null, "aperçu d'un texte vide : rien");
            Egal("58 Go", SourcesIle.Taille(58000000000L), "taille d'un disque en gigaoctets");
            Egal("1,8 To", SourcesIle.Taille(1800000000000L), "taille au-delà de 1000 Go : téraoctets, virgule française");
            Egal("7,5 Go", SourcesIle.Taille(7500000000L), "petite clé : une décimale");
            Egal("1,8 Ko", SourcesIle.Taille(1800), "petit fichier : kilooctets, jamais « 0,0 Go »");
            Egal("512 octets", SourcesIle.Taille(512), "moins de 1000 octets : en octets");
            Egal("25 Mo", SourcesIle.Taille(25300000), "fichier moyen : mégaoctets sans décimale");
            Egal("1,0 Mo", SourcesIle.Taille(999600), "arrondi à 1000 Ko : l'unité monte");
        }

        // Micro et notifications réels. L'essai ouvre le micro avec waveIn, et le programme doit nommer
        // l'application puis la voir partir ; sans micro, l'essai le dit et ne juge pas. Une vraie
        // notification, envoyée au nom de PowerShell puis retirée, doit être lue en moins de 3 s. Un mutex
        // écarte les essais lancés en parallèle, dont les notifications fausseraient l'état de repos.
        static void NotificationReelle()
        {
            using (var verrou = new System.Threading.Mutex(false, "Design.Essais.Notification"))
            {
                bool pris;
                try { pris = verrou.WaitOne(60000); } catch (System.Threading.AbandonedMutexException) { pris = true; }
                if (!pris) { Verifier(false, "notification réelle : verrou des essais parallèles non obtenu en 60 s"); return; }
                try { NotificationReelleSeule(); } finally { verrou.ReleaseMutex(); }
            }
        }

        static void NotificationReelleSeule()
        {
            const string appPS = @"{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\WindowsPowerShell\v1.0\powershell.exe";
            if (!Design.Natif.Notifications.Permises(appPS)) { Console.WriteLine("Non vérifié : notification réelle (notifications de Windows PowerShell coupées dans Windows)"); return; }
            var signal = new System.Threading.ManualResetEvent(false);
            var n = new Design.Natif.Notifications(delegate { signal.Set(); });
            n.Demarrer();
            if (!n.Autorisees) { Console.WriteLine("Non vérifié : notification réelle (lecture des notifications refusée par Windows)"); n.Dispose(); return; }
            string jeton = "Essai " + Guid.NewGuid().ToString("N").Substring(0, 8);
            try
            {
                bool reveil = signal.WaitOne(1500);
                Verifier(!reveil, "notifications : rien d'annoncé au repos (1,5 s)" + (reveil ? " ; lu : " + string.Join(", ", n.Prendre().ConvertAll(r => r.Application)) : ""));
                signal.Reset();
                var x = new Windows.Data.Xml.Dom.XmlDocument();
                x.LoadXml("<toast><visual><binding template='ToastGeneric'><text>" + jeton + "</text><text>Notification d'essai</text></binding></visual></toast>");
                var t = new Windows.UI.Notifications.ToastNotification(x) { Tag = "DesignEssai", Group = "DesignEssai" };
                var montre = System.Diagnostics.Stopwatch.StartNew();
                Windows.UI.Notifications.ToastNotificationManager.CreateToastNotifier(appPS).Show(t);
                bool vu = signal.WaitOne(3000);
                Verifier(vu, "notification réelle : lecture réveillée par Windows (" + montre.ElapsedMilliseconds + " ms)");
                var recues = n.Prendre();
                Verifier(recues.Exists(r => r.Titre == jeton), "notification réelle : lue avec son titre (" + recues.Count + " reçue(s))");
            }
            finally
            {
                try { Windows.UI.Notifications.ToastNotificationManager.History.Remove("DesignEssai", "DesignEssai", appPS); } catch (Exception) { }
                n.Dispose();
            }
        }

        static void MicroReel()
        {
            var signal = new System.Threading.AutoResetEvent(false);
            var c = new Confidentialite(delegate { signal.Set(); });
            c.Demarrer();
            c.Relire();
            var f = new FormatOnde { Tag = 1, Canaux = 1, Frequence = 16000, OctetsSeconde = 32000, Alignement = 2, Bits = 16 };
            IntPtr h;
            int r = waveInOpen(out h, -1, ref f, IntPtr.Zero, IntPtr.Zero, 0);
            if (r != 0) { Console.WriteLine("Non vérifié : micro réel (aucun micro ouvert, code " + r + ")"); c.Dispose(); return; }
            IntPtr tampon = Marshal.AllocHGlobal(32000), entete = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(EnteteOnde)));
            try
            {
                var e = new EnteteOnde { Donnees = tampon, Longueur = 32000 };
                Marshal.StructureToPtr(e, entete, false);
                int t = Marshal.SizeOf(typeof(EnteteOnde));
                waveInPrepareHeader(h, entete, t); waveInAddBuffer(h, entete, t); waveInStart(h);
                bool vu = false;
                for (int i = 0; i < 20 && !vu; i++) { signal.WaitOne(100); c.Relire(); vu = c.Micro.Count > 0; }
                string nom = string.Join(", ", c.Micro);
                Verifier(vu, "micro ouvert par l'essai : le programme voit qu'une application écoute (" + nom + ")");
                Verifier(nom.IndexOf("Essais", StringComparison.OrdinalIgnoreCase) >= 0, "micro : l'application qui écoute est nommée (" + nom + ")");
                waveInReset(h); waveInUnprepareHeader(h, entete, t); waveInClose(h); h = IntPtr.Zero;
                bool libre = false;
                for (int i = 0; i < 30 && !libre; i++) { signal.WaitOne(100); c.Relire(); libre = !c.Micro.Exists(n => n.IndexOf("Essais", StringComparison.OrdinalIgnoreCase) >= 0); }
                Verifier(libre, "micro refermé : le programme le voit libre");
            }
            finally
            {
                if (h != IntPtr.Zero) { waveInReset(h); waveInClose(h); }
                Marshal.FreeHGlobal(tampon); Marshal.FreeHGlobal(entete);
                c.Dispose();
            }
        }

        // « /micro <secondes> » : garde le micro ouvert sans rien enregistrer, avec deux tampons d'une
        // demi-seconde.
        static int MicroOuvert(int secondes)
        {
            var f = new FormatOnde { Tag = 1, Canaux = 1, Frequence = 16000, OctetsSeconde = 32000, Alignement = 2, Bits = 16 };
            IntPtr h;
            int r = waveInOpen(out h, -1, ref f, IntPtr.Zero, IntPtr.Zero, 0);
            if (r != 0) { Console.WriteLine("Micro d'essai : aucun micro ouvert (code " + r + ")"); return 1; }
            int t = Marshal.SizeOf(typeof(EnteteOnde)), drapeaux = (int)Marshal.OffsetOf(typeof(EnteteOnde), "Drapeaux");
            var tampons = new IntPtr[2]; var entetes = new IntPtr[2];
            try
            {
                for (int i = 0; i < 2; i++)
                {
                    tampons[i] = Marshal.AllocHGlobal(16000); entetes[i] = Marshal.AllocHGlobal(t);
                    Marshal.StructureToPtr(new EnteteOnde { Donnees = tampons[i], Longueur = 16000 }, entetes[i], false);
                    waveInPrepareHeader(h, entetes[i], t); waveInAddBuffer(h, entetes[i], t);
                }
                waveInStart(h);
                Console.WriteLine("Micro d'essai : ouvert, " + secondes + " s");
                var fin = DateTime.UtcNow.AddSeconds(secondes);
                while (DateTime.UtcNow < fin)
                {
                    System.Threading.Thread.Sleep(100);
                    for (int i = 0; i < 2; i++)
                        if ((Marshal.ReadInt32(entetes[i], drapeaux) & 1) != 0) { waveInUnprepareHeader(h, entetes[i], t); Marshal.StructureToPtr(new EnteteOnde { Donnees = tampons[i], Longueur = 16000 }, entetes[i], false); waveInPrepareHeader(h, entetes[i], t); waveInAddBuffer(h, entetes[i], t); }
                }
                return 0;
            }
            finally
            {
                waveInReset(h);
                for (int i = 0; i < 2; i++) if (entetes[i] != IntPtr.Zero) waveInUnprepareHeader(h, entetes[i], t);
                waveInClose(h);
                for (int i = 0; i < 2; i++) { if (tampons[i] != IntPtr.Zero) Marshal.FreeHGlobal(tampons[i]); if (entetes[i] != IntPtr.Zero) Marshal.FreeHGlobal(entetes[i]); }
            }
        }

        [StructLayout(LayoutKind.Sequential)] struct FormatOnde { public ushort Tag, Canaux; public int Frequence, OctetsSeconde; public ushort Alignement, Bits, Supplement; }
        [StructLayout(LayoutKind.Sequential)] struct EnteteOnde { public IntPtr Donnees; public int Longueur, Enregistre; public IntPtr Utilisateur; public int Drapeaux, Boucles; public IntPtr Suivant, Reserve; }
        [DllImport("winmm.dll")] static extern int waveInOpen(out IntPtr h, int peripherique, ref FormatOnde f, IntPtr rappel, IntPtr instance, int drapeaux);
        [DllImport("winmm.dll")] static extern int waveInPrepareHeader(IntPtr h, IntPtr e, int taille);
        [DllImport("winmm.dll")] static extern int waveInUnprepareHeader(IntPtr h, IntPtr e, int taille);
        [DllImport("winmm.dll")] static extern int waveInAddBuffer(IntPtr h, IntPtr e, int taille);
        [DllImport("winmm.dll")] static extern int waveInStart(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveInReset(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveInClose(IntPtr h);
    }
}
