using Design.Natif;

namespace Design.Interface
{
    public struct Couleur
    {
        public readonly float R, G, B, A;
        public Couleur(int r, int g, int b, float a) { R = r / 255f; G = g / 255f; B = b / 255f; A = a; }
        Couleur(float r, float g, float b, float a, bool brut) { R = r; G = g; B = b; A = a; }

        // La même couleur, opacité multipliée par k.
        public Couleur Opacite(float k) { return new Couleur(R, G, B, A * k, true); }

        public bool Meme(Couleur c) { return R == c.R && G == c.G && B == c.B && A == c.A; }

        // Mélange linéaire de a vers b, t de 0 à 1.
        public static Couleur Entre(Couleur a, Couleur b, float t)
        {
            t = t < 0 ? 0 : t > 1 ? 1 : t;
            return new Couleur(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t, a.A + (b.A - a.A) * t, true);
        }
    }

    public struct Police
    {
        public readonly string Famille; public readonly float Taille; public readonly int Graisse;
        public Police(string famille, float taille, int graisse) { Famille = famille; Taille = taille; Graisse = graisse; }
    }

    // Couleurs, tailles et polices de toute l'interface, en pixels à 100 %.
    public static class Theme
    {
        // Polices de Windows 11, avec repli sur celles de Windows 10. Les icônes utilisées ont le même code
        // dans les deux polices.
        public static readonly string TEXTE = DirectWrite.Choisir(DirectWrite.FamillePresente, "Segoe UI Variable Text", "Segoe UI"),
            TITRE = DirectWrite.Choisir(DirectWrite.FamillePresente, "Segoe UI Variable Display", "Segoe UI"),
            ICONES = DirectWrite.Choisir(DirectWrite.FamillePresente, "Segoe Fluent Icons", "Segoe MDL2 Assets");

        public static readonly Couleur Texte = new Couleur(0xF3, 0xF4, 0xF6, 1f);
        public static readonly Couleur Texte2 = new Couleur(0xF3, 0xF4, 0xF6, .66f);
        public static readonly Couleur GlypheEteint = new Couleur(0xF3, 0xF4, 0xF6, .32f);   // barres Wi-Fi éteintes

        // Accent de Windows, suivi à chaud : sélection des menus, coches, boutons, recherche, progression du
        // dock. Les couleurs propres aux widgets et à l'île n'en dépendent pas. Toutes ces teintes sont
        // calculées dans AppliquerAccent.
        static Couleur accent, accentHaut, accentClair, reglageFond;
        public static Couleur Accent { get { return accent; } }
        public static Couleur MenuSelectionHaut { get { return accentHaut; } }
        public static Couleur ProgressionIndeterminee { get { return accent.Opacite(.55f); } }
        public static Couleur CapsuleEgaliseur { get { return accentClair; } }
        public static Couleur LanceurReglageFond { get { return reglageFond; } }
        static readonly Couleur ReglageGris = new Couleur(0x3A, 0x3D, 0x44, 1f);

        // Vrai quand Windows refuse la transparence : les fonds de verre deviennent pleins.
        static bool plein = Transparence.Refusee();
        public static bool AppliquerPlein(bool p) { if (p == plein) return false; plein = p; return true; }
        static Couleur Fond(int r, int v, int b, float a) { return new Couleur(r, v, b, plein ? 1f : a); }

        static Theme() { AppliquerAccent(CouleurAccent.Lire() ?? CouleurAccent.ParDefaut); }

        // Applique la palette, dans l'ordre de CouleurAccent. Vrai si une teinte a changé.
        public static bool AppliquerAccent(Couleur[] palette)
        {
            var b = palette[CouleurAccent.BASE];
            var haut = palette[CouleurAccent.CLAIR1];
            var clair = palette[CouleurAccent.CLAIR3];
            if (b.Meme(accent) && haut.Meme(accentHaut) && clair.Meme(accentClair)) return false;
            accent = b; accentHaut = haut; accentClair = clair; reglageFond = Couleur.Entre(ReglageGris, b, .25f);
            return true;
        }

        public static Couleur Verre { get { return Fond(16, 20, 28, .58f); } }
        public static readonly Couleur VerreBord = new Couleur(255, 255, 255, .09f);
        public static readonly Couleur Ouvert = new Couleur(255, 255, 255, .16f);
        public static readonly Couleur Survol = new Couleur(255, 255, 255, .10f);
        public static readonly Couleur Separateur = new Couleur(255, 255, 255, .16f);
        public static Couleur MenuFond { get { return Fond(30, 34, 42, .86f); } }
        public static readonly Couleur MenuBord = new Couleur(255, 255, 255, .12f);
        public static readonly Couleur MenuTrait = new Couleur(255, 255, 255, .10f);
        // Ligne choisie : dégradé un peu plus clair en haut, reflet d'un pixel au sommet.
        public static readonly Couleur MenuSelectionReflet = new Couleur(255, 255, 255, .30f);
        // Raccourcis dessinés en touches, plus contrastés sur la ligne choisie.
        public static readonly Couleur ToucheFond = new Couleur(255, 255, 255, .06f);
        public static readonly Couleur ToucheBord = new Couleur(255, 255, 255, .16f);
        public static readonly Couleur ToucheFondSelection = new Couleur(255, 255, 255, .20f);
        public static readonly Couleur ToucheBordSelection = new Couleur(255, 255, 255, .45f);
        // Ligne choisie d'une action qui supprime.
        public static readonly Couleur Danger = new Couleur(0xC4, 0x2B, 0x1C, 1f), DangerHaut = new Couleur(0xDB, 0x44, 0x35, 1f);
        public static readonly Couleur Ombre = new Couleur(0, 0, 0, .5f);

        // Verre du dock, des menus, des bulles et des volets ; pas des widgets, qui sont du contenu. Le bord
        // s'éclaire selon son orientation, et une bande de lumière court dessous, large de 40 % du rayon (2 à
        // 8 px).
        public static readonly Couleur VerreLumiere = new Couleur(255, 255, 255, 1f);
        public const float VerreEclat = .46f, VerreLentille = .09f, VerreBandePart = .4f, VerreBandeMin = 2f, VerreBandeMax = 8f, VerreBase = .6f;
        public static readonly Couleur DockLueur = new Couleur(255, 255, 255, .11f), DockLueurBord = new Couleur(255, 255, 255, .42f);

        // Barre du haut
        public const int BarreHauteur = 30, BarreMarge = 10, BmHauteur = 22, BmMarge = 9, BmRayon = 6, BmEcart = 6;
        public const int EcartGauche = 2, EcartDroite = 4, SepHauteur = 14, SepMarge = 6, HeureMargeGauche = 8, HeureMargeDroite = 6;
        public const float LogoTaille = 14f, LogoEcart = 1.5f, LogoRayon = 1f;
        public static readonly Police Barre = new Police(TEXTE, 13f, DirectWrite.GRAISSE_NORMALE);
        public static readonly Police BarreApp = new Police(TEXTE, 13f, DirectWrite.GRAISSE_DEMI_GRAS);
        public static readonly Police Glyphe = new Police(ICONES, 14f, DirectWrite.GRAISSE_NORMALE);

        // Menus déroulants
        public const int MenuLargeurMin = 300, MenuMarge = 5, MenuRayon = 10, ItemMargeV = 5, ItemMargeH = 10, ItemRayon = 6;
        public const int ItemEcart = 30, TraitMargeV = 4, TraitMargeH = 8, OmbreMarge = 48, OmbreDecalage = 16, OmbreFlou = 40;
        public static readonly Police Menu = new Police(TEXTE, 13f, DirectWrite.GRAISSE_NORMALE);
        public static readonly Police Raccourci = new Police(TEXTE, 12.5f, DirectWrite.GRAISSE_NORMALE);
        public static readonly Police TitreMenu = new Police(TEXTE, 11.5f, DirectWrite.GRAISSE_DEMI_GRAS);
        public const int MenuIcone = 16, MenuIconeEcart = 8, SousMenuLargeurMin = 190, SousMenuChevauchement = 3;
        public const int ToucheH = 18, ToucheMargeH = 5, ToucheEcart = 3;
        public const float ToucheRayon = 4.5f;
        public static readonly Police ToucheTexte = new Police(TEXTE, 11f, DirectWrite.GRAISSE_NORMALE);
        public static readonly Police MenuGlyphe = new Police(ICONES, 14f, DirectWrite.GRAISSE_NORMALE);
        public static readonly Police MenuChevron = new Police(ICONES, 9f, DirectWrite.GRAISSE_NORMALE);

        // Curseur dans un menu.
        public const int RegletteHauteur = 34, RegletteLargeurMin = 190, RegletteValeur = 44, ReglettePiste = 4, RegletteBouton = 14;

        // Dock. Mesures pour une case de 48 px, mises à l'échelle de la taille choisie.
        public const int DockCaseBase = 48, DockCaseMin = 32, DockCaseMax = 96, DockMargeBase = 5, DockSepBase = 13, DockRayonBase = 18;
        public const int DockEcartEcran = 6, DockIconeSource = 128;
        // Agrandissement, en pour cent de la case (réglage « dock.agrandissement », 100 pour aucun), borné à
        // 128 px.
        public const int DockAgrandissement = 160;
        public const float DockIconeRapport = .84f, DockPointBase = 4f, DockSepHauteur = .75f;
        public static Couleur DockFond { get { return Fond(28, 28, 30, .34f); } }
        public static readonly Couleur DockBord = new Couleur(255, 255, 255, .16f);
        public static readonly Couleur DockBordExterieur = new Couleur(0, 0, 0, .25f);
        public static readonly Couleur DockPoint = new Couleur(229, 231, 235, .75f);
        public static readonly Couleur DockSeparateur = new Couleur(255, 255, 255, .20f);
        public static readonly Couleur DockOmbre = new Couleur(0, 0, 0, .30f);
        public const int DockOmbreDecalage = 4, DockOmbreFlou = 20;

        // Progression : rouge en erreur, jaune en pause, accent sinon.
        public const float ProgressionLargeur = .78f, ProgressionHauteur = .09f, PastilleTaille = .42f;
        public static readonly Couleur ProgressionPiste = new Couleur(0, 0, 0, .45f);
        public static readonly Couleur ProgressionErreur = new Couleur(255, 69, 58, 1f);
        public static readonly Couleur ProgressionPause = new Couleur(255, 214, 10, 1f);

        // Bulle du dock : nom de l'application, puis aperçu de ses fenêtres.
        public static Couleur BulleFond { get { return Fond(36, 36, 40, .78f); } }
        public static readonly Couleur BulleBord = new Couleur(255, 255, 255, .22f);
        public const int EtiquetteRayon = 8, EtiquetteEcart = 7;
        public const int BulleRayon = 6, BulleMargeH = 11, BulleMargeV = 5, BulleEcart = 10;
        public const int ApercuLargeur = 236, ApercuHauteur = 138, ApercuMarge = 10, ApercuRayon = 14, ApercuEcart = 10, ApercuLegende = 26, ApercuMax = 5;
        // La légende passe au-dessus de la vignette pour loger la croix de fermeture, rouge au survol comme
        // celle de Windows.
        public const int ApercuFermer = 22, ApercuVignetteRayon = 8;
        public static readonly Couleur ApercuFermerSurvol = new Couleur(0xC4, 0x2B, 0x1C, 1f);
        public static readonly Police ApercuGlyphe = new Police(ICONES, 10f, DirectWrite.GRAISSE_NORMALE);
        public static readonly Police Bulle = new Police(TEXTE, 13f, DirectWrite.GRAISSE_NORMALE);
        public static readonly Police Legende = new Police(TEXTE, 12.5f, DirectWrite.GRAISSE_NORMALE);

        // Île : 132 × 22 dans la barre au repos, plus large pour une activité, 420 × 112 ouverte.
        public const int CapsuleRentreeL = 132, CapsuleRentreeH = 22, CapsuleRentreeHaut = 4, CapsuleSousL = 184;
        public const int CapsuleOuverteL = 420, CapsuleOuverteH = 112, CapsuleOuverteRayon = 28, CapsuleMargeV = 14, CapsuleMargeH = 18;
        // Bannière d'alerte, lignes de l'île ouverte, bulles détachées, anneau de progression, points du
        // micro (orange) et de la caméra (vert).
        public const int CapsuleAlerteL = 372, CapsuleAlerteH = 76, CapsuleAlerteIcone = 44, CapsuleLigneActivite = 40, CapsuleOuverteHMax = 168;
        public const int CapsuleBulleEcart = 6, CapsuleAnneau = 20, CapsulePoint = 6, CapsuleBulleIcone = 16;
        public const float CapsuleAnneauTrait = 2.5f, CapsuleBulleAnneau = 4.5f;   // bulle : anneau à 4,5 px du bord, icône au centre
        public const float CapsuleVignetteRayon = 6;   // coins de la vignette d'une capture dans la bannière
        public static readonly Couleur CapsuleMicro = new Couleur(0xFF, 0x9F, 0x0A, 1f);
        public static readonly Couleur CapsuleCamera = new Couleur(0x30, 0xD1, 0x58, 1f);
        public static readonly Police CapsuleAlerteTitre = new Police(TEXTE, 13.5f, DirectWrite.GRAISSE_DEMI_GRAS);
        public static readonly Police CapsuleAlerteDetail = new Police(TEXTE, 12f, DirectWrite.GRAISSE_NORMALE);

        public static readonly Couleur CapsuleHaut = new Couleur(0x1B, 0x1C, 0x20, 1f);
        public static readonly Couleur CapsuleMilieu = new Couleur(0x0A, 0x0A, 0x0C, 1f);
        public static readonly Couleur CapsuleBas = new Couleur(0x05, 0x05, 0x06, 1f);
        public const float CapsuleMilieuPart = .55f;
        public static readonly Couleur CapsuleBord = new Couleur(255, 255, 255, .12f);
        public static readonly Couleur CapsuleReflet = new Couleur(255, 255, 255, .08f);
        public static readonly Couleur CapsuleOmbre = new Couleur(0, 0, 0, .45f);
        public static readonly Couleur CapsuleOmbreOuverte = new Couleur(0, 0, 0, .55f);
        public const int CapsuleOmbreDecalage = 6, CapsuleOmbreFlou = 18, CapsuleOmbreOuverteDecalage = 18, CapsuleOmbreOuverteFlou = 40;
        // Île ouverte et mini-pochette de la barre.
        public const int CapsulePochette = 64, CapsulePochetteRayon = 14, CapsuleMini = 16, CapsuleMiniRayon = 4, CapsuleMiniMarge = 3;
        public const int CapsuleEcart = 14, CapsuleBouton = 32, CapsuleBoutonsEcart = 6, CapsuleProgression = 4, CapsuleTete = 10;
        public static readonly Couleur CapsulePiste = new Couleur(255, 255, 255, .16f);
        public static readonly Couleur CapsuleClair = new Couleur(0xF3, 0xF4, 0xF6, 1f);
        public static readonly Couleur CapsuleSombre = new Couleur(0x0B, 0x0B, 0x0C, 1f);
        public static readonly Couleur CapsulePuce = new Couleur(255, 255, 255, .10f);
        public static readonly Couleur CapsuleOnglet = new Couleur(10, 10, 12, .82f);
        public static readonly Couleur CapsuleOngletBord = new Couleur(255, 255, 255, .08f);
        public const int CapsuleOngletsDroite = 18, CapsuleOngletsBas = 28, CapsuleOngletRayon = 10, CapsuleOngletMargeH = 10, CapsuleOngletMargeV = 4;
        public static readonly Police CapsuleTitre = new Police(TEXTE, 14f, DirectWrite.GRAISSE_DEMI_GRAS);
        public static readonly Police CapsuleArtiste = new Police(TEXTE, 12.5f, DirectWrite.GRAISSE_NORMALE);
        public static readonly Police CapsuleTemps = new Police(TEXTE, 11f, DirectWrite.GRAISSE_NORMALE);
        public static readonly Police CapsulePetit = new Police(TEXTE, 12f, DirectWrite.GRAISSE_NORMALE);
        public static readonly Police CapsuleGlyphe = new Police(ICONES, 16f, DirectWrite.GRAISSE_NORMALE);
        public static readonly Police CapsuleGlypheLecture = new Police(ICONES, 15f, DirectWrite.GRAISSE_NORMALE);

        // Lanceur : 780 × 620, grille de 7 colonnes, icônes de 36 px.
        public const int LanceurL = 780, LanceurH = 620, LanceurBas = 82, LanceurRayon = 12;
        public static Couleur LanceurFond { get { return Fond(32, 36, 44, .80f); } }
        public static readonly Couleur LanceurBord = new Couleur(255, 255, 255, .10f);
        public static readonly Couleur LanceurOmbre = new Couleur(0, 0, 0, .55f);
        public const int LanceurOmbreDecalage = 24, LanceurOmbreFlou = 60;
        public const int RechercheHaut = 24, RechercheMarge = 32, RechercheH = 36, RechercheMargeH = 14, RechercheEcart = 10;
        public static readonly Couleur RechercheFond = new Couleur(255, 255, 255, .07f);
        public static readonly Couleur RechercheBord = new Couleur(255, 255, 255, .08f);
        public const int TitreHaut = 22, TitreMarge = 48, TitreBas = 10;
        public const int GrilleColonnes = 7, GrilleMarge = 36, GrilleEcart = 6, TuileMargeV = 8, TuileIcone = 36, TuileEcart = 7;
        // Marge du bas et lignes de résultats.
        public const int LanceurMargeBas = 18, LanceurLigneH = 36, LanceurLigneIcone = 24;
        // Tuile dossier : quatre miniatures sur une plaque de verre clair.
        public const int DossierRayon = 9, DossierMarge = 4, DossierEcart = 2, DossierRetour = 22;
        public static readonly Couleur DossierFond = new Couleur(255, 255, 255, .13f);
        public static readonly Couleur DossierBord = new Couleur(255, 255, 255, .16f);
        public static readonly Police LanceurTexte = new Police(TEXTE, 13f, DirectWrite.GRAISSE_NORMALE);
        public static readonly Police LanceurTitre = new Police(TEXTE, 14f, DirectWrite.GRAISSE_DEMI_GRAS);
        public static readonly Police LanceurPetit = new Police(TEXTE, 12f, DirectWrite.GRAISSE_NORMALE);
        public static readonly Police LanceurGlyphe = new Police(ICONES, 14f, DirectWrite.GRAISSE_NORMALE);

        // Widgets, sur une grille : un moyen vaut deux petits et un écart, soit une unité de 153 =
        // (320 - 14) / 2. Les rayons intérieurs sont concentriques : rayon de la carte moins la marge.
        public const int WidgetHaut = 92, WidgetBord = 28, WidgetLargeur = 320, WidgetEcart = 14, WidgetUnite = 153, WidgetRayon = 20;
        public const int WidgetMarge = 14, WidgetMargeSerree = 10, WidgetOmbreDecalage = 10, WidgetOmbreFlou = 30;
        public static readonly Couleur WidgetOmbre = new Couleur(0, 0, 0, .30f);
        // Fond de verre sombre en léger dégradé ; reflet vif en haut, éteint en bas.
        public static Couleur WidgetFondHaut { get { return Fond(44, 48, 58, .66f); } }
        public static Couleur WidgetFondBas { get { return Fond(18, 20, 26, .78f); } }
        public static readonly Couleur WidgetLisereHaut = new Couleur(255, 255, 255, .34f), WidgetLisereBas = new Couleur(255, 255, 255, .07f);
        public static readonly Couleur WidgetReflet = new Couleur(255, 255, 255, .07f);
        public static readonly Couleur Texte3 = new Couleur(0xF3, 0xF4, 0xF6, .42f);
        public static readonly Couleur WidgetPiste = new Couleur(255, 255, 255, .13f);
        public static readonly Couleur WidgetPisteSombre = new Couleur(0, 0, 0, .22f);
        public static readonly Couleur WidgetSquelette = new Couleur(255, 255, 255, .11f);
        public static readonly Couleur WidgetBouton = new Couleur(255, 255, 255, .14f);
        public static readonly Couleur WidgetBoutonSurvol = new Couleur(255, 255, 255, .24f);

        // Couleurs vives sur fond sombre, une par widget.
        public static readonly Couleur Rouge = new Couleur(0xFF, 0x45, 0x3A, 1f), Orange = new Couleur(0xFF, 0x9F, 0x0A, 1f);
        public static readonly Couleur Jaune = new Couleur(0xFF, 0xD6, 0x0A, 1f), Vert = new Couleur(0x30, 0xD1, 0x58, 1f);
        public static readonly Couleur Menthe = new Couleur(0x63, 0xE6, 0xE2, 1f), Sarcelle = new Couleur(0x40, 0xCB, 0xE0, 1f);
        public static readonly Couleur Cyan = new Couleur(0x64, 0xD2, 0xFF, 1f), Bleu = new Couleur(0x0A, 0x84, 0xFF, 1f);
        public static readonly Couleur Indigo = new Couleur(0x5E, 0x5C, 0xE6, 1f), Violet = new Couleur(0xBF, 0x5A, 0xF2, 1f);
        public static readonly Couleur Rose = new Couleur(0xFF, 0x37, 0x5F, 1f), Brun = new Couleur(0xAC, 0x8E, 0x68, 1f);
        public static readonly Couleur Gris = new Couleur(0x98, 0x98, 0x9D, 1f);
        public static readonly Couleur[] Palette = { Bleu, Orange, Vert, Violet, Rose, Sarcelle, Jaune, Indigo, Rouge, Menthe, Brun, Cyan };

        // Dessins de la météo et des astres.
        public static readonly Couleur NuageCouleur = new Couleur(0xF2, 0xF4, 0xF8, .96f), NuageOmbre = new Couleur(0xB8, 0xC2, 0xD2, .95f);
        public static readonly Couleur Pluie = new Couleur(0x7C, 0xC4, 0xFF, 1f);
        public static readonly Couleur Soleil = new Couleur(0xFF, 0xD6, 0x0A, 1f), SoleilCoeur = new Couleur(0xFF, 0xF2, 0xB0, 1f);
        public static readonly Couleur LuneClaire = new Couleur(0xEC, 0xEE, 0xF2, 1f);

        // Grands chiffres en Segoe UI Variable Display, texte en Segoe UI Variable Text.
        public static readonly Police WidgetHeros = new Police(TITRE, 46f, DirectWrite.GRAISSE_LEGERE);
        public static readonly Police WidgetChiffre = new Police(TITRE, 40f, DirectWrite.GRAISSE_DEMI_GRAS);
        public static readonly Police WidgetGrand = new Police(TITRE, 28f, DirectWrite.GRAISSE_DEMI_GRAS);
        public static readonly Police WidgetMoyen = new Police(TITRE, 20f, DirectWrite.GRAISSE_DEMI_GRAS);
        public static readonly Police WidgetTitre = new Police(TEXTE, 13.5f, DirectWrite.GRAISSE_DEMI_GRAS);
        public static readonly Police WidgetTexte = new Police(TEXTE, 13f, DirectWrite.GRAISSE_NORMALE);
        public static readonly Police WidgetGras = new Police(TEXTE, 13f, DirectWrite.GRAISSE_DEMI_GRAS);
        public static readonly Police WidgetLegende = new Police(TEXTE, 11.5f, DirectWrite.GRAISSE_NORMALE);
        public static readonly Police WidgetLegendeGras = new Police(TEXTE, 11.5f, DirectWrite.GRAISSE_DEMI_GRAS);
        public static readonly Police WidgetGlyphe = new Police(ICONES, 14f, DirectWrite.GRAISSE_NORMALE);
        public static readonly Police WidgetGlyphePetit = new Police(ICONES, 11f, DirectWrite.GRAISSE_NORMALE);
        public static readonly Police WidgetGlypheGrand = new Police(ICONES, 22f, DirectWrite.GRAISSE_NORMALE);
        public static readonly Police CalculSaisie = new Police(TEXTE, 12.5f, DirectWrite.GRAISSE_NORMALE);
        public static readonly Police CalculResultat = new Police(TITRE, 22f, DirectWrite.GRAISSE_DEMI_GRAS);
    }
}
