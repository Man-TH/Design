using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Design
{
    // Réglages de l'utilisateur, une ligne « clé=valeur » chacun. Lus une fois, écrits à chaque changement.
    public static class Reglages
    {
        static readonly object verrou = new object();
        static volatile Dictionary<string, string> valeurs;
        static string Chemin { get { return Path.Combine(Journal.Dossier, "reglages.txt"); } }

        static Dictionary<string, string> Valeurs
        {
            get
            {
                if (valeurs != null) return valeurs;
                lock (verrou)
                {
                    if (valeurs != null) return valeurs;
                    try { return valeurs = Charger(); }
                    catch (IOException e) { Journal.Erreur("Réglages illisibles : " + e.Message); }
                    catch (UnauthorizedAccessException e) { Journal.Erreur("Réglages illisibles : " + e.Message); }
                    return new Dictionary<string, string>();
                }
            }
        }

        static Dictionary<string, string> Charger()
        {
            var d = new Dictionary<string, string>();
            try { foreach (var l in File.ReadAllLines(Chemin)) Lire(l, d); }
            catch (FileNotFoundException) { }   // premier démarrage
            return d;
        }

        public static void Lire(string ligne, Dictionary<string, string> dans)
        {
            int i = ligne.IndexOf('=');
            if (i > 0 && !ligne.StartsWith("#")) dans[ligne.Substring(0, i).Trim()] = ligne.Substring(i + 1).Trim();
        }

        public static int Entier(string cle, int defaut)
        {
            string v; int n;
            return Valeurs.TryGetValue(cle, out v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? n : defaut;
        }

        public static string Texte(string cle, string defaut)
        {
            string v;
            return Valeurs.TryGetValue(cle, out v) ? v : defaut;
        }

        public static void Ecrire(string cle, int valeur) { Ecrire(cle, valeur.ToString(CultureInfo.InvariantCulture)); }

        public static void Ecrire(string cle, string valeur)
        {
            try
            {
                lock (verrou)
                {
                    var d = valeurs == null ? Charger() : new Dictionary<string, string>(valeurs);
                    string actuelle;
                    if (d.TryGetValue(cle, out actuelle) && actuelle == valeur) return;
                    d[cle] = valeur;
                    var lignes = new List<string>();
                    foreach (var p in d) lignes.Add(p.Key + "=" + p.Value);
                    valeurs = d;
                    // Un enregistrement refusé fait relire le fichier : le réglage affiché reste celui qui est gardé.
                    Sauvegarde.EnFond(Chemin, lignes, e => { lock (verrou) valeurs = null; NonEnregistre(e); });
                }
            }
            catch (IOException e) { NonEnregistre(e); }
            catch (UnauthorizedAccessException e) { NonEnregistre(e); }
        }

        static void NonEnregistre(Exception e) { Journal.Echouer(Langue.T("Réglage de Design non enregistré", "Design setting not saved"), e.Message); }
    }
}
