using System;
using System.Numerics;
using Design.Interface;
using Windows.UI.Composition;

namespace Design.Natif
{
    // Pluie, neige, nuages, étoiles, soleil : quelques formes douces que Windows déplace seul. Chaque mouvement part de
    // l'image au repos et y revient au bout de quelques secondes.
    static class Atmosphere
    {
        const float DUREE = 9;   // secondes de vie à chaque réveil

        public static void Poser(Decor d, Fond f, float l, float h)
        {
            var r = new Random(7);   // même ciel à chaque fois : seule la météo le change
            switch (f.Ambiance)
            {
                case Ambiance.Pluie: Averse(d, r, l, h, f.Teinte); break;
                case Ambiance.Orage: Averse(d, r, l, h, f.Teinte); Eclair(d, l, h); break;
                case Ambiance.Neige: Flocons(d, r, l, h); break;
                case Ambiance.Nuages: Bancs(d, r, l, h, f.Teinte); break;
                case Ambiance.Etoiles: Etoiles(d, r, l, h); break;
                case Ambiance.Soleil: Soleil(d, l, f.Teinte); break;
                case Ambiance.Ecoute: Ondes(d, l, h, f.Teinte); break;
            }
        }

        static float Entre(Random r, float a, float b) { return a + (float)r.NextDouble() * (b - a); }

        // Va-et-vient d'une propriété autour de sa valeur au repos.
        static void Bercer(Decor d, Visual v, string propriete, float repos, float vers, float secondes, float retard)
        {
            var c = d.Compositeur;
            d.Animer(delegate
            {
                var a = c.CreateScalarKeyFrameAnimation();
                var doux = c.CreateCubicBezierEasingFunction(new Vector2(.45f, 0), new Vector2(.55f, 1));
                a.InsertKeyFrame(0, repos); a.InsertKeyFrame(.5f, vers, doux); a.InsertKeyFrame(1, repos, doux);
                a.Duration = TimeSpan.FromSeconds(secondes); a.DelayTime = TimeSpan.FromSeconds(retard);
                a.IterationCount = Math.Max(1, (int)Math.Round(DUREE / secondes));
                v.StartAnimation(propriete, a);
            });
        }

        // Chute en boucle : du repos au bas de la carte, puis du haut au repos.
        static void Tomber(Decor d, Visual v, float y, float haut, float bas, float secondes)
        {
            var c = d.Compositeur;
            float p = Math.Max(.01f, Math.Min(.98f, (bas - y) / (bas - haut)));
            d.Animer(delegate
            {
                var a = c.CreateScalarKeyFrameAnimation();
                var droit = c.CreateLinearEasingFunction();
                a.InsertKeyFrame(0, y); a.InsertKeyFrame(p, bas, droit); a.InsertKeyFrame(p + .0001f, haut, droit); a.InsertKeyFrame(1, y, droit);
                a.Duration = TimeSpan.FromSeconds(secondes); a.IterationCount = Math.Max(1, (int)Math.Round(DUREE / secondes));
                v.StartAnimation("Offset.Y", a);
            });
        }

        static void Averse(Decor d, Random r, float l, float h, Couleur t)
        {
            Bancs(d, r, l, h, new Couleur(10, 16, 26, .30f));
            int n = (int)(l / 9);
            for (int i = 0; i < n; i++)
            {
                float loin = (float)r.NextDouble(), long_ = 9 + 13 * (1 - loin), y = Entre(r, 0, h);
                var v = d.Lueur(i * l / n + Entre(r, 0, 6), y, .8f + .7f * (1 - loin), long_, t.Opacite(.55f - .35f * loin), true);
                v.RotationAngleInDegrees = 7;
                Tomber(d, v, y, -long_ - 4, h + 4, .55f + .5f * loin);
            }
        }

        static void Flocons(Decor d, Random r, float l, float h)
        {
            int n = (int)(l / 11);
            for (int i = 0; i < n; i++)
            {
                float t = Entre(r, 3, 7), x = Entre(r, 0, l), y = Entre(r, 0, h);
                var v = d.Lueur(x, y, t, t, new Couleur(255, 255, 255, .35f + t / 14), false);
                Tomber(d, v, y, -t, h, 5 + (7 - t));
                Bercer(d, v, "Offset.X", x, x + Entre(r, -14, 14), 4.5f, 0);
            }
        }

        static void Bancs(Decor d, Random r, float l, float h, Couleur t)
        {
            for (int i = 0; i < 4; i++)
            {
                float lc = l * Entre(r, .55f, .85f), hc = lc * .42f, x = l * (i * .28f - .2f), y = Entre(r, -hc * .55f, h * .12f);
                Bercer(d, d.Lueur(x, y, lc, hc, t.Opacite(.6f + .4f * (float)r.NextDouble()), false), "Offset.X", x, x + Entre(r, 18, 42) * (i % 2 == 0 ? 1 : -1), DUREE, 0);
            }
        }

        static void Etoiles(Decor d, Random r, float l, float h)
        {
            int n = (int)(l * h / 1500);
            for (int i = 0; i < n; i++)
            {
                float t = Entre(r, 1.8f, 4.2f), force = Entre(r, .35f, .95f);
                var v = d.Lueur(Entre(r, 4, l - 6), Entre(r, 3, h * .72f), t, t, new Couleur(255, 255, 255, force), false);
                if (i % 3 == 0) Bercer(d, v, "Opacity", 1, .15f, Entre(r, 1.8f, 3.4f), Entre(r, 0, 1.6f));
            }
        }

        static void Soleil(Decor d, float l, Couleur t)
        {
            float g = l * .95f, p = l * .42f;
            var grand = d.Lueur(l * .92f - g / 2, -g / 2, g, g, t, false);
            var petit = d.Lueur(l * .92f - p / 2, -p / 2, p, p, new Couleur(255, 244, 214, .5f), false);
            foreach (var axe in new[] { "Scale.X", "Scale.Y" })
            {
                Bercer(d, grand, axe, 1, 1.18f, DUREE / 2, 0);
                Bercer(d, petit, axe, 1, 1.28f, DUREE / 3, 0);
            }
        }

        static void Eclair(Decor d, float l, float h)
        {
            var c = d.Compositeur;
            var v = d.Lueur(l * .3f, -h * .9f, l * 1.1f, h * 2, new Couleur(214, 226, 255, .9f), false);
            v.Opacity = 0;
            d.Animer(delegate
            {
                var a = c.CreateScalarKeyFrameAnimation(); var droit = c.CreateLinearEasingFunction();
                foreach (var k in new[] { new[] { 0f, 0 }, new[] { .30f, 0 }, new[] { .31f, .8f }, new[] { .335f, .15f }, new[] { .35f, .6f }, new[] { .43f, 0 }, new[] { 1f, 0 } }) a.InsertKeyFrame(k[0], k[1], droit);
                a.Duration = TimeSpan.FromSeconds(DUREE);
                v.StartAnimation("Opacity", a);
            });
        }

        // Deux lueurs de la couleur de la pochette, qui se croisent lentement.
        static void Ondes(Decor d, float l, float h, Couleur t)
        {
            float g = h * 1.5f;
            var a = d.Lueur(l * .62f, -h * .7f, g, g, t.Opacite(.55f), false); var b = d.Lueur(l * .15f, h * .25f, g, g, t.Opacite(.40f), false);
            Bercer(d, a, "Offset.X", l * .62f, l * .38f, DUREE, 0); Bercer(d, b, "Offset.X", l * .15f, l * .42f, DUREE, 0);
        }
    }
}
