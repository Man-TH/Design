using System;
using System.IO;

namespace Design
{
    // Journal local : erreurs et événements utiles au diagnostic. Il reste sur le PC.
    public static class Journal
    {
        const long TAILLE_MAX = 1024 * 1024;
        static string chemin, dossier;

        // Dossier des données : « donnees » à côté de l'exécutable, ou celui que les essais se donnent avec
        // `Isoler`, pour ne pas toucher à celui de l'utilisateur.
        public static string Dossier
        {
            get
            {
                string d = dossier ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "donnees");
                Directory.CreateDirectory(d);
                return d;
            }
        }

        public static void Isoler(string d) { dossier = d; chemin = null; }

        public static void Info(string texte) { Ecrire("info", texte); }

        // Un traitement plus long que LENT_MS sur le fil de l'interface fige la barre, le dock et l'île : il est noté.
        public const int LENT_MS = 250;
        public static Natif.Win32.WndProc Chronometrer(string quoi, Natif.Win32.WndProc p)
        {
            return delegate(IntPtr h, int msg, IntPtr w, IntPtr l)
            {
                long debut = System.Diagnostics.Stopwatch.GetTimestamp();
                try { return p(h, msg, w, l); }
                finally { SiLent(debut, quoi, msg); }
            };
        }

        public static void SiLent(long debut, string quoi, int msg)
        {
            Interface.RelevesImages.Autre(System.Diagnostics.Stopwatch.GetTimestamp() - debut, quoi, msg);
            long ms = (System.Diagnostics.Stopwatch.GetTimestamp() - debut) * 1000 / System.Diagnostics.Stopwatch.Frequency;
            if (ms >= LENT_MS) Info("Lent : " + quoi + ", message 0x" + msg.ToString("X") + ", traité en " + ms + " ms");
        }
        // Nomme l'étape lente dans un message qui en enchaîne plusieurs.
        public static void Etape(string quoi, Action a)
        {
            long debut = System.Diagnostics.Stopwatch.GetTimestamp();
            try { a(); }
            finally { SiLent(debut, quoi, 0); }
        }

        public static void Erreur(string texte) { Ecrire("erreur", texte); }

        // Action de l'utilisateur refusée par Windows (arrêter, ouvrir, vider la corbeille) : notée au
        // journal, puis montrée par l'abonné. Appelable de tout fil.
        public static event Action<string, string> Echec;

        public static void Echouer(string titre, string detail)
        {
            Erreur(titre + " : " + detail);
            var e = Echec;
            if (e != null) e(titre, detail);
        }

        static void Ecrire(string niveau, string texte)
        {
            try
            {
                if (chemin == null) chemin = Path.Combine(Dossier, "journal.txt");
                // Au-delà de 1 Mo, le journal devient « journal.precedent.txt » et remplace le précédent.
                var f = new FileInfo(chemin);
                if (f.Exists && f.Length > TAILLE_MAX)
                {
                    string precedent = Path.Combine(Path.GetDirectoryName(chemin), "journal.precedent.txt");
                    File.Delete(precedent);
                    File.Move(chemin, precedent);
                }
                File.AppendAllText(chemin, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + niveau + " " + texte + Environment.NewLine);
            }
            catch (IOException) { }
        }
    }
}
