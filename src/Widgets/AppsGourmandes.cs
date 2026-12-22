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
                if (Nommable(r))
                {
                    s.Ecrire(NomLisible(m[i].Nom), new RectF(r.G + 6, r.H + 4, r.D - 4, r.H + 19), Theme.WidgetLegendeGras, Theme.Texte);
                    s.Ecrire(EtatPoste.Go(m[i].Memoire), new RectF(r.G + 6, r.H + 17, r.D - 4, r.H + 32), Theme.WidgetLegende, Theme.Texte2);
                }
            }
        }

        // Assez de place pour le nom et la mémoire, sur deux lignes.
        public static bool Nommable(RectF r) { return r.D - r.G >= 46 && r.B - r.H >= 30; }

        // Carte proportionnelle : chaque poids, du plus grand au plus petit, reçoit sa part de la surface. On remplit
        // des bandes le long du côté le plus court, tant qu'y ajouter une case ne l'étire pas : des cases presque
        // carrées gardent la place d'un nom. « ecart » sépare les cases.
        public static List<RectF> Carte(List<double> poids, RectF zone, float ecart)
        {
            var r = new List<RectF>();
            double reste = 0; foreach (var p in poids) reste += Math.Max(0, p);
            var z = zone;
            for (int i = 0; i < poids.Count; )
            {
                if (reste <= 0) { r.Add(z); break; }
                bool debout = z.D - z.G >= z.B - z.H;   // bande verticale, à gauche ; sinon horizontale, en haut
                float cote = debout ? z.B - z.H : z.D - z.G, longueur = debout ? z.D - z.G : z.B - z.H;
                int n = 1;
                while (i + n < poids.Count && Etirement(poids, i, n + 1, cote, longueur / reste) <= Etirement(poids, i, n, cote, longueur / reste)) n++;
                double somme = 0; for (int k = i; k < i + n; k++) somme += Math.Max(0, poids[k]);
                float bande = (float)(longueur * somme / reste); double pris = 0;
                for (int k = i; k < i + n; k++)
                {
                    float de = (float)(cote * pris / somme); pris += Math.Max(0, poids[k]);
                    float a = (float)(cote * pris / somme);
                    r.Add(Separer(debout ? new RectF(z.G, z.H + de, z.G + bande, z.H + a) : new RectF(z.G + de, z.H, z.G + a, z.H + bande), zone, ecart / 2));
                }
                z = debout ? new RectF(z.G + bande, z.H, z.D, z.B) : new RectF(z.G, z.H + bande, z.D, z.B);
                reste -= somme; i += n;
            }
            return r;
        }

        // Rapport du plus grand côté au plus petit, pour la case la plus étirée de la bande.
        static double Etirement(List<double> poids, int debut, int n, float cote, double epaisseurParPoids)
        {
            double somme = 0, pire = 0;
            for (int k = debut; k < debut + n; k++) somme += Math.Max(0, poids[k]);
            double e = somme * epaisseurParPoids;
            for (int k = debut; k < debut + n; k++) { double l = cote * Math.Max(0, poids[k]) / somme; pire = Math.Max(pire, Math.Max(e / l, l / e)); }
            return pire;
        }

        // Retire l'écart sur les bords qui touchent une autre case, pas sur ceux de la carte.
        static RectF Separer(RectF c, RectF zone, float e)
        {
            float g = c.G > zone.G + .5f ? c.G + e : c.G, h = c.H > zone.H + .5f ? c.H + e : c.H;
            return new RectF(g, h, Math.Max(g, c.D < zone.D - .5f ? c.D - e : c.D), Math.Max(h, c.B < zone.B - .5f ? c.B - e : c.B));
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
