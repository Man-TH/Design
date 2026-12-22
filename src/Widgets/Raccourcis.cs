using System;
using System.Collections.Generic;
using System.IO;
using Design.Interface;
using Design.Natif;

namespace Design.Widgets
{
    // Boutons vers des applications, dossiers, réglages ou documents, écrits dans « raccourcis.txt » (« Nom |
    // cible » par ligne). Un clic hors des boutons ouvre le fichier.
    public sealed class Raccourcis : Widget
    {
        const int MAX = 10;
        // Contenu par défaut : des dossiers et des réglages, puisque les applications sont déjà dans le dock.
        static readonly string MODELE = Langue.T("# Un raccourci par ligne : nom | application, dossier, document ou adresse ms-settings:\r\n"
            + "Téléchargements | shell:Downloads\r\nDocuments | shell:Personal\r\nAffichage | ms-settings:display\r\nSon | ms-settings:sound\r\n"
            + "Bluetooth | ms-settings:bluetooth\r\nMises à jour | ms-settings:windowsupdate\r\n",
            "# One shortcut per line: name | app, folder, document or ms-settings: address\r\n"
            + "Downloads | shell:Downloads\r\nDocuments | shell:Personal\r\nDisplay | ms-settings:display\r\nSound | ms-settings:sound\r\n"
            + "Bluetooth | ms-settings:bluetooth\r\nUpdates | ms-settings:windowsupdate\r\n");
        readonly string chemin;
        FileSystemWatcher veille;
        List<KeyValuePair<string, string>> liens = new List<KeyValuePair<string, string>>();
        readonly Dictionary<string, ImagePixels> icones = new Dictionary<string, ImagePixels>(StringComparer.OrdinalIgnoreCase);

        public Raccourcis(string dossier) { chemin = Path.Combine(dossier, "raccourcis.txt"); }

        public override string Cle { get { return "raccourcis"; } }
        public override string Nom { get { return Langue.T("Raccourcis", "Shortcuts"); } }
        public override Format[] Formats { get { return new[] { Format.Moyen, Format.Petit, Format.Grand }; } }
        public override Action Ouvrir { get { return Editer; } }
        void Editer() { Veille.Editer(chemin, MODELE); }

        public override void Demarrer() { veille = Veille.Dossier(Path.GetDirectoryName(chemin), Path.GetFileName(chemin), Change); }
        public override void Arreter() { Veille.Arreter(ref veille); icones.Clear(); }

        public override void Relire(DateTime t)
        {
            var l = File.Exists(chemin) ? Veille.Lignes(chemin) : MODELE.Split(new[] { "\r\n" }, StringSplitOptions.None);
            if (l != null) liens = Lire(l, MAX);
        }

        public static List<KeyValuePair<string, string>> Lire(IEnumerable<string> lignes, int max)
        {
            var r = new List<KeyValuePair<string, string>>();
            foreach (var brute in lignes)
            {
                string s = brute.Trim();
                if (s.Length == 0 || s[0] == '#') continue;
                int b = s.IndexOf('|');
                string nom = b < 0 ? Path.GetFileNameWithoutExtension(s) : s.Substring(0, b).Trim(), cible = b < 0 ? s : s.Substring(b + 1).Trim();
                if (cible.Length == 0) continue;
                r.Add(new KeyValuePair<string, string>(nom.Length > 0 ? nom : cible, Environment.ExpandEnvironmentVariables(cible)));
                if (r.Count >= max) break;
            }
            return r;
        }

        ImagePixels Icone(string cible)
        {
            ImagePixels i;
            if (icones.TryGetValue(cible, out i)) return i;
            string source = Source(cible, Environment.GetEnvironmentVariable("PATH"));
            try { i = source == null ? null : Applications.Icone(source, 64); }
            catch (Exception) { i = null; }
            icones[cible] = i;
            return i;
        }

        // Icône propre à chaque page « ms-settings: », plutôt que celle des Paramètres pour toutes. Null pour
        // une autre cible.
        public static string GlypheDe(string cible)
        {
            if (cible == null || !cible.StartsWith("ms-settings:", StringComparison.OrdinalIgnoreCase)) return null;
            string page = cible.Substring(12).ToLowerInvariant();
            if (page.StartsWith("display")) return "\uE7F4";
            if (page.StartsWith("sound")) return "\uE767";
            if (page.StartsWith("bluetooth")) return "\uE702";
            if (page.StartsWith("windowsupdate")) return "\uE895";
            if (page.StartsWith("network")) return "\uE701";
            if (page.StartsWith("personalization")) return "\uE771";
            if (page.StartsWith("privacy")) return "\uE72E";
            if (page.StartsWith("apps")) return "\uE71D";
            if (page.StartsWith("power") || page.StartsWith("batterysaver")) return "\uE83F";
            return "\uE713";
        }

        const string PARAMETRES = "windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel";

        // Chemin dont l'Explorateur sait tirer une icône. Un programme donné par son seul nom est cherché
        // dans Windows, puis dans le PATH. Null pour une autre adresse.
        public static string Source(string cible, string path)
        {
            if (string.IsNullOrEmpty(cible)) return null;
            if (Applications.EstChemin(cible) || cible.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)) return cible;
            if (cible.StartsWith("ms-settings:", StringComparison.OrdinalIgnoreCase)) return PARAMETRES;
            if (cible.IndexOf(':') >= 0 || cible.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
            var dossiers = new List<string> { Environment.SystemDirectory, Environment.GetEnvironmentVariable("SystemRoot") };
            if (path != null) dossiers.AddRange(path.Split(';'));
            foreach (var d in dossiers)
            {
                if (string.IsNullOrWhiteSpace(d)) continue;
                string c;
                try { c = Path.Combine(Environment.ExpandEnvironmentVariables(d.Trim()), cible); } catch (ArgumentException) { continue; }
                if (File.Exists(c)) return c;
            }
            return null;
        }

        // Un clavier : chaque raccourci est une touche qui s'enfonce au survol. Deux colonnes, sur deux à
        // quatre rangées selon la taille.
        public override void Peindre(Scene s)
        {
            s.Fond(new Couleur(0x1A, 0x1C, 0x22, .90f), new Couleur(0x0C, 0x0D, 0x11, .94f), 0);
            int colonnes = 2, rangees = s.Petit ? 2 : !s.Grand ? 3 : Math.Max(2, Math.Min(4, (liens.Count + 1) / 2));
            const float E = 8;
            var z = new RectF(s.Cadre.G + Theme.WidgetMargeSerree, s.Cadre.H + Theme.WidgetMargeSerree, s.Cadre.D - Theme.WidgetMargeSerree, s.Cadre.B - Theme.WidgetMargeSerree);
            float lt = (z.D - z.G - (colonnes - 1) * E) / colonnes, ht = (z.B - z.H - (rangees - 1) * E) / rangees;
            float rayon = Theme.WidgetRayon - Theme.WidgetMargeSerree;
            if (liens.Count == 0)
            {
                for (int i = 0; i < colonnes; i++)
                {
                    float x = z.G + i * (lt + E);
                    s.P.ContourArrondi(new RectF(x, z.H, x + lt, z.H + ht), rayon, Theme.Bleu.Opacite(.28f), 1);
                }
                s.Consigne(new RectF(z.G + 4, z.H + ht + E, z.D - 4, z.B - 4), Theme.Bleu, Langue.T("Aucun raccourci", "No shortcuts"), Langue.T("Lieux, réglages, documents", "Places, settings, documents"), Langue.T("Ajouter", "Add"), Editer);
                return;
            }
            for (int i = 0; i < liens.Count && i < colonnes * rangees; i++)
            {
                float x = z.G + (i % colonnes) * (lt + E), y = z.H + (i / colonnes) * (ht + E);
                string cible = liens[i].Value, sous = "t:" + cible;
                bool sur = s.Survol(sous);
                var socle = new RectF(x, y, x + lt, y + ht);
                var dessus = new RectF(x + 1, y + (sur ? 2 : 0), x + lt - 1, y + ht - (sur ? 1 : 3));
                Touche(s, socle, dessus, rayon, sur, Theme.Palette[i % Theme.Palette.Length]);
                string glyphe = GlypheDe(cible);
                var ic = glyphe == null ? Icone(cible) : null;
                if (lt < 90)
                {
                    float cx = (dessus.G + dessus.D) / 2, cy = (dessus.H + dessus.B) / 2;
                    if (glyphe != null) s.Glyphe(glyphe, cx, cy, Theme.WidgetGlypheGrand, Theme.Texte);
                    else if (ic != null) s.P.Image(ic, new RectF(cx - 16, cy - 16, cx + 16, cy + 16), 1);
                    else s.Ecrire(Texte.Initiale(liens[i].Key), dessus, Theme.WidgetGrand, Theme.Texte, DirectWrite.ALIGNE_CENTRE);
                }
                else if (ht < 48)
                {
                    float cy = (dessus.H + dessus.B) / 2;
                    if (glyphe != null) s.Glyphe(glyphe, dessus.G + 18, cy, Theme.WidgetGlyphe, Theme.Texte);
                    else if (ic != null) s.P.Image(ic, new RectF(dessus.G + 9, cy - 9, dessus.G + 27, cy + 9), 1);
                    s.Ecrire(liens[i].Key, new RectF(dessus.G + 34, cy - 9, dessus.D - 16, cy + 9), Theme.WidgetLegendeGras, Theme.Texte);
                }
                else
                {
                    if (glyphe != null) s.Glyphe(glyphe, dessus.G + 20, dessus.H + 19, Theme.WidgetGlypheGrand, Theme.Texte);
                    else if (ic != null) s.P.Image(ic, new RectF(dessus.G + 9, dessus.H + 8, dessus.G + 31, dessus.H + 30), 1);
                    s.Ecrire(liens[i].Key, new RectF(dessus.G + 9, dessus.B - 22, dessus.D - 6, dessus.B - 5), Theme.WidgetLegendeGras, Theme.Texte);
                }
                s.Zone(sous, socle, delegate { Applications.Lancer(cible); });
            }
        }

        // Une touche : socle, dessus en dégradé, liseré clair, voyant de couleur.
        static void Touche(Scene s, RectF socle, RectF dessus, float rayon, bool enfoncee, Couleur voyant)
        {
            s.P.RemplirArrondi(socle, rayon, new Couleur(0, 0, 0, .45f));
            var haut = enfoncee ? new Couleur(0x4A, 0x4E, 0x58, 1f) : new Couleur(0x44, 0x48, 0x52, 1f);
            var bas = enfoncee ? new Couleur(0x34, 0x37, 0x3F, 1f) : new Couleur(0x2B, 0x2E, 0x35, 1f);
            s.P.ArrondiDegrade(dessus, rayon - 1, 0, dessus.H, 0, dessus.B, new[] { haut, bas }, new[] { 0f, 1f });
            s.P.ContourDegrade(dessus, rayon - 1, 1, new Couleur(255, 255, 255, .20f), new Couleur(255, 255, 255, .02f));
            float vx = dessus.D - 9, vy = dessus.H + 9;
            s.P.Halo(vx, vy, 6, 6, voyant.Opacite(.55f));
            s.P.Disque(vx, vy, 2.6f, voyant);
        }
    }
}
