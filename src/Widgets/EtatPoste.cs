using System;
using System.Collections.Generic;
using System.Globalization;
using Design.Natif;
using Design.Interface;

namespace Design.Widgets
{
    // Processeur, carte graphique, mémoire, mémoire vidéo et disque : quatre cases à la même échelle, avec
    // leur courbe des deux dernières minutes. Relu toutes les 2 s. Un clic ouvre le Gestionnaire des tâches.
    public sealed class EtatPoste : Widget
    {
        Poste poste;
        const int POINTS = 60;   // deux minutes, un relevé toutes les 2 s
        readonly Queue<float> histoProcesseur = new Queue<float>(), histoCarte = new Queue<float>(), histoMemoire = new Queue<float>(), histoVideo = new Queue<float>();

        public override string Cle { get { return "poste"; } }
        public override string Nom { get { return Langue.T("Poste", "System"); } }
        public override Format[] Formats { get { return new[] { Format.Moyen, Format.Grand }; } }
        public override TimeSpan Rythme { get { return TimeSpan.FromSeconds(2); } }
        public override bool ADroite { get { return true; } }
        public override Action Ouvrir { get { return delegate { Applications.Lancer("taskmgr.exe"); }; } }

        public override void Demarrer() { if (poste == null) poste = new Poste(); }
        public override void Arreter()
        {
            if (poste != null) { poste.Dispose(); poste = null; }
            histoProcesseur.Clear(); histoCarte.Clear(); histoMemoire.Clear(); histoVideo.Clear();
        }

        public override void Relire(DateTime maintenant)
        {
            if (poste == null) return;
            poste.Relire();
            if (poste.Processeur >= 0) Ajouter(histoProcesseur, poste.Processeur);
            if (poste.Carte != null && poste.CarteCharge >= 0) Ajouter(histoCarte, poste.CarteCharge);
            if (poste.MemoireTotale > 0) Ajouter(histoMemoire, Part(poste.MemoireUtilisee, poste.MemoireTotale));
            if (poste.MemoireVideoTotale > 0) Ajouter(histoVideo, Part(poste.MemoireVideoUtilisee, poste.MemoireVideoTotale));
        }

        static void Ajouter(Queue<float> q, float v) { q.Enqueue(Math.Max(0, Math.Min(1, v))); while (q.Count > POINTS) q.Dequeue(); }

        sealed class Case { public string Nom, Note; public float Part; public float[] Histo; public Couleur Teinte; }

        public override void Peindre(Scene s)
        {
            if (poste == null) return;
            var cases = new List<Case>();
            cases.Add(new Case { Nom = Langue.T("Processeur", "CPU"), Part = poste.Processeur, Histo = histoProcesseur.ToArray(), Teinte = Theme.Cyan });
            if (poste.Carte != null)
                cases.Add(new Case { Nom = "GPU", Note = poste.CarteTemperature > 0 ? Math.Round(poste.CarteTemperature).ToString(Langue.Culture) + "\u202F°C" : null, Part = poste.CarteCharge, Histo = histoCarte.ToArray(), Teinte = Theme.Vert });
            cases.Add(new Case { Nom = Langue.T("Mémoire", "Memory"), Note = Go(poste.MemoireUtilisee) + Langue.T(" sur ", " of ") + Go(poste.MemoireTotale), Part = Part(poste.MemoireUtilisee, poste.MemoireTotale), Histo = histoMemoire.ToArray(), Teinte = Theme.Violet });
            if (poste.Carte != null && poste.MemoireVideoTotale > 0)
                cases.Add(new Case { Nom = s.Grand ? Langue.T("Mémoire vidéo", "Video memory") : Langue.T("Vidéo", "Video"), Note = Go(poste.MemoireVideoUtilisee) + Langue.T(" sur ", " of ") + Go(poste.MemoireVideoTotale), Part = Part(poste.MemoireVideoUtilisee, poste.MemoireVideoTotale), Histo = histoVideo.ToArray(), Teinte = Theme.Orange });

            const float E = 8;
            float hCase = s.Grand ? 112 : 42, lCase = (s.L - E) / 2;
            for (int i = 0; i < cases.Count; i++)
            {
                float g = s.G + (i % 2) * (lCase + E), h = s.H - 2 + (i / 2) * (hCase + E);
                Peindre(s, new RectF(g, h, g + lCase, h + hCase), cases[i]);
            }
            float y = s.H - 2 + ((cases.Count + 1) / 2) * (hCase + E) + 2;
            if (s.Grand)
            {
                if (poste.Carte != null) y = s.Texte(poste.Carte, s.G, y, s.L, Theme.WidgetLegende, Theme.Texte3) + 8;
            }
            foreach (var d in poste.Disques)
            {
                if (y + 22 > s.B + 4) break;
                y = Detail(s, y, Langue.T("Disque ", "Drive ") + d.Nom, EspaceLibre(d.Libre, d.Total), Part(d.Total - d.Libre, d.Total), Theme.Sarcelle, Theme.Menthe);
            }
        }

        // Une case : nom, valeur, courbe. Tant que la valeur manque, une forme d'attente la remplace.
        static void Peindre(Scene s, RectF c, Case k)
        {
            s.P.RemplirArrondi(c, 10, k.Teinte.Opacite(.07f));
            s.P.ContourArrondi(c, 10, k.Teinte.Opacite(.16f), 1);
            float m = 8;
            s.Ecrire(k.Nom, new RectF(c.G + m, c.H + 5, c.D - 50, c.H + 20), Theme.WidgetLegendeGras, k.Teinte);
            s.Valeur(k.Part < 0 ? null : Pourcent(k.Part), new RectF(c.D - 70, c.H + 2, c.D - m, c.H + 24), Theme.WidgetGras, Theme.Texte, DirectWrite.ALIGNE_FIN);
            var z = new RectF(c.G + m, c.H + 26, c.D - m, c.B - 6);
            if (k.Note != null && c.B - c.H > 60) { s.Ecrire(k.Note, new RectF(c.G + m, c.H + 20, c.D - m, c.H + 34), Theme.WidgetLegende, Theme.Texte2); z = new RectF(z.G, c.H + 38, z.D, z.B); }
            s.P.Segment(z.G, z.B + .5f, z.D, z.B + .5f, 1, Theme.Texte.Opacite(.12f));
            if (k.Histo.Length >= 2) s.Courbe(z, k.Histo, k.Teinte, 1.4f, true);
            else if (k.Histo.Length == 1) s.P.Disque(z.D, z.B - (z.B - z.H) * k.Histo[0], 2.2f, k.Teinte);
        }

        static float Detail(Scene s, float y, string nom, string valeur, float part, Couleur c0, Couleur c1)
        {
            s.Texte(nom, s.G, y, s.L / 2, Theme.WidgetLegendeGras, Theme.Texte);
            s.Texte(valeur, s.G + s.L / 3, y, s.L * 2 / 3, Theme.WidgetLegende, Theme.Texte2, DirectWrite.ALIGNE_FIN);
            s.Barre(new RectF(s.G, y + 17, s.D, y + 21), part, Theme.WidgetPiste, c0, c1);
            return y + 26;
        }

        public static float Part(ulong a, ulong total) { return total == 0 ? 0 : (float)(a / (double)total); }

        public static string Pourcent(float part) { return Math.Round(Math.Max(0, Math.Min(1, part)) * 100).ToString(Langue.Culture) + Langue.PourCent; }

        // « 18,6 Go » en octets binaires, comme le Gestionnaire des tâches ; « 64 Go » pour un compte rond.
        public static string Go(ulong octets)
        {
            double g = octets / 1073741824.0;
            return (g >= 100 || Math.Abs(g - Math.Round(g)) < .05 ? Math.Round(g).ToString(Langue.Culture) : g.ToString("0.0", Langue.Culture)) + Langue.T("\u202FGo", "\u202FGB");
        }

        // « 512 Go libres sur 1,02 To ».
        public static string EspaceLibre(ulong libre, ulong total) { return Octets(libre) + Langue.T(" libres sur ", " free of ") + Octets(total); }

        // En unités décimales, comme l'Explorateur.
        public static string Octets(ulong octets)
        {
            double go = octets / 1e9;
            if (go >= 1000) return (go / 1000).ToString("0.00", Langue.Culture) + Langue.T("\u202FTo", "\u202FTB");
            return Math.Round(go).ToString(Langue.Culture) + Langue.T("\u202FGo", "\u202FGB");
        }
    }
}
