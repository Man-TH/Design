using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Design.Barre;
using Design.Capsule;
using Design.Interface;
using Design.Lanceur;
using Design.Natif;
using Design.Widgets;

namespace Design.Essais
{
    // Interface en français et en anglais. Les essais tournent en français ; les tables remplies une seule
    // fois sont vérifiées dans un second processus (« Essais.exe /anglais »). Les sources sont relues : tout
    // texte affiché doit exister dans les deux langues.
    public static partial class Lanceur
    {
        static void DeuxLangues()
        {
            Verifier(!Langue.Choisir("", "fr") && Langue.Choisir("", "en") && Langue.Choisir("", "de"), "langue : celle de Windows, anglais pour toute autre que le français");
            Verifier(Langue.Choisir("en", "fr") && !Langue.Choisir("fr", "en") && Langue.Choisir(" EN ", "fr"), "langue : le réglage l'emporte sur Windows");
            Verifier(!Langue.Choisir("xx", "fr") && Langue.Choisir("xx", "en"), "langue : réglage inconnu, celle de Windows");
            Egal("Ctrl+Maj+N", Langue.Touches("Ctrl+Maj+N"), "raccourci lu en français : inchangé");
            Egal("14/07", new DateTime(2026, 7, 14).ToString(Langue.JourMois, Langue.Culture), "date courte en français");
            Langue.Forcer("en");
            try
            {
                Egal("New reminder", Design.Widgets.Rappels.Nouveau, "ligne d'ajout des rappels en anglais");
                Egal("Ctrl+Shift+Esc", Langue.Touches("Ctrl+Maj+Échap"), "raccourci lu en anglais");
                Egal("Win+Ctrl+Right", Langue.Touches("Win+Ctrl+Droite"), "raccourci à flèche lu en anglais");
                Egal("14 Jul", new DateTime(2026, 7, 14).ToString(Langue.JourMois, Langue.Culture), "date courte en anglais : mois en lettres");
                Egal("Tue 14 Jul\u00A0\u00A009:05", BarreDuHaut.TexteHeure(new DateTime(2026, 7, 14, 9, 5, 0)), "heure de la barre en anglais");
                Egal("06:00", Langue.Heure(6), "repère d'heure en anglais");
                Egal("2h 05m", Veille.Duree(TimeSpan.FromMinutes(125)), "durée en anglais");
                Egal("45%", Activites.Pourcent(.45f), "pourcentage en anglais : sans espace");
                Egal("1.8 KB", SourcesIle.Taille(1800), "taille en anglais : point décimal, unités anglaises");
                Egal("1 byte", SourcesIle.Taille(1), "taille en anglais : singulier");
                Egal("5 min ago", Recents.Depuis(new DateTime(2026, 7, 14, 9, 0, 0), new DateTime(2026, 7, 14, 9, 5, 0)), "âge d'un document en anglais");
                Egal("in 3 d", Calendrier.Dans(new DateTime(2026, 7, 17), new DateTime(2026, 7, 14)), "jours restants en anglais");
                var v = Calculs.Evaluer("1,250.5 * 2");
                Verifier(v.HasValue && Math.Abs(v.Value - 2501) < 1e-9, "calcul en anglais : la virgule sépare les milliers (" + v + ")");
                Egal("2,501", Calculs.Ecrire(2501), "nombre écrit en anglais");
                Egal("2,501", Calculs.Lisible("2,501"), "nombre anglais relu tel quel");
                v = Calculs.Evaluer("4 GB to MB");
                Verifier(v.HasValue && Math.Abs(v.Value - 4000) < 1e-9, "conversion en anglais : unités et mot « to » (" + v + ")");
                v = Calculs.Evaluer("30 °C to °F");
                Verifier(v.HasValue && Math.Abs(v.Value - 86) < 1e-9, "degrés en anglais (" + v + ")");
                v = Calculs.Evaluer("15% of 240");
                Verifier(v.HasValue && Math.Abs(v.Value - 36) < 1e-9, "part en anglais : « 15% of 240 » (" + v + ")");
            }
            finally { Langue.Forcer("fr"); }
            var vf = Calculs.Evaluer("1250,5 * 2");
            Verifier(vf.HasValue && Math.Abs(vf.Value - 2501) < 1e-9, "calcul en français : la virgule marque les décimales (" + vf + ")");

            var i = new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, "/anglais") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8 };
            using (var p = Process.Start(i))
            {
                string sortie = p.StandardOutput.ReadToEnd();
                p.WaitForExit();
                Verifier(p.ExitCode == 0, "tables en anglais (menus, réglages, galerie) : " + sortie.Trim());
            }
            TextesDansLesDeuxLangues();
        }

        // Rend 1 si un texte français reste dans les tables anglaises.
        static readonly Regex MotsFrancais = new Regex(@"[À-ÿ]|\b(le|la|les|de|du|des|un|une|et|ou|sur|dans|fermer|ouvrir|rechercher|nouveau|nouvelle|aucun|aucune|poste|bureau)\b", RegexOptions.IgnoreCase);
        static int TablesEnAnglais()
        {
            var textes = new List<string>();
            foreach (var t in MenusBarre.Applications) foreach (var c in t.Value) if (!c.Trait) textes.Add(c.Libelle);
            Action<List<ElementMenu>> menu = null;
            menu = l => { foreach (var e in l) { if (e.Trait) continue; textes.Add(e.Libelle); if (e.ADroite != null) textes.Add(e.ADroite); if (e.SousMenu != null && e.Libelle != "Recent documents") menu(e.SousMenu); } };
            menu(MenusBarre.Systeme(null, () => true, null, () => true, null, null, null, Planche.Reglables()));
            var commandes = new Commandes(); commandes.AjouterDesign(null, null, null, null, null);
            foreach (var c in commandes.Entrees) { textes.Add(c.Nom); if (c.Mots.Length > 0) textes.Add(c.Mots); }
            foreach (var cle in new[] { "reseau", "volume", "reglages", "heure", "rechercher" }) menu(MenusBarre.ClicDroit(cle, false));
            menu(Ile.ElementsMenu(null, 3, delegate { }, delegate { }, delegate { }, delegate { }, delegate { }, delegate { }, k => { }));
            foreach (var r in PagesReglages.Entrees()) { textes.Add(r.Nom); textes.Add(r.Mots); }
            foreach (var f in Catalogue.Familles) textes.Add(f.Key);
            foreach (var w in Catalogue.Tous(null)) textes.Add(w.Nom);
            foreach (var f in Calendrier.Feries("FR", 2026)) textes.Add(f.Nom);
            for (int c = 0; c < 100; c++) textes.Add(Meteo.Libelle(c));
            foreach (var e in Calculatrice.Exemples) { textes.Add(e); if (!Calculs.Evaluer(e).HasValue) { Console.WriteLine("exemple de calcul non compris : " + e); return 1; } }
            int fautes = 0;
            foreach (var t in textes) if (string.IsNullOrEmpty(t) || MotsFrancais.IsMatch(t)) { fautes++; Console.WriteLine("texte français : " + t); }
            Console.WriteLine(textes.Count + " textes lus en anglais, " + fautes + " en français");
            return fautes == 0 && textes.Count > 150 ? 0 : 1;
        }

        // Mots identiques dans les deux langues, seuls admis hors de Langue.T.
        static readonly HashSet<string> MemesMots = new HashSet<string> { "Volume", "Pause", "Design", "Wi-Fi", "Ethernet", "Bluetooth", "USB", "Application", "GPU", "Image", "Widgets", "Notes",
            "Palette", "Machine", "Attention", "NOTIFICATIONS", "WI-FI", "ETHERNET", "60 min", "min", "YouTube", "Logitech" };
        static readonly Regex Litteral = new Regex("\"(?:[^\"\\\\]|\\\\.)*\""), Montre = new Regex(@"\b(Titre|Detail|Nom|Libelle|Liaison|Note)\s*=[^=]|\bNom \{ get|ElementMenu\.\w+\(|\.(Texte|Ecrire|Consigne|Invitation|Bouton|Valeur)\(|\bJournal\.Echouer\(|\bTouches\(|\bPage\(|new (Case|Ferie|KeyValuePair<string, string\[\]>)\b");
        static void TextesDansLesDeuxLangues()
        {
            string src = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..\\src"));
            if (!Directory.Exists(src)) { Console.WriteLine("Non vérifié : textes dans les deux langues (sources absentes de " + src + ")"); return; }
            Egal(1, TextesSeuls("s.Texte(\"Rien ici\", s.G);").Count, "relecture des sources : un texte d'une seule langue est vu");
            Egal(0, TextesSeuls("s.Texte(Langue.T(\"Rien ici (vide)\", \"Nothing here (empty)\"), s.G);").Count, "relecture des sources : un texte dans les deux langues passe");
            int lus = 0;
            foreach (var f in Directory.GetFiles(src, "*.cs", SearchOption.AllDirectories))
            {
                var lignes = File.ReadAllLines(f);
                for (int i = 0; i < lignes.Length; i++)
                {
                    if (lignes[i].Contains("Langue.T(")) lus++;
                    foreach (var t in TextesSeuls(lignes[i])) Verifier(false, "texte montré dans une seule langue : " + Path.GetFileName(f) + ":" + (i + 1) + " « " + t + " »");
                }
            }
            Verifier(lus > 250, "relecture des sources : " + lus + " lignes à deux langues");
        }

        // Textes d'une ligne affichés hors de Langue.T, sans les clés internes, les formats de date et les
        // icônes.
        static List<string> TextesSeuls(string ligne)
        {
            var r = new List<string>();
            int c = ligne.IndexOf("// ", StringComparison.Ordinal);
            if (c >= 0) ligne = ligne.Substring(0, c);
            if (!Montre.IsMatch(ligne) || ligne.Contains("Journal.Info(") || ligne.Contains("Journal.Erreur(") || ligne.Contains("const string")) return r;
            foreach (Match m in Litteral.Matches(SansLangue(ligne)))
            {
                string t = Regex.Replace(m.Value.Substring(1, m.Length - 2), @"\\u[0-9A-Fa-f]{4}|\\.", "").Trim();
                if (!Regex.IsMatch(t, @"[A-Za-zÀ-ÿ]{2}") || MemesMots.Contains(t)) continue;
                if (Regex.IsMatch(t, @"^[a-z0-9.:_]+$") || Regex.IsMatch(t, @"^[dMyHhms:/ -]+$") || Regex.IsMatch(t, @"^(Win|Ctrl|Alt|Maj)\+") || Regex.IsMatch(t, @"^(/|ms-|shell:|windowsdefender:|outlookcal:)") || Regex.IsMatch(t, @"\.(exe|txt|lnk)$")) continue;
                r.Add(t);
            }
            return r;
        }

        // La ligne sans ses appels à Langue.T(…).
        static string SansLangue(string ligne)
        {
            for (;;)
            {
                int d = ligne.IndexOf("Langue.T(", StringComparison.Ordinal);
                if (d < 0) return ligne;
                int i = d + 9, p = 1; bool texte = false;
                for (; i < ligne.Length && p > 0; i++)
                {
                    if (texte) { if (ligne[i] == '\\') i++; else if (ligne[i] == '"') texte = false; }
                    else if (ligne[i] == '"') texte = true;
                    else if (ligne[i] == '(') p++;
                    else if (ligne[i] == ')') p--;
                }
                ligne = ligne.Substring(0, d) + ligne.Substring(i);
            }
        }
    }
}
