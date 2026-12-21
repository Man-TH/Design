using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using Design.Capsule;
using Design.Interface;
using Design.Natif;

namespace Design.Essais
{
    // Couleur d'accent : lue dans le registre et comparée à UISettings. Toutes les teintes du thème doivent
    // en dériver, et l'avis de Windows doit faire repeindre les surfaces.
    public static partial class Lanceur
    {
        sealed class Pastille : Surface
        {
            public int Dessins; public Couleur Vue;
            public Pastille() : base("Design.Essai.Accent", false, false) { }
            protected override void Dessiner(Pinceau p) { Dessins++; Vue = Theme.Accent; p.Remplir(new RectF(0, 0, Largeur, Hauteur), Vue); }
        }

        static void AccentDeWindows()
        {
            // 1. Lecture du registre et repli, comparés l'un à l'autre. UISettings est fiable ici : c'est son
            // premier appel dans ce processus.
            var lue = CouleurAccent.Lire();
            Verifier(lue != null && lue.Length == 7, "accent : sept teintes lues dans Windows");
            var cle = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent");
            var octets = cle == null ? null : cle.GetValue("AccentPalette") as byte[];
            if (cle != null) cle.Dispose();
            Verifier(octets != null && octets.Length >= 28, "accent : palette du registre lue (voie indépendante)");
            if (lue == null || octets == null || octets.Length < 28) return;
            var ui = new Windows.UI.ViewManagement.UISettings();
            var types = new[] { Windows.UI.ViewManagement.UIColorType.AccentDark3, Windows.UI.ViewManagement.UIColorType.AccentDark2, Windows.UI.ViewManagement.UIColorType.AccentDark1, Windows.UI.ViewManagement.UIColorType.Accent, Windows.UI.ViewManagement.UIColorType.AccentLight1, Windows.UI.ViewManagement.UIColorType.AccentLight2, Windows.UI.ViewManagement.UIColorType.AccentLight3 };
            var repli = CouleurAccent.ParUISettings();
            for (int j = 0; j < 7; j++)
            {
                var w = ui.GetColorValue(types[j]);
                var u = new Couleur(w.R, w.G, w.B, 1f);
                Verifier(u.Meme(lue[j]), "accent : teinte " + j + " lue = interface de Windows (" + Hex(lue[j]) + " / " + Hex(u) + ")");
                int o = (6 - j) * 4;
                var r = new Couleur(octets[o], octets[o + 1], octets[o + 2], 1f);
                Verifier(r.Meme(repli[j]), "accent : teinte " + j + " du repli = registre (" + Hex(repli[j]) + " / " + Hex(r) + ")");
            }
            Verifier(CouleurAccent.Palette(null) == null && CouleurAccent.Palette(new byte[27]) == null, "accent : palette absente ou tronquée refusée (repli)");
            Verifier(Theme.Accent.Meme(lue[CouleurAccent.BASE]), "accent : le thème démarre sur l'accent de Windows (" + Hex(Theme.Accent) + ")");

            // 2. Avec deux palettes différentes, chaque teinte du thème doit changer. Une teinte figée échoue
            // ici.
            var bleue = CouleurAccent.ParDefaut;
            var orange = new[] { C(0x69, 0x12, 0x02), C(0xA1, 0x31, 0x05), C(0xE0, 0x53, 0x07), C(0xF7, 0x63, 0x0C), C(0xF8, 0x74, 0x1D), C(0xFB, 0x9A, 0x44), C(0xFE, 0xBD, 0x68) };
            try
            {
                Theme.AppliquerAccent(bleue);
                var avant = new[] { Theme.Accent, Theme.MenuSelectionHaut, Theme.ProgressionIndeterminee, Theme.CapsuleEgaliseur, Theme.LanceurReglageFond };
                Verifier(Theme.AppliquerAccent(orange), "accent : une palette neuve est vue comme un changement");
                Verifier(!Theme.AppliquerAccent(orange), "accent : la même palette ne change rien (aucun repeint inutile)");
                var apres = new[] { Theme.Accent, Theme.MenuSelectionHaut, Theme.ProgressionIndeterminee, Theme.CapsuleEgaliseur, Theme.LanceurReglageFond };
                string[] noms = { "Accent", "MenuSelectionHaut", "ProgressionIndeterminee", "CapsuleEgaliseur", "LanceurReglageFond" };
                for (int i = 0; i < noms.Length; i++) Verifier(!avant[i].Meme(apres[i]), "accent : " + noms[i] + " suit la palette");
                Verifier(Theme.Accent.Meme(orange[CouleurAccent.BASE]), "accent : base de la palette");
                Verifier(Theme.MenuSelectionHaut.Meme(orange[CouleurAccent.CLAIR1]), "accent : haut de la sélection d'un cran plus clair");
                Verifier(Theme.ProgressionIndeterminee.Meme(orange[CouleurAccent.BASE].Opacite(.55f)), "accent : progression indéterminée à 55 %");
                Verifier(Theme.CapsuleEgaliseur.Meme(orange[CouleurAccent.CLAIR3]), "accent : égaliseur trois crans plus clair");
                Verifier(FormesCapsule.Contraste(Theme.CapsuleEgaliseur, Theme.CapsuleMilieu) >= 3, "accent : égaliseur lisible sur l'île (3:1)");
                Verifier(Theme.LanceurReglageFond.R > Theme.LanceurReglageFond.B, "accent : tuile des réglages teintée d'orange");
                Verifier(Theme.MenuSelectionHaut.R + Theme.MenuSelectionHaut.G + Theme.MenuSelectionHaut.B > Theme.Accent.R + Theme.Accent.G + Theme.Accent.B, "accent : haut de la sélection plus clair que la base");
            }
            finally { Theme.AppliquerAccent(lue); }

            // 3. Aucun bleu d'accent écrit en dur dans le code.
            string src = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\src"));
            int fichiers = 0;
            var figes = new Regex(@"new Couleur\(\s*(0x3D,\s*0x8B,\s*0xFF|0x5C,\s*0xA0,\s*0xFF|0x9F,\s*0xC3,\s*0xFF|0x3A,\s*0x4C,\s*0x66|61,\s*139,\s*255|92,\s*160,\s*255)", RegexOptions.IgnoreCase);
            foreach (var f in Directory.GetFiles(src, "*.cs", SearchOption.AllDirectories))
            {
                fichiers++;
                foreach (Match m in figes.Matches(File.ReadAllText(f))) Verifier(false, "accent figé écrit dans " + Path.GetFileName(f) + " : " + m.Value);
            }
            Verifier(fichiers > 100, "accent : tout le code relu (" + fichiers + " fichiers)");

            // 4. L'avis de Windows fait relire et repeindre ; un autre avis ne fait rien.
            var pastille = new Pastille();
            IntPtr texte = Marshal.StringToHGlobalUni("ImmersiveColorSet"), autre = Marshal.StringToHGlobalUni("Policy");
            try
            {
                pastille.Placer(-200, -200, 20, 20);
                pastille.Afficher(false);
                Pomper(50);
                Theme.AppliquerAccent(Theme.Accent.Meme(orange[CouleurAccent.BASE]) ? bleue : orange);
                int d0 = pastille.Dessins;
                Win32.SendMessage(pastille.Hwnd, Win32.WM_SETTINGCHANGE, IntPtr.Zero, autre);
                Pomper(100);
                Verifier(!Theme.Accent.Meme(lue[CouleurAccent.BASE]) && pastille.Dessins == d0, "accent : un autre réglage annoncé ne relit rien");
                // L'avis général arrive avant que UISettings soit à jour : il ne relit rien.
                Win32.SendMessage(pastille.Hwnd, Win32.WM_SETTINGCHANGE, IntPtr.Zero, texte);
                Win32.SendMessage(pastille.Hwnd, Win32.WM_DWMCOLORIZATIONCOLORCHANGED, IntPtr.Zero, IntPtr.Zero);
                Pomper(100);
                Verifier(!Theme.Accent.Meme(lue[CouleurAccent.BASE]) && pastille.Dessins == d0, "accent : l'avis général de Windows ne relit plus rien");
                // Deux avis levés sur un autre fil : une seule relecture, un seul repeint.
                string repere = "Essai de l'accent " + Guid.NewGuid().ToString("N");
                Journal.Info(repere);
                var fil = new System.Threading.Thread(delegate() { CouleurAccent.Annoncer(); CouleurAccent.Annoncer(); });
                fil.Start(); fil.Join();
                Pomper(150);
                int relectures = Relectures(repere);
                Verifier(relectures == 1, "accent : deux annonces rapprochées, une seule relecture (" + relectures + ")");
                Verifier(Theme.Accent.Meme(lue[CouleurAccent.BASE]), "accent : l'annonce de la veille relit l'accent de Windows (" + Hex(Theme.Accent) + ")");
                Verifier(pastille.Dessins == d0 + 1 && pastille.Vue.Meme(lue[CouleurAccent.BASE]), "accent : la surface visible est repeinte une fois, à la nouvelle couleur (" + (pastille.Dessins - d0) + ")");
                Theme.AppliquerAccent(bleue.Meme(lue) ? orange : bleue);
                fil = new System.Threading.Thread(delegate() { CouleurAccent.Annoncer(); });
                fil.Start(); fil.Join();
                Pomper(150);
                Verifier(Theme.Accent.Meme(lue[CouleurAccent.BASE]), "accent : l'annonce suivante relit de nouveau");
            }
            finally
            {
                Marshal.FreeHGlobal(texte); Marshal.FreeHGlobal(autre);
                pastille.Dispose();
                Theme.AppliquerAccent(lue);
            }

            // 5. La clé est surveillée dès la première surface, une seule fois.
            var champ = typeof(CouleurAccent).GetField("veille", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            var veille = champ.GetValue(null) as VeilleRegistre;
            Verifier(veille != null && veille.Active, "accent : la clé de l'accent de Windows est veillée");
            CouleurAccent.Suivre();
            Verifier(ReferenceEquals(veille, champ.GetValue(null)), "accent : une seule veille pour tout le processus");

            // 6. Surveillance du registre sur une clé d'essai : chaque écriture signale ; une fois libérée,
            // plus rien.
            const string essai = @"Software\DesignEssais\Veille";
            var signal = new System.Threading.ManualResetEvent(false);
            try
            {
                using (Registry.CurrentUser.CreateSubKey(essai)) { }
                var v = new VeilleRegistre(essai, delegate { signal.Set(); });
                try
                {
                    Verifier(v.Active, "veille : clé ouverte");
                    Verifier(!signal.WaitOne(150), "veille : rien sans écriture");
                    using (var k = Registry.CurrentUser.CreateSubKey(essai)) k.SetValue("a", 1);
                    Verifier(signal.WaitOne(2000), "veille : une écriture est signalée");
                    signal.Reset();
                    using (var k = Registry.CurrentUser.CreateSubKey(essai)) k.SetValue("a", 2);
                    Verifier(signal.WaitOne(2000), "veille : réarmée, l'écriture suivante aussi");
                    signal.Reset();
                }
                finally { v.Dispose(); }
                v.Dispose();
                Verifier(!signal.WaitOne(300), "veille : la libération ne signale rien");
                using (var k = Registry.CurrentUser.CreateSubKey(essai)) k.SetValue("a", 3);
                Verifier(!signal.WaitOne(300), "veille : libérée, plus aucun signal");
                using (var absente = new VeilleRegistre(essai + @"\Absente", delegate { }))
                    Verifier(!absente.Active, "veille : clé absente, veille inactive");

                // Clés seules : une valeur réécrite ne signale rien, une clé créée oui.
                signal.Reset();
                using (var cles = new VeilleRegistre(RegistryHive.CurrentUser, essai, false, delegate { signal.Set(); }))
                {
                    Verifier(cles.Active, "veille des clés : clé ouverte");
                    using (var k = Registry.CurrentUser.CreateSubKey(essai)) k.SetValue("a", 4);
                    Verifier(!signal.WaitOne(300), "veille des clés : une valeur écrite ne signale rien");
                    using (Registry.CurrentUser.CreateSubKey(essai + @"\Neuve")) { }
                    Verifier(signal.WaitOne(2000), "veille des clés : une clé créée est signalée");
                }
                // HKLM en lecture seule, pour Windows Update.
                using (var machine = new VeilleRegistre(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update", false, delegate { }))
                    Verifier(machine.Active, "veille de la machine : clé de Windows Update ouverte");
            }
            finally
            {
                try { Registry.CurrentUser.DeleteSubKeyTree(essai, false); } catch (Exception) { }
                try { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\DesignEssais")) if (k != null && k.SubKeyCount == 0 && k.ValueCount == 0) Registry.CurrentUser.DeleteSubKey(@"Software\DesignEssais", false); } catch (Exception) { }
                signal.Dispose();
            }
        }

        // Relectures notées au journal après le repère. Le journal a pu être archivé entre-temps.
        static int Relectures(string repere)
        {
            string p = Path.Combine(Journal.Dossier, "journal.precedent.txt"), j = Path.Combine(Journal.Dossier, "journal.txt");
            string texte = (File.Exists(p) ? File.ReadAllText(p) : "") + (File.Exists(j) ? File.ReadAllText(j) : "");
            int i = texte.LastIndexOf(repere, StringComparison.Ordinal);
            return i < 0 ? -1 : Regex.Matches(texte.Substring(i), "Couleur d'accent de Windows (relue|changée)").Count;
        }

        static Couleur C(int r, int g, int b) { return new Couleur(r, g, b, 1f); }
        static string Hex(Couleur c) { return ((int)Math.Round(c.R * 255)).ToString("X2") + ((int)Math.Round(c.G * 255)).ToString("X2") + ((int)Math.Round(c.B * 255)).ToString("X2"); }
    }

    static class Palettes
    {
        public static bool Meme(this Couleur[] a, Couleur[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (!a[i].Meme(b[i])) return false;
            return true;
        }
    }
}
