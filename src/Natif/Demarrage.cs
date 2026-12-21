using System;
using Microsoft.Win32;

namespace Design.Natif
{
    // Lancement à l'ouverture de session, par la clé Run de l'utilisateur. Paramètres > Applications >
    // Démarrage garde son propre interrupteur dans StartupApproved : on le lit aussi, sinon la case dirait
    // « oui » alors que Windows ne lance rien.
    public sealed class Demarrage
    {
        const string RACINE = @"Software\Microsoft\Windows\CurrentVersion\", NOM = "Design";
        readonly string run, accord, exe;

        public Demarrage() : this(RACINE + "Run", RACINE + @"Explorer\StartupApproved\Run", System.Reflection.Assembly.GetExecutingAssembly().Location) { }
        public Demarrage(string run, string accord, string exe) { this.run = run; this.accord = accord; this.exe = exe; }

        public string Commande { get { return "\"" + exe + "\""; } }

        public bool Actif
        {
            get
            {
                using (var r = Registry.CurrentUser.OpenSubKey(run))
                {
                    string c = r == null ? null : r.GetValue(NOM) as string;
                    // Une copie de Design rangée ailleurs a pu s'inscrire : ce n'est pas celle-ci.
                    if (c == null || !string.Equals(c.Trim(), Commande, StringComparison.OrdinalIgnoreCase)) return false;
                }
                using (var a = Registry.CurrentUser.OpenSubKey(accord)) return Permis(a == null ? null : a.GetValue(NOM) as byte[]);
            }
        }

        // Premier octet pair : lancement permis. Pas de valeur : l'utilisateur n'y a jamais touché.
        public static bool Permis(byte[] accord) { return accord == null || accord.Length == 0 || (accord[0] & 1) == 0; }

        public void Activer(bool oui)
        {
            try
            {
                using (var r = Registry.CurrentUser.CreateSubKey(run))
                {
                    if (oui) r.SetValue(NOM, Commande); else r.DeleteValue(NOM, false);
                }
                using (var a = Registry.CurrentUser.OpenSubKey(accord, true)) if (a != null) a.DeleteValue(NOM, false);
                Journal.Info("Lancement à l'ouverture de session : " + (oui ? "oui" : "non"));
            }
            catch (Exception e)
            {
                if (!(e is UnauthorizedAccessException || e is System.Security.SecurityException || e is System.IO.IOException)) throw;
                Journal.Echouer(Langue.T("Lancement à l’ouverture de session non modifié", "Start at sign-in not changed"), e.Message);
            }
        }
    }
}
