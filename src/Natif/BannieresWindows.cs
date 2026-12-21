using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Microsoft.Win32;

namespace Design.Natif
{
    // Coupe les bannières de Windows tant que l'île les remplace, pour ne pas voir chaque notification deux
    // fois. On met « ShowBanner » à 0 pour chaque application, comme le fait la page Notifications des
    // Paramètres ; les notifications restent dans le centre, où l'île les lit. L'état d'origine est écrit
    // dans « bannieres.txt » avant toute modification. Il est rétabli quand l'île se masque, à l'arrêt, ou
    // avec « /restaurer » après un arrêt brutal. Les applications déjà coupées par l'utilisateur ne sont pas
    // touchées.
    public sealed class BannieresWindows : IDisposable
    {
        public const string CLE = @"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings";
        const string VALEUR = "ShowBanner", ABSENTE = "absente";
        readonly string fichier, racine;
        readonly object verrou = new object();
        readonly Dictionary<string, string> origines = new Dictionary<string, string>();   // application → valeur d'origine
        bool actives;
        VeilleRegistre veille;

        public BannieresWindows(string dossier) : this(dossier, CLE) { }
        public BannieresWindows(string dossier, string racine) { fichier = Path.Combine(dossier, "bannieres.txt"); this.racine = racine; }

        public bool Coupees { get { return actives; } }

        // Un identifiant qui contient « \ » crée des clés imbriquées dont le parent est vide : seules les
        // clés avec des valeurs comptent.
        public static List<string> Applications(string racine)
        {
            var l = new List<string>();
            using (var k = Registry.CurrentUser.OpenSubKey(racine))
                if (k != null) Parcourir(k, "", l);
            return l;
        }

        static void Parcourir(RegistryKey k, string chemin, List<string> l)
        {
            foreach (var n in k.GetSubKeyNames())
            {
                string c = chemin.Length == 0 ? n : chemin + "\\" + n;
                using (var s = k.OpenSubKey(n))
                {
                    if (s == null) continue;
                    if (s.ValueCount > 0) l.Add(c);
                    Parcourir(s, c, l);
                }
            }
        }

        // Vrai s'il faut couper les bannières de cette application (et noter son état d'origine).
        public static bool ACouper(object enabled, object showBanner)
        {
            if (enabled is int && (int)enabled == 0) return false;         // notifications coupées par l'utilisateur
            if (showBanner is int && (int)showBanner == 0) return false;   // bannières déjà coupées par l'utilisateur
            return true;
        }

        public void Couper()
        {
            lock (verrou)
            {
                if (actives) return;
                if (!Charger()) return;
                int n = CouperLot(Applications(racine));
                if (n < 0) return;
                actives = true;
                Journal.Info("Bannières de Windows coupées (l'île les remplace) : " + n + " application(s) de plus, " + origines.Count + " en tout");
            }
            Veiller();
        }

        // Première notification lue d'une application inconnue : ses bannières suivantes sont coupées.
        public void Assurer(string application)
        {
            if (string.IsNullOrEmpty(application)) return;
            lock (verrou)
            {
                if (!actives || origines.ContainsKey(application)) return;
                if (CouperLot(new[] { application }) > 0) Journal.Info("Bannières de Windows coupées pour " + application);
            }
        }

        // Le fichier de retour doit être complet avant la première écriture dans le registre. Un seul
        // enregistrement par lot.
        int CouperLot(IEnumerable<string> applications)
        {
            var nouvelles = new List<string>();
            foreach (var a in applications)
            {
                if (origines.ContainsKey(a) || a.IndexOfAny(new[] { '\r', '\n' }) >= 0) continue;
                try
                {
                    using (var k = Registry.CurrentUser.OpenSubKey(racine + "\\" + a))
                    {
                        if (k == null) continue;
                        object b = k.GetValue(VALEUR);
                        if ((b != null && !(b is int)) || !ACouper(k.GetValue("Enabled"), b)) continue;
                        origines.Add(a, b == null ? ABSENTE : b.ToString());
                        nouvelles.Add(a);
                    }
                }
                catch (Exception e) { Journal.Erreur("Bannières : lecture impossible : " + e.Message); }
            }
            if (nouvelles.Count == 0) return 0;
            if (!Enregistrer())
            {
                foreach (var a in nouvelles) origines.Remove(a);
                return -1;
            }
            int n = 0;
            foreach (var a in nouvelles)
            {
                try
                {
                    using (var k = Registry.CurrentUser.OpenSubKey(racine + "\\" + a, true))
                    {
                        if (k != null)
                        {
                            object b = k.GetValue(VALEUR);
                            if ((b == null ? ABSENTE : b.ToString()) == origines[a] &&
                                (b == null || b is int) && ACouper(k.GetValue("Enabled"), b))
                            {
                                k.SetValue(VALEUR, 0, RegistryValueKind.DWord);
                                n++;
                                continue;
                            }
                        }
                    }
                }
                catch (Exception e) { Journal.Erreur("Bannières : changement refusé : " + e.Message); }
                origines.Remove(a);
            }
            if (n != nouvelles.Count) Enregistrer();
            return n;
        }

        // Rend chaque valeur notée, sauf si elle a changé depuis.
        public void Rendre()
        {
            lock (verrou) actives = false;
            ArreterVeille();
            lock (verrou)
            {
                if (!Charger()) return;
                if (origines.Count == 0) return;
                var restantes = new Dictionary<string, string>();
                int n = 0;
                foreach (var o in origines)
                    try
                    {
                        using (var k = Registry.CurrentUser.OpenSubKey(racine + "\\" + o.Key, true))
                        {
                            if (k == null) continue;
                            object b = k.GetValue(VALEUR);
                            if (!(b is int && (int)b == 0)) continue;   // changée par l'utilisateur entre-temps : on n'y touche pas
                            if (o.Value == ABSENTE) k.DeleteValue(VALEUR, false); else k.SetValue(VALEUR, int.Parse(o.Value), RegistryValueKind.DWord);
                            n++;
                        }
                    }
                    catch (Exception e) { restantes.Add(o.Key, o.Value); Journal.Erreur("Bannière non rendue : " + e.Message); }
                origines.Clear();
                foreach (var r in restantes) origines.Add(r.Key, r.Value);
                Enregistrer();
                if (n > 0) Journal.Info("Bannières de Windows rendues : " + n + " application(s)");
            }
        }

        // Rétablit ce que note le fichier, après un arrêt brutal (« Design.exe /restaurer »).
        public static void RendreDepuis(string dossier) { new BannieresWindows(dossier).Rendre(); }

        bool Charger()
        {
            try { Lire(); return true; }
            catch (Exception e) { Journal.Erreur("Bannières : lecture des origines impossible : " + e.Message); return false; }
        }

        void Lire()
        {
            if (!File.Exists(fichier)) return;
            foreach (var ligne in File.ReadAllLines(fichier))
            {
                int i = ligne.LastIndexOf('=');
                if (i > 0 && !origines.ContainsKey(ligne.Substring(0, i))) origines[ligne.Substring(0, i)] = ligne.Substring(i + 1);
            }
        }

        bool Enregistrer()
        {
            try
            {
                if (origines.Count == 0) File.Delete(fichier);
                else
                {
                    var l = new List<string>();
                    foreach (var o in origines) l.Add(o.Key + "=" + o.Value);
                    Sauvegarde.Lignes(fichier, l);
                }
                return true;
            }
            catch (Exception e) { Journal.Erreur("Bannières : enregistrement impossible : " + e.Message); return false; }
        }

        // Une nouvelle application vient de créer sa clé. On surveille les ajouts de clés et non les valeurs,
        // que Windows réécrit à chaque notification. La surveillance démarre avant le premier balayage, pour
        // ne rien manquer entre les deux.
        void Veiller()
        {
            if (veille != null) return;
            // Windows crée la clé d'abord et ses valeurs juste après.
            veille = new VeilleRegistre(RegistryHive.CurrentUser, racine, false, delegate { Thread.Sleep(50); Balayer(); });
            if (!veille.Active) { Journal.Erreur("Bannières : clé des notifications non surveillée"); return; }
            ThreadPool.QueueUserWorkItem(delegate { Balayer(); });
        }

        void Balayer()
        {
            lock (verrou)
            {
                if (!actives) return;
                int n = CouperLot(Applications(racine));
                if (n > 0) Journal.Info("Bannières de Windows coupées : " + n + " application(s) nouvelle(s)");
            }
        }

        // À faire hors du verrou : la libération attend la fin d'un balayage en cours, qui a besoin du
        // verrou.
        void ArreterVeille()
        {
            if (veille == null) return;
            veille.Dispose();
            veille = null;
        }

        public void Dispose() { if (actives) Rendre(); }
    }
}
