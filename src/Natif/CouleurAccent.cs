using System;
using Microsoft.Win32;
using Windows.UI.ViewManagement;
using Design.Interface;

namespace Design.Natif
{
    // Couleur d'accent de Windows et ses six dérivées (trois plus sombres, trois plus claires), lues dans le
    // registre (Explorer\Accent, AccentPalette). UISettings ne sert que de repli : dans un processus qui
    // dure, il peut rendre l'ancienne couleur, et ColorValuesChanged n'arrive pas à chaque changement.
    public static class CouleurAccent
    {
        // Ordre de la palette rendue : sombre 3, 2, 1, base, clair 1, 2, 3.
        public const int SOMBRE3 = 0, SOMBRE2 = 1, SOMBRE1 = 2, BASE = 3, CLAIR1 = 4, CLAIR2 = 5, CLAIR3 = 6;
        public const string CLE = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent";
        static readonly UIColorType[] Types =
        {
            UIColorType.AccentDark3, UIColorType.AccentDark2, UIColorType.AccentDark1, UIColorType.Accent,
            UIColorType.AccentLight1, UIColorType.AccentLight2, UIColorType.AccentLight3
        };

        // Palette par défaut de Windows (bleu #0078D4), si la lecture échoue.
        public static readonly Couleur[] ParDefaut =
        {
            new Couleur(0x00, 0x1A, 0x68, 1f), new Couleur(0x00, 0x3E, 0x92, 1f), new Couleur(0x00, 0x5A, 0x9E, 1f),
            new Couleur(0x00, 0x78, 0xD4, 1f), new Couleur(0x42, 0x9C, 0xE3, 1f), new Couleur(0x76, 0xB9, 0xED, 1f),
            new Couleur(0x99, 0xEB, 0xFF, 1f)
        };

        static VeilleRegistre veille;

        // Levé sur un fil du pool à chaque écriture dans la clé.
        public static event Action Change;

        static void Annonce() { var c = Change; if (c != null) c(); }

        // Pour les essais : lève Change comme le ferait le registre.
        internal static void Annoncer() { Annonce(); }

        // Surveille la clé pendant toute la vie du processus. Les appels suivants sont sans effet.
        public static void Suivre()
        {
            if (veille != null) return;
            veille = new VeilleRegistre(CLE, Annonce);
            if (!veille.Active) Journal.Erreur("Couleur d'accent de Windows : changements non suivis, clé illisible.");
        }

        // Les sept teintes, ou null si Windows ne répond pas.
        public static Couleur[] Lire()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(CLE))
                {
                    var p = Palette(k == null ? null : k.GetValue("AccentPalette") as byte[]);
                    if (p != null) return p;
                }
                Journal.Erreur("Couleur d'accent de Windows : palette absente du registre, lecture par UISettings.");
                return ParUISettings();
            }
            catch (Exception e)
            {
                Journal.Erreur("Couleur d'accent de Windows illisible : " + e.Message);
                return null;
            }
        }

        // Repli sur UISettings, juste au premier appel du processus.
        internal static Couleur[] ParUISettings()
        {
            var reglages = new UISettings();
            var palette = new Couleur[Types.Length];
            for (int i = 0; i < Types.Length; i++)
            {
                var c = reglages.GetColorValue(Types[i]);
                palette[i] = new Couleur(c.R, c.G, c.B, 1f);
            }
            return palette;
        }

        // AccentPalette : huit couleurs de quatre octets (R, V, B, réservé), de la plus claire à la plus
        // sombre ; la huitième est hors palette. Null si la valeur n'a pas cette forme.
        public static Couleur[] Palette(byte[] v)
        {
            if (v == null || v.Length < 28) return null;
            var palette = new Couleur[7];
            for (int j = 0; j < 7; j++)
            {
                int o = (6 - j) * 4;
                palette[j] = new Couleur(v[o], v[o + 1], v[o + 2], 1f);
            }
            return palette;
        }
    }
}
