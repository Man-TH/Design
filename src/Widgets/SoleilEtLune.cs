using System;
using Design.Interface;
using Design.Natif;

namespace Design.Widgets
{
    // Soleil et Lune : prochain lever ou coucher, hauteur du Soleil sur la journée, phase de la Lune. Tout
    // est calculé sur place. Relu toutes les 10 minutes.
    public sealed class SoleilEtLune : Widget
    {
        bool connu, toujours, lu;
        DateTime lever, coucher;
        double phase;

        public override string Cle { get { return "astre"; } }
        public override string Nom { get { return Langue.T("Soleil et Lune", "Sun and Moon"); } }
        public override Format[] Formats { get { return new[] { Format.Moyen, Format.Petit }; } }
        public override TimeSpan Rythme { get { return TimeSpan.FromMinutes(10); } }
        public override bool Lent { get { return true; } }   // la position de Windows peut prendre quelques secondes

        public override void Relire(DateTime t)
        {
            double ph = Astronomie.PhaseLune(t.ToUniversalTime()), la, lo;
            bool c = Lieu.Lire(out la, out lo), tj = false;
            DateTime l = DateTime.MinValue, co = DateTime.MinValue;
            if (c) tj = !Astronomie.LeverCoucher(t, la, lo, TimeZoneInfo.Local, out l, out co);
            lock (this) { phase = ph; connu = c; toujours = tj; lever = l; coucher = co; lu = true; }
        }

        // Position dans la journée : 0 au lever, 1 au coucher, -1 la nuit.
        public static float Course(DateTime t, DateTime lever, DateTime coucher)
        {
            if (t < lever || t > coucher || coucher <= lever) return -1;
            return (float)((t - lever).TotalMinutes / (coucher - lever).TotalMinutes);
        }

        // Hauteur relative du Soleil à l'heure h : une sinusoïde de 24 h, nulle au lever et au coucher.
        public static float Hauteur(double h, double hLever, double hCoucher)
        {
            double midi = (hLever + hCoucher) / 2, k = 2 * Math.PI / 24;
            return (float)(Math.Cos(k * (h - midi)) - Math.Cos(k * (hLever - midi)));
        }

        public override void Peindre(Scene s)
        {
            bool c, tj, l0; DateTime lv, co; double ph;
            lock (this) { c = connu; tj = toujours; lv = lever; co = coucher; ph = phase; l0 = lu; }
            var t = DateTime.Now;
            float course = c && !tj ? Course(t, lv, co) : -1;
            bool nuit = course < 0, doree = !nuit && (course < .08f || course > .92f);
            if (nuit)
            {
                s.Fond(new Couleur(0x06, 0x0A, 0x1E, .97f), new Couleur(0x1B, 0x22, 0x4A, .97f), 0);
                if (!s.Animer(Ambiance.Etoiles, Theme.Texte)) Pictos.Etoiles(s.P, s.Cadre, s.Petit ? 18 : 34, 3);
            }
            else if (doree) s.Fond(new[] { new Couleur(0x2A, 0x36, 0x6E, .95f), new Couleur(0xB4, 0x5A, 0x6E, .95f), new Couleur(0xF4, 0xA2, 0x55, .95f) }, new[] { 0f, .6f, 1f }, 0);
            else s.Fond(new Couleur(0x1D, 0x5C, 0xB5, .95f), new Couleur(0x73, 0xAE, 0xE0, .95f), 0);

            if (!l0) { s.Squelette(new RectF(s.G, s.H, s.G + 60, s.H + 12)); s.Squelette(new RectF(s.G, s.H + 22, s.G + 90, s.H + 50)); return; }
            if (!c)
            {
                s.Texte(Langue.T("Soleil et Lune", "Sun and Moon"), s.G, s.H, s.L, Theme.WidgetTitre, Theme.Texte);
                s.Texte(Langue.T("Position de Windows coupée", "Windows location is off"), s.G, s.H + 22, s.L, Theme.WidgetLegende, Theme.Texte2);
                Lune(s, s.D - 22, s.B - 22, 20, ph);
                return;
            }

            // Prochain événement.
            string titre, heure, autre;
            if (tj) { titre = Langue.T("SOLEIL", "SUN"); heure = "—"; autre = Langue.T("Ni lever ni coucher", "No sunrise or sunset"); }
            else if (t < lv) { titre = Langue.T("LEVER", "SUNRISE"); heure = Langue.HeureMinute(lv); autre = Langue.T("Coucher ", "Sunset ") + Langue.HeureMinute(co); }
            else if (t < co) { titre = Langue.T("COUCHER", "SUNSET"); heure = Langue.HeureMinute(co); autre = Langue.T("Lever ", "Sunrise ") + Langue.HeureMinute(lv); }
            else { titre = Langue.T("LEVER", "SUNRISE"); heure = Langue.HeureMinute(lv.AddDays(1)); autre = Langue.T("Coucher ", "Sunset ") + Langue.HeureMinute(co); }
            s.Texte(titre, s.G, s.H - 2, 120, Theme.WidgetLegendeGras, doree || nuit ? Theme.Jaune : Theme.SoleilCoeur);
            s.Ecrire(heure, new RectF(s.G - 1, s.H + 10, s.G + 140, s.H + 46), Theme.WidgetGrand, Theme.Texte);
            s.Texte(autre, s.G, s.H + 46, 140, Theme.WidgetLegende, Theme.Texte2);

            // Lune.
            float rl = s.Petit ? 13 : 20;
            Lune(s, s.D - rl, s.H + rl, rl, ph);
            if (!s.Petit)
            {
                s.Texte(Astronomie.NomPhase(ph), s.D - 150, s.H + 2 * rl + 6, 150, Theme.WidgetLegende, Theme.Texte2, DirectWrite.ALIGNE_FIN);
                s.Texte(Math.Round(Astronomie.Eclairement(ph) * 100) + Langue.PourCent + Langue.T(" éclairée", " lit"), s.D - 150, s.H + 2 * rl + 21, 150, Theme.WidgetLegende, Theme.Texte3, DirectWrite.ALIGNE_FIN);
            }
            if (tj) return;

            // Hauteur du Soleil sur la journée, avec sa position actuelle.
            var z = new RectF(s.G, s.B - (s.Petit ? 40 : 42), s.D, s.B);
            double hl = lv.TimeOfDay.TotalHours, hc = co.TimeOfDay.TotalHours;
            float min = Hauteur(0, hl, hc), max = Hauteur((hl + hc) / 2, hl, hc), etendue = Math.Max(.01f, max - min);
            float yHorizon = z.B - (z.B - z.H) * (0 - min) / etendue;
            const int N = 97;
            var xs = new float[N]; var ys = new float[N];
            for (int i = 0; i < N; i++)
            {
                double h = 24.0 * i / (N - 1);
                xs[i] = z.G + (z.D - z.G) * i / (N - 1);
                ys[i] = z.B - (z.B - z.H) * (Hauteur(h, hl, hc) - min) / etendue;
            }
            s.P.Aire(xs, ys, yHorizon, z.H, Theme.Jaune.Opacite(.30f), yHorizon, Theme.Jaune.Opacite(.04f));
            s.P.Trace(xs, ys, 1.6f, Theme.Texte.Opacite(.55f));
            s.P.Segment(z.G, yHorizon, z.D, yHorizon, 1, Theme.Texte.Opacite(.35f));
            double hm = t.TimeOfDay.TotalHours;
            float sx = z.G + (z.D - z.G) * (float)(hm / 24), sy = z.B - (z.B - z.H) * (Hauteur(hm, hl, hc) - min) / etendue;
            if (sy <= yHorizon)
            {
                s.P.Halo(sx, sy, 16, 16, Theme.Soleil.Opacite(.55f));
                s.P.Disque(sx, sy, 6, Theme.Soleil);
                s.P.Disque(sx - 1.5f, sy - 1.5f, 2.5f, Theme.SoleilCoeur);
            }
            else s.P.Disque(sx, sy, 4.5f, Theme.Texte.Opacite(.55f));
        }

        static void Lune(Scene s, float cx, float cy, float r, double ph)
        {
            s.P.Halo(cx, cy, r * 2.2f, r * 2.2f, Theme.LuneClaire.Opacite(.16f));
            s.P.Lune(cx, cy, r, (float)ph, Theme.LuneClaire, new Couleur(255, 255, 255, .14f));
        }
    }
}
