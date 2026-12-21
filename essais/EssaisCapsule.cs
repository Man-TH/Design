using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Design.Capsule;
using Design.Interface;
using Design.Natif;

namespace Design.Essais
{
    // Île : état choisi, formes, temps, ressort, dessin et sessions de lecture réelles.
    public static partial class Lanceur
    {
        static void Capsule()
        {
            EtatsCapsule();
            TempsCapsule();
            RessortCapsule();
            DessinCapsule();
            MediaReel();
        }

        static void EtatsCapsule()
        {
            var t0 = new DateTime(2026, 12, 16, 21, 0, 0);
            var lecture = A(Genre.Lecture, t0); var progression = A(Genre.Progression, t0);
            var tout = new[] { lecture, progression };
            Egal(EtatCapsule.Cachee, Activites.Presenter(tout, Alerte(Genre.Volume, t0, true), t0, true, true).Etat, "plein écran ou île masquée : cachée, quoi qu'il arrive");
            Egal(EtatCapsule.Ouverte, Activites.Presenter(tout, null, t0, false, true).Etat, "ouverte par l'utilisateur");
            Egal(EtatCapsule.Lecture, Activites.Presenter(tout, null, t0, false, false).Etat, "lecture avant progression");
            Egal(EtatCapsule.Compacte, Activites.Presenter(new[] { progression }, null, t0, false, false).Etat, "progression seule : compacte");
            Egal(EtatCapsule.Vide, Activites.Presenter(new Activite[0], null, t0, false, false).Etat, "rien : vide");
            Ile2(t0);

            // Toutes les formes partent du même haut, à 4 px.
            var v = FormesCapsule.Forme(EtatCapsule.Vide);
            Verifier(v.L == 132 && v.H == 22 && v.Haut == 4 && v.Rayon == 11, "forme vide 132 × 22 à 4 px dans la barre, rayon 11");
            var s = FormesCapsule.Forme(EtatCapsule.Lecture);
            Verifier(s.L == 184 && s.H == 22 && s.Haut == 4 && s.Rayon == 11 && FormesCapsule.Forme(EtatCapsule.Compacte).L == 184, "forme réduite 184 × 22 à 4 px, rayon 11");
            var o = FormesCapsule.Forme(EtatCapsule.Ouverte);
            Verifier(o.L == 420 && o.H == 112 && o.Haut == 4 && o.Rayon == 28, "forme ouverte 420 × 112 dépliée depuis 4 px, rayon 28");
            Verifier(o.Haut + o.H > Theme.BarreHauteur && v.Haut + v.H < Theme.BarreHauteur, "la forme vide tient dans la barre ; l'ouverte en sort vers le bas");
        }

        static void TempsCapsule()
        {
            Egal("1:24", FormesCapsule.Temps(TimeSpan.FromSeconds(84.9)), "temps de lecture : secondes tronquées");
            Egal("0:00", FormesCapsule.Temps(TimeSpan.FromSeconds(-3)), "temps négatif : 0:00");
            Egal("1:02:03", FormesCapsule.Temps(new TimeSpan(1, 2, 3)), "au-delà d'une heure");
            Egal(.5f, FormesCapsule.Part(TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(120)), "part écoulée");
            Egal(1f, FormesCapsule.Part(TimeSpan.FromSeconds(200), TimeSpan.FromSeconds(120)), "part bornée à 1");
            Egal(0f, FormesCapsule.Part(TimeSpan.FromSeconds(20), TimeSpan.Zero), "sans durée : rien");
            var t = new DateTime(2026, 12, 16, 20, 0, 0);
            var e = new EtatMedia { EnLecture = true, Position = TimeSpan.FromSeconds(10), Duree = TimeSpan.FromSeconds(100), Releve = t };
            Egal(15.0, e.PositionA(t.AddSeconds(5)).TotalSeconds, "lecture en cours : la position avance avec le temps");
            Egal(100.0, e.PositionA(t.AddSeconds(500)).TotalSeconds, "position bornée à la durée");
            e.EnLecture = false;
            Egal(10.0, e.PositionA(t.AddSeconds(5)).TotalSeconds, "en pause : la position reste");
        }

        static void RessortCapsule()
        {
            // Ouverture : vive, avec un léger dépassement.
            var r = new Ressort(150) { Cible = 420 };
            float max = 150; int pas = 0;
            while (!r.AuRepos && pas < 1000) { r.Avancer(.007f, FormesCapsule.OUVRIR_REPONSE, FormesCapsule.OUVRIR_AMORTI); max = Math.Max(max, r.Valeur); pas++; }
            Verifier(r.AuRepos && r.Valeur == 420, "ressort d'ouverture : arrive et s'arrête sur la cible (" + pas + " pas)");
            Verifier(pas * 7 < 2000 && pas * 7 > 250, "ressort d'ouverture : durée d'une animation d'interface (" + pas * 7 + " ms)");
            Verifier(max > 420 && max < 420 + 270 * .05f, "ressort d'ouverture : léger dépassement, moins de 5 % (" + max + ")");
            // Fermeture : sans rebond.
            var f = new Ressort(420) { Cible = 150 };
            float min = 420; pas = 0;
            while (!f.AuRepos && pas < 1000) { f.Avancer(.007f, FormesCapsule.FERMER_REPONSE, FormesCapsule.FERMER_AMORTI); min = Math.Min(min, f.Valeur); pas++; }
            Verifier(f.AuRepos && f.Valeur == 150 && min >= 150 - .05f, "ressort de fermeture : sans rebond (minimum " + min + ")");
            Verifier(pas * 7 < 2000, "ressort de fermeture : moins de 2 s (" + pas * 7 + " ms)");
            var a = new Ressort(30) { Cible = 30 };
            a.Avancer(.1f, FormesCapsule.OUVRIR_REPONSE, FormesCapsule.OUVRIR_AMORTI);
            Verifier(a.AuRepos, "ressort sur sa cible : au repos");
            Verifier(FormesCapsule.Grandit(FormesCapsule.Forme(EtatCapsule.Vide), FormesCapsule.Forme(EtatCapsule.Alerte)) && !FormesCapsule.Grandit(FormesCapsule.Forme(EtatCapsule.Ouverte), FormesCapsule.Forme(EtatCapsule.Lecture)),
                     "sens du changement : grandir vers l'alerte, se replier vers la compacte");
        }


        static unsafe void DessinCapsule()
        {
            int l = 200, h = 60;
            var px = new byte[l * h * 4];
            fixed (byte* b = px)
            {
                var toile = new Toile((IntPtr)b, l, h);
                toile.RectangleArrondiDegrade(new RectF(10, 10, 190, 50), 20, Theme.CapsuleHaut, Theme.CapsuleMilieu, Theme.CapsuleMilieuPart, Theme.CapsuleBas, Theme.CapsuleReflet);
                Func<int, int, int> vert = (x, y) => toile.Lire(x, y, 1);
                Verifier(toile.Lire(100, 30, 3) == 255, "capsule : fond opaque au centre");
                Verifier(toile.Lire(12, 12, 3) == 0, "capsule : coin arrondi transparent");
                Verifier(vert(100, 12) > vert(100, 30) && vert(100, 30) > vert(100, 48), "capsule : dégradé du haut (clair) vers le bas (sombre)");
                Verifier(vert(100, 10) > vert(100, 12) + 5, "capsule : reflet clair sur la première ligne (" + vert(100, 10) + " / " + vert(100, 12) + ")");
                Verifier(Math.Abs(vert(100, 49) - 0x05) <= 2, "capsule : bas à la couleur de la maquette (" + vert(100, 49) + ")");
            }
            var carre = new byte[8 * 8 * 4];
            for (int i = 0; i < carre.Length; i++) carre[i] = 200;
            var arrondie = new ImagePixels(8, 8, carre).Arrondie(4);
            Verifier(arrondie.Pixels[3] < 40 && arrondie.Pixels[(4 * 8 + 4) * 4 + 3] == 200, "pochette : coin effacé, centre intact");
            Verifier(carre[3] == 200, "pochette : l'image d'origine n'est pas touchée");
            var c = Couleur.Entre(new Couleur(0, 0, 0, 0), new Couleur(255, 255, 255, 1), .5f);
            Verifier(Math.Abs(c.R - .5f) < .01f && Math.Abs(c.A - .5f) < .01f, "mélange de couleurs à mi-chemin");
            Verifier(Math.Abs(Theme.CapsuleBord.Opacite(.5f).A - .06f) < .001f, "opacité multipliée");
        }

        // Le gestionnaire de sessions de Windows répond.
        static void MediaReel()
        {
            var pauses = new List<int>(); int demandes = 0;
            Egal("prêt", Media.Insister(() => ++demandes == 3 ? "prêt" : null, ms => { pauses.Add(ms); return true; }), "sessions de lecture : redemandées après une réponse trop tardive");
            Egal("2000,4000", string.Join(",", pauses), "sessions de lecture : demandes de plus en plus espacées");
            demandes = 0;
            Egal(null, Media.Insister<string>(() => { demandes++; return null; }, ms => true), "sessions de lecture : abandon si Windows ne répond jamais");
            Egal(6, demandes, "sessions de lecture : six demandes au plus");
            demandes = 0;
            Media.Insister<string>(() => { demandes++; return null; }, ms => false);
            Egal(1, demandes, "sessions de lecture : plus aucune demande quand Design s'arrête");
            var fait = new System.Threading.ManualResetEvent(false);
            var m = new Media(delegate { fait.Set(); });
            m.Demarrer();
            Verifier(fait.WaitOne(30000), "sessions de lecture de Windows : un premier relevé arrive");
            var e = m.Etat;
            Verifier(e != null && (!e.Present || e.Titre != "" || e.EnLecture), "relevé cohérent (" + (e.Present ? e.Titre : "aucune lecture") + ")");
            Console.WriteLine("Lecture vue : " + (e.Present ? "« " + e.Titre + " » de " + e.Source + (e.Pochette != null ? ", pochette " + e.Pochette.Largeur + " px" : ", sans pochette") : "aucune"));
            m.Dispose();
        }

        // Lecteur d'essai : publie une session de lecture muette de 3 minutes, dont les boutons et la
        // position répondent. Il ne joue rien, car la machine peut ne pas avoir de sortie audio. Rend 0 à la
        // fin.
        static int Lecteur(int secondes, bool video, string titre)
        {
            var lecteur = new Windows.Media.Playback.MediaPlayer();
            lecteur.CommandManager.IsEnabled = false;
            var smtc = lecteur.SystemMediaTransportControls;
            smtc.IsEnabled = true; smtc.IsPlayEnabled = true; smtc.IsPauseEnabled = true;
            var d = smtc.DisplayUpdater;
            if (video) { d.Type = Windows.Media.MediaPlaybackType.Video; d.VideoProperties.Title = titre; d.VideoProperties.Subtitle = "Design"; }
            else { d.Type = Windows.Media.MediaPlaybackType.Music; d.MusicProperties.Title = titre; d.MusicProperties.Artist = "Design"; }
            d.Update();
            smtc.ButtonPressed += (s, a) =>
            {
                if (a.Button == Windows.Media.SystemMediaTransportControlsButton.Play) s.PlaybackStatus = Windows.Media.MediaPlaybackStatus.Playing;
                else if (a.Button == Windows.Media.SystemMediaTransportControlsButton.Pause) s.PlaybackStatus = Windows.Media.MediaPlaybackStatus.Paused;
                Console.WriteLine("Lecteur d'essai : " + a.Button + " → " + s.PlaybackStatus);
            };
            var piste = new Windows.Media.SystemMediaTransportControlsTimelineProperties
            {
                StartTime = TimeSpan.Zero, EndTime = TimeSpan.FromMinutes(3), MinSeekTime = TimeSpan.Zero, MaxSeekTime = TimeSpan.FromMinutes(3), Position = TimeSpan.Zero,
            };
            smtc.UpdateTimelineProperties(piste);
            smtc.PlaybackPositionChangeRequested += (s, a) =>
            {
                piste.Position = a.RequestedPlaybackPosition;
                s.UpdateTimelineProperties(piste);
                Console.WriteLine("Lecteur d'essai : position " + (int)a.RequestedPlaybackPosition.TotalSeconds + " s");
            };
            smtc.PlaybackStatus = Windows.Media.MediaPlaybackStatus.Playing;
            Console.WriteLine("Lecteur d'essai : « " + titre + " »" + (video ? ", vidéo" : "") + ", " + secondes + " s");
            System.Threading.Thread.Sleep(secondes * 1000);
            lecteur.Dispose();
            return 0;
        }

        // Valeurs reprises du prototype HTML.
        static void CapsuleContreMaquette(string css)
        {
            Func<string, string> val = motif => { var mm = Regex.Match(css, motif); return mm.Success ? mm.Groups[1].Value : null; };
            Egal(Theme.CapsuleRentreeL + "," + Theme.CapsuleRentreeH + "," + Theme.CapsuleRentreeHaut,
                 val(@"#capsule \{[^}]*?width: (\d+)px") + "," + val(@"#capsule \{[^}]*?height: (\d+)px") + "," + val(@"#capsule \{[^}]*?top: (\d+)px"), "capsule rentrée : largeur, hauteur, haut");
            Egal(Theme.CapsuleSousL.ToString(), val(@"#capsule\.sous \{[^}]*?width: (\d+)px"), "capsule en lecture : largeur de la maquette (hauteur réduite à celle de la barre)");
            Egal(Theme.CapsuleOuverteL + "," + Theme.CapsuleOuverteH + "," + Theme.CapsuleOuverteRayon,
                 val(@"#capsule\.ouverte \{ width: (\d+)px") + "," + val(@"#capsule\.ouverte \{[^}]*?height: (\d+)px") + "," + val(@"#capsule\.ouverte \{[^}]*?border-radius: (\d+)px"), "capsule ouverte : largeur, hauteur, rayon");
            Egal(Theme.CapsuleMargeV + " " + Theme.CapsuleMargeH, val(@"#capsule\.ouverte \{[^}]*?padding: (\d+px \d+)px").Replace("px", ""), "capsule ouverte : marges");
            Egal(Theme.CapsulePochette + "," + Theme.CapsulePochetteRayon, val(@"\.pochette \{ width: (\d+)px") + "," + val(@"\.pochette \{[^}]*?border-radius: (\d+)px"), "pochette");
            // Mini-pochette : le prototype la dessinait pour une île de 34 px. Dans la barre, elle garde ses
            // proportions.
            float artMaquette = float.Parse(val(@"\.mini-art \{ width: (\d+)px")), rayonMaquette = float.Parse(val(@"\.mini-art \{[^}]*?border-radius: (\d+)px"));
            Egal("22,6", artMaquette + "," + rayonMaquette, "mini-pochette de la maquette lue");
            Verifier(Math.Abs(Theme.CapsuleMiniRayon / (float)Theme.CapsuleMini - rayonMaquette / artMaquette) < .03f, "mini-pochette : proportions de la maquette gardées");
            Verifier(Theme.CapsuleMini + 2 * Theme.CapsuleMiniMarge <= Theme.CapsuleRentreeH, "mini-pochette : tient dans l'île de la barre avec sa marge");
            Egal(Theme.CapsuleOngletsDroite + "," + Theme.CapsuleOngletsBas, val(@"\.onglets-ile \{[^}]*?right: (\d+)px") + "," + val(@"\.onglets-ile \{[^}]*?bottom: -(\d+)px"), "rangée sous la capsule ouverte (puces des sessions de lecture)");
            var g = Regex.Match(css, @"#capsule \{[^}]*?linear-gradient\(180deg, #([0-9A-F]{6}) 0%, #([0-9A-F]{6}) (\d+)%, #([0-9A-F]{6}) 100%");
            Egal("1B1C20,0A0A0C,55,050506", g.Groups[1].Value + "," + g.Groups[2].Value + "," + g.Groups[3].Value + "," + g.Groups[4].Value, "dégradé de la capsule lu");
            Egal(0x1B / 255f, Theme.CapsuleHaut.R, "haut du dégradé repris");
            Egal(.55f, Theme.CapsuleMilieuPart, "arrêt du milieu repris");
        }
    }
}
