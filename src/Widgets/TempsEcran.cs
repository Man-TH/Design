using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Design.Interface;
using Design.Natif;

namespace Design.Widgets
{
    // Temps passé aujourd'hui dans chaque application, sans compter les absences de plus de 5 minutes. Gardé
    // dans « temps_ecran.txt » et effacé chaque jour. Format : la date, puis « application<TAB>secondes » et
    // « @HH<TAB>secondes ».
    public sealed class TempsEcran : Widget
    {
        const int MAX = 5;
        static readonly TimeSpan ABSENCE = TimeSpan.FromMinutes(5);
        readonly string chemin;
        readonly Dictionary<string, double> secondes = new Dictionary<string, double>();
        readonly double[] heures = new double[24];
        string courante;
        DateTime depuis = DateTime.Now, jour = DateTime.Today;

        public TempsEcran(string dossier) { chemin = Path.Combine(dossier, "temps_ecran.txt"); }

        public override string Cle { get { return "tempsecran"; } }
        public override string Nom { get { return Langue.T("Temps d’écran", "Screen time"); } }
        public override Format[] Formats { get { return new[] { Format.Moyen, Format.Grand }; } }
        public override bool ADroite { get { return true; } }
        public override TimeSpan Rythme { get { return TimeSpan.FromMinutes(1); } }

        public override void Demarrer() { Charger(); depuis = DateTime.Now; }
        public override void Arreter() { Noter(DateTime.Now); Enregistrer(false); }

        public override void PremierPlan(string application)
        {
            var t = DateTime.Now;
            Noter(t);
            courante = string.IsNullOrEmpty(application) || application == ApplicationActive.Bureau ? null : application;
        }

        // Ajoute le temps écoulé à l'application courante, sans l'absence au-delà de 5 minutes.
        void Noter(DateTime t)
        {
            if (t.Date != jour) { secondes.Clear(); Array.Clear(heures, 0, 24); jour = t.Date; depuis = t.Date; }
            var fin = t;
            var derniere = DerniereEntree();
            if (t - derniere > ABSENCE) fin = derniere + ABSENCE < depuis ? depuis : derniere + ABSENCE;
            if (courante != null && fin > depuis)
            {
                double s; secondes.TryGetValue(courante, out s);
                secondes[courante] = s + (fin - depuis).TotalSeconds;
                Repartir(heures, depuis, fin);
            }
            depuis = t;
        }

        public override void Relire(DateTime t)
        {
            Noter(t);
            if (t - enregistre < ENTRE_ECRITURES && t.Date == enregistre.Date) return;
            enregistre = t; Enregistrer(true);
        }
        static readonly TimeSpan ENTRE_ECRITURES = TimeSpan.FromMinutes(5);   // perte bornée si le poste s'éteint d'un coup
        DateTime enregistre;

        // Répartit l'intervalle [a, b[ sur les heures qu'il couvre.
        public static void Repartir(double[] heures, DateTime a, DateTime b)
        {
            while (a < b)
            {
                var suivante = a.Date.AddHours(a.Hour + 1);
                var f = suivante < b ? suivante : b;
                heures[a.Hour] += (f - a).TotalSeconds;
                a = f;
            }
        }

        void Charger()
        {
            secondes.Clear(); Array.Clear(heures, 0, 24); jour = DateTime.Today;
            var l = Veille.Lignes(chemin);
            if (l == null || l.Length == 0 || l[0] != jour.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) return;
            for (int i = 1; i < l.Length; i++)
            {
                int tab = l[i].LastIndexOf('\t'); double s;
                if (tab <= 0 || !double.TryParse(l[i].Substring(tab + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out s)) continue;
                string cle = l[i].Substring(0, tab); int h;
                if (cle.Length == 3 && cle[0] == '@' && int.TryParse(cle.Substring(1), NumberStyles.None, CultureInfo.InvariantCulture, out h) && h < 24) heures[h] = s;
                else secondes[cle] = s;
            }
        }

        // « ApresCoup » : hors du fil de l'interface, qu'une écriture retient de 4 à 8 ms. Rien de neuf : rien n'est écrit.
        readonly object ecriture = new object();
        string ecrit = "";
        void Enregistrer(bool apresCoup)
        {
            var sb = new StringBuilder(jour.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append("\r\n");
            foreach (var p in secondes) sb.Append(p.Key).Append('\t').Append(Math.Round(p.Value).ToString(CultureInfo.InvariantCulture)).Append("\r\n");
            for (int h = 0; h < 24; h++) if (heures[h] >= 1) sb.Append('@').Append(h.ToString("00", CultureInfo.InvariantCulture)).Append('\t').Append(Math.Round(heures[h]).ToString(CultureInfo.InvariantCulture)).Append("\r\n");
            string texte = sb.ToString();
            if (apresCoup) System.Threading.Tasks.Task.Run(() => Deposer(texte)); else Deposer(texte);
        }

        void Deposer(string texte)
        {
            lock (ecriture)
            {
                if (texte == ecrit) return;
                try { Sauvegarde.Texte(chemin, texte, true); ecrit = texte; }
                catch (IOException e) { Journal.Erreur("Temps d'écran : " + e.Message); }
                catch (UnauthorizedAccessException e) { Journal.Erreur("Temps d'écran : " + e.Message); }
            }
        }

        static DateTime DerniereEntree()
        {
            var i = new ENTREE { Taille = (uint)Marshal.SizeOf(typeof(ENTREE)) };
            if (!GetLastInputInfo(ref i)) return DateTime.Now;
            return DateTime.Now.AddMilliseconds(-(uint)(Environment.TickCount - (int)i.Quand));
        }

        // Total du jour, une barre empilée aux couleurs des applications, puis les premières.
        public override void Peindre(Scene s)
        {
            var tri = new List<KeyValuePair<string, double>>(secondes);
            tri.Sort((a, b) => b.Value.CompareTo(a.Value));
            double total = 0;
            foreach (var p in tri) total += p.Value;
            s.Halo(0, 0, .8f, .8f, Theme.Indigo.Opacite(.18f));
            s.Texte(Langue.T("TEMPS D’ÉCRAN", "SCREEN TIME"), s.G, s.H - 2, s.L, Theme.WidgetLegendeGras, new Couleur(0x9F, 0x9D, 0xFF, 1f));
            s.Ecrire(Veille.Duree(TimeSpan.FromSeconds(total)), new RectF(s.G - 1, s.H + 12, s.D, s.H + 46), Theme.WidgetGrand, Theme.Texte);
            s.Texte(Langue.T("aujourd’hui", "today"), s.G, s.H + 12, s.L, Theme.WidgetLegende, Theme.Texte3, DirectWrite.ALIGNE_FIN);
            var barre = new RectF(s.G, s.H + 52, s.D, s.H + 62);
            if (s.Grand) { Journee(s, new RectF(s.G, s.H + 54, s.D, s.H + 138)); barre = new RectF(s.G, s.H + 150, s.D, s.H + 158); }
            s.Capsule(barre, Theme.WidgetPiste);
            if (total <= 0)
            {
                // Sans données : la barre en segments fantômes, puis la consigne.
                float[] parts = { .38f, .24f, .14f };
                float x = barre.G;
                for (int i = 0; i < parts.Length; i++) { float l = (barre.D - barre.G) * parts[i]; s.P.Decouper(barre, 5); s.P.Remplir(new RectF(x, barre.H, x + l - 1.5f, barre.B), Theme.Indigo.Opacite(.30f - .08f * i)); x += l; }
                s.P.Decouper(s.Cadre, s.Rayon);
                s.Consigne(new RectF(s.G, barre.B + 8, s.D, s.B), Theme.Indigo, Langue.T("Rien de compté aujourd’hui", "Nothing tracked today"), Langue.T("Le temps passé dans chaque application", "Time spent in each app"), null, null);
                return;
            }
            int n = Math.Min(tri.Count, s.Grand ? 8 : 4);
            double fait = 0;
            s.P.Decouper(barre, 5);
            for (int i = 0; i < n; i++)
            {
                float a = barre.G + (float)(fait / total) * (barre.D - barre.G), b = barre.G + (float)((fait + tri[i].Value) / total) * (barre.D - barre.G);
                s.P.Remplir(new RectF(a, barre.H, Math.Max(a + 1, b - (i < n - 1 ? 1.5f : 0)), barre.B), Theme.Palette[i % Theme.Palette.Length]);
                fait += tri[i].Value;
            }
            s.P.Decouper(s.Cadre, s.Rayon);
            float y = barre.B + 10, h = s.Grand ? 24 : 0;
            if (!s.Grand)
            {
                // Légende sur deux colonnes.
                float l = s.L / 2;
                for (int i = 0; i < n; i++)
                {
                    float x = s.G + (i % 2) * l, yl = y + (i / 2) * 20;
                    s.P.Disque(x + 4, yl + 8, 4, Theme.Palette[i % Theme.Palette.Length]);
                    string d = Veille.Duree(TimeSpan.FromSeconds(tri[i].Value));
                    float ld = Scene.Largeur(d, Theme.WidgetLegendeGras) + 2;
                    s.Ecrire(tri[i].Key, new RectF(x + 13, yl, x + l - ld - 12, yl + 16), Theme.WidgetLegende, Theme.Texte);
                    s.Ecrire(d, new RectF(x + l - ld - 10, yl, x + l - 10, yl + 16), Theme.WidgetLegendeGras, Theme.Texte2, DirectWrite.ALIGNE_FIN);
                }
                return;
            }
            double max = tri[0].Value;
            n = Math.Min(n, (int)((s.B - y + 4) / h));
            for (int i = 0; i < n; i++, y += h)
            {
                var c = Theme.Palette[i % Theme.Palette.Length];
                string d = Veille.Duree(TimeSpan.FromSeconds(tri[i].Value));
                s.Ecrire(tri[i].Key, new RectF(s.G, y, s.D - 70, y + 16), Theme.WidgetLegende, Theme.Texte);
                s.Ecrire(d, new RectF(s.D - 70, y, s.D, y + 16), Theme.WidgetLegendeGras, Theme.Texte2, DirectWrite.ALIGNE_FIN);
                s.Barre(new RectF(s.G, y + 17, s.D, y + 21), (float)(tri[i].Value / max), Theme.WidgetPiste, c, Scene.Nuance(c, .25f));
            }
        }

        static readonly Couleur Pervenche = new Couleur(0x9F, 0x9D, 0xFF, 1f);

        // Les 24 heures en barres, 60 minutes au plus, l'heure en cours éclairée.
        void Journee(Scene s, RectF z)
        {
            int maintenant = DateTime.Now.Hour;
            bool vide = true; foreach (var x in heures) if (x > 0) { vide = false; break; }
            float bas = z.B - 16, pas = (z.D - z.G) / 24f, lb = Math.Max(2, pas - 4);
            for (int k = 1; k <= 2; k++) s.P.Remplir(new RectF(z.G, (float)Math.Round(bas - (bas - z.H) * k / 2f), z.D, (float)Math.Round(bas - (bas - z.H) * k / 2f) + 1), Theme.Texte.Opacite(.06f));
            for (int h = 0; h < 24; h++)
            {
                float x = z.G + h * pas + (pas - lb) / 2, part = (float)Math.Min(1, heures[h] / 3600);
                float haut = bas - Math.Max(part > 0 ? 3 : 0, (bas - z.H) * part);
                if (part > 0) s.P.ArrondiDegrade(new RectF(x, haut, x + lb, bas), Math.Min(lb / 2, 3), 0, haut, 0, bas, new[] { h == maintenant ? Theme.Texte : Pervenche, Theme.Indigo }, new[] { 0f, 1f });
                else if (vide && h >= 8 && h <= maintenant && h <= 20)
                {
                    // Sans données : barres fantômes sur les heures passées.
                    float fh = (bas - z.H) * (.25f + .35f * (float)Math.Abs(Math.Sin(h * 1.7)));
                    s.P.RemplirArrondi(new RectF(x, bas - fh, x + lb, bas), Math.Min(lb / 2, 3), Theme.Indigo.Opacite(.18f));
                }
                else s.P.Disque(x + lb / 2, bas - 1.5f, 1.5f, h <= maintenant ? Theme.Texte.Opacite(.18f) : Theme.Texte.Opacite(.08f));
            }
            s.P.Remplir(new RectF(z.G, bas, z.D, bas + 1), Theme.Texte.Opacite(.14f));
            for (int h = 0; h < 24; h += 6) s.Ecrire(Langue.Heure(h), new RectF(z.G + h * pas, bas + 2, z.G + h * pas + 40, z.B), Theme.WidgetLegende, Theme.Texte3);
            s.Ecrire("60 min", new RectF(z.D - 60, z.H - 14, z.D, z.H), Theme.WidgetLegende, Theme.Texte3, DirectWrite.ALIGNE_FIN);
        }

        [StructLayout(LayoutKind.Sequential)] struct ENTREE { public uint Taille, Quand; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref ENTREE e);
    }
}
