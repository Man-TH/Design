using System;
using System.Collections.Generic;
using Design.Interface;
using Design.Natif;
using Design.Widgets;

namespace Design.Essais
{
    // Fond décrit et composé des cartes, ce qui les couvre, et ce que les widgets disent d'un mot.
    public static partial class Lanceur
    {
        static void DecorDesCartes()
        {
            // Fond : même description, même signature ; tout ce qui se voit la change.
            Func<Action<Fond>, string> signe = a => { var f = new Fond(); a(f); return f.Signature; };
            string temoin = signe(f => f.Halo(10, 10, 40, 40, Theme.Cyan));
            Egal(temoin, signe(f => f.Halo(10, 10, 40, 40, Theme.Cyan)), "fond : même halo, même signature");
            Verifier(temoin != signe(f => f.Halo(10, 10, 41, 40, Theme.Cyan)) && temoin != signe(f => f.Halo(10, 10, 40, 40, Theme.Cyan.Opacite(.5f)))
                     && temoin != signe(f => { f.Halo(10, 10, 40, 40, Theme.Cyan); f.Animer(Ambiance.Pluie, Theme.Cyan); }), "fond : taille, force ou atmosphère changées, signature changée");
            Verifier(signe(f => f.Animer(Ambiance.Ecoute, Theme.Cyan)) != signe(f => f.Animer(Ambiance.Ecoute, Theme.Rouge)), "fond : ondes d'écoute d'une autre couleur, signature changée");
            Verifier(Fond.Chute(0) == 1 && Fond.Chute(1) == 0 && Math.Abs(Fond.Chute(.5f) - .5f) < 1e-6 && Math.Abs(Fond.Chute(.25f) - .84375f) < 1e-6 && Fond.Chute(2) == 0, "fond : halo plein au centre, nul au bord et au-delà, pentes douces");
            var vide = new Fond(); vide.Halo(1, 1, 1, 1, Theme.Cyan); vide.Barre(new RectF(0, 0, 10, 4), .5f, Theme.Texte, Theme.Cyan, Theme.Cyan); vide.Vider();
            Verifier(vide.Couches.Count == 0 && vide.Jauges.Count == 0, "fond : vidé avant chaque dessin");

            // Jauges : une valeur neuve garde la forme, qui glisse ; une couleur neuve en crée une autre.
            var j = new Fond();
            j.Barre(new RectF(0, 0, 100, 4), .2f, Theme.Texte, Theme.Cyan, Theme.Cyan); j.Barre(new RectF(0, 0, 100, 4), .9f, Theme.Texte, Theme.Cyan, Theme.Cyan);
            j.Barre(new RectF(0, 0, 100, 4), .2f, Theme.Texte, Theme.Cyan, Theme.Rouge);
            Verifier(j.Jauges[0].MemeDessin(j.Jauges[1]) && !j.Jauges[0].MemeDessin(j.Jauges[2]), "jauge : seule la part peut glisser");
            Verifier(j.Jauges[0].X0 == 2 && j.Jauges[0].X1 == 98 && j.Jauges[0].Trait == 4, "jauge : bouts ronds compris dans la barre");

            // Carte vue ou couverte.
            var carte = new Win32.RECT { Left = 100, Top = 100, Right = 400, Bottom = 250 };
            Func<int, int, int, int, bool, Couverture.Devant> f1 = (g, h, d, b, sure) => new Couverture.Devant { Place = new Win32.RECT { Left = g, Top = h, Right = d, Bottom = b }, Sure = sure };
            int questions = 0;
            Func<Win32.POINT, bool> demander = p => { questions++; return false; };
            Verifier(Couverture.SeVoit(carte, new Couverture.Devant[0], demander) && questions == 0, "couverture : rien devant, carte vue sans rien demander");
            Verifier(!Couverture.SeVoit(carte, new[] { f1(0, 0, 1000, 1000, true) }, demander) && questions == 0, "couverture : fenêtre pleine devant, carte cachée sans rien demander");
            Verifier(Couverture.SeVoit(carte, new[] { f1(0, 0, 300, 1000, true) }, demander) && questions == 0, "couverture : bord droit libre, carte vue");
            Verifier(!Couverture.SeVoit(carte, new[] { f1(0, 0, 250, 1000, true), f1(250, 0, 1000, 1000, true) }, demander), "couverture : deux fenêtres la cachent ensemble");
            questions = 0;
            Verifier(!Couverture.SeVoit(carte, new[] { f1(0, 0, 1000, 1000, false) }, demander) && questions > 0, "couverture : fenêtre en couche, la question revient à Windows");
            Verifier(Couverture.SeVoit(carte, new[] { f1(0, 0, 1000, 1000, false) }, p => true), "couverture : fenêtre en couche vide à cet endroit, carte vue");

            // Pluie : quand elle commence, quand elle finit, rien au-delà de l'horizon.
            var midi = new DateTime(2026, 3, 2, 12, 0, 0);
            var heures = new List<KeyValuePair<DateTime, double>>(); for (int i = 0; i < 8; i++) heures.Add(new KeyValuePair<DateTime, double>(midi.AddHours(i), 15));
            Egal("Pluie vers " + Langue.Heure(15), MeteoDuJour.Annonce(false, heures, new[] { 0, 20, 40, 60, 80, 10, 0, 0 }, 7), "pluie : début annoncé à la première heure probable");
            Egal("Pluie jusqu’à " + Langue.Heure(14), MeteoDuJour.Annonce(true, heures, new[] { 90, 40, 20, 80, 0, 0, 0, 0 }, 7), "pluie : fin annoncée à la première éclaircie");
            Verifier(MeteoDuJour.Annonce(false, heures, new[] { 90, 0, 0, 0, 0, 0, 90, 0 }, 5) == null && MeteoDuJour.Annonce(true, heures, new[] { 90, 90, 90 }, 7) == null, "pluie : ni l'heure en cours, ni au-delà de l'horizon, ni sans éclaircie");

            // Appareils : l'état le plus utile d'abord.
            Func<int, bool, bool, string> etat = (pc, charge, ancien) => Appareils.Etat(new Peripherique { Nom = "A", Pourcent = pc, EnCharge = charge, Liaison = "Bluetooth", Releve = ancien ? (DateTime?)midi : null });
            Egal("À recharger", etat(19, false, false), "appareil : presque vide");
            Egal("À recharger", etat(5, false, true), "appareil : presque vide passe avant l'heure du relevé");
            Egal("En charge", etat(5, true, false), "appareil : vide mais branché");
            Egal("à " + Langue.HeureMinute(midi), etat(60, false, true), "appareil : relevé ancien daté");
            Egal("Pleine", etat(100, false, false), "appareil : pleine");
            Egal("Bluetooth", etat(20, false, false), "appareil : rien à signaler, sa liaison");
            Egal("Bluetooth", etat(-1, false, false), "appareil : sans batterie, sa liaison");

            // Bureaux : les miniatures les plus grandes possible, toutes dans la carte.
            float cote;
            Egal(2, Bureaux.Colonnes(2, 292, 103, out cote), "bureaux : deux miniatures côte à côte");
            for (int n = 1; n <= 12; n++)
            {
                int c = Bureaux.Colonnes(n, 125, 103, out cote), r = (n + c - 1) / c;
                Verifier(cote > 0 && c * cote + (c - 1) * 8 <= 125.01f && r * (cote * 9 / 16 + 17) + (r - 1) * 8 <= 103.01f, "bureaux : " + n + " miniatures tiennent dans la petite carte");
            }

            Egal("Lecteur", Applications.SansExtension("lecteur.EXE"), "nom : fichier annoncé pour nom, sans son extension");
            Egal("Lecteur", Applications.SansExtension("Lecteur"), "nom : déjà propre, gardé");
            Egal(".exe", Applications.SansExtension(".exe"), "nom : rien d'autre que l'extension, gardé");
        }
    }
}
