using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Design.Natif;

namespace Design.Interface
{
    // Ce qui vit derrière un contenu. Windows l'anime ; Design n'y redessine rien.
    public enum Ambiance { Aucune, Soleil, Etoiles, Nuages, Pluie, Orage, Neige, Ecoute }

    // Fond d'une carte, décrit au lieu d'être peint. Peindre dégradés et halos prenait la moitié du temps d'une
    // carte, à chaque image et même quand seul un chiffre changeait.
    public sealed class Fond
    {
        public sealed class Couche
        {
            public bool Radiale;
            public float X0, Y0, X1, Y1;   // dégradé : départ et arrivée ; halo : centre et rayons
            public Couleur[] Couleurs; public float[] Positions;
        }

        // Barre ou anneau dont la part glisse vers sa nouvelle valeur. Anneau : centre et rayon ; barre : ses deux bouts.
        public sealed class Jauge
        {
            public bool Ronde;
            public float X0, Y0, X1, Y1, Trait, Part;
            public Couleur Piste, C0, C1;
            // Deux jauges de même dessin ne diffèrent que par leur part.
            public bool MemeDessin(Jauge j)
            {
                return Ronde == j.Ronde && X0 == j.X0 && Y0 == j.Y0 && X1 == j.X1 && Y1 == j.Y1 && Trait == j.Trait
                    && Piste.Meme(j.Piste) && C0.Meme(j.C0) && C1.Meme(j.C1);
            }
        }

        readonly List<Jauge> jauges = new List<Jauge>();
        public IList<Jauge> Jauges { get { return jauges; } }

        public void Barre(RectF r, float part, Couleur piste, Couleur c0, Couleur c1)
        {
            float t = r.B - r.H, y = (r.H + r.B) / 2;
            jauges.Add(new Jauge { X0 = r.G + t / 2, Y0 = y, X1 = Math.Max(r.G + t / 2 + .01f, r.D - t / 2), Y1 = y, Trait = t, Part = part, Piste = piste, C0 = c0, C1 = c1 });
        }

        public void Anneau(float cx, float cy, float rayon, float trait, float part, Couleur piste, Couleur c0, Couleur c1)
        {
            jauges.Add(new Jauge { Ronde = true, X0 = cx, Y0 = cy, X1 = rayon, Trait = trait, Part = part, Piste = piste, C0 = c0, C1 = c1 });
        }

        readonly List<Couche> couches = new List<Couche>();
        public IList<Couche> Couches { get { return couches; } }
        public Ambiance Ambiance { get; private set; }
        public Couleur Teinte { get; private set; }

        public void Vider() { couches.Clear(); jauges.Clear(); Ambiance = Ambiance.Aucune; Teinte = default(Couleur); }

        public void Degrade(float x0, float y0, float x1, float y1, Couleur[] c, float[] pos)
        {
            couches.Add(new Couche { X0 = x0, Y0 = y0, X1 = x1, Y1 = y1, Couleurs = c, Positions = pos });
        }

        // Même chute que Toile.Halo : pleine au centre, nulle au bord, sans arête.
        const int PALIERS = 6;
        public void Halo(float cx, float cy, float rx, float ry, Couleur c)
        {
            var l = new Couleur[PALIERS]; var p = new float[PALIERS];
            for (int i = 0; i < PALIERS; i++) { p[i] = i / (PALIERS - 1f); l[i] = c.Opacite(Chute(p[i])); }
            couches.Add(new Couche { Radiale = true, X0 = cx, Y0 = cy, X1 = rx, Y1 = ry, Couleurs = l, Positions = p });
        }

        public static float Chute(float d) { float f = 1 - Math.Max(0, Math.Min(1, d)); return f * f * (3 - 2 * f); }

        public void Animer(Ambiance a, Couleur teinte) { Ambiance = a; Teinte = teinte; }

        // Deux fonds de même signature ont la même image : rien n'est alors redemandé à Windows.
        public string Signature
        {
            get
            {
                var s = new StringBuilder().Append((int)Ambiance); Ajouter(s, Teinte);
                foreach (var c in couches)
                {
                    s.Append(c.Radiale ? 'h' : 'd');
                    foreach (var v in new[] { c.X0, c.Y0, c.X1, c.Y1 }) s.Append(v.ToString("0.#", CultureInfo.InvariantCulture)).Append(';');
                    for (int i = 0; i < c.Couleurs.Length; i++) { Ajouter(s, c.Couleurs[i]); s.Append(c.Positions[i].ToString("0.##", CultureInfo.InvariantCulture)); }
                }
                return s.ToString();
            }
        }

        static void Ajouter(StringBuilder s, Couleur c)
        {
            foreach (var v in new[] { c.R, c.G, c.B, c.A }) s.Append(((int)Math.Round(v * 255)).ToString("x2"));
        }
    }
}
