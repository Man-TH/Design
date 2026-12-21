using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.IO;
using System.Text;

namespace Design.Natif
{
    // Recherche de fichiers par nom dans l'index de Windows (fournisseur OLE DB de Windows Search), limitée
    // au dossier de l'utilisateur. Une requête prend de 50 à 200 ms : à appeler hors du fil de l'interface.
    public static class IndexWindows
    {
        const string CONNEXION = "Provider=Search.CollatorDSO;Extended Properties='Application=Windows';";

        // Les plus récemment modifiés d'abord, sans AppData, fichiers en point, raccourcis ni programmes. Le
        // texte est échappé (apostrophe doublée, jokers de LIKE entre crochets). System.ItemUrl donne le
        // chemin réel ; le dossier traduit (« Images » pour « Pictures ») ne sert qu'à l'affichage.
        public static string Requete(string texte, string dossier, int nombre)
        {
            var t = new StringBuilder();
            foreach (char c in (texte ?? "").Trim())
            {
                if (c == '\'') t.Append("''");
                else if (c == '%' || c == '_' || c == '[') t.Append('[').Append(c).Append(']');
                else if (!char.IsControl(c)) t.Append(c);
            }
            string portee = (dossier ?? "").Replace('\\', '/').Replace("'", "''");
            return "SELECT TOP " + nombre + " System.ItemNameDisplay, System.ItemUrl, System.DateModified, System.ItemFolderPathDisplay FROM SystemIndex" +
                   " WHERE SCOPE='file:" + portee + "' AND System.ItemNameDisplay LIKE '%" + t + "%'" +
                   " AND NOT System.ItemUrl LIKE 'file:" + portee + "/AppData/%' AND NOT System.ItemNameDisplay LIKE '.%'" +
                   " AND System.FileExtension <> '.lnk' AND System.FileExtension <> '.exe' AND System.FileExtension <> '.url'" +
                   " ORDER BY System.DateModified DESC";
        }

        // Rend au plus « nombre » éléments. Liste vide si le service est arrêté ; l'échec va au journal.
        public static List<Document> Chercher(string texte, int nombre)
        {
            var l = new List<Document>();
            if (string.IsNullOrEmpty((texte ?? "").Trim())) return l;
            string dossier = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            try
            {
                using (var c = new OleDbConnection(CONNEXION))
                {
                    c.Open();
                    using (var cmd = c.CreateCommand())
                    {
                        cmd.CommandText = Requete(texte, dossier, nombre);
                        using (var r = cmd.ExecuteReader())
                        {
                            while (r.Read())
                            {
                                string chemin = Chemin(r.IsDBNull(1) ? null : r.GetString(1));
                                if (chemin == null) continue;
                                l.Add(new Document
                                {
                                    Nom = r.IsDBNull(0) ? Path.GetFileName(chemin) : r.GetString(0),
                                    Chemin = chemin,
                                    Quand = r.IsDBNull(2) ? DateTime.MinValue : Convert.ToDateTime(r.GetValue(2)).ToLocalTime(),
                                    Affiche = r.IsDBNull(3) ? null : r.GetString(3),
                                });
                            }
                        }
                    }
                }
            }
            catch (Exception e) { Journal.Erreur("Index de Windows : recherche impossible : " + e.Message); }
            return l;
        }

        // « file:C:/Users/Moi/a b.txt » → « C:\Users\Moi\a b.txt » ; null pour une autre adresse.
        public static string Chemin(string url)
        {
            if (url == null || !url.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) return null;
            string c = url.Substring(5).Replace('/', '\\');
            return c.Length > 2 && c[1] == ':' ? c : null;
        }
    }
}
