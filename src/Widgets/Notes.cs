using System;
using System.Collections.Generic;
using System.IO;
using Design.Interface;
using Design.Natif;

namespace Design.Widgets
{
    // Notes : les premières lignes de « notes.txt », une par ligne. Un clic ouvre le fichier ; le widget suit
    // ses changements.
    public sealed class Notes : Widget
    {
        public const int MAX = 4;
        readonly string chemin;
        FileSystemWatcher veille;
        List<string> notes = new List<string>();
        DateTime modifie = DateTime.MinValue;   // dernière écriture du fichier

        public Notes(string dossier) { chemin = Path.Combine(dossier, "notes.txt"); }

        public override string Cle { get { return "notes"; } }
        public override string Nom { get { return "Notes"; } }
        public override bool SuitLHeure { get { return true; } }
        public override Format[] Formats { get { return new[] { Format.Moyen, Format.Petit }; } }
        public override Action Ouvrir { get { return OuvrirNotes; } }

        void OuvrirNotes() { Veille.Editer(chemin, ""); }

        public override void Demarrer()
        {
            try
            {
                veille = new FileSystemWatcher(Path.GetDirectoryName(chemin), Path.GetFileName(chemin)) { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size };
                FileSystemEventHandler h = delegate { Change(); };
                veille.Changed += h; veille.Created += h; veille.Deleted += h;
                veille.Renamed += delegate { Change(); };
                veille.EnableRaisingEvents = true;
            }
            catch (Exception e) { Journal.Erreur("Notes : fichier non surveillé : " + e.Message); }
        }

        public override void Arreter() { if (veille != null) { veille.Dispose(); veille = null; } }

        public override void Relire(DateTime maintenant)
        {
            try
            {
                bool existe = File.Exists(chemin);
                notes = existe ? Premieres(File.ReadAllLines(chemin), MAX) : new List<string>();
                modifie = existe ? File.GetLastWriteTime(chemin) : DateTime.MinValue;
            }
            catch (IOException) { }   // fichier en cours d'écriture : relu au prochain avis
        }

        // Lignes non vides, sans les puces tapées à la main (« - », « * », « • »).
        public static List<string> Premieres(IEnumerable<string> lignes, int max)
        {
            var l = new List<string>();
            foreach (var brute in lignes)
            {
                string s = brute.Trim().TrimStart('-', '*', '•').Trim();
                if (s.Length == 0) continue;
                l.Add(s);
                if (l.Count >= max) break;
            }
            return l;
        }

        public const float PAS = 22;   // interligne de la feuille

        // Une feuille de cahier : lignes réglées, marge rouge, une note par ligne.
        public override void Peindre(Scene s)
        {
            var jaune = Theme.Jaune;
            s.Fond(new Couleur(0x40, 0x34, 0x10, .50f), new Couleur(0x14, 0x12, 0x0C, .72f), 20);
            s.Glyphe("\uE70B", s.G + 7, s.H + 7, Theme.WidgetGlyphe, jaune);
            s.Texte("Notes", s.G + 20, s.H - 2, s.L - 20, Theme.WidgetTitre, jaune);
            if (notes.Count > 0 && modifie != DateTime.MinValue) s.Texte(Recents.Depuis(modifie, DateTime.Now), s.G, s.H - 1, s.L, Theme.WidgetLegende, Theme.Texte3, DirectWrite.ALIGNE_FIN);
            float y0 = s.H + 24, marge = s.G + 14;
            int lignes = notes.Count == 0 ? 2 : (int)((s.B - y0 + 4) / PAS);
            s.P.Remplir(new RectF(marge - 1, y0 - 4, marge, s.Cadre.B), Theme.Rouge.Opacite(.32f));
            for (int i = 1; i <= lignes; i++)
            {
                float yl = (float)Math.Round(y0 + i * PAS);
                s.P.Remplir(new RectF(s.Cadre.G, yl, s.Cadre.D, yl + 1), jaune.Opacite(.11f));
            }
            if (notes.Count == 0)
            {
                s.Squelette(new RectF(marge + 8, y0 + PAS - 11, marge + 8 + (s.D - marge - 8) * .62f, y0 + PAS - 4), jaune, .24f);
                s.Squelette(new RectF(marge + 8, y0 + 2 * PAS - 11, marge + 8 + (s.D - marge - 8) * .34f, y0 + 2 * PAS - 4), jaune, .14f);
                s.Consigne(new RectF(s.G, y0 + 2 * PAS + 6, s.D, s.B), jaune, Langue.T("Aucune note", "No notes"), Langue.T("Cliquer pour écrire", "Click to write"), null, null);
                return;
            }
            for (int i = 0; i < notes.Count && i < lignes; i++)
            {
                float yl = (float)Math.Round(y0 + (i + 1) * PAS);
                var police = i == 0 ? Theme.WidgetGras : Theme.WidgetTexte;
                s.Ecrire(notes[i], new RectF(marge + 8, yl - Scene.Ligne(police) - 1, s.D, yl - 1), police, i == 0 ? Theme.Texte : Theme.Texte2);
            }
        }
    }
}
