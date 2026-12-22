using System;
using System.Collections.Generic;
using System.IO;
using Design.Interface;
using Design.Natif;

namespace Design.Widgets
{
    // Liste à cocher dans « rappels.txt » (« [ ] à faire », « [x] fait », ou une simple ligne). Cocher
    // réécrit la ligne. Un clic ailleurs ouvre le fichier.
    public sealed class Rappels : Widget
    {
        public const int MAX = 6;
        readonly string chemin;
        FileSystemWatcher veille;
        string[] lignes = new string[0];

        public sealed class Rappel { public int Ligne; public string Texte; public bool Fait; }

        public Rappels(string dossier) { chemin = Path.Combine(dossier, "rappels.txt"); }

        public override string Cle { get { return "rappels"; } }
        public override string Nom { get { return Langue.T("Rappels", "Reminders"); } }
        public override Format[] Formats { get { return new[] { Format.Moyen, Format.Grand }; } }
        public override Action Ouvrir { get { return Editer; } }
        void Editer() { Veille.Editer(chemin, Langue.T("[ ] Premier rappel\r\n", "[ ] First reminder\r\n")); }

        public override void Demarrer() { veille = Veille.Dossier(Path.GetDirectoryName(chemin), Path.GetFileName(chemin), Change); }
        public override void Arreter() { Veille.Arreter(ref veille); }
        public override void Relire(DateTime t) { var l = Veille.Lignes(chemin); if (l != null) lignes = l; }

        public static List<Rappel> Lire(string[] l)
        {
            var r = new List<Rappel>();
            for (int i = 0; i < l.Length; i++)
            {
                string s = l[i].Trim();
                if (s.Length == 0 || s[0] == '#') continue;
                bool fait = false;
                if (s.StartsWith("[x]", StringComparison.OrdinalIgnoreCase)) { fait = true; s = s.Substring(3); }
                else if (s.StartsWith("[ ]") || s.StartsWith("[]")) s = s.Substring(s[1] == ']' ? 2 : 3);
                else s = s.TrimStart('-', '*', '•');
                s = s.Trim();
                if (s.Length > 0) r.Add(new Rappel { Ligne = i, Texte = s, Fait = fait });
            }
            return r;
        }

        // Coche ou décoche une ligne ; le reste du fichier ne change pas.
        public static string[] Basculer(string[] l, int ligne)
        {
            var c = (string[])l.Clone();
            var r = Lire(new[] { l[ligne] });
            if (r.Count == 1) c[ligne] = (r[0].Fait ? "[ ] " : "[x] ") + r[0].Texte;
            return c;
        }

        internal void Cocher(int ligne, string attendu)
        {
            try
            {
                var l = File.ReadAllLines(chemin);
                if (ligne < 0 || ligne >= l.Length || l[ligne] != attendu)
                {
                    Change();
                    Journal.Echouer(Langue.T("La liste des rappels a changé", "The reminder list has changed"), Langue.T("Vérifiez le rappel avant de le cocher à nouveau.", "Check the reminder before ticking it again."));
                    return;
                }
                Sauvegarde.Lignes(chemin, Basculer(l, ligne), true);
            }
            catch (IOException e) { Journal.Echouer(Langue.T("Rappel non enregistré", "Reminder not saved"), e.Message); }
            catch (UnauthorizedAccessException e) { Journal.Echouer(Langue.T("Rappel non enregistré", "Reminder not saved"), e.Message); }
        }

        // Un grain par rappel, allumé quand il est fait. S'ils ne tiennent pas (moins de 4 px), une barre les
        // remplace.
        public const float GRAIN_MIN = 4, ECART = 3;
        public static bool EnGrains(int total, float largeur) { return total > 0 && (largeur - (total - 1) * ECART) / total >= GRAIN_MIN; }

        static void Chapelet(Scene s, RectF z, int total, int faits)
        {
            float l = z.D - z.G, e = z.B - z.H;
            var eteint = Theme.Texte.Opacite(.12f);
            if (!EnGrains(total, l))
            {
                s.Capsule(z, eteint);
                if (faits > 0) s.Capsule(new RectF(z.G, z.H, z.G + Math.Max(e, l * faits / total), z.B), Theme.Orange);
                return;
            }
            float g = (l - (total - 1) * ECART) / total;
            for (int i = 0; i < total; i++)
            {
                float x = z.G + i * (g + ECART);
                s.Capsule(new RectF(x, z.H, x + g, z.B), i < faits ? Theme.Orange : eteint);
            }
        }

        internal static string Nouveau { get { return Langue.T("Nouveau rappel", "New reminder"); } }

        // La ligne suivante est déjà là, prête à recevoir le prochain rappel.
        void Ajout(Scene s, float cy, float h)
        {
            bool sur = s.Survol("nouveau");
            s.P.Anneau(s.G + 8.5f, cy, 7.6f, 1.4f, 1, Theme.Texte.Opacite(sur ? .5f : .22f));
            s.Glyphe("\uE710", s.G + 8.5f, cy, Theme.WidgetGlyphePetit, Theme.Texte.Opacite(sur ? 1 : .5f));
            s.Ecrire(Nouveau, new RectF(s.G + 26, cy - 10, s.D, cy + 10), Theme.WidgetTexte, sur ? Theme.Texte : Theme.Texte3);
            s.Zone("nouveau", new RectF(s.G - 4, cy - h / 2, s.D, cy + h / 2), Editer);
        }

        // Nombre de rappels à faire, puis la liste, ceux à faire en premier.
        public override void Peindre(Scene s)
        {
            var r = Lire(lignes);
            r.Sort((a, b) => a.Fait != b.Fait ? a.Fait.CompareTo(b.Fait) : a.Ligne.CompareTo(b.Ligne));
            int afaire = r.FindAll(x => !x.Fait).Count;
            s.Halo(1, 0, .7f, .9f, Theme.Orange.Opacite(.12f));
            s.Texte(Langue.T("Rappels", "Reminders"), s.G, s.H - 2, s.L - 60, Theme.WidgetTitre, Theme.Orange);
            s.Ecrire(afaire.ToString(), new RectF(s.D - 80, s.H - 10, s.D, s.H + 26), Theme.WidgetGrand, Theme.Orange, DirectWrite.ALIGNE_FIN);
            if (r.Count > 0) Chapelet(s, new RectF(s.G, s.H + 17, s.D - 64, s.H + 20), r.Count, r.Count - afaire);
            float y = s.H + 26, h = 24;
            if (r.Count == 0 && !s.Grand)
            {
                // Liste vide : deux cases éteintes et une consigne.
                for (int i = 0; i < 2; i++)
                {
                    float yl = y + 4 + i * 20;
                    s.P.ContourArrondi(new RectF(s.G, yl, s.G + 14, yl + 14), 7, Theme.Orange.Opacite(.35f), 1.5f);
                    s.Squelette(new RectF(s.G + 22, yl + 4, s.G + 22 + s.L * (i == 0 ? .5f : .32f), yl + 10), Theme.Orange, .18f - .05f * i);
                }
                s.Consigne(new RectF(s.G, y + 46, s.D, s.B), Theme.Orange, Langue.T("Aucun rappel", "No reminders"), Langue.T("Tout est fait", "All done"), Langue.T("Ajouter un rappel", "Add a reminder"), Editer);
                return;
            }
            if (r.Count == 0)
            {
                // Grand et vide : des lignes réglées et des cases éteintes, avec « Tout est fait » en bas.
                y += 6;
                int lignesVides = (int)((s.B - 26 - y) / h);
                for (int i = 0; i < lignesVides; i++)
                {
                    float cy = y + i * h + h / 2 - 2;
                    bool premiere = i == 0, sur = premiere && s.Survol("nouveau");
                    if (premiere) { s.P.Disque(s.G + 8.5f, cy, 8.5f, Theme.Orange.Opacite(sur ? .9f : .7f)); s.Glyphe("\uE710", s.G + 8.5f, cy, Theme.WidgetGlyphePetit, Theme.CapsuleSombre); }
                    else s.P.Anneau(s.G + 8.5f, cy, 7.6f, 1.4f, 1, Theme.Texte.Opacite(.14f));
                    if (premiere) s.Ecrire(Nouveau, new RectF(s.G + 26, cy - 10, s.D, cy + 10), Theme.WidgetTexte, sur ? Theme.Texte : Theme.Texte2);
                    s.P.Segment(s.G + 26, y + (i + 1) * h - 2, s.D, y + (i + 1) * h - 2, 1, Theme.Texte.Opacite(.08f));
                    if (premiere) s.Zone("nouveau", new RectF(s.G - 4, cy - h / 2, s.D, cy + h / 2), Editer);
                }
                s.Glyphe("\uE73E", s.G + 8, s.B - 9, Theme.WidgetGlyphePetit, Theme.Orange);
                s.Texte(Langue.T("Tout est fait", "All done"), s.G + 22, s.B - 18, s.L - 22, Theme.WidgetLegendeGras, Theme.Texte2);
                return;
            }
            int n = Math.Min(Math.Min(r.Count, MAX), (int)((s.B - y + 4) / h));
            if (s.Grand) { h = 30; n = Math.Min(r.Count, (int)((s.B - y + 4) / h)); }
            for (int i = 0; i < n; i++)
            {
                var x = r[i];
                int ligne = x.Ligne;
                float cy = y + i * h + h / 2 - 2, rc = 8.5f;
                string attendu = lignes[ligne];
                string sous = "r" + ligne + ":" + attendu;
                bool sur = s.Survol(sous);
                if (x.Fait)
                {
                    s.P.Disque(s.G + rc, cy, rc, Theme.Orange);
                    s.Glyphe("\uE73E", s.G + rc, cy, Theme.WidgetGlyphePetit, Theme.Texte);
                }
                else s.P.Anneau(s.G + rc, cy, rc - .9f, 1.6f, 1, sur ? Theme.Orange : Theme.Orange.Opacite(.75f));
                s.Ecrire(x.Texte, new RectF(s.G + 2 * rc + 9, cy - 10, s.D, cy + 10), Theme.WidgetTexte, x.Fait ? Theme.Texte3 : Theme.Texte);
                if (i < n - 1) s.P.Segment(s.G + 2 * rc + 9, y + (i + 1) * h - 2, s.D, y + (i + 1) * h - 2, 1, Theme.Texte.Opacite(.08f));
                s.Zone(sous, new RectF(s.G - 4, cy - h / 2, s.D, cy + h / 2), delegate { Cocher(ligne, attendu); });
            }
            if (n == r.Count && y + (n + 1) * h <= s.B + 4) Ajout(s, y + n * h + h / 2 - 2, h);
        }
    }
}
