using System;
using System.Collections.Generic;
using Design.Natif;
using Design.Interface;

namespace Design.Widgets
{
    // Courriels non lus et derniers messages, lus dans Outlook classique quand il est ouvert. Rien n'est
    // enregistré, ni écrit au journal. Relu toutes les 5 minutes.
    public sealed class Courriels : Widget
    {
        const int MAX = 7;
        Outlook.Boite boite;
        bool lu;

        public override string Cle { get { return "courriels"; } }
        public override string Nom { get { return Langue.T("Courriels", "Email"); } }
        public override Format[] Formats { get { return new[] { Format.Moyen, Format.Grand }; } }
        public override bool ADroite { get { return true; } }
        public override bool Lent { get { return true; } }
        public override bool SuitLHeure { get { return true; } }
        public override TimeSpan Rythme { get { return TimeSpan.FromMinutes(5); } }
        public override Action Ouvrir { get { return delegate { Applications.Lancer("outlook.exe"); }; } }

        public override void Relire(DateTime t) { var b = Outlook.Reception(MAX); lock (this) { boite = b; lu = true; } }

        // Heure d'arrivée sur la journée, de 0 à 1 ; -1 si elle n'est pas d'aujourd'hui.
        public static float SurLeFil(DateTime recu, DateTime maintenant)
        {
            if (recu.Date != maintenant.Date || recu > maintenant) return -1;
            return (float)(recu.TimeOfDay.TotalMinutes / 1440.0);
        }

        // Journée en frise : un trait par courriel arrivé.
        static void Flux(Scene s, RectF z, List<Outlook.Courriel> l, DateTime maintenant)
        {
            float l0 = z.D - z.G, ya = z.B - 1, xn = z.G + l0 * SurLeFil(maintenant, maintenant);
            s.P.Segment(z.G, ya, xn, ya, 1, Theme.Texte.Opacite(.30f));
            s.P.Segment(xn, ya, z.D, ya, 1, Theme.Texte.Opacite(.10f));
            if (l != null)
                foreach (var c in l)
                {
                    float p = SurLeFil(c.Recu, maintenant);
                    if (p >= 0) s.P.Segment(z.G + l0 * p, z.H, z.G + l0 * p, ya, 1.6f, Theme.Cyan);
                }
            s.P.Disque(xn, ya, 2, Theme.Texte);
        }

        // Nombre de non lus à gauche, derniers messages à droite avec les initiales de l'expéditeur. En
        // grand, l'un sous l'autre.
        public override void Peindre(Scene s)
        {
            Outlook.Boite b; bool l0;
            lock (this) { b = boite; l0 = lu; }
            s.Fond(Theme.Bleu.Opacite(.30f), new Couleur(0, 0x20, 0x50, .40f), 30);
            s.Texte(Langue.T("COURRIER", "MAIL"), s.G, s.H - 2, 92, Theme.WidgetLegendeGras, Theme.Cyan);
            var z = s.Grand ? new RectF(s.G, s.H + 76, s.D, s.B) : new RectF(s.G + 104, s.H - 2, s.D, s.B + 2);
            if (!l0) { s.Squelette(new RectF(s.G, s.H + 18, s.G + 50, s.H + 56)); for (int i = 0; i < 3; i++) s.Squelette(new RectF(z.G, z.H + i * 42 + 4, z.D, z.H + i * 42 + 32)); return; }
            if (b == null)
            {
                // Outlook fermé : la mise en page reste, en lignes éteintes, avec une invitation à l'ouvrir.
                if (s.Grand)
                {
                    s.Texte(Langue.T("Boîte de réception", "Inbox"), s.G, s.H + 18, s.L, Theme.WidgetMoyen, Theme.Texte2);
                    s.Texte(Langue.T("Les derniers courriels s'afficheront ici", "Your latest emails will appear here"), s.G, s.H + 46, s.L, Theme.WidgetLegende, Theme.Texte3);
                }
                else
                {
                    s.Ecrire("–", new RectF(s.G - 2, s.H + 8, s.G + 100, s.H + 60), Theme.WidgetChiffre, Theme.Texte3);
                    s.Texte(Langue.T("non lus", "unread"), s.G, s.H + 58, 92, Theme.WidgetGras, Theme.Texte3);
                    Flux(s, new RectF(s.G, s.B - 12, s.G + 88, s.B - 2), null, DateTime.Now);
                }
                var zi = s.Grand ? new RectF(s.G, z.H, s.D, s.B) : new RectF(z.G, z.H, z.D, s.B);
                float pied = s.Invitation(zi, "\uE715", Theme.Bleu, s.Grand ? Langue.T("Outlook est fermé", "Outlook is closed") : Langue.T("Fermé", "Closed"), s.Grand ? Langue.T("Ouvrir Outlook", "Open Outlook") : Langue.T("Ouvrir", "Open"), Ouvrir);
                float[] longueurs = { .62f, .48f, .70f, .55f };
                var eteint = Theme.Texte.Opacite(.07f);
                for (int i = 0; z.H + (i + 1) * 42 <= pied; i++)
                {
                    float cy = z.H + i * 42 + 16;
                    s.P.Disque(z.G + 14, cy, 14, eteint);
                    s.Capsule(new RectF(z.G + 37, cy - 10, z.G + 37 + (z.D - z.G - 37) * longueurs[i % 4] * .7f, cy - 3), eteint);
                    s.Capsule(new RectF(z.G + 37, cy + 3, z.G + 37 + (z.D - z.G - 37) * longueurs[(i + 2) % 4], cy + 9), eteint);
                }
                return;
            }
            s.Ecrire(b.NonLus.ToString(), new RectF(s.G - 2, s.H + 8, s.G + 100, s.H + 60), Theme.WidgetChiffre, Theme.Texte);
            s.Texte(b.NonLus > 1 ? Langue.T("non lus", "unread") : Langue.T("non lu", "unread"), s.G, s.H + 58, 92, Theme.WidgetGras, Theme.Texte2);
            Flux(s, s.Grand ? new RectF(s.G + 120, s.H + 40, s.D, s.H + 50) : new RectF(s.G, s.B - 12, s.G + 88, s.B - 2), b.Derniers, DateTime.Now);
            if (b.Derniers.Count == 0) { s.Consigne(z, Theme.Bleu, Langue.T("Tout est lu", "All caught up"), Langue.T("Rien de neuf dans la boîte", "Nothing new in your inbox"), null, null); return; }
            float h = 42;
            for (int i = 0; i < b.Derniers.Count && z.H + (i + 1) * h <= z.B + 8; i++)
            {
                var c = b.Derniers[i];
                float y = z.H + i * h, cy = y + 16;
                var couleur = Scene.CouleurDe(c.Expediteur);
                s.P.ArrondiDegrade(new RectF(z.G, cy - 14, z.G + 28, cy + 14), 14, 0, cy - 14, 0, cy + 14, new[] { Scene.Nuance(couleur, .15f), Scene.Nuance(couleur, -.25f) }, new[] { 0f, 1f });
                s.Ecrire(Scene.Initiales(c.Expediteur), new RectF(z.G, cy - 14, z.G + 28, cy + 14), Theme.WidgetLegendeGras, Theme.Texte, DirectWrite.ALIGNE_CENTRE);
                string quand = c.Recu.Date == DateTime.Today ? Langue.HeureMinute(c.Recu) : c.Recu.ToString(Langue.JourMois, Langue.Culture);
                float lq = Scene.Largeur(quand, Theme.WidgetLegende) + 2;
                s.Ecrire(c.Expediteur, new RectF(z.G + 37, y, z.D - lq - 6, y + 17), Theme.WidgetGras, Theme.Texte);
                s.Ecrire(quand, new RectF(z.D - lq, y, z.D, y + 17), Theme.WidgetLegende, Theme.Texte3, DirectWrite.ALIGNE_FIN);
                s.Ecrire(c.Sujet, new RectF(z.G + 37, y + 17, z.D, y + 32), Theme.WidgetLegende, Theme.Texte2);
            }
        }
    }
}
