using System;
using Design.Interface;
using Design.Natif;

namespace Design.Widgets
{
    // Horloge : cadran clair le jour, sombre la nuit, d'après le lever et le coucher du lieu. En moyen,
    // l'heure en chiffres à côté. Redessinée à la minute.
    public sealed class Horloge : Widget
    {
        DateTime maintenant = DateTime.Now;
        DateTime jourLu = DateTime.MinValue, lever, coucher;   // lever et coucher du lieu, relus une fois par jour
        bool astre;

        public override string Cle { get { return "horloge"; } }
        public override string Nom { get { return Langue.T("Horloge", "Clock"); } }
        public override Format[] Formats { get { return new[] { Format.Petit, Format.Moyen }; } }
        public override TimeSpan Rythme { get { return TimeSpan.FromSeconds(60 - DateTime.Now.Second + .2); } }
        public override Action Ouvrir { get { return delegate { Applications.Lancer("ms-clock:"); }; } }

        public override bool Lent { get { return true; } }   // la position de Windows peut tarder

        public override void Relire(DateTime t)
        {
            maintenant = t;
            if (t.Date == jourLu) return;
            double la, lo; DateTime l = t.Date, c = t.Date;
            bool ok = Lieu.Lire(out la, out lo) && Astronomie.LeverCoucher(t.Date, la, lo, TimeZoneInfo.Local, out l, out c);
            lock (this) { astre = ok; if (ok) { lever = l; coucher = c; } jourLu = t.Date; }
        }

        // Jour entre le lever et le coucher ; sans lieu, de 6 h à 18 h.
        public static bool EstJour(DateTime t, bool astre, DateTime lever, DateTime coucher)
        {
            return astre ? t >= lever && t < coucher : t.Hour >= 6 && t.Hour < 18;
        }

        public override void Peindre(Scene s)
        {
            var t = DateTime.Now;
            float r = (s.Cadre.B - s.Cadre.H) / 2 - Theme.WidgetMargeSerree;
            float cx = s.Petit ? (s.Cadre.G + s.Cadre.D) / 2 : s.Cadre.G + Theme.WidgetMargeSerree + r, cy = (s.Cadre.H + s.Cadre.B) / 2;
            s.P.Halo(cx, cy + 4, r * 1.25f, r * 1.25f, new Couleur(0, 0, 0, .35f));
            bool a; DateTime l, c; lock (this) { a = astre; l = lever; c = coucher; }
            Pictos.Cadran(s.P, t, cx, cy, r, EstJour(t, a, l, c));
            if (s.Petit) return;
            // L'heure en chiffres et la lumière du jour. La date est dans le Calendrier.
            float g = cx + r + 22;
            s.Texte(a ? (EstJour(t, a, l, c) ? Langue.T("JOUR", "DAY") : Langue.T("NUIT", "NIGHT")) : Langue.T("HEURE", "TIME"), g, s.H + 4, s.D - g, Theme.WidgetLegendeGras, Theme.Orange);
            s.Ecrire(Langue.HeureSeule(t), new RectF(g - 2, s.H + 16, s.D, s.H + 70), Theme.WidgetChiffre, Theme.Texte);
            if (!a) return;
            s.Texte(Langue.T("Lever ", "Sunrise ") + Langue.HeureMinute(l) + Langue.T(" · coucher ", " · sunset ") + Langue.HeureMinute(c), g, s.H + 72, s.D - g, Theme.WidgetLegende, Theme.Texte2);
            s.Texte(Lumiere(t, l, c), g, s.H + 90, s.D - g, Theme.WidgetLegende, Theme.Texte3);
        }

        // Temps restant avant le coucher, ou avant le lever.
        public static string Lumiere(DateTime t, DateTime lever, DateTime coucher)
        {
            if (t < lever) return Langue.T("Lever dans ", "Sunrise in ") + Veille.Duree(lever - t);
            if (t < coucher) return Veille.Duree(coucher - t) + Langue.T(" de jour restant", " of daylight left");
            return Langue.T("Nuit tombée à ", "Dark since ") + Langue.HeureMinute(coucher);
        }
    }
}
