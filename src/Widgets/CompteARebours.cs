using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Design.Interface;
using Design.Natif;

namespace Design.Widgets
{
    // Comptes à rebours, un par ligne dans « comptes.txt » (« 2027-01-01 Nouvel an » ou « 01/01/2027 Nouvel
    // an »). Un clic ouvre le fichier.
    public sealed class CompteARebours : Widget
    {
        const int MAX = 3;
        readonly string chemin;
        FileSystemWatcher veille;
        List<KeyValuePair<DateTime, string>> dates = new List<KeyValuePair<DateTime, string>>();
        DateTime jour = DateTime.Today;

        public CompteARebours(string dossier) { chemin = Path.Combine(dossier, "comptes.txt"); }

        public override string Cle { get { return "compte"; } }
        public override string Nom { get { return Langue.T("Comptes à rebours", "Countdowns"); } }
        public override Format[] Formats { get { return new[] { Format.Petit, Format.Moyen }; } }
        public override TimeSpan Rythme { get { return TimeSpan.FromMinutes(10); } }
        public override Action Ouvrir { get { return Editer; } }
        void Editer() { Veille.Editer(chemin, Langue.T("# Une date par ligne, puis son nom :\r\n", "# One date per line, then its name:\r\n") + (DateTime.Today.Year + 1) + Langue.T("-01-01 Nouvel an\r\n", "-01-01 New Year\r\n")); }

        public override void Demarrer() { veille = Veille.Dossier(Path.GetDirectoryName(chemin), Path.GetFileName(chemin), Change); }
        public override void Arreter() { Veille.Arreter(ref veille); }

        public override void Relire(DateTime t)
        {
            jour = t.Date;
            var l = Veille.Lignes(chemin);
            if (l != null) dates = Lire(l, jour);
        }

        // Dates à venir (aujourd'hui compris), triées.
        public static List<KeyValuePair<DateTime, string>> Lire(IEnumerable<string> lignes, DateTime jour)
        {
            var r = new List<KeyValuePair<DateTime, string>>();
            foreach (var brute in lignes)
            {
                string s = brute.Trim();
                if (s.Length == 0 || s[0] == '#') continue;
                int sp = s.IndexOf(' ');
                string d = sp < 0 ? s : s.Substring(0, sp), nom = sp < 0 ? "" : s.Substring(sp + 1).Trim();
                DateTime v;
                if (!DateTime.TryParseExact(d, new[] { "yyyy-MM-dd", "dd/MM/yyyy", "d/M/yyyy" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out v)) continue;
                if (v.Date >= jour) r.Add(new KeyValuePair<DateTime, string>(v.Date, nom.Length > 0 ? nom : v.ToString("d MMMM yyyy", Langue.Culture)));
            }
            r.Sort((a, b) => a.Key.CompareTo(b.Key));
            return r;
        }

        // Position d'une date sur la route, sur une échelle logarithmique pour qu'une semaine et six mois se
        // lisent ensemble. Deux dates gardent au moins « ecart » entre elles.
        public static float[] Arrets(int[] jours, float g, float d, float ecart)
        {
            var x = new float[jours.Length];
            if (jours.Length == 0) return x;
            double max = Math.Log(2 + Math.Max(7, jours[jours.Length - 1]));
            for (int i = 0; i < jours.Length; i++) x[i] = g + (d - g) * (float)(Math.Log(2 + jours[i]) / max);
            for (int i = 1; i < x.Length; i++) x[i] = Math.Max(x[i], x[i - 1] + ecart);
            for (int i = x.Length - 1; i >= 0; i--) x[i] = Math.Min(x[i], d - (x.Length - 1 - i) * ecart);
            return x;
        }

        // Une route qui part d'aujourd'hui, avec un arrêt par date. En petit, seulement la plus proche.
        public override void Peindre(Scene s)
        {
            var violet = Theme.Violet;
            if (s.Petit && dates.Count > 0) { Petit(s, dates[0]); return; }
            s.Fond(new Couleur(0x2A, 0x16, 0x3E, .80f), new Couleur(0x10, 0x0A, 0x1C, .88f), 30);
            s.Halo(0, 0, .7f, .9f, violet.Opacite(.16f));
            s.Texte(s.Petit ? Langue.T("À venir", "Upcoming") : Langue.T("Comptes à rebours", "Countdowns"), s.G, s.H - 2, s.L, Theme.WidgetTitre, Scene.Nuance(violet, .3f));
            float yr = s.Petit ? s.H + 42 : dates.Count == 0 ? s.H + 50 : (s.H + 18 + s.B) / 2 - 3, g = s.G + 4, d = s.D - 4;
            s.P.Remplir(new RectF(g, yr - 1, d, yr + 1), Theme.Texte.Opacite(.16f));
            s.P.Disque(g, yr, 4, Theme.Texte);
            s.Texte(Langue.T("auj.", "today"), g - 4, yr + 8, 40, Theme.WidgetLegende, Theme.Texte3);
            if (dates.Count == 0)
            {
                float[] fantomes = s.Petit ? new[] { .45f, .9f } : new[] { .3f, .58f, .95f };
                for (int i = 0; i < fantomes.Length; i++) { float x = g + (d - g) * fantomes[i]; s.P.Disque(x, yr, 5, violet.Opacite(.30f - i * .06f)); s.Squelette(new RectF(x - 12, yr - 22, x + 12, yr - 12), violet, .20f); }
                s.Consigne(new RectF(s.G, yr + 26, s.D, s.B), violet, Langue.T("Aucune date à venir", "No upcoming dates"), Langue.T("Anniversaires, voyages, échéances", "Birthdays, trips, deadlines"), Langue.T("Ajouter", "Add"), Editer);
                return;
            }
            int n = Math.Min(MAX, dates.Count);
            var jours = new int[n];
            for (int i = 0; i < n; i++) jours[i] = (int)(dates[i].Key - jour).TotalDays;
            float ecart = 84;
            var xs = Arrets(jours, g + 44, d - 30, ecart);
            // Route jusqu'au premier arrêt, dans sa couleur.
            var c0 = Scene.CouleurDe(dates[0].Value);
            s.P.Degrade(new RectF(g, yr - 1, xs[0], yr + 1), g, 0, xs[0], 0, new[] { Theme.Texte.Opacite(.5f), c0 }, new[] { 0f, 1f });
            for (int i = 0; i < n; i++)
            {
                var e = dates[i];
                var c = Scene.CouleurDe(e.Value);
                float x = xs[i], lo = Math.Min(ecart - 6, 110);
                s.P.Halo(x, yr, 12, 12, c.Opacite(.35f));
                s.P.Disque(x, yr, 6, c);
                s.P.Disque(x, yr, 2.5f, Theme.Texte);
                s.Ecrire(jours[i] == 0 ? Langue.T("auj.", "today") : jours[i] + Langue.T(" j", " d"), new RectF(x - 40, yr - 34, x + 40, yr - 10), i == 0 ? Theme.WidgetMoyen : Theme.WidgetGras, Theme.Texte, DirectWrite.ALIGNE_CENTRE);
                s.Ecrire(e.Value, new RectF(x - lo / 2, yr + 10, x + lo / 2, yr + 26), Theme.WidgetLegendeGras, Theme.Texte, DirectWrite.ALIGNE_CENTRE);
                s.Ecrire(e.Key.ToString("d MMM", Langue.Culture), new RectF(x - lo / 2, yr + 25, x + lo / 2, yr + 40), Theme.WidgetLegende, Theme.Texte3, DirectWrite.ALIGNE_CENTRE);
            }
        }

        // Petit : la date la plus proche sur un fond de sa couleur.
        void Petit(Scene s, KeyValuePair<DateTime, string> d)
        {
            var c = Scene.CouleurDe(d.Value);
            s.Fond(Scene.Nuance(c, -.15f).Opacite(.92f), Scene.Nuance(c, -.6f).Opacite(.92f), 30);
            s.Halo(.9f, .1f, .6f, .6f, Theme.Texte.Opacite(.12f));
            int n = (int)(d.Key - jour).TotalDays;
            s.Texte(d.Value, s.G, s.H - 2, s.L, Theme.WidgetGras, Theme.Texte);
            if (n == 0) { s.Ecrire(Langue.T("Aujourd’hui", "Today"), new RectF(s.G, s.H + 22, s.D, s.H + 56), Theme.WidgetGrand, Theme.Texte); return; }
            s.Ecrire(n.ToString(), new RectF(s.G - 2, s.H + 12, s.D, s.H + 64), Theme.WidgetHeros, Theme.Texte);
            bool semaines = n > 30;
            int k = semaines ? (n + 6) / 7 : n, total = 30;
            s.Texte(semaines ? (k > 1 ? Langue.T("semaines", "weeks") : Langue.T("semaine", "week")) : (n > 1 ? Langue.T("jours", "days") : Langue.T("jour", "day")), s.G, s.H + 62, s.L, Theme.WidgetGras, Theme.Texte2);
            // 30 points sur deux rangées, un par jour restant, ou par semaine au-delà de 30 jours.
            float pas = s.L / 15f;
            for (int i = 0; i < total; i++)
                s.P.Disque(s.G + (i % 15) * pas + pas / 2, s.B - 18 + (i / 15) * 10, 2.6f, i < Math.Min(k, 30) ? Theme.Texte.Opacite(.92f) : Theme.Texte.Opacite(.22f));
        }
    }
}
