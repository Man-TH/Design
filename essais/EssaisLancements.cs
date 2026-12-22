using System;
using System.IO;
using System.Text.RegularExpressions;

namespace Design.Essais
{
    // Aucun lancement ne doit ouvrir de console. En C#, un ProcessStartInfo utilise le Shell ou
    // CreateNoWindow. Dans les scripts, Start-Process vise un programme graphique connu ou utilise
    // -WindowStyle Hidden. L'essai relit les sources.
    public static partial class Lanceur
    {
        static readonly Regex StartProcess = new Regex(@"Start-Process\s+(?:-FilePath\s+)?(\S+)", RegexOptions.IgnoreCase);
        static readonly string[] Graphiques = { "$Exe", "explorer.exe", "charmap.exe", "\"$racine\\sortie\\Design.exe\"" };

        static readonly Regex DemandeDirecte = new Regex(@"\b(?:SetForegroundWindow|SwitchToThisWindow|BringWindowToTop|AttachThreadInput)\s*\(");

        // Une demande de premier plan hors de PremierPlan ne serait ni vérifiée, ni reprise, ni notée.
        static void PremierPlanParUneSeuleVoie()
        {
            string src = Path.Combine(Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..")), "src");
            if (!Directory.Exists(src)) { Console.WriteLine("Non vérifié : voie du premier plan (sources absentes de " + src + ")"); return; }
            int permises = 0;
            foreach (var f in Directory.GetFiles(src, "*.cs", SearchOption.AllDirectories))
            {
                var lignes = File.ReadAllLines(f);
                for (int i = 0; i < lignes.Length; i++)
                {
                    int commentaire = lignes[i].IndexOf("// ", StringComparison.Ordinal);
                    string code = commentaire < 0 ? lignes[i] : lignes[i].Substring(0, commentaire);
                    if (!DemandeDirecte.IsMatch(code) || code.Contains("[DllImport(")) continue;
                    if (Path.GetFileName(f) == "PremierPlan.cs") permises++;
                    else Verifier(false, "premier plan demandé hors du passage commun : " + Path.GetFileName(f) + ":" + (i + 1));
                }
            }
            Verifier(permises >= 3, "premier plan : une seule voie dans tout le programme (" + permises + " demandes)");
        }

        static void LancementsSansFenetre()
        {
            string racine = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".."));
            if (!Directory.Exists(Path.Combine(racine, "src"))) { Console.WriteLine("Non vérifié : lancements (sources absentes de " + racine + ")"); return; }
            int vus = 0;
            foreach (var f in Directory.GetFiles(Path.Combine(racine, "src"), "*.cs", SearchOption.AllDirectories))
            {
                var lignes = File.ReadAllLines(f);
                for (int i = 0; i < lignes.Length; i++)
                {
                    if (!lignes[i].Contains("new ProcessStartInfo(") && !lignes[i].Contains("new System.Diagnostics.ProcessStartInfo(")) continue;
                    vus++;
                    bool sur = lignes[i].Contains("UseShellExecute = true") || lignes[i].Contains("CreateNoWindow = true");
                    Verifier(sur, "lancement sans console : " + Path.GetFileName(f) + ":" + (i + 1) + " par l'ouverture de Windows ou CreateNoWindow");
                }
            }
            foreach (var dossier in new[] { "essais", "outils" })
                foreach (var f in Directory.GetFiles(Path.Combine(racine, dossier), "*.ps1"))
                {
                    var lignes = File.ReadAllLines(f);
                    for (int i = 0; i < lignes.Length; i++)
                        foreach (Match m in StartProcess.Matches(lignes[i]))
                        {
                            vus++;
                            bool graphique = Array.IndexOf(Graphiques, m.Groups[1].Value) >= 0;
                            bool cache = lignes[i].IndexOf("-WindowStyle Hidden", StringComparison.OrdinalIgnoreCase) >= 0;
                            Verifier(graphique || cache, "lancement sans console : " + dossier + "\\" + Path.GetFileName(f) + ":" + (i + 1) + " (« " + m.Groups[1].Value + " ») graphique ou caché");
                        }
                }
            Verifier(vus >= 15, "lancements : la classe est bien parcourue (" + vus + ")");

            // Le programme ne lance rien en dehors de Lancement.Ouvrir.
            int voie = 0;
            foreach (var f in Directory.GetFiles(Path.Combine(racine, "src"), "*.cs", SearchOption.AllDirectories))
            {
                var lignes = File.ReadAllLines(f);
                for (int i = 0; i < lignes.Length; i++)
                    foreach (Match m in AutreLancement.Matches(lignes[i]))
                    {
                        if (Path.GetFileName(f) == "Lancement.cs") { voie++; continue; }
                        Verifier(false, "lancement hors de Lancement.cs : " + Path.GetFileName(f) + ":" + (i + 1) + " (« " + m.Value + " »)");
                    }
            }
            Verifier(voie >= 1, "lancements : la voie unique est trouvée dans Lancement.cs (" + voie + ")");
        }

        static readonly Regex AutreLancement = new Regex(@"\bProcess\.Start\s*\(|\bShellExecute(?:Ex)?W?\b|\bCreateProcess\w*\b|\bWinExec\b");
    }
}
