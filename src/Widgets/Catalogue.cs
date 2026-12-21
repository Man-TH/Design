using System.Collections.Generic;
using Design.Capsule;

namespace Design.Widgets
{
    // Tous les widgets, dans l'ordre de la galerie.
    public static class Catalogue
    {
        // Familles de la galerie. Un widget oublié ici paraît quand même, sous « Autres ».
        public static readonly KeyValuePair<string, string[]>[] Familles =
        {
            new KeyValuePair<string, string[]>(Langue.T("Journée", "Day"), new[] { "calendrier", "meteo", "astre", "agenda", "rappels", "notes", "horloge", "progression", "compte" }),
            new KeyValuePair<string, string[]>(Langue.T("Médias et notifications", "Media and notifications"), new[] { "lecture", "photo", "notifications", "tempsecran" }),
            new KeyValuePair<string, string[]>(Langue.T("Outils", "Tools"), new[] { "raccourcis", "palette", "calcul", "bureaux", "fichiers", "courriels", "corbeille" }),
            new KeyValuePair<string, string[]>("Machine", new[] { "poste", "activite", "reseau", "gourmandes", "batteries" }),
        };

        // Widgets rangés par famille ; « Autres » en dernier s'il en reste.
        public static List<KeyValuePair<string, List<Widget>>> ParFamille(List<Widget> tous)
        {
            var l = new List<KeyValuePair<string, List<Widget>>>();
            var ranges = new HashSet<string>();
            foreach (var f in Familles)
            {
                var membres = new List<Widget>();
                foreach (var k in f.Value) { var w = tous.Find(x => x.Cle == k); if (w != null && ranges.Add(k)) membres.Add(w); }
                if (membres.Count > 0) l.Add(new KeyValuePair<string, List<Widget>>(f.Key, membres));
            }
            var autres = tous.FindAll(x => !ranges.Contains(x.Cle));
            if (autres.Count > 0) l.Add(new KeyValuePair<string, List<Widget>>(Langue.T("Autres", "Other"), autres));
            return l;
        }

        public static List<Widget> Tous(Ile ile)
        {
            string d = Journal.Dossier;
            return new List<Widget>
            {
                new CalendrierDuMois(), new MeteoDuJour(), new SoleilEtLune(), new Agenda(), new Rappels(d), new Notes(d),
                new Horloge(), new Progression(), new CompteARebours(d), new LectureEnCours(ile),
                new PhotoDuJour(), new Raccourcis(d), new Palette(), new Calculatrice(), new Bureaux(),
                new EtatPoste(), new Activite(), new DebitReseau(), new Fichiers(), new Courriels(), new AppsGourmandes(),
                new Appareils(), new Corbeille(), new TempsEcran(d), new NotificationsDuJour(ile),
            };
        }
    }
}
