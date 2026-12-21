using System;
using System.IO;
using System.Threading;
using Design.Natif;
using Microsoft.Win32;

namespace Design.Essais
{
    // Bannières de Windows coupées puis rendues, sur une clé d'essai effacée à la fin. Couvre les réglages
    // déjà faits par l'utilisateur, les identifiants imbriqués, les applications inscrites en cours de route
    // et l'arrêt brutal.
    public static partial class Lanceur
    {
        static void BannieresDeWindows()
        {
            string cle = @"Software\DesignEssais\Bannieres" + Guid.NewGuid().ToString("N").Substring(0, 8);
            string dossier = Path.Combine(Journal.Dossier, "bannieres");
            Directory.CreateDirectory(dossier);
            string fichier = Path.Combine(dossier, "bannieres.txt");
            try
            {
                Poser(cle, "A", "Rang", 1);
                Poser(cle, "B", "ShowBanner", 1);
                Poser(cle, "C", "ShowBanner", 0);
                Poser(cle, "D", "Enabled", 0);
                Poser(cle, @"E\F", "Rang", 1);

                // Si le disque refuse le fichier de retour, aucune clé ne doit avoir changé.
                Directory.CreateDirectory(fichier);
                using (var sansNote = new BannieresWindows(dossier, cle))
                {
                    try { sansNote.Couper(); }
                    catch (IOException) { Verifier(false, "écriture refusée propagée"); }
                    catch (UnauthorizedAccessException) { Verifier(false, "accès refusé propagé"); }
                    Verifier(Valeur(cle, "A") == null && Valeur(cle, "B") == "1", "aucune bannière coupée sans origine enregistrée");
                    Directory.Delete(fichier);
                }

                var b = new BannieresWindows(dossier, cle);
                b.Couper();
                Verifier(b.Coupees, "bannières : coupées au départ");
                Verifier(Valeur(cle, "A") == "0" && Valeur(cle, "B") == "0" && Valeur(cle, @"E\F") == "0", "bannières : valeur absente, valeur 1 et identifiant imbriqué coupés");
                Verifier(Valeur(cle, "E") == null, "bannières : clé parente vide laissée");
                Verifier(Valeur(cle, "D") == null, "bannières : notifications coupées par l'utilisateur, application laissée");
                var notees = File.ReadAllLines(fichier);
                Verifier(notees.Length == 3 && Array.IndexOf(notees, "A=absente") >= 0 && Array.IndexOf(notees, "B=1") >= 0 && Array.IndexOf(notees, @"E\F=absente") >= 0,
                         "bannières : origines notées, réglage de l'utilisateur non noté (" + string.Join(" ; ", notees) + ")");

                // Application inscrite après le départ. Sa clé est créée une fois le balayage fini, pour que
                // seule la surveillance puisse la voir.
                Thread.Sleep(300);
                Poser(cle, "G", "Rang", 1);
                Verifier(Attendre(() => Valeur(cle, "G") == "0", 2000), "bannières : application nouvelle coupée par la veille");

                // Clé créée vide, valeurs posées ensuite : seule l'île peut signaler l'application.
                using (Registry.CurrentUser.CreateSubKey(cle + @"\H")) { }
                Thread.Sleep(300);
                Poser(cle, "H", "Rang", 1);
                Thread.Sleep(300);
                Verifier(Valeur(cle, "H") == null, "bannières : application H non vue par la veille (condition de l'essai)");
                b.Assurer("H");
                Verifier(Valeur(cle, "H") == "0", "bannières : application coupée à sa première notification lue");

                // L'utilisateur rétablit lui-même les bannières de E\F : on n'y touche plus.
                Poser(cle, @"E\F", "ShowBanner", 1);
                b.Rendre();
                Verifier(!b.Coupees, "bannières : rendues");
                Verifier(Valeur(cle, "A") == null && Valeur(cle, "G") == null && Valeur(cle, "H") == null, "bannières : valeurs absentes à l'origine retirées");
                Verifier(Valeur(cle, "B") == "1", "bannières : valeur d'origine rendue");
                Verifier(Valeur(cle, @"E\F") == "1", "bannières : réglage changé par l'utilisateur gardé");
                Verifier(Valeur(cle, "C") == "0", "bannières : réglage de l'utilisateur intact");
                Verifier(!File.Exists(fichier), "bannières : note effacée une fois rendues");

                Poser(cle, "I", "Rang", 1);
                Thread.Sleep(400);
                Verifier(Valeur(cle, "I") == null, "bannières : veille arrêtée une fois rendues");
                b.Assurer("I");
                Verifier(Valeur(cle, "I") == null, "bannières : rien coupé hors de l'île");

                // Arrêt brutal : un nouveau départ garde l'état d'origine noté, puis le rend.
                Poser(cle, "A", "ShowBanner", 0);
                File.WriteAllLines(fichier, new[] { "A=absente" });
                var apres = new BannieresWindows(dossier, cle);
                apres.Couper();
                Verifier(Array.IndexOf(File.ReadAllLines(fichier), "A=absente") >= 0, "bannières : origine d'avant l'arrêt brutal gardée");
                apres.Rendre();
                Verifier(Valeur(cle, "A") == null, "bannières : rendue après un arrêt brutal");

                // « /restaurer » rend d'après le fichier seul.
                Poser(cle, "A", "ShowBanner", 0);
                File.WriteAllLines(fichier, new[] { "A=absente" });
                new BannieresWindows(dossier, cle).Rendre();
                Verifier(Valeur(cle, "A") == null && !File.Exists(fichier), "bannières : rendues d'après la note seule");
            }
            finally
            {
                try { Registry.CurrentUser.DeleteSubKeyTree(cle, false); } catch (Exception) { }
                try { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\DesignEssais")) if (k != null && k.SubKeyCount == 0 && k.ValueCount == 0) Registry.CurrentUser.DeleteSubKey(@"Software\DesignEssais", false); } catch (Exception) { }
            }
        }

        static void Poser(string cle, string application, string nom, int valeur)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(cle + "\\" + application)) k.SetValue(nom, valeur, RegistryValueKind.DWord);
        }

        // ShowBanner d'une application, en texte ; null si absente.
        static string Valeur(string cle, string application)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(cle + "\\" + application))
            {
                object v = k == null ? null : k.GetValue("ShowBanner");
                return v == null ? null : v.ToString();
            }
        }
    }
}
