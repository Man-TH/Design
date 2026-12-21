using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Design
{
    // Écrit à côté du fichier puis le remplace d'un coup : une écriture interrompue laisse l'ancien intact.
    // Un antivirus ou un indexeur peut tenir un fichier quelques millisecondes et faire échouer le
    // remplacement, donc on réessaie, 0,6 s au plus en tout.
    internal static class Sauvegarde
    {
        // Enregistrement hors du fil de l'interface : remplacer un fichier peut attendre l'antivirus un quart de
        // seconde. Seul le dernier état demandé pour chaque fichier est écrit. Vider attend la fin.
        static readonly Dictionary<string, KeyValuePair<List<string>, Action<Exception>>> dus = new Dictionary<string, KeyValuePair<List<string>, Action<Exception>>>(StringComparer.OrdinalIgnoreCase);
        static bool enCours;

        public static void EnFond(string chemin, List<string> lignes, Action<Exception> echec)
        {
            lock (dus)
            {
                dus[chemin] = new KeyValuePair<List<string>, Action<Exception>>(lignes, echec);
                if (enCours) return;
                enCours = true;
            }
            ThreadPool.QueueUserWorkItem(delegate { Ecouler(); });
        }

        static void Ecouler()
        {
            for (;;)
            {
                string chemin = null;
                KeyValuePair<List<string>, Action<Exception>> d;
                lock (dus)
                {
                    foreach (var c in dus.Keys) { chemin = c; break; }
                    if (chemin == null) { enCours = false; Monitor.PulseAll(dus); return; }
                    d = dus[chemin];
                    dus.Remove(chemin);
                }
                try { Lignes(chemin, d.Key); }
                catch (IOException e) { d.Value(e); }
                catch (UnauthorizedAccessException e) { d.Value(e); }
            }
        }

        // Faux si tout n'est pas écrit à temps.
        public static bool Vider(int ms)
        {
            var fin = DateTime.UtcNow.AddMilliseconds(ms);
            lock (dus)
            {
                while (enCours)
                {
                    int reste = (int)(fin - DateTime.UtcNow).TotalMilliseconds;
                    if (reste <= 0) return false;
                    Monitor.Wait(dus, reste);
                }
                return true;
            }
        }

        // Un arrêt brutal pendant un enregistrement laisse le fichier provisoire, le nôtre ou celui de Windows (« ~RF »).
        // On ne le retire que si le fichier qu'il devait remplacer est là : sinon, c'est la seule copie.
        static readonly Regex Provisoire = new Regex(@"^(.+?)(~RF[0-9a-f]+|\.[a-z0-9]{8})\.tmp$", RegexOptions.IgnoreCase);

        public static void Balayer(string dossier)
        {
            if (!Directory.Exists(dossier)) return;
            foreach (var f in Directory.GetFiles(dossier, "*.tmp"))
            {
                var m = Provisoire.Match(Path.GetFileName(f));
                if (!m.Success) continue;
                var voulu = new FileInfo(Path.Combine(dossier, m.Groups[1].Value));
                if (!voulu.Exists || voulu.Length == 0) { Journal.Erreur("Enregistrement inachevé : contenu gardé dans " + f); continue; }
                try { File.Delete(f); }
                catch (IOException e) { Journal.Erreur("Fichier provisoire non retiré : " + e.Message); }
                catch (UnauthorizedAccessException e) { Journal.Erreur("Fichier provisoire non retiré : " + e.Message); }
            }
        }

        static readonly int[] PAUSES = { 5, 10, 20, 40, 80, 160, 320 };

        public static void Lignes(string chemin, IEnumerable<string> lignes, bool signature = false)
        {
            Ecrire(chemin, signature, false, w => { foreach (var ligne in lignes) w.WriteLine(ligne); });
        }

        public static void Texte(string chemin, string texte, bool signature, bool creation = false)
        {
            Ecrire(chemin, signature, creation, w => w.Write(texte));
        }

        static void Ecrire(string chemin, bool signature, bool creation, Action<TextWriter> remplir)
        {
            string provisoire = chemin + "." + Path.GetRandomFileName().Substring(0, 8) + ".tmp";
            bool cree = false, existait = File.Exists(chemin);
            try
            {
                using (var f = new FileStream(provisoire, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    cree = true;
                    using (var w = new StreamWriter(f, new UTF8Encoding(signature, true))) remplir(w);
                }
            }
            catch (Exception e)
            {
                if (cree) File.Delete(provisoire);
                if (e is EncoderFallbackException) throw new IOException(Langue.T("Texte Unicode incomplet.", "Incomplete Unicode text."), e);
                throw;
            }
            try { Publier(provisoire, chemin, creation); }
            catch (Exception e)
            {
                // ReplaceFile peut retirer l'ancien fichier avant d'échouer (erreurs 1176 et 1177). Le
                // fichier provisoire est alors la seule copie : on le garde et on donne son nom.
                if (existait && !File.Exists(chemin)) throw new IOException(Langue.T("Enregistrement inachevé ; contenu gardé dans ", "Save not completed; content kept in ") + provisoire, e);
                File.Delete(provisoire);
                throw;
            }
        }

        // Chaque tentative relit l'état. Si la destination a disparu, un déplacement suffit. Une création
        // n'écrase jamais un fichier apparu entre-temps.
        static void Publier(string provisoire, string chemin, bool creation)
        {
            for (int i = 0; ; i++)
            {
                try
                {
                    if (!creation && File.Exists(chemin)) File.Replace(provisoire, chemin, null);
                    else File.Move(provisoire, chemin);
                    return;
                }
                catch (IOException e) { if (i == PAUSES.Length || !Passager(e)) throw; }
                Thread.Sleep(PAUSES[i]);
            }
        }

        // Fichier tenu par un autre (32, 33, 1175) ou état changé pendant le remplacement (2, 1176, 1177).
        internal static bool Passager(IOException e)
        {
            int c = e.HResult & 0xFFFF;
            return c == 2 || c == 32 || c == 33 || c == 1175 || c == 1176 || c == 1177;
        }
    }
}
