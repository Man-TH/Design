using System;
using System.Collections.Generic;
using Design.Interface;
using Design.Natif;

namespace Design.Widgets
{
    // Surface de dessin d'un widget : fond de la carte, texte, boutons, graphiques, puis le reflet du verre
    // par-dessus. Les coordonnées sont celles de la colonne ; « Contenu » est la carte moins ses marges.
    public sealed class Scene
    {
        public readonly IntPtr Fenetre;
        public readonly Pinceau P;
        public readonly RectF Cadre;
        public readonly Format Format;
        readonly Fond fond;   // décrit pour Windows ; nul : tout se peint ici (galerie, versions sans composition)
        readonly string cle;
        readonly Func<string, bool> survolee;
        readonly Action<string, RectF, Action> zone;
        static readonly Dictionary<string, float> lignes = new Dictionary<string, float>();

        public Scene(Pinceau p, RectF cadre, Format format, string cle, Func<string, bool> survolee, Action<string, RectF, Action> zone, IntPtr fenetre = default(IntPtr), Fond fond = null)
        {
            this.fond = fond;
            Fenetre = fenetre;
            P = p; Cadre = cadre; Format = format; this.cle = cle; this.survolee = survolee; this.zone = zone;
        }

        public bool Petit { get { return Format == Format.Petit; } }
        public bool Grand { get { return Format == Format.Grand; } }
        public float G { get { return Cadre.G + Theme.WidgetMarge; } }
        public float H { get { return Cadre.H + Theme.WidgetMarge; } }
        public float D { get { return Cadre.D - Theme.WidgetMarge; } }
        public float B { get { return Cadre.B - Theme.WidgetMarge; } }
        public float L { get { return D - G; } }
        public RectF Contenu { get { return new RectF(G, H, D, B); } }
        public float Rayon { get { return Theme.WidgetRayon; } }

        // ---------- carte ----------

        public void Commencer()
        {
            if (fond != null)
            {
                fond.Vider();
                // Windows laisse passer la souris là où un pixel est vide. Un voile invisible garde la carte entière cliquable.
                P.RemplirArrondi(Cadre, Rayon, Voile);
            }
            P.Decouper(Cadre, Rayon);
            Fond(Theme.WidgetFondHaut, Theme.WidgetFondBas, 0);
        }

        static readonly Couleur Voile = new Couleur(0, 0, 0, .012f);

        // Fond en dégradé de « haut » à « bas ». Angle en degrés : 0 de haut en bas, 45 en diagonale.
        public void Fond(Couleur haut, Couleur bas, float angle)
        {
            Fond(new[] { haut, bas }, new[] { 0f, 1f }, angle);
        }

        public void Fond(Couleur[] c, float[] pos, float angle)
        {
            double a = angle * Math.PI / 180;
            float cx = (Cadre.G + Cadre.D) / 2, cy = (Cadre.H + Cadre.B) / 2;
            float dx = (float)Math.Sin(a), dy = (float)Math.Cos(a);
            float demi = Math.Abs(dx) * (Cadre.D - Cadre.G) / 2 + Math.Abs(dy) * (Cadre.B - Cadre.H) / 2;
            float x0 = cx - dx * demi, y0 = cy - dy * demi, x1 = cx + dx * demi, y1 = cy + dy * demi;
            if (fond != null) fond.Degrade(x0 - Cadre.G, y0 - Cadre.H, x1 - Cadre.G, y1 - Cadre.H, c, pos); else P.Degrade(Cadre, x0, y0, x1, y1, c, pos);
        }

        // Halo, en fractions de la carte.
        public void Halo(float fx, float fy, float frx, float fry, Couleur c)
        {
            float l = Cadre.D - Cadre.G, h = Cadre.B - Cadre.H;
            if (fond != null) fond.Halo(fx * l, fy * h, frx * l, fry * h, c); else P.Halo(Cadre.G + fx * l, Cadre.H + fy * h, frx * l, fry * h, c);
        }

        // Ce qui vit derrière le contenu. Rend faux si rien ne peut l'animer : au widget d'en peindre une image fixe.
        public bool Animer(Ambiance a, Couleur teinte) { if (fond != null) fond.Animer(a, teinte); return fond != null; }

        public void Finir()
        {
            Halo(.22f, 0, .75f, 46 / (Cadre.B - Cadre.H), Theme.WidgetReflet);
            P.LibererDecoupe();
            if (fond == null) P.ContourDegrade(Cadre, Rayon, 1, Theme.WidgetLisereHaut, Theme.WidgetLisereBas);
        }

        // ---------- texte ----------

        public static float Ligne(Police p)
        {
            string k = p.Famille + "|" + p.Taille + "|" + p.Graisse;
            float h;
            if (!lignes.TryGetValue(k, out h)) { h = (float)Math.Round(Pinceau.HauteurLigne(p)); lignes[k] = h; }
            return h;
        }

        public static float Largeur(string t, Police p) { return string.IsNullOrEmpty(t) ? 0 : Pinceau.Largeur(t, p, true); }

        // Texte raccourci par « … » s'il déborde. Chiffres à largeur fixe.
        public void Ecrire(string t, RectF r, Police p, Couleur c, int alignement)
        {
            if (string.IsNullOrEmpty(t)) return;
            P.Ecrire(Pinceau.Tronquer(t, p, r.D - r.G), r, p, c, alignement, true);
        }

        public void Ecrire(string t, RectF r, Police p, Couleur c) { Ecrire(t, r, p, c, DirectWrite.ALIGNE_DEBUT); }

        // Valeur mesurée. Null tant qu'elle manque : une forme d'attente prend sa place.
        public void Valeur(string t, RectF r, Police p, Couleur c, int alignement)
        {
            if (t != null) { Ecrire(t, r, p, c, alignement); return; }
            float h = Math.Min(r.B - r.H, p.Taille * .62f), l = Math.Min(r.D - r.G, p.Taille * 2.2f), cy = (r.H + r.B) / 2;
            float g = alignement == DirectWrite.ALIGNE_CENTRE ? (r.G + r.D - l) / 2 : alignement == DirectWrite.ALIGNE_FIN ? r.D - l : r.G;
            Squelette(new RectF(g, cy - h / 2, g + l, cy + h / 2));
        }

        // Texte posé par le haut de sa ligne.
        public float Texte(string t, float x, float y, float largeur, Police p, Couleur c, int alignement)
        {
            float h = Ligne(p);
            Ecrire(t, new RectF(x, y, x + largeur, y + h), p, c, alignement);
            return y + h;
        }

        public float Texte(string t, float x, float y, float largeur, Police p, Couleur c) { return Texte(t, x, y, largeur, p, c, DirectWrite.ALIGNE_DEBUT); }

        // Glyphe de Segoe Fluent Icons centré sur (cx, cy).
        public void Glyphe(string g, float cx, float cy, Police p, Couleur c)
        {
            float t = p.Taille + 4;
            P.Ecrire(g, new RectF(cx - t, cy - t, cx + t, cy + t), p, c, DirectWrite.ALIGNE_CENTRE, false);
        }

        // ---------- interaction ----------

        public void Zone(string sous, RectF r, Action a) { if (a != null) zone(cle + ":" + sous, r, a); }
        public bool Survol(string sous) { return survolee(cle + ":" + sous); }

        // Bouton en capsule : fond plus clair au survol.
        public void Bouton(string sous, RectF r, string texte, Action a, Couleur fond, Couleur survol, Couleur couleurTexte, Police p)
        {
            P.RemplirArrondi(r, (r.B - r.H) / 2, Survol(sous) ? survol : fond);
            P.Ecrire(texte, r, p, couleurTexte, DirectWrite.ALIGNE_CENTRE, false);
            Zone(sous, r, a);
        }

        public void Bouton(string sous, RectF r, string texte, Action a) { Bouton(sous, r, texte, a, Theme.WidgetBouton, Theme.WidgetBoutonSurvol, Theme.Texte, Theme.WidgetLegendeGras); }

        public static float LargeurBouton(string texte, Police p) { return (float)Math.Ceiling(Pinceau.Largeur(texte, p) + 26); }

        // Bouton rond portant un glyphe.
        public void BoutonRond(string sous, float cx, float cy, float r, string glyphe, Action a, Couleur fond, Couleur survol, Couleur couleur, Police p)
        {
            P.Disque(cx, cy, r, Survol(sous) ? survol : fond);
            Glyphe(glyphe, cx, cy, p, couleur);
            Zone(sous, new RectF(cx - r, cy - r, cx + r, cy + r), a);
        }

        // ---------- formes ----------

        // Forme d'attente, sans texte « chargement ».
        public void Squelette(RectF r) { P.RemplirArrondi(r, Math.Min(6, (r.B - r.H) / 2), Theme.WidgetSquelette); }

        public void Capsule(RectF r, Couleur c) { P.RemplirArrondi(r, (r.B - r.H) / 2, c); }

        // Forme d'attente dans la couleur du widget, pour qu'il reste reconnaissable sans données.
        public void Squelette(RectF r, Couleur teinte, float force) { P.RemplirArrondi(r, Math.Min(6, (r.B - r.H) / 2), teinte.Opacite(force)); }

        // État vide : ce qui manque, le geste qui le remplit et un bouton, en bas à gauche. Si la place
        // manque, le bouton passe dessous, puis la phrase disparaît ; rien n'est coupé.
        public void Consigne(RectF z, Couleur teinte, string titre, string texte, string bouton, Action a)
        {
            // Un titre trop large passe en plus petit avant d'être coupé.
            var pt = Largeur(titre, Theme.WidgetGras) <= z.D - z.G ? Theme.WidgetGras : Theme.WidgetLegendeGras;
            float lt = Ligne(pt), ll = Ligne(Theme.WidgetLegende), hb = 24;
            float lb = bouton == null ? 0 : LargeurBouton(bouton, Theme.WidgetLegendeGras);
            bool cote = bouton != null && z.D - z.G - lb - 12 >= Largeur(titre, pt);
            float lTexte = z.D - z.G - (cote ? lb + 12 : 0), sous = bouton != null && !cote ? hb + 8 : 0;
            bool phrase = texte != null && Largeur(texte, Theme.WidgetLegende) <= lTexte && z.B - z.H >= lt + ll + sous;
            float h = lt + (phrase ? ll : 0), y = z.B - sous - h;
            y = Texte(titre, z.G, y, lTexte, pt, Theme.Texte);
            if (phrase) Texte(texte, z.G, y, lTexte, Theme.WidgetLegende, Theme.Texte2);
            if (bouton == null) return;
            float yc = z.B - sous - h / 2;
            var r = cote ? new RectF(z.D - lb, yc - hb / 2, z.D, yc + hb / 2) : new RectF(z.G, z.B - hb, z.G + lb, z.B);
            Bouton("vide", r, bouton, a, teinte.Opacite(.24f), teinte.Opacite(.38f), Theme.Texte, Theme.WidgetLegendeGras);
        }

        // Pied d'un grand widget dont la source est fermée : une phrase et un bouton. Rend le haut du pied.
        public float Invitation(RectF z, string glyphe, Couleur teinte, string texte, string bouton, Action a)
        {
            float yb = z.B - 26, lb = LargeurBouton(bouton, Theme.WidgetLegendeGras);
            P.Remplir(new RectF(z.G, yb - 8, z.D, yb - 7), Theme.Texte.Opacite(.08f));
            Glyphe(glyphe, z.G + 9, yb + 13, Theme.WidgetGlyphe, teinte);
            Ecrire(texte, new RectF(z.G + 26, yb, z.D - lb - 8, yb + 26), Theme.WidgetGras, Theme.Texte2);
            Bouton("vide", new RectF(z.D - lb, yb, z.D, yb + 26), bouton, a, teinte.Opacite(.24f), teinte.Opacite(.38f), Theme.Texte, Theme.WidgetLegendeGras);
            return yb - 8;
        }

        RectF Local(RectF r) { return new RectF(r.G - Cadre.G, r.H - Cadre.H, r.D - Cadre.G, r.B - Cadre.H); }

        // Barre de progression, dégradé de c0 à c1.
        public void Barre(RectF r, float part, Couleur piste, Couleur c0, Couleur c1)
        {
            part = Borne(part);
            if (fond != null) { fond.Barre(Local(r), part, piste, c0, c1); return; }
            Capsule(r, piste);
            if (part <= 0) return;
            float h = r.B - r.H, d = r.G + Math.Max(h, (r.D - r.G) * part);
            P.ArrondiDegrade(new RectF(r.G, r.H, d, r.B), h / 2, r.G, 0, r.D, 0, new[] { c0, c1 }, new[] { 0f, 1f });
        }

        // Anneau : piste sombre, part remplie en dégradé.
        public void Anneau(float cx, float cy, float rayon, float trait, float part, Couleur c0, Couleur c1)
        {
            if (fond != null) { fond.Anneau(cx - Cadre.G, cy - Cadre.H, rayon, trait, Borne(part), c1.Opacite(.22f), c0, c1); return; }
            P.Arc(cx, cy, rayon, trait, 0, 1, c1.Opacite(.22f), c1.Opacite(.22f));
            if (part > 0) P.Arc(cx, cy, rayon, trait, 0, Math.Max(.005f, Math.Min(1, part)), c0, c1);
        }

        // Courbe lissée (Catmull-Rom) de valeurs entre 0 et 1, avec une aire en dégradé et un point sur la
        // dernière.
        public void Courbe(RectF z, float[] v, Couleur ligne, float epaisseur, bool point)
        {
            if (v == null || v.Length < 2) return;
            float[] xs, ys;
            Lisser(z, v, out xs, out ys);
            P.Aire(xs, ys, z.B, z.H, ligne.Opacite(.42f), z.B, ligne.Opacite(0));
            P.Trace(xs, ys, epaisseur, ligne);
            if (point)
            {
                float x = xs[xs.Length - 1], y = ys[ys.Length - 1];
                P.Halo(x, y, 9, 9, ligne.Opacite(.55f));
                P.Disque(x, y, 3.2f, Theme.Texte);
                P.Disque(x, y, 2.2f, ligne);
            }
        }

        // Six points par intervalle.
        public static void Lisser(RectF z, float[] v, out float[] xs, out float[] ys)
        {
            const int SOUS = 6;
            int n = v.Length, m = (n - 1) * SOUS + 1;
            xs = new float[m]; ys = new float[m];
            float pas = (z.D - z.G) / (n - 1), h = z.B - z.H;
            for (int i = 0; i < n - 1; i++)
            {
                float p0 = Borne(v[Math.Max(0, i - 1)]), p1 = Borne(v[i]), p2 = Borne(v[i + 1]), p3 = Borne(v[Math.Min(n - 1, i + 2)]);
                for (int k = 0; k < SOUS; k++)
                {
                    float t = k / (float)SOUS, t2 = t * t, t3 = t2 * t;
                    float y = .5f * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3);
                    xs[i * SOUS + k] = z.G + (i + t) * pas;
                    ys[i * SOUS + k] = z.B - h * Borne(y);
                }
            }
            xs[m - 1] = z.D; ys[m - 1] = z.B - h * Borne(v[n - 1]);
        }

        public static float Borne(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }

        // Couleur stable tirée d'un texte (expéditeur, rendez-vous).
        public static Couleur CouleurDe(string texte)
        {
            uint h = 2166136261;
            foreach (char c in texte ?? "") { h ^= c; h *= 16777619; }
            return Theme.Palette[(int)(h % (uint)Theme.Palette.Length)];
        }

        // Initiales d'un nom : « Jean Dupont » → « JD ».
        public static string Initiales(string nom)
        {
            var s = "";
            foreach (var mot in (nom ?? "").Split(new[] { ' ', '.', '-', '_', '@' }, StringSplitOptions.RemoveEmptyEntries))
                if (char.IsLetterOrDigit(mot[0])) { s += char.ToUpper(mot[0]); if (s.Length == 2) break; }
            return s.Length == 0 ? "?" : s;
        }

        // k < 0 fonce la couleur, k > 0 l'éclaircit.
        public static Couleur Nuance(Couleur c, float k)
        {
            var cible = k < 0 ? new Couleur(0, 0, 0, c.A) : new Couleur(255, 255, 255, c.A);
            return Couleur.Entre(c, cible, Math.Abs(k));
        }
    }
}
