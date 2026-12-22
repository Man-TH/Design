using System;
using System.Collections.Generic;
using Design.Capsule;
using Design.Natif;
using Design.Interface;

namespace Design.Widgets
{
    // Nombre de notifications par application depuis minuit. Seul le nom de l'application est gardé, jamais
    // le texte. Un clic ouvre le centre de notifications.
    public sealed class NotificationsDuJour : Widget
    {
        const int MAX = 5;
        readonly Ile ile;
        readonly Dictionary<string, int> parApplication = new Dictionary<string, int>();
        readonly Dictionary<string, string> identifiants = new Dictionary<string, string>();
        readonly List<KeyValuePair<DateTime, string>> fil = new List<KeyValuePair<DateTime, string>>();   // heure et application
        DateTime jour = DateTime.Today;

        public NotificationsDuJour(Ile ile) { this.ile = ile; }

        public override string Cle { get { return "notifications"; } }
        public override string Nom { get { return Langue.T("Notifications du jour", "Today’s notifications"); } }
        public override Format[] Formats { get { return new[] { Format.Moyen, Format.Petit }; } }
        public override bool ADroite { get { return true; } }
        public override TimeSpan Rythme { get { return TimeSpan.FromMinutes(10); } }
        public override bool SuitLHeure { get { return true; } }
        public override Action Ouvrir { get { return delegate { Win32.Touches(global::Design.Barre.Raccourci.Touches("Win+N")); }; } }

        // Sans île, dans la planche des widgets : aucune notification.
        public override void Demarrer() { if (ile != null) ile.NotificationVue += Recue; }
        public override void Arreter() { if (ile != null) ile.NotificationVue -= Recue; }

        internal void Recue(NotificationRecue n)
        {
            lock (parApplication)
            {
                if (jour != n.Quand.Date) { jour = n.Quand.Date; parApplication.Clear(); fil.Clear(); }
                fil.Add(new KeyValuePair<DateTime, string>(n.Quand, n.Application));
                int c; parApplication.TryGetValue(n.Application, out c); parApplication[n.Application] = c + 1;
                if (!string.IsNullOrEmpty(n.Identifiant)) identifiants[n.Application] = n.Identifiant;
            }
            Change();
        }

        public override void Relire(DateTime t) { lock (parApplication) if (t.Date != jour) { jour = t.Date; parApplication.Clear(); fil.Clear(); } }

        // Journée en frise : un trait par notification, dans la couleur de l'application, plus haut quand
        // elles se suivent de près. En moyen, les applications les plus bavardes en dessous.
        public override void Peindre(Scene s)
        {
            List<KeyValuePair<string, int>> tri; List<KeyValuePair<DateTime, string>> f;
            lock (parApplication) { tri = new List<KeyValuePair<string, int>>(parApplication); f = new List<KeyValuePair<DateTime, string>>(fil); }
            tri.Sort((a, b) => b.Value.CompareTo(a.Value));
            int total = 0;
            foreach (var p in tri) total += p.Value;
            var rouge = Theme.Rouge;
            s.Halo(0, 0, .8f, .8f, rouge.Opacite(.14f));
            s.Texte("NOTIFICATIONS", s.G, s.H - 2, s.L, Theme.WidgetLegendeGras, rouge);
            float gauche = s.Petit ? s.G : s.G + 84;
            s.Ecrire(total.ToString(), new RectF(s.G - 2, s.H + 10, s.G + 80, s.H + 58), Theme.WidgetChiffre, Theme.Texte);
            s.Texte(Langue.T("aujourd’hui", "today"), s.G, s.H + 56, 80, Theme.WidgetLegende, Theme.Texte2);
            var axe = s.Petit ? new RectF(s.G, s.B - 34, s.D, s.B) : new RectF(gauche, s.H + 14, s.D, s.H + 52);
            Fil(s, axe, f);
            if (tri.Count == 0)
            {
                if (s.Petit) s.Texte(Langue.T("Calme", "Quiet"), s.D - 60, s.H + 30, 60, Theme.WidgetGras, Theme.Texte2, DirectWrite.ALIGNE_FIN);
                else s.Consigne(new RectF(gauche, axe.B + 8, s.D, s.B), rouge, Langue.T("Calme depuis minuit", "Quiet since midnight"), Langue.T("Aucune notification aujourd’hui", "No notifications today"), null, null);
                return;
            }
            if (s.Petit) return;
            float h = 22, y0 = axe.B + 10;
            int n = Math.Min(3, (int)((s.B - y0 + 4) / h));
            for (int i = 0; i < tri.Count && i < n; i++)
            {
                float y = y0 + i * h;
                string compte = tri[i].Value.ToString();
                float lc = Math.Max(22, Scene.Largeur(compte, Theme.WidgetLegendeGras) + 12);
                var c = Scene.CouleurDe(tri[i].Key);
                s.P.Disque(gauche + 4, y + 9, 3.5f, c);
                var pastille = new RectF(s.D - lc, y + 1, s.D, y + 17);
                s.Capsule(pastille, rouge);
                s.Ecrire(compte, pastille, Theme.WidgetLegendeGras, Theme.Texte, DirectWrite.ALIGNE_CENTRE);
                s.Ecrire(tri[i].Key, new RectF(gauche + 13, y, s.D - lc - 8, y + 18), Theme.WidgetLegende, Theme.Texte);
                string id; identifiants.TryGetValue(tri[i].Key, out id);
                if (id != null) s.Zone("n:" + id, new RectF(gauche - 4, y, s.D, y + h), delegate { Fenetres.MontrerOuLancer(id); });
            }
        }

        // Hauteur d'un trait : 40 % de la zone, plus 20 % par autre notification dans le même quart d'heure.
        public static float Hauteur(List<KeyValuePair<DateTime, string>> fil, int i)
        {
            int voisines = 0;
            for (int k = 0; k < fil.Count; k++) if (k != i && Math.Abs((fil[k].Key - fil[i].Key).TotalMinutes) <= 7.5) voisines++;
            return Math.Min(1f, .4f + .2f * voisines);
        }

        // La frise : ligne pleine jusqu'à maintenant, pointillée ensuite, repères à 6, 12 et 18 h.
        static void Fil(Scene s, RectF z, List<KeyValuePair<DateTime, string>> f)
        {
            var maintenant = DateTime.Now;
            float bas = z.B - 14, haut = z.H, l = z.D - z.G;
            Func<DateTime, float> X = t => z.G + l * (float)(t.TimeOfDay.TotalHours / 24);
            float xn = X(maintenant);
            s.P.Remplir(new RectF(z.G, bas, xn, bas + 1), Theme.Texte.Opacite(.30f));
            for (float x = xn + 3; x < z.D; x += 5) s.P.Remplir(new RectF(x, bas, Math.Min(z.D, x + 2), bas + 1), Theme.Texte.Opacite(.14f));
            for (int h = 6; h < 24; h += 6)
            {
                float x = z.G + l * h / 24f;
                s.P.Remplir(new RectF(x, bas + 2, x + 1, bas + 5), Theme.Texte.Opacite(.25f));
                s.Ecrire(Langue.Heure(h), new RectF(x - 20, bas + 3, x + 20, z.B + 2), Theme.WidgetLegende, Theme.Texte3, DirectWrite.ALIGNE_CENTRE);
            }
            for (int i = 0; i < f.Count; i++)
            {
                float x = X(f[i].Key), ht = (bas - haut) * Hauteur(f, i);
                s.P.RemplirArrondi(new RectF(x - 1, bas - ht, x + 1, bas), 1, Scene.CouleurDe(f[i].Value));
            }
            s.P.Halo(xn, bas, 6, 6, Theme.Texte.Opacite(.4f));
            s.P.Disque(xn, bas, 2.5f, Theme.Texte);
        }
    }
}
