using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using Design.Interface;
using Design.Natif;

namespace Design.Widgets
{
    // Documents récents, téléchargements et captures d'écran, en trois onglets. Les dossiers sont
    // surveillés ; l'âge des fichiers avance à la minute.
    public sealed class Fichiers : Widget
    {
        public const int MAX = 8, VIGNETTES = 4, ICONE = 20;
        static readonly Guid CAPTURES = new Guid("b7bede81-df94-4682-a7d8-57a52620b86f");
        static readonly string[] Onglets = { Langue.T("Récents", "Recent"), Langue.T("Téléchargements", "Downloads"), Langue.T("Captures", "Screenshots") };
        int choix = Math.Max(0, Math.Min(Onglets.Length - 1, Reglages.Entier("fichiers.onglet", 0)));
        internal int Onglet { get { return choix; } }
        FileSystemWatcher veilleRecents, veilleTelechargements, veilleCaptures;
        // Une lecture finie, avec l'onglet qu'elle concerne : celle d'un onglet quitté entre-temps reste cohérente.
        sealed class Lus { public int Onglet; public List<Document> Documents = new List<Document>(); }
        volatile Lus lus = new Lus();
        readonly ConcurrentDictionary<string, ImagePixels> icones = new ConcurrentDictionary<string, ImagePixels>(StringComparer.OrdinalIgnoreCase);
        readonly ConcurrentDictionary<string, ImagePixels> vignettes = new ConcurrentDictionary<string, ImagePixels>(StringComparer.OrdinalIgnoreCase);
        DateTime maintenant;

        public override string Cle { get { return "fichiers"; } }
        public override string Nom { get { return Langue.T("Fichiers", "Files"); } }
        public override Format[] Formats { get { return new[] { Format.Moyen, Format.Grand }; } }
        public override bool ADroite { get { return true; } }
        public override bool Lent { get { return true; } }   // suivre huit raccourcis prend 30 à 65 ms
        public override TimeSpan Rythme { get { return TimeSpan.FromMinutes(1); } }
        public override Action Ouvrir { get { return delegate { Applications.Lancer(choix == 0 ? "shell:recent" : Dossier(choix)); }; } }

        static string Dossier(int onglet)
        {
            return onglet == 0 ? Natif.Recents.Dossier : DossiersConnus.Chemin(onglet == 1 ? DossiersConnus.Telechargements : CAPTURES);
        }

        public override void Demarrer()
        {
            veilleRecents = Veille.Dossier(Natif.Recents.Dossier, "*.lnk", Change);
            veilleTelechargements = Veille.Dossier(Dossier(1), "*", Change);
            veilleCaptures = Veille.Dossier(Dossier(2), "*", Change);
        }

        public override void Arreter()
        {
            Veille.Arreter(ref veilleRecents); Veille.Arreter(ref veilleTelechargements); Veille.Arreter(ref veilleCaptures);
            vignettes.Clear();
        }

        public override void Relire(DateTime t)
        {
            maintenant = t;
            int o = choix;
            var l = new Lus { Onglet = o, Documents = o == 0 ? Natif.Recents.Lire(MAX) : Derniers(Dossier(o), o == 2 ? VIGNETTES : MAX, o == 2) };
            foreach (var d in l.Documents) if (o == 2) Vignette(d.Chemin); else { Icone(d.Chemin); Lieu(d.Chemin); }
            lus = l;
        }

        ImagePixels Vignette(string chemin) { return vignettes.GetOrAdd(chemin, c => Applications.Vignette(c, 192)); }
        readonly ConcurrentDictionary<string, string> dossiers = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        void Lieu(string chemin) { string d = Path.GetDirectoryName(chemin); if (!string.IsNullOrEmpty(d)) dossiers.GetOrAdd(d, x => DossiersConnus.Nom(x) ?? (Path.GetFileName(x).Length > 0 ? Path.GetFileName(x) : x)); }
        ImagePixels Icone(string chemin) { return icones.GetOrAdd(Path.GetExtension(chemin), e => Applications.IconeApart(chemin, ICONE * 2)); }

        // Fichiers les plus récents d'un dossier, sans les téléchargements en cours ni les fichiers cachés.
        public static List<Document> Derniers(string dossier, int n, bool images)
        {
            var l = new List<Document>();
            if (string.IsNullOrEmpty(dossier) || !Directory.Exists(dossier)) return l;
            var fichiers = new List<FileInfo>();
            try
            {
                foreach (var f in new DirectoryInfo(dossier).EnumerateFiles())
                {
                    if ((f.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                    string ext = f.Extension.ToLowerInvariant();
                    if (ext == ".crdownload" || ext == ".part" || ext == ".tmp" || ext == ".partial") continue;
                    if (images && ext != ".png" && ext != ".jpg" && ext != ".jpeg" && ext != ".gif" && ext != ".bmp") continue;
                    fichiers.Add(f);
                }
            }
            catch (Exception e) { Journal.Erreur("Fichiers : " + e.Message); }
            fichiers.Sort((a, b) => b.LastWriteTime.CompareTo(a.LastWriteTime));
            for (int i = 0; i < n && i < fichiers.Count; i++) l.Add(new Document { Chemin = fichiers[i].FullName, Nom = fichiers[i].Name, Quand = fichiers[i].LastWriteTime });
            return l;
        }

        // Fraîcheur, de 1 (à l'instant) à 0,15 (une semaine et plus), en décroissance logarithmique.
        public static float Fraicheur(TimeSpan age)
        {
            double m = Math.Max(0, age.TotalMinutes), semaine = 7 * 1440;
            if (m >= semaine) return .15f;
            return (float)(1 - .85 * Math.Log(1 + m) / Math.Log(1 + semaine));
        }

        // Trois onglets ; les captures en vignettes, le reste avec icône et âge. Un clic ouvre le fichier.
        public override void Peindre(Scene s)
        {
            s.Halo(0, 0, .8f, .8f, Theme.Bleu.Opacite(.10f));
            var piste = new RectF(s.G, s.H - 2, s.D, s.H + 22);
            s.Capsule(piste, new Couleur(0, 0, 0, .25f));
            float l = (piste.D - piste.G) / Onglets.Length;
            for (int i = 0; i < Onglets.Length; i++)
            {
                int k = i;
                var o = new RectF(piste.G + l * i + 2, piste.H + 2, piste.G + l * (i + 1) - 2, piste.B - 2);
                if (i == choix) s.Capsule(o, new Couleur(255, 255, 255, .20f));
                else if (s.Survol("o" + i)) s.Capsule(o, new Couleur(255, 255, 255, .08f));
                s.Ecrire(Onglets[i], o, Theme.WidgetLegendeGras, i == choix ? Theme.Texte : Theme.Texte2, DirectWrite.ALIGNE_CENTRE);
                s.Zone("o" + i, o, delegate { if (choix != k) { choix = k; Reglages.Ecrire("fichiers.onglet", k); Change(); } });
            }
            float y = piste.B + 8;
            var vus = lus; var docs = vus.Documents;
            if (docs.Count == 0)
            {
                // Onglet vide : deux lignes fantômes et une consigne.
                for (int i = 0; i < 2; i++)
                {
                    float yl = y + 4 + i * 22;
                    s.Squelette(new RectF(s.G, yl, s.G + 12, yl + 14), Theme.Bleu, .18f);
                    s.Squelette(new RectF(s.G + 20, yl + 4, s.G + 20 + s.L * (i == 0 ? .55f : .38f), yl + 10), Theme.Bleu, .14f);
                }
                string[] textes = { Langue.T("Les documents ouverts s’affichent ici", "Documents you open appear here"), Langue.T("Le dossier Téléchargements est vide", "The Downloads folder is empty"), Langue.T("Aucune capture d’écran", "No screenshots") };
                s.Consigne(new RectF(s.G, y + 48, s.D, s.B), Theme.Bleu, Langue.T("Rien pour l’instant", "Nothing yet"), textes[Math.Min(vus.Onglet, textes.Length - 1)], null, null);
                return;
            }
            if (vus.Onglet == 2)
            {
                // En grand, deux par rangée : une capture se reconnaît à son contenu.
                int parRang = s.Grand ? 2 : VIGNETTES;
                float lv = (s.L - (parRang - 1) * 8) / parRang, hv = Math.Min((s.B - y) * parRang / VIGNETTES - 20, lv * .75f);
                for (int i = 0; i < docs.Count && i < VIGNETTES; i++)
                {
                    var d = docs[i]; string c = d.Chemin;
                    ImagePixels v = Vignette(c);
                    float xv = s.G + i % parRang * (lv + 8), yv = y + i / parRang * (hv + 20);
                    var r = new RectF(xv, yv, xv + lv, yv + hv);
                    s.P.RemplirArrondi(r, 6, new Couleur(255, 255, 255, .08f));
                    if (v != null)
                    {
                        float k2 = Math.Min(lv / v.Largeur, hv / v.Hauteur), il = v.Largeur * k2, ih = v.Hauteur * k2;
                        s.P.Image(v, new RectF((r.G + r.D - il) / 2, (r.H + r.B - ih) / 2, (r.G + r.D + il) / 2, (r.H + r.B + ih) / 2), 1);
                    }
                    s.Ecrire(Natif.Recents.Depuis(d.Quand, maintenant), new RectF(r.G - 4, r.B + 2, r.D + 4, r.B + 17), Theme.WidgetLegende, Theme.Texte2, DirectWrite.ALIGNE_CENTRE);
                    s.Zone("f:" + c, r, delegate { Applications.Lancer(c); });
                }
                return;
            }
            // Peu de documents : chacun prend deux lignes, avec une icône plus grande et son dossier.
            float ample = Math.Min(46, (s.B + 4 - y) / docs.Count);
            bool deux = ample >= 40;
            float h = deux ? ample : 26, ti = deux ? 32 : ICONE;
            for (int i = 0; i < docs.Count && y + h <= s.B + 4; i++, y += h)
            {
                var d = docs[i];
                string chemin = d.Chemin;
                ImagePixels ic; icones.TryGetValue(Path.GetExtension(chemin), out ic);   // lue par Relire, hors du dessin
                var ligne = new RectF(s.G - 6, y, s.D + 6, y + h);
                if (s.Survol("f:" + chemin)) s.P.RemplirArrondi(ligne, 7, new Couleur(255, 255, 255, .08f));
                if (ic != null) s.P.Image(ic, new RectF(s.G, y + (h - ti) / 2, s.G + ti, y + (h + ti) / 2), 1);
                string age = Natif.Recents.Depuis(d.Quand, maintenant);
                float la = Scene.Largeur(age, Theme.WidgetLegende) + 2, f = Fraicheur(maintenant - d.Quand);
                float xn = s.G + ti + 9, dn = s.D - la - 18, cy = y + h / 2;
                s.Ecrire(d.Nom, deux ? new RectF(xn, cy - 17, dn, cy + 1) : new RectF(xn, y, dn, y + h), Theme.WidgetTexte, Theme.Texte);
                string lieu;
                if (deux && dossiers.TryGetValue(Path.GetDirectoryName(chemin) ?? "", out lieu)) s.Ecrire(lieu, new RectF(xn, cy, dn, cy + 16), Theme.WidgetLegende, Theme.Texte2);
                s.P.Disque(s.D - la - 7, y + h / 2, 3, Theme.Bleu.Opacite(f));
                s.Ecrire(age, new RectF(s.D - la, y, s.D, y + h), Theme.WidgetLegende, Theme.Texte.Opacite(.35f + .5f * f), DirectWrite.ALIGNE_FIN);
                s.Zone("f:" + chemin, ligne, delegate { Applications.Lancer(chemin); });
            }
        }
    }
}
