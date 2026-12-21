using System;
using System.Collections.Generic;
using System.IO;

namespace Design.Natif
{
    public sealed class Document
    {
        public string Nom, Chemin;
        public string Affiche;   // dossier tel que l'Explorateur le nomme (traduit), s'il est connu
        public DateTime Quand;
    }

    // Documents récents, d'après le dossier « Récent » de Windows : les plus récents d'abord, sans les
    // dossiers, les programmes ni les fichiers disparus.
    public static class Recents
    {
        static readonly HashSet<string> Exclues = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".exe", ".lnk", ".url", ".tmp", ".ini", ".dll" };

        public static string Dossier { get { return Environment.GetFolderPath(Environment.SpecialFolder.Recent); } }

        public static List<Document> Lire(int nombre)
        {
            var l = new List<Document>();
            FileInfo[] liens;
            try { liens = new DirectoryInfo(Dossier).GetFiles("*.lnk"); }
            catch (Exception) { return l; }
            Array.Sort(liens, (a, b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
            var vus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in liens)
            {
                if (l.Count >= nombre) break;
                // Le raccourci porte le nom du document (« Rapport.xlsx.lnk »). Sans extension, c'est un
                // dossier : inutile de lire la cible.
                string nom = Path.GetFileNameWithoutExtension(f.Name);
                if (!Retenu(nom)) continue;
                string cible = Applications.CibleDuRaccourci(f.FullName);
                if (cible == null || !File.Exists(cible) || !vus.Add(cible)) continue;
                l.Add(new Document { Nom = Path.GetFileName(cible), Chemin = cible, Quand = f.LastWriteTime });
            }
            return l;
        }

        // Vrai si le nom du raccourci porte l'extension d'un document.
        public static bool Retenu(string nom)
        {
            string ext = Path.GetExtension(nom ?? "");
            return ext.Length > 1 && !Exclues.Contains(ext);
        }

        // « à l'instant », « il y a 5 min », « il y a 3 h », « hier », « lun. 14 », « 02/11 ».
        public static string Depuis(DateTime quand, DateTime maintenant)
        {
            var d = maintenant - quand;
            if (d < TimeSpan.FromMinutes(1)) return Langue.T("à l’instant", "just now");
            if (d < TimeSpan.FromHours(1)) return Langue.T("il y a " + (int)d.TotalMinutes + " min", (int)d.TotalMinutes + " min ago");
            if (quand.Date == maintenant.Date) return Langue.T("il y a " + (int)d.TotalHours + " h", (int)d.TotalHours + " h ago");
            if (quand.Date == maintenant.Date.AddDays(-1)) return Langue.T("hier", "yesterday");
            if (maintenant.Date - quand.Date < TimeSpan.FromDays(7)) return quand.ToString("ddd d", Langue.Culture);
            return quand.ToString(Langue.JourMois, Langue.Culture);
        }
    }
}
