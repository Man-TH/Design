using System;
using System.Collections.Generic;
using System.IO;
using Design.Natif;

namespace Design.Dock
{
    public sealed class ElementDock
    {
        public string Id;        // identifiant d'application, ou chemin d'exécutable
        public string Cible;     // exécutable lancé, pour rattacher les fenêtres qui ne déclarent pas d'identifiant
        public bool Epingle;
        public int Section;      // ContenuDock.GAUCHE ou ContenuDock.PRINCIPALE
        public readonly List<FenetreApp> Fenetres = new List<FenetreApp>();
    }

    // Contenu du dock, en deux sections. À gauche, des épingles à portée d'un droitier. À droite, les
    // épingles principales, puis les applications ouvertes non épinglées dans leur ordre d'apparition.
    // « dock.txt » contient un identifiant par ligne, avec une ligne « | » entre les deux sections ; sans elle,
    // tout est dans la principale. Au premier lancement, on reprend les épingles de la barre des tâches.
    public static class ContenuDock
    {
        public const int PRINCIPALE = 0, GAUCHE = 1;   // sans section : la principale
        public const string SEPARATION = "|";

        static string Chemin { get { return Path.Combine(Journal.Dossier, "dock.txt"); } }

        public static List<string> LireEpingles()
        {
            try
            {
                if (File.Exists(Chemin)) return Lignes(File.ReadAllLines(Chemin));
                var l = Applications.EpinglesWindows();
                Enregistrer(l);
                return l;
            }
            catch (IOException e) { Journal.Erreur("Épingles du dock illisibles : " + e.Message); return new List<string>(); }
        }

        public static List<string> Lignes(IEnumerable<string> lignes)
        {
            var l = new List<string>();
            foreach (var brute in lignes)
            {
                string s = brute.Trim();
                if (s.Length > 0 && !s.StartsWith("#") && !l.Contains(s)) l.Add(s);
            }
            return l;
        }

        // Section de chaque épingle, d'après la ligne de séparation.
        public static void Sections(List<string> ids, out List<string> gauche, out List<string> principale)
        {
            gauche = new List<string>(); principale = new List<string>();
            int s = ids.IndexOf(SEPARATION);
            for (int i = 0; i < ids.Count; i++)
                if (i != s) (s >= 0 && i < s ? gauche : principale).Add(ids[i]);
        }

        public static List<string> Joindre(List<string> gauche, List<string> principale)
        {
            var l = new List<string>(gauche);
            l.Add(SEPARATION);
            l.AddRange(principale);
            return Lignes(l);
        }

        public static void Enregistrer(List<string> epingles)
        {
            Sauvegarde.EnFond(Chemin, new List<string>(epingles), e => Journal.Echouer(Langue.T("Dock non enregistré", "Dock not saved"), e.Message));
        }

        // Épingles à dessiner. Demander sa cible à Windows prend une vingtaine de millisecondes : on garde celle des
        // épingles déjà connues.
        public static List<ElementDock> Epingles(List<string> ids, List<ElementDock> connues, Func<string, string> cible)
        {
            List<string> gauche, principale;
            Sections(ids, out gauche, out principale);
            var l = new List<ElementDock>();
            foreach (var section in new[] { GAUCHE, PRINCIPALE })
                foreach (var id in section == GAUCHE ? gauche : principale)
                {
                    var c = connues.Find(e => string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase));
                    l.Add(new ElementDock { Id = id, Cible = c != null ? c.Cible : cible(id), Epingle = true, Section = section });
                }
            return l;
        }

        // Ordre du dock : épingles de gauche, épingles principales, puis applications ouvertes non épinglées.
        public static List<ElementDock> Ranger(IEnumerable<ElementDock> tous)
        {
            var t = new List<ElementDock>(tous);
            var l = t.FindAll(e => e.Epingle && e.Section == GAUCHE);
            l.AddRange(t.FindAll(e => e.Epingle && e.Section != GAUCHE));
            l.AddRange(t.FindAll(e => !e.Epingle));
            return l;
        }

        // Rattache chaque fenêtre à une épingle, par identifiant puis par exécutable. Les autres forment un
        // élément par application, au bout du dock.
        public static List<ElementDock> Composer(List<ElementDock> epingles, IEnumerable<FenetreApp> fenetres)
        {
            var resultat = new List<ElementDock>();
            foreach (var e in epingles) resultat.Add(new ElementDock { Id = e.Id, Cible = e.Cible, Epingle = true, Section = e.Section });
            var triees = new List<FenetreApp>(fenetres);
            triees.Sort((a, b) => a.RangApp != b.RangApp ? a.RangApp.CompareTo(b.RangApp) : a.Arrivee.CompareTo(b.Arrivee));
            foreach (var f in triees)
            {
                ElementDock cible = null;
                if (f.Id != null) cible = resultat.Find(e => string.Equals(e.Id, f.Id, StringComparison.OrdinalIgnoreCase));
                if (cible == null && f.Exe != null) cible = resultat.Find(e => e.Epingle && Chemins.MemeChemin(e.Cible, f.Exe));
                if (cible == null)
                {
                    string id = f.Id ?? f.Exe;
                    if (id == null) continue;
                    cible = resultat.Find(e => !e.Epingle && string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase));
                    if (cible == null) { cible = new ElementDock { Id = id, Cible = f.Exe, Section = PRINCIPALE }; resultat.Add(cible); }
                }
                cible.Fenetres.Add(f);
            }
            return Ranger(resultat);
        }

        // Nombre d'éléments de la section de gauche, toujours en tête de la liste.
        public static int NombreAGauche(List<ElementDock> visibles)
        {
            int n = 0;
            foreach (var e in visibles) if (e != null && e.Section == GAUCHE) n++;
            return n;
        }

        // Rang où un dépôt range « deplace » (null s'il vient de Windows) dans la liste visible sans lui. Il
        // reste parmi les épingles de la section, puisque les applications ouvertes non épinglées restent au
        // bout. Une application ouverte reposée parmi elles y reste ; « Reste » le signale. Le dessin de la
        // case vide et le rangement utilisent tous deux cette méthode, pour que l'élément tombe là où la case
        // s'ouvrait.
        public static int RangDuDepot(List<ElementDock> sans, ElementDock deplace, int rang, int section, out bool reste)
        {
            int n = NombreAGauche(sans), fin = n;
            while (fin < sans.Count && sans[fin] != null && sans[fin].Epingle) fin++;
            reste = deplace != null && !deplace.Epingle && section != GAUCHE && rang > fin;
            if (reste) return Math.Min(sans.Count, rang);
            return section == GAUCHE ? Math.Max(0, Math.Min(n, rang)) : Math.Max(n, Math.Min(fin, rang));
        }

        // Épingle l'élément au rang « rang » de la section visée. Rend les épingles à enregistrer, séparateur
        // compris.
        public static List<string> Ordonner(List<ElementDock> visibles, string id, int rang, int section)
        {
            var sans = visibles.FindAll(e => e != null && !string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase));
            var deplace = visibles.Find(e => e != null && string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase));
            bool reste;
            int r = RangDuDepot(sans, deplace, rang, section, out reste), n = NombreAGauche(sans);
            var gauche = new List<string>(); var principale = new List<string>();
            for (int i = 0; i < sans.Count; i++)
            {
                if (!reste && i == r) (section == GAUCHE ? gauche : principale).Add(id);
                if (sans[i].Epingle) (i < n ? gauche : principale).Add(sans[i].Id);
            }
            if (!reste && r >= sans.Count) (section == GAUCHE ? gauche : principale).Add(id);
            return Joindre(gauche, principale);
        }

        // « Garder dans le Dock » : épingle au bout de la section principale.
        public static List<string> Garder(List<ElementDock> visibles, string id)
        {
            return Ordonner(visibles, id, visibles.FindAll(e => e.Epingle).Count, PRINCIPALE);
        }

        // Rang d'insertion : nombre de cases dont le centre est avant le point. Ouvrir la case vide écarte
        // les voisines d'une demi-case de chaque côté, donc le rang reste stable.
        public static int RangParCentres(float[] x, float c, float point)
        {
            int r = 0;
            foreach (var g in x) if (g + c / 2f < point) r++;
            return r;
        }

        // Section visée par un point, selon le côté du séparateur.
        public static int SectionDuPoint(float separateur, float point) { return point < separateur ? GAUCHE : PRINCIPALE; }

        public enum Bascule { Montrer, Garder, Differer }

        // Que faire au survol d'une case quand l'aperçu d'une autre application est ouvert (apercuDe) : on le
        // garde le temps du délai de bascule, pour laisser la souris le rejoindre en traversant le dock.
        public static Bascule SurvolPendantApercu(string apercuDe, string survole, bool corbeille)
        {
            if (apercuDe == null) return Bascule.Montrer;
            if (survole == apercuDe) return Bascule.Garder;
            if (corbeille || survole != null) return Bascule.Differer;
            return Bascule.Montrer;
        }

        // Place d'un élément dessiné dans la liste courante, -1 s'il n'y est plus. Par identifiant : chaque changement de
        // fenêtre refait la liste avec des objets neufs, même quand l'image reste la même.
        public static int Rang(List<ElementDock> elements, ElementDock dessine)
        {
            return elements.FindIndex(e => string.Equals(e.Id, dessine.Id, StringComparison.OrdinalIgnoreCase));
        }

        // Résumé de ce qui se voit. Le dock ne se redessine que s'il change.
        public static string Signature(List<ElementDock> elements)
        {
            var s = new System.Text.StringBuilder();
            foreach (var e in elements) s.Append(e.Id).Append(e.Section).Append(e.Epingle ? '*' : '-').Append(e.Fenetres.Count).Append('|');
            return s.ToString();
        }
    }
}
