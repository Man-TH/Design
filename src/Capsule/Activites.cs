using System;
using System.Collections.Generic;
using Design.Interface;

namespace Design.Capsule
{
    // Ce que l'île peut montrer. Une activité durable vit autant que sa source (lecture, progression, demande
    // d'attention) ; une alerte passe quelques secondes (notification, volume, disque, capture, copie,
    // réseau).
    public enum Genre { Lecture, Progression, Attention, Volume, Sortie, Disque, Capture, Copie, Notification, Alimentation, Reseau,
        Telechargement, Micro, Ecran, Apparence, Clavier, Radio, Systeme, Installation, Appareil }

    public sealed class Activite
    {
        public Genre Genre;
        public string Cle = "";          // une annonce remplace la précédente de la même source
        public string Titre = "", Detail = "";
        public string Source = "";       // application d'une notification, pour le journal
        public string Glyphe;            // glyphe de Segoe Fluent Icons quand il n'y a pas d'image
        public ImagePixels Image;        // icône d'application, pochette ou vignette
        public bool ImageLarge;          // vignette rectangulaire (vidéo, capture) plutôt qu'icône carrée
        public float Part = -1;          // progression ou niveau, de 0 à 1 ; -1 : sans
        public bool Erreur, Pause;       // progression en erreur ou en pause
        public DateTime Debut;
        public DateTime Des;             // pas montrée avant cet instant : une progression d'une demi-seconde ferait clignoter l'île
        public DateTime Fin = DateTime.MaxValue;   // alerte : instant où elle se retire ; durable : jamais
        public bool Etendue;             // bannière ; sinon en compacte, plus discrète
        public bool SansBouton;          // bannière cliquable en entier, sans bouton « Ouvrir »
        public Action Ouvrir;            // clic sur l'activité
        public Action Afficher;          // second bouton (« Afficher » dans l'Explorateur)
        public bool Barre;               // pictogramme barré : coupé, désactivé
        public bool Discrete;            // listée dans l'île ouverte, jamais montrée en compacte (micro en usage)

        public bool EstAlerte { get { return Fin != DateTime.MaxValue; } }
    }

    // Ce que l'île montre à un instant : sa forme, l'activité principale, deux autres au plus en bulles, et
    // l'alerte en cours.
    public sealed class Presentation
    {
        public EtatCapsule Etat;
        public Activite Principale, Alerte;
        public readonly List<Activite> Secondaires = new List<Activite>();
    }

    // Choix de l'activité montrée. Par ordre de priorité : lecture en cours, progression, demande
    // d'attention, lecture en pause récente ; à égalité, la plus récente.
    public static class Activites
    {
        public const int SECONDAIRES_MAX = 2, RECENTS_MAX = 20;
        public static readonly TimeSpan PauseGardee = TimeSpan.FromMinutes(3);   // lecture en pause encore montrée
        public static readonly TimeSpan ProgressionInstallee = TimeSpan.FromMilliseconds(800);   // une progression plus courte n'est jamais montrée

        public static int Rang(Activite a)
        {
            switch (a.Genre)
            {
                case Genre.Lecture: return a.Pause ? 4 : 0;
                case Genre.Progression: case Genre.Installation: return 2;
                case Genre.Attention: case Genre.Systeme: return 3;
                default: return 5;
            }
        }

        // Activités durables par priorité, puis de la plus récente à la plus ancienne.
        public static List<Activite> Trier(IEnumerable<Activite> durables)
        {
            var l = new List<Activite>();
            foreach (var a in durables) if (a != null && !a.EstAlerte) l.Add(a);
            l.Sort((x, y) => { int r = Rang(x).CompareTo(Rang(y)); return r != 0 ? r : y.Debut.CompareTo(x.Debut); });
            return l;
        }

        // Rien en plein écran. Une alerte passe devant tout le reste ; sinon la première activité durable, et
        // les suivantes en bulles.
        public static Presentation Presenter(IEnumerable<Activite> durables, Activite alerte, DateTime maintenant, bool pleinEcran, bool ouverte)
        {
            var p = new Presentation();
            var triees = Trier(durables);
            if (alerte != null && alerte.Fin <= maintenant) alerte = null;
            p.Alerte = alerte;
            if (pleinEcran) { p.Etat = EtatCapsule.Cachee; return p; }
            triees.RemoveAll(a => a.Discrete || a.Des > maintenant);
            if (ouverte) { p.Etat = EtatCapsule.Ouverte; if (triees.Count > 0) p.Principale = triees[0]; return p; }
            if (alerte != null) { p.Etat = alerte.Etendue ? EtatCapsule.Alerte : EtatCapsule.Compacte; p.Principale = alerte; return p; }
            if (triees.Count == 0) { p.Etat = EtatCapsule.Vide; return p; }
            p.Principale = triees[0];
            p.Etat = triees[0].Genre == Genre.Lecture ? EtatCapsule.Lecture : EtatCapsule.Compacte;
            for (int i = 1; i < triees.Count && p.Secondaires.Count < SECONDAIRES_MAX; i++) p.Secondaires.Add(triees[i]);
            return p;
        }

        // Prochain moment où l'affichage change de lui-même (fin d'une alerte, pause trop longue, progression installée) ;
        // DateTime.MaxValue si aucun.
        public static DateTime ProchainChangement(IEnumerable<Activite> durables, Activite alerte, DateTime maintenant)
        {
            var t = DateTime.MaxValue;
            if (alerte != null && alerte.Fin > maintenant) t = alerte.Fin;
            foreach (var a in durables)
            {
                if (a == null) continue;
                if (a.Des > maintenant && a.Des < t) t = a.Des;
                if (a.Genre == Genre.Lecture && a.Pause && a.Debut + PauseGardee > maintenant && a.Debut + PauseGardee < t) t = a.Debut + PauseGardee;
            }
            return t;
        }

        // Passé ce délai, une lecture en pause disparaît de l'île.
        public static bool PauseVisible(DateTime depuis, DateTime maintenant) { return maintenant - depuis < PauseGardee; }

        // Durée d'une alerte : le temps de la lire.
        public static TimeSpan Duree(Genre g)
        {
            switch (g)
            {
                case Genre.Volume: return TimeSpan.FromMilliseconds(1500);
                case Genre.Copie: return TimeSpan.FromMilliseconds(1600);
                case Genre.Sortie: case Genre.Disque: return TimeSpan.FromSeconds(4);
                case Genre.Capture: case Genre.Telechargement: return TimeSpan.FromSeconds(5);
                case Genre.Micro: case Genre.Clavier: case Genre.Radio: case Genre.Apparence: return TimeSpan.FromMilliseconds(2200);
                case Genre.Notification: case Genre.Systeme: case Genre.Appareil: return TimeSpan.FromSeconds(6);   // le temps de lire deux lignes
                default: return TimeSpan.FromSeconds(4);
            }
        }

        // Vrai si l'alerte reste dans les activités récentes : notifications, avertissements, et tout ce qui
        // ouvre quelque chose (capture, téléchargement, disque). Une copie n'y entre jamais, elle peut être
        // privée.
        public static bool Memorable(Activite a)
        {
            if (a == null || a.Genre == Genre.Copie) return false;
            return a.Ouvrir != null || a.Genre == Genre.Notification || a.Genre == Genre.Systeme;
        }

        // Ajoute une alerte aux récentes. Elle remplace la même annonce déjà présente ; RECENTS_MAX au plus.
        public static void Retenir(List<Activite> recents, Activite a)
        {
            if (!Memorable(a)) return;
            recents.RemoveAll(r => r.Genre == a.Genre && r.Titre == a.Titre && r.Detail == a.Detail);
            recents.Insert(0, a);
            if (recents.Count > RECENTS_MAX) recents.RemoveRange(RECENTS_MAX, recents.Count - RECENTS_MAX);
        }

        // Liste de l'île ouverte : les activités en cours, puis les récentes.
        public static List<Activite> Lister(IEnumerable<Activite> durables, IEnumerable<Activite> recents)
        {
            var l = Trier(durables);
            foreach (var r in recents) if (r != null) l.Add(r);
            return l;
        }

        // Première ligne visible, bornée pour que la fin de la liste reste en bas de l'île.
        public static int Defilement(int voulu, int n, int lignes)
        {
            return Math.Max(0, Math.Min(voulu, n - lignes));
        }

        // Âge d'une activité : « maintenant », « 12 min », l'heure du jour, « hier », puis la date.
        public static string Age(DateTime debut, DateTime maintenant)
        {
            var e = maintenant - debut;
            if (e < TimeSpan.FromMinutes(1)) return Langue.T("maintenant", "now");
            if (e < TimeSpan.FromHours(1)) return (int)e.TotalMinutes + " min";
            if (debut.Date == maintenant.Date) return Langue.HeureMinute(debut);
            if (debut.Date == maintenant.Date.AddDays(-1)) return Langue.T("hier", "yesterday");
            return debut.ToString(Langue.JourMois, Langue.Culture);
        }

        // Pourcentage arrondi vers le bas, pour ne pas annoncer « 100 % » avant la fin.
        public static string Pourcent(float part)
        {
            if (part < 0) return "";
            int p = (int)Math.Floor(Math.Max(0, Math.Min(1, part)) * 100 + 1e-4);
            return p + Langue.PourCent;
        }
    }
}
