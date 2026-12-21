using System;
using System.IO;
using System.Text;
using Design.Natif;

namespace Design.Widgets
{
    // Outils communs : surveiller un dossier, ouvrir un fichier texte dans le Bloc-notes en le créant au
    // besoin.
    public static class Veille
    {
        public static FileSystemWatcher Dossier(string dossier, string filtre, Action change)
        {
            try
            {
                if (!Directory.Exists(dossier)) return null;
                var v = new FileSystemWatcher(dossier, filtre) { NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size };
                FileSystemEventHandler h = delegate { change(); };
                v.Created += h; v.Changed += h; v.Deleted += h;
                v.Renamed += delegate { change(); };
                v.EnableRaisingEvents = true;
                return v;
            }
            catch (Exception e) { Journal.Erreur("Widgets : dossier non surveillé (" + dossier + ") : " + e.Message); return null; }
        }

        public static void Arreter(ref FileSystemWatcher v) { if (v != null) { v.Dispose(); v = null; } }

        public static void Editer(string chemin, string modele)
        {
            try
            {
                if (!File.Exists(chemin)) Sauvegarde.Texte(chemin, modele ?? "", true, true);
                Lancement.Ouvrir(new System.Diagnostics.ProcessStartInfo("notepad.exe", "\"" + chemin + "\"") { UseShellExecute = true }, Langue.T("Bloc-notes", "Notepad"));
            }
            catch (Exception e) { Journal.Echouer(Langue.T("Ouverture impossible de ", "Could not open ") + Path.GetFileName(chemin), e.Message); }
        }

        public static string[] Lignes(string chemin)
        {
            try { return File.Exists(chemin) ? File.ReadAllLines(chemin, Encoding.UTF8) : new string[0]; }
            catch (IOException) { return null; }   // en cours d'écriture : relu au prochain avis
        }

        // « 2 h 05 », « 45 min ».
        public static string Duree(TimeSpan t)
        {
            int m = (int)Math.Round(t.TotalMinutes);
            return m >= 60 ? (m / 60) + Langue.T(" h ", "h ") + (m % 60).ToString("00") + Langue.T("", "m") : m + " min";
        }
    }
}
