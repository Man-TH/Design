using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Design.Natif;
using Design.Interface;

namespace Design.Widgets
{
    // Applications qui consomment le plus de processeur et de mémoire. Un relevé toutes les 5 s. Un clic
    // ouvre le Gestionnaire des tâches.
    public sealed class AppsGourmandes : Widget
    {
        const int MAX = 3;
        readonly Processus releve = new Processus();
        List<Processus.Groupe> groupes = new List<Processus.Groupe>();
        bool premier = true;

        public override string Cle { get { return "gourmandes"; } }
        public override string Nom { get { return Langue.T("Applications gourmandes", "Busiest apps"); } }
        public override bool ADroite { get { return true; } }
        public override bool Lent { get { return true; } }
        public override TimeSpan Rythme { get { return TimeSpan.FromSeconds(5); } }
        public override Action Ouvrir { get { return delegate { Applications.Lancer("taskmgr.exe"); }; } }

        public override void Arreter() { lock (releve) releve.Liberer(); premier = true; }

        public override void Relire(DateTime t)
        {
            List<Processus.Groupe> g;
            lock (releve) g = releve.Relever();
            foreach (var ordre in new[] { ParProcesseur, ParMemoire }) foreach (var x in Premiers(g, ordre, CARTE)) Nommer(x);
            lock (this) { groupes = g; premier = false; }
        }

        // Les « n » premiers, sans le processus d'inactivité ni le noyau.
        public static List<Processus.Groupe> Premiers(List<Processus.Groupe> l, Comparison<Processus.Groupe> ordre, int n)
        {
            var c = l.FindAll(g => g.Nom.Length > 0 && !g.Nom.Equals("Idle", StringComparison.OrdinalIgnoreCase) && !g.Nom.Equals("Memory Compression", StringComparison.OrdinalIgnoreCase));
            c.Sort(ordre);
            return c.GetRange(0, Math.Min(n, c.Count));
        }

        static readonly Comparison<Processus.Groupe> ParProcesseur = (a, b) => b.Processeur.CompareTo(a.Processeur), ParMemoire = (a, b) => b.Memoire.CompareTo(a.Memoire);

        // Le nom que l'éditeur donne à son application (« Microsoft Edge » plutôt que « msedge »), lu une fois par processus.
        readonly ConcurrentDictionary<string, string> noms = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        void Nommer(Processus.Groupe g) { noms.GetOrAdd(g.Nom, n => ApplicationActive.NomAffiche(Win32.CheminProcessus(g.Pid), n)); }
        string NomLisible(string n) { string v; return noms.TryGetValue(n, out v) ? v : ApplicationActive.NomDepuis(null, n); }

        public const int CARTE = 4;   // applications dans la carte de la mémoire

        // À gauche, le processeur en barres. À droite, la mémoire en carte proportionnelle : la surface de
        // chaque application est la place qu'elle occupe.
        public override void Peindre(Scene s)
        {
            List<Processus.Groupe> g; bool p;
            lock (this) { g = groupes; p = premier; }
            float l = (s.L - 16) / 2;
            Colonne(s, s.G, l, Langue.T("PROCESSEUR", "CPU"), p ? null : Premiers(g, ParProcesseur, MAX), x => x.Processeur, x => EtatPoste.Pourcent((float)x.Processeur), Theme.Orange, Theme.Jaune);
            s.P.Segment(s.G + l + 8, s.H + 4, s.G + l + 8, s.B, 1, Theme.Texte.Opacite(.10f));
            float x0 = s.G + l + 16;
            s.Texte(Langue.T("MÉMOIRE", "MEMORY"), x0, s.H - 2, l, Theme.WidgetLegendeGras, Theme.Rose);
            var zone = new RectF(x0, s.H + 18, s.D, s.B);
            if (p) { s.Squelette(new RectF(zone.G, zone.H, zone.G + (zone.D - zone.G) * .6f, zone.B), Theme.Violet, .18f); s.Squelette(new RectF(zone.G + (zone.D - zone.G) * .6f + 3, zone.H, zone.D, zone.B), Theme.Violet, .10f); return; }
            var m = Premiers(g, ParMemoire, CARTE);
            var poids = m.ConvertAll(x => (double)x.Memoire);
            var cases = Carte(poids, zone, 3);
            for (int i = 0; i < cases.Count; i++)
            {
                var r = cases[i];
                var c = Couleur.Entre(Theme.Violet, Theme.Rose, i / (float)Math.Max(1, cases.Count - 1));
                s.P.ArrondiDegrade(r, 6, 0, r.H, 0, r.B, new[] { c.Opacite(.62f), c.Opacite(.38f) }, new[] { 0f, 1f });
                if (r.D - r.G >= 46 && r.B - r.H >= 30)
                {
                    s.Ecrire(NomLisible(m[i].Nom), new RectF(r.G + 6, r.H + 4, r.D - 4, r.H + 19), Theme.WidgetLegendeGras, Theme.Texte);
                    s.Ecrire(EtatPoste.Go(m[i].Memoire), new RectF(r.G + 6, r.H + 17, r.D - 4, r.H + 32), Theme.WidgetLegende, Theme.Texte2);
                }
            }
        }

        // Carte proportionnelle : on découpe la zone sur son côté le plus long, en donnant à chaque poids sa
        // part du total. « ecart » sépare les cases.
        public static List<RectF> Carte(List<double> poids, RectF zone, float ecart)
        {
            var r = new List<RectF>();
            double reste = 0; foreach (var p in poids) reste += Math.Max(0, p);
            var z = zone;
            for (int i = 0; i < poids.Count; i++)
            {
                if (i == poids.Count - 1 || reste <= 0) { r.Add(z); break; }
                float f = (float)(Math.Max(0, poids[i]) / reste);
                if (z.D - z.G >= z.B - z.H)
                {
                    float x = z.G + (z.D - z.G) * f;
                    r.Add(new RectF(z.G, z.H, Math.Max(z.G, x - ecart / 2), z.B));
                    z = new RectF(Math.Min(z.D, x + ecart / 2), z.H, z.D, z.B);
                }
                else
                {
                    float y = z.H + (z.B - z.H) * f;
                    r.Add(new RectF(z.G, z.H, z.D, Math.Max(z.H, y - ecart / 2)));
                    z = new RectF(z.G, Math.Min(z.B, y + ecart / 2), z.D, z.B);
                }
                reste -= Math.Max(0, poids[i]);
            }
            return r;
        }

        void Colonne(Scene s, float x, float l, string titre, List<Processus.Groupe> liste, Func<Processus.Groupe, double> mesure, Func<Processus.Groupe, string> valeur, Couleur c0, Couleur c1)
        {
            s.Texte(titre, x, s.H - 2, l, Theme.WidgetLegendeGras, c1);
            float y = s.H + 20, h = (s.B - y) / MAX;
            for (int i = 0; i < MAX; i++, y += h)
            {
                if (liste == null || i >= liste.Count) { s.Squelette(new RectF(x, y + 4, x + l * (.8f - .2f * i), y + 14)); continue; }
                var a = liste[i];
                string v = valeur(a);
                float lv = Scene.Largeur(v, Theme.WidgetLegendeGras) + 2;
                s.Ecrire(NomLisible(a.Nom), new RectF(x, y, x + l - lv - 6, y + 17), Theme.WidgetLegende, Theme.Texte);
                s.Ecrire(v, new RectF(x + l - lv, y, x + l, y + 17), Theme.WidgetLegendeGras, Theme.Texte, DirectWrite.ALIGNE_FIN);
                double max = Math.Max(1e-9, mesure(liste[0]));
                s.Barre(new RectF(x, y + 19, x + l, y + 23), (float)(mesure(a) / max), Theme.WidgetPiste, c0, c1);
            }
        }
    }
}
