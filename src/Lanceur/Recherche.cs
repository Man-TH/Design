using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Design.Lanceur
{
    public sealed class EntreeLanceur
    {
        public string Id, Nom, Cle;   // Cle : nom sans accents ni majuscules
        public string Mots = "";      // synonymes, cherchés après le nom
        public string Dossier;        // dossier du menu Démarrer, ou null
        public string Application, Icone;   // fenêtre ouverte : nom de son application, et de quoi lire son icône
        public List<EntreeLanceur> Membres;   // applications d'une tuile dossier ; null pour une application
        public EntreeLanceur(string id, string nom) { Id = id; Nom = nom; Cle = Recherche.Cle(nom); }
        public EntreeLanceur(string id, string nom, string mots) : this(id, nom) { Mots = Recherche.Cle(mots); }
        public bool EstDossier { get { return Membres != null; } }
    }

    // Recherche du lanceur : clé, rang des résultats, ordre alphabétique et sélection au clavier.
    public static class Recherche
    {
        // « Éditeur de Texte » devient « editeur de texte ».
        public static string Cle(string texte)
        {
            if (string.IsNullOrEmpty(texte)) return "";
            var d = texte.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(d.Length);
            bool espace = false;
            foreach (char c in d)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                if (char.IsWhiteSpace(c)) { if (sb.Length > 0 && !espace) { sb.Append(' '); espace = true; } continue; }
                sb.Append(char.ToLowerInvariant(c)); espace = false;
            }
            return sb.ToString().TrimEnd();
        }

        // Rang d'un nom : 0 s'il commence par la recherche, 1 si un de ses mots commence par elle, 2 s'il la
        // contient, -1 sinon. Tous les mots cherchés doivent y être.
        public static int Rang(string cleNom, string cleRecherche)
        {
            if (cleRecherche.Length == 0) return 0;
            if (cleNom.StartsWith(cleRecherche, StringComparison.Ordinal)) return 0;
            if (cleNom.Contains(" " + cleRecherche)) return 1;
            if (cleNom.Contains(cleRecherche)) return 2;
            var mots = cleRecherche.Split(' ');
            bool tous = mots.Length >= 2;
            foreach (var m in mots) if (!cleNom.Contains(m)) { tous = false; break; }
            if (tous) return 2;
            // Compare sans tirets, espaces ni apostrophes, depuis le début d'un mot : « wifi » trouve «
            // Wi-Fi ».
            string r = Serre(cleRecherche);
            if (r.Length == 0) return -1;
            for (int k = 0; k < cleNom.Length; k++)
            {
                if (k > 0 && cleNom[k - 1] != ' ') continue;
                if (Serre(cleNom.Substring(k)).StartsWith(r, StringComparison.Ordinal)) return k == 0 ? 0 : 1;
            }
            return -1;
        }

        static string Serre(string cle)
        {
            var sb = new StringBuilder(cle.Length);
            foreach (char c in cle) if (c != ' ' && c != '-' && c != '\'' && c != '\u2019' && c != '.') sb.Append(c);
            return sb.ToString();
        }

        // Rang d'une entrée : celui de son nom, sinon 3 ou 4 si un synonyme commence par la recherche. Un
        // synonyme qui la contient seulement ne compte pas, sans quoi « son » trouverait «
        // personnalisation ».
        public static int Rang(EntreeLanceur e, string cleRecherche)
        {
            int r = Rang(e.Cle, cleRecherche);
            if (r >= 0 || e.Mots.Length == 0) return r;
            r = Rang(e.Mots, cleRecherche);
            return r < 0 || r > 1 ? -1 : r + 3;
        }

        // Résultats par rang, puis par ordre alphabétique, sans doublon.
        public static List<EntreeLanceur> Filtrer(List<EntreeLanceur> toutes, string recherche) { return Filtrer(toutes, recherche, null); }

        // Idem, l'habitude départageant les résultats de même rang.
        public static List<EntreeLanceur> Filtrer(List<EntreeLanceur> toutes, string recherche, Func<string, double> poids)
        {
            string c = Cle(recherche);
            var trouvees = new List<KeyValuePair<int, EntreeLanceur>>();
            var usage = new Dictionary<string, double>();
            var vus = new HashSet<string>();
            foreach (var e in toutes)
            {
                int r = Rang(e, c);
                if (r < 0 || !vus.Add(e.Id)) continue;
                trouvees.Add(new KeyValuePair<int, EntreeLanceur>(r, e));
                usage[e.Id] = poids == null ? 0 : poids(e.Id);
            }
            trouvees.Sort((a, b) =>
            {
                if (a.Key != b.Key) return a.Key.CompareTo(b.Key);
                int u = usage[b.Value.Id].CompareTo(usage[a.Value.Id]);
                return u != 0 ? u : string.CompareOrdinal(a.Value.Cle, b.Value.Cle);
            });
            return trouvees.ConvertAll(k => k.Value);
        }

        // Ordre alphabétique sans accents ni majuscules, sans doublon.
        public static List<EntreeLanceur> Alphabetique(List<EntreeLanceur> toutes) { return Filtrer(toutes, ""); }

        // Accueil : un dossier du menu Démarrer qui contient au moins DOSSIER_MIN applications devient une
        // tuile ; les autres applications restent seules. Tout est de A à Z.
        public const int DOSSIER_MIN = 2;
        public const string PREFIXE_DOSSIER = "dossier:";
        public static List<EntreeLanceur> Accueil(List<EntreeLanceur> toutes)
        {
            var groupes = new Dictionary<string, List<EntreeLanceur>>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in toutes)
            {
                if (e.Dossier == null) continue;
                List<EntreeLanceur> g;
                if (!groupes.TryGetValue(e.Dossier, out g)) groupes[e.Dossier] = g = new List<EntreeLanceur>();
                g.Add(e);
            }
            var l = new List<EntreeLanceur>();
            var faits = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in toutes)
            {
                List<EntreeLanceur> g;
                if (e.Dossier == null || !groupes.TryGetValue(e.Dossier, out g) || Alphabetique(g).Count < DOSSIER_MIN) { l.Add(e); continue; }
                if (!faits.Add(e.Dossier)) continue;
                l.Add(new EntreeLanceur(PREFIXE_DOSSIER + e.Dossier, e.Dossier) { Membres = Alphabetique(g) });
            }
            return Alphabetique(l);
        }

        // Déplacement au clavier : une grille d'applications, puis une liste. Haut et bas changent de rangée
        // dans la grille et de ligne dans la liste.
        public const int VK_GAUCHE = 0x25, VK_HAUT = 0x26, VK_DROITE = 0x27, VK_BAS = 0x28;
        public static int Deplacer(int selection, int grille, int liste, int colonnes, int vk)
        {
            int n = grille + liste;
            if (n == 0) return 0;
            int s = Math.Max(0, Math.Min(n - 1, selection)), r = s;
            if (vk == VK_DROITE) r = s + 1;
            else if (vk == VK_GAUCHE) r = s - 1;
            else if (vk == VK_BAS) r = s < grille ? (s + colonnes < grille ? s + colonnes : (liste > 0 ? grille : s)) : s + 1;
            else if (vk == VK_HAUT) r = s < grille ? (s - colonnes >= 0 ? s - colonnes : s) : (s == grille && grille > 0 ? (grille - 1) / colonnes * colonnes : s - 1);
            return Math.Max(0, Math.Min(n - 1, r));
        }
    }
}
