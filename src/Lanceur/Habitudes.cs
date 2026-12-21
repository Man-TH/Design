using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Design.Lanceur
{
    // Applications lancées depuis le lanceur, pour départager deux résultats qui conviennent autant : « w »
    // propose d'abord celui que vous ouvrez. Chaque lancement vaut 1 et perd la moitié de son poids en deux
    // semaines. Reste dans « habitudes.txt » ; supprimer le fichier remet tout à zéro.
    public sealed class Habitudes
    {
        public const double DEMI_VIE_JOURS = 14;
        public const int MAX = 200;

        struct Usage { public double Score; public DateTime Quand; }
        readonly Dictionary<string, Usage> usages = new Dictionary<string, Usage>(StringComparer.OrdinalIgnoreCase);
        readonly string chemin;

        public Habitudes(string dossier)
        {
            chemin = Path.Combine(dossier, "habitudes.txt");
            string[] lignes;
            try { lignes = File.ReadAllLines(chemin); }
            catch (FileNotFoundException) { return; }
            catch (IOException e) { Journal.Erreur("Lanceur : habitudes illisibles : " + e.Message); return; }
            catch (UnauthorizedAccessException e) { Journal.Erreur("Lanceur : habitudes illisibles : " + e.Message); return; }
            foreach (var l in lignes)
            {
                var p = l.Split('\t');
                double s; DateTime q;
                if (p.Length == 3 && double.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out s) && s > 0 && !double.IsInfinity(s)
                    && DateTime.TryParseExact(p[1], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out q))
                    usages[p[2]] = new Usage { Score = s, Quand = q };
            }
        }

        public double Poids(string id, DateTime maintenant)
        {
            Usage u;
            if (id == null || !usages.TryGetValue(id, out u)) return 0;
            // Une horloge reculée ne doit pas gonfler le poids.
            return u.Score * Math.Pow(.5, Math.Max(0, (maintenant.Date - u.Quand.Date).TotalDays) / DEMI_VIE_JOURS);
        }

        public void Noter(string id, DateTime maintenant)
        {
            usages[id] = new Usage { Score = Poids(id, maintenant) + 1, Quand = maintenant.Date };
            var l = new List<KeyValuePair<double, string>>();
            foreach (var u in usages)
                l.Add(new KeyValuePair<double, string>(Poids(u.Key, maintenant), u.Value.Score.ToString("0.###", CultureInfo.InvariantCulture) + "\t" + u.Value.Quand.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "\t" + u.Key));
            l.Sort((a, b) => b.Key.CompareTo(a.Key));
            if (l.Count > MAX) l.RemoveRange(MAX, l.Count - MAX);
            Sauvegarde.EnFond(chemin, l.ConvertAll(k => k.Value), e => Journal.Erreur("Lanceur : habitudes non enregistrées : " + e.Message));
        }
    }
}
