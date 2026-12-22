using System;
using System.Collections.Generic;
using System.Reflection;
using Design.Natif;

namespace Design.Essais
{
    // Différences entre versions de Windows : chaque fonction absente a un repli qui marche.
    public static partial class Lanceur
    {
        static void VersionsDeWindows()
        {
            // Première police présente, sinon la dernière.
            Func<string, bool> win10 = f => f == "Segoe UI" || f == "Segoe MDL2 Assets";
            Func<string, bool> aucune = f => false;
            Verifier(DirectWrite.Choisir(win10, "Segoe UI Variable Text", "Segoe UI") == "Segoe UI", "versions : police de texte absente (Windows 10), repli Segoe UI");
            Verifier(DirectWrite.Choisir(win10, "Segoe Fluent Icons", "Segoe MDL2 Assets") == "Segoe MDL2 Assets", "versions : police d'icônes absente (Windows 10), repli Segoe MDL2 Assets");
            Verifier(DirectWrite.Choisir(f => true, "Segoe Fluent Icons", "Segoe MDL2 Assets") == "Segoe Fluent Icons", "versions : police de Windows 11 présente, retenue");
            Verifier(DirectWrite.Choisir(aucune, "A", "B") == "B", "versions : aucune police lue, la dernière sert de repli");
            // Collection réelle de DirectWrite : une police de Windows, une police inventée.
            Verifier(DirectWrite.FamillePresente("Segoe UI"), "versions : DirectWrite lit Segoe UI dans la collection du système");
            Verifier(!DirectWrite.FamillePresente("Famille Inexistante 7Q"), "versions : DirectWrite dit absente une famille inventée");

            // Fenêtre qui porte les icônes du bureau : Progman, ou un WorkerW avant Windows 11 24H2.
            IntPtr p = (IntPtr)1, w1 = (IntPtr)2, w2 = (IntPtr)3;
            var travailleurs = new List<IntPtr> { w1, w2 };
            Verifier(IconesBureau.Hote(p, h => h == p ? (IntPtr)9 : IntPtr.Zero, travailleurs) == p, "versions : vue des icônes sous Progman, hôte Progman");
            Verifier(IconesBureau.Hote(p, h => h == w2 ? (IntPtr)9 : IntPtr.Zero, travailleurs) == w2, "versions : vue des icônes sous un WorkerW, hôte ce WorkerW");
            Verifier(IconesBureau.Hote(p, h => IntPtr.Zero, travailleurs) == p, "versions : aucune vue des icônes, hôte Progman");
            Verifier(IconesBureau.Hote() != IntPtr.Zero, "versions : hôte des icônes trouvé sur ce poste");

            // Le verre composé n'est permis que si Windows accepte le pinceau.
            Verifier(Plaque.PinceauAccepte(0), "versions : pinceau d'arrière-plan accepté, verre composé");
            Verifier(!Plaque.PinceauAccepte(unchecked((int)0x80070057)), "versions : pinceau refusé (Windows 10), flou d'accent");

            IconesSelonVersion();
            PlancherDeVersion();
        }

        // Une icône absente de la police est retirée du texte.
        static void IconesSelonVersion()
        {
            Egal("", DirectWrite.SansIconesAbsentes("\uE701", c => false), "icônes : icône absente retirée");
            Egal(" Wi-Fi", DirectWrite.SansIconesAbsentes("\uE701 Wi-Fi", c => false), "icônes : libellé gardé sans l'icône absente");
            Egal("\uE701", DirectWrite.SansIconesAbsentes("\uE701", c => true), "icônes : icône présente gardée");
            Egal("AB\uE701", DirectWrite.SansIconesAbsentes("A\uE000B\uE701", c => c == 0xE701), "icônes : seule l'absente part");
            Egal("Aé\u2026", DirectWrite.SansIconesAbsentes("Aé\u2026", c => false), "icônes : hors de la zone privée, rien ne part");

            // Lecture réelle dans DirectWrite, comparée à celle de WPF.
            Verifier(DirectWrite.CaracterePresent("Segoe MDL2 Assets", 0xE701), "icônes : DirectWrite lit E701 dans Segoe MDL2 Assets");
            Verifier(!DirectWrite.CaracterePresent("Segoe MDL2 Assets", 0xE000), "icônes : DirectWrite dit E000 absent de Segoe MDL2 Assets");
            Verifier(DirectWrite.CaracterePresent("Segoe UI", 0x41), "icônes : DirectWrite lit A dans Segoe UI");
            Verifier(!DirectWrite.CaracterePresent("Segoe UI", 0xE701), "icônes : DirectWrite dit E701 absent de Segoe UI");
            Verifier(!DirectWrite.CaracterePresent("Famille Inexistante 7Q", 0x41), "icônes : famille absente, caractère absent");

            // Une icône présente se dessine, une absente non.
            Verifier(Encre("\uE701") > 0, "icônes : icône présente dessinée (témoin)");
            Egal(0, Encre("\uE000"), "icônes : icône absente de la police, rien dessiné");

            // Chaque icône du programme est dans la police de cette machine, dans Segoe MDL2 Assets et dans
            // la liste publiée par Microsoft (« Segoe MDL2 Assets icons »), sauf celles notées plus bas.
            // Vérifier cette page avant d'en ajouter une.
            const string listees = "E701 E702 E705 E706 E707 E708 E709 E70B E70D E70E E70F E710 E711 E713 E714 E715 E718 E71B E71D E720 E721 E722 E72C E72E E738 E73E E740 E748 E749 E74D E74F E756 E765 E767 E768 E769 E76B E76C E771 E772 E774 E776 E777 E77A E77B E77F E783 E787 E7BA E7C3 E7C4 E7E8 E7F4 E7F5 E7F6 E7FC E81C E838 E839 E83D E83E E83F E850 E872 E873 E874 E88E E892 E893 E894 E895 E896 E8A5 E8A7 E8BB E8C8 E8D2 E8D6 E8EF E945 E946 E962 E992 E993 E994 E995 E9D9 E9E9 EA18 EA8F EC4F ECF0 EDA2 F384";
            const string nonListees = "ED1A";
            var connues = new HashSet<string>((listees + " " + nonListees).Split(' '));
            var employees = IconesDuProgramme();
            Verifier(employees.Count >= 80, "icônes : relevé des icônes du programme (" + employees.Count + ")");
            var hors = new List<string>(); var absentes = new List<string>();
            foreach (int c in employees)
            {
                string h = c.ToString("X4");
                if (!connues.Contains(h)) hors.Add(h);
                if (!DirectWrite.CaracterePresent(Design.Interface.Theme.ICONES, c) || !DirectWrite.CaracterePresent("Segoe MDL2 Assets", c)) absentes.Add(h);
            }
            Egal("", string.Join(" ", hors), "icônes : toutes vérifiées contre la liste de Windows 10");
            Egal("", string.Join(" ", absentes), "icônes : toutes présentes dans les polices d'icônes de ce poste");
        }

        // Nombre de pixels marqués par le texte sur une toile vide.
        static int Encre(string texte)
        {
            const int l = 40, h = 40;
            IntPtr mem = System.Runtime.InteropServices.Marshal.AllocHGlobal(l * h * 4);
            try
            {
                for (int i = 0; i < l * h * 4; i++) System.Runtime.InteropServices.Marshal.WriteByte(mem, i, 0);
                var t = new Design.Interface.Toile(mem, l, h);
                new Design.Interface.Pinceau(t).Ecrire(texte, new RectF(0, 0, l, h), Design.Interface.Theme.MenuGlyphe, Design.Interface.Theme.Texte, DirectWrite.ALIGNE_CENTRE, false);
                int n = 0;
                for (int y = 0; y < h; y++) for (int x = 0; x < l; x++) if (t.Lire(x, y, 3) != 0) n++;
                return n;
            }
            finally { System.Runtime.InteropServices.Marshal.FreeHGlobal(mem); }
        }

        // Le code compilé ne doit rien demander de plus récent que Windows 10 1809 (build 17763).
        static void PlancherDeVersion()
        {
            Verifier(Programme.VersionSuffisante(new Version(10, 0, 17763)), "plancher : Windows 10 1809 servi");
            Verifier(!Programme.VersionSuffisante(new Version(10, 0, 17134)), "plancher : Windows 10 1803 refusé");
            Verifier(Programme.VersionSuffisante(new Version(10, 0, 26300)), "plancher : Windows 11 servi");
            Verifier(!Programme.VersionSuffisante(new Version(6, 3, 9600)), "plancher : Windows 8.1 refusé");
            Verifier(Programme.VersionSuffisante(Environment.OSVersion.Version), "plancher : ce poste servi");

            // Build qui apporte chaque version de UniversalApiContract, d'après Microsoft. Une version
            // absente de la table fait échouer l'essai : la vérifier avant de l'ajouter.
            var builds = new Dictionary<int, int> { { 1, 10240 }, { 2, 10586 }, { 3, 14393 }, { 4, 15063 }, { 5, 16299 }, { 6, 17134 }, { 7, 17763 }, { 8, 18362 } };
            string erreurs;
            Dictionary<string, string> origines;
            // Le décor ne naît que sur une plaque de verre, et Windows n'en accorde qu'à partir de la build 22000 : lui seul peut
            // employer des membres plus récents que le plancher.
            Func<MethodBase, bool> decor = m => { for (var t = m.DeclaringType; t != null; t = t.DeclaringType) if (t == typeof(Decor) || t.Name == "Atmosphere" || t.Name == "Jauges") return true; return false; };
            var createurs = new List<string>();
            foreach (var x in InstructionsDuProgramme())
            {
                if (x.Item2.OperandType == System.Reflection.Emit.OperandType.InlineString || decor(x.Item1) || x.Item2 != System.Reflection.Emit.OpCodes.Newobj) continue;
                MethodBase c;
                try { c = x.Item1.Module.ResolveMethod(x.Item3, x.Item1.DeclaringType.IsGenericType ? x.Item1.DeclaringType.GetGenericArguments() : null, x.Item1.IsGenericMethod ? x.Item1.GetGenericArguments() : null); }
                catch (Exception) { continue; }
                if (c.DeclaringType == typeof(Decor)) createurs.Add(x.Item1.DeclaringType.Name);
            }
            Egal("Plaque", string.Join(" ", createurs), "plancher : seule une plaque de verre accordée par Windows crée un décor");
            var contrats = ContratsWinRT(m => !decor(m), out erreurs, out origines);
            Egal("", erreurs, "plancher : chaque membre WinRT employé se résout");
            int universel; contrats.TryGetValue("UniversalApiContract", out universel);
            Verifier(universel >= 1, "plancher : relevé des contrats WinRT lu (UniversalApiContract " + universel + ")");
            int build; builds.TryGetValue(universel, out build);
            Verifier(build > 0 && build <= Programme.BUILD_MINIMAL, "plancher : UniversalApiContract " + universel + " (build " + build + ", par " + (universel > 0 ? origines["UniversalApiContract"] : "aucun") + ") au plus " + Programme.BUILD_MINIMAL);
            int fondation; contrats.TryGetValue("FoundationContract", out fondation);
            Verifier(fondation <= 1, "plancher : FoundationContract " + fondation + " (par " + (fondation > 0 ? origines["FoundationContract"] : "aucun") + ") au plus 1 (Windows 10 1507) ; plus récent : vérifier son build avant de relever ce seuil");
        }
    }
}
