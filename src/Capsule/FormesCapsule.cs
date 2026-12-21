using System;
using Design.Interface;

namespace Design.Capsule
{
    // Compacte : une activité autre que la lecture, ou une alerte discrète. Alerte : une bannière.
    public enum EtatCapsule { Cachee, Vide, Lecture, Ouverte, Compacte, Alerte }

    public struct FormeCapsule
    {
        public float L, H, Haut, Rayon;
        public FormeCapsule(float l, float h, float haut, float rayon) { L = l; H = h; Haut = haut; Rayon = rayon; }
    }

    // Dimensions de l'île dans chaque état, teinte de la pochette et écriture des temps.
    public static class FormesCapsule
    {
        public static FormeCapsule Forme(EtatCapsule e) { return Forme(e, 0); }

        // Toutes les formes partent du même haut, dans la barre, et se déplient vers le bas. « lignes » :
        // activités listées dans l'île ouverte, qui grandit d'autant jusqu'à une limite.
        public static FormeCapsule Forme(EtatCapsule e, int lignes)
        {
            switch (e)
            {
                case EtatCapsule.Ouverte:
                    return new FormeCapsule(Theme.CapsuleOuverteL, HauteurOuverte(lignes), Theme.CapsuleRentreeHaut, Theme.CapsuleOuverteRayon);
                case EtatCapsule.Alerte:
                    return new FormeCapsule(Theme.CapsuleAlerteL, Theme.CapsuleAlerteH, Theme.CapsuleRentreeHaut, Theme.CapsuleAlerteH / 2f);
                case EtatCapsule.Lecture: case EtatCapsule.Compacte:
                    return new FormeCapsule(Theme.CapsuleSousL, Theme.CapsuleRentreeH, Theme.CapsuleRentreeHaut, Theme.CapsuleRentreeH / 2f);
                default:
                    return new FormeCapsule(Theme.CapsuleRentreeL, Theme.CapsuleRentreeH, Theme.CapsuleRentreeHaut, Theme.CapsuleRentreeH / 2f);
            }
        }

        public static float HauteurOuverte(int lignes)
        {
            float h = Theme.CapsuleOuverteH + Math.Max(0, lignes - 1) * Theme.CapsuleLigneActivite;
            return Math.Min(Theme.CapsuleOuverteHMax, h);
        }

        // Ressorts : ouverture vive avec un léger dépassement, fermeture sans rebond.
        public const float OUVRIR_REPONSE = .42f, OUVRIR_AMORTI = .8f, FERMER_REPONSE = .45f, FERMER_AMORTI = 1f;
        public static bool Grandit(FormeCapsule de, FormeCapsule vers) { return vers.L * vers.H > de.L * de.H; }

        // Vignette d'une capture : hauteur de l'icône, largeur au plus 3:2, proportions gardées.
        public static void TailleVignette(int largeur, int hauteur, out float l, out float h)
        {
            float t = Theme.CapsuleAlerteIcone, k = largeur / (float)Math.Max(1, hauteur);
            h = t; l = t * k;
            if (l > t * 1.5f) { l = t * 1.5f; h = l / k; }
        }

        // Couleur de l'égaliseur : moyenne de la pochette pondérée par la saturation, éclaircie pour rester
        // lisible sur le noir. Null si la pochette est grise ou absente ; l'accent de Windows prend alors le
        // relais.
        public static Couleur? Teinte(ImagePixels img)
        {
            if (img == null) return null;
            double sr = 0, sg = 0, sb = 0, sw = 0;
            var p = img.Pixels;
            for (int i = 0; i + 3 < p.Length; i += 4)
            {
                int a = p[i + 3];
                if (a < 128) continue;
                float b = p[i] * 255f / a, g = p[i + 1] * 255f / a, r = p[i + 2] * 255f / a;
                float max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
                float sat = max <= 0 ? 0 : (max - min) / max, w = sat * sat * (max / 255f);
                sr += r * w; sg += g * w; sb += b * w; sw += w;
            }
            if (sw < img.Largeur * img.Hauteur * .02) return null;
            float rr = (float)(sr / sw), gg = (float)(sg / sw), bb = (float)(sb / sw);
            float haut = Math.Max(rr, Math.Max(gg, bb));
            // Éclaircit : le canal le plus fort monte à 80 % au moins, puis on ajoute un quart de blanc.
            float k = haut <= 0 ? 1 : Math.Max(1, 255 * .8f / haut);
            rr = Math.Min(255, rr * k); gg = Math.Min(255, gg * k); bb = Math.Min(255, bb * k);
            rr += (255 - rr) * .25f; gg += (255 - gg) * .25f; bb += (255 - bb) * .25f;
            // Au moins 3:1 de contraste sur le fond de l'île (WCAG, éléments graphiques), en ajoutant du
            // blanc.
            for (int i = 0; i < 20 && Contraste(new Couleur((int)rr, (int)gg, (int)bb, 1f), Theme.CapsuleMilieu) < 3; i++)
            { rr += (255 - rr) * .1f; gg += (255 - gg) * .1f; bb += (255 - bb) * .1f; }
            return new Couleur((int)rr, (int)gg, (int)bb, 1f);
        }

        // Rapport de contraste WCAG de deux couleurs opaques.
        public static float Contraste(Couleur a, Couleur b)
        {
            float la = Luminance(a), lb = Luminance(b);
            return (Math.Max(la, lb) + .05f) / (Math.Min(la, lb) + .05f);
        }

        static float Luminance(Couleur c) { return .2126f * Lineaire(c.R) + .7152f * Lineaire(c.G) + .0722f * Lineaire(c.B); }
        static float Lineaire(float v) { return v <= .04045f ? v / 12.92f : (float)Math.Pow((v + .055) / 1.055, 2.4); }


        // « 1:24 », ou « 1:02:03 » au-delà d'une heure. Les secondes sont tronquées.

        public static string Temps(TimeSpan t)
        {
            long s = (long)Math.Max(0, Math.Floor(t.TotalSeconds));
            long h = s / 3600, m = s / 60 % 60, sec = s % 60;
            return h > 0 ? h + ":" + m.ToString("00") + ":" + sec.ToString("00") : (s / 60) + ":" + sec.ToString("00");
        }

        // Position dans la piste pour un clic en x.
        public static TimeSpan PositionDe(float x, float g, float d, TimeSpan duree)
        {
            if (duree <= TimeSpan.Zero || d <= g) return TimeSpan.Zero;
            double k = Math.Max(0, Math.Min(1, (x - g) / (d - g)));
            return TimeSpan.FromMilliseconds(Math.Round(duree.TotalMilliseconds * k));
        }

        // Part écoulée, de 0 à 1 ; 0 si la durée est inconnue.
        public static float Part(TimeSpan position, TimeSpan duree)
        {
            if (duree <= TimeSpan.Zero) return 0;
            return (float)Math.Max(0, Math.Min(1, position.TotalMilliseconds / duree.TotalMilliseconds));
        }
    }

    // Ressort amorti, décrit par sa réponse et son amortissement comme dans SwiftUI. Avancé par pas de
    // temps ; au repos quand il ne bouge plus.
    public struct Ressort
    {
        public float Valeur, Vitesse, Cible;
        public Ressort(float v) { Valeur = Cible = v; Vitesse = 0; }

        public bool AuRepos { get { return Valeur == Cible && Vitesse == 0; } }

        public void Avancer(float secondes, float reponse, float amortissement)
        {
            float w = (float)(2 * Math.PI / reponse), k = w * w, c = 2 * amortissement * w;
            // Pas fins, pour rester stable quelle que soit la cadence.
            int n = Math.Max(1, (int)Math.Ceiling(secondes / .004f));
            float dt = secondes / n;
            for (int i = 0; i < n; i++)
            {
                Vitesse += (-k * (Valeur - Cible) - c * Vitesse) * dt;
                Valeur += Vitesse * dt;
            }
            if (Math.Abs(Valeur - Cible) < .05f && Math.Abs(Vitesse) < .5f) { Valeur = Cible; Vitesse = 0; }
        }
    }
}
