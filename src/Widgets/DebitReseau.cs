using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Design.Interface;
using Design.Natif;

namespace Design.Widgets
{
    // Débits du réseau sur deux minutes, carte active, adresse locale et vitesse du lien. En bits par
    // seconde, comme les offres d'accès. Relu toutes les 2 s ; la carte active est recherchée une fois par
    // minute.
    public sealed class DebitReseau : Widget
    {
        const int POINTS = 60;
        NetworkInterface carte;
        DateTime cherchee = DateTime.MinValue, avant;
        long recus0 = -1, envoyes0;
        readonly Queue<double> recus = new Queue<double>(), envoyes = new Queue<double>();
        string adresse = "";
        long lien;                                  // vitesse du lien, en bits par seconde

        public override string Cle { get { return "reseau"; } }
        public override string Nom { get { return Langue.T("Réseau", "Network"); } }
        public override bool ADroite { get { return true; } }
        public override TimeSpan Rythme { get { return TimeSpan.FromSeconds(2); } }
        public override Action Ouvrir { get { return delegate { Natif.Applications.Lancer("ms-settings:network-status"); }; } }

        public override void Arreter() { recus.Clear(); envoyes.Clear(); recus0 = -1; carte = null; }

        public override void Relire(DateTime t)
        {
            if (carte == null || (t - cherchee).TotalMinutes >= 1)
            {
                cherchee = t;
                var c = NetworkInterface.GetAllNetworkInterfaces()
                    .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback && n.NetworkInterfaceType != NetworkInterfaceType.Tunnel
                        && n.GetIPProperties().GatewayAddresses.Count > 0)
                    .OrderByDescending(n => n.Speed).FirstOrDefault();
                if (c == null || carte == null || c.Id != carte.Id) { carte = c; recus0 = -1; recus.Clear(); envoyes.Clear(); }
                adresse = "";
                if (carte != null)
                    foreach (var a in carte.GetIPProperties().UnicastAddresses)
                        if (a.Address.AddressFamily == AddressFamily.InterNetwork) { adresse = a.Address.ToString(); break; }
            }
            if (carte == null) return;
            try { lien = carte.Speed; } catch (NetworkInformationException) { lien = 0; }
            var s = carte.GetIPStatistics();
            long r = s.BytesReceived, e = s.BytesSent;
            if (recus0 >= 0)
            {
                double dt = Math.Max(.5, (t - avant).TotalSeconds);
                Ajouter(recus, Math.Max(0, (r - recus0) / dt)); Ajouter(envoyes, Math.Max(0, (e - envoyes0) / dt));
            }
            recus0 = r; envoyes0 = e; avant = t;
        }

        static void Ajouter(Queue<double> q, double v) { q.Enqueue(v); while (q.Count > POINTS) q.Dequeue(); }

        // Octets par seconde écrits en bits : « 8,3 Mb/s », « 340 kb/s ».
        public static string Debit(double octets) { return Bits(octets * 8); }

        // Multiples décimaux, une décimale sous 10. L'unité change dès que l'arrondi atteindrait 1000.
        public static string Bits(double b)
        {
            b = Math.Max(0, b);
            if (b >= 999.5e6) return (b / 1e9).ToString("0.0", Langue.Culture) + "\u202FGb/s";
            if (b >= 999.5e3) return (b / 1e6).ToString(b < 9.95e6 ? "0.0" : "0", Langue.Culture) + "\u202FMb/s";
            if (b >= 999.5) return Math.Round(b / 1e3).ToString(Langue.Culture) + "\u202Fkb/s";
            return Math.Round(b).ToString(Langue.Culture) + "\u202Fb/s";
        }

        // Adresse locale et vitesse du lien, si elles sont connues.
        public static string Tete(string adresse, long lien)
        {
            string l = lien > 0 ? Langue.T("lien ", "link ") + Bits(lien) : "";
            return adresse.Length > 0 && l.Length > 0 ? adresse + " · " + l : adresse + l;
        }

        // Ramène les valeurs entre 0 et 1. L'échelle ne descend pas sous 100 Ko/s, pour qu'un trafic minime
        // ne remplisse pas le graphique.
        public static float[] Echelle(IEnumerable<double> v)
        {
            var a = v.ToArray();
            double max = Math.Max(1e5, a.Length == 0 ? 0 : a.Max());
            return Array.ConvertAll(a, x => (float)(x / max));
        }

        // Débits du moment, puis deux minutes en miroir autour d'un axe, chaque sens à son échelle.
        public override void Peindre(Scene s)
        {
            s.Halo(1, 0, .8f, .8f, Theme.Cyan.Opacite(.10f));
            if (carte == null)
            {
                s.Texte(Langue.T("Réseau", "Network"), s.G, s.H - 2, s.L, Theme.WidgetTitre, Theme.Texte);
                s.Texte(Langue.T("Hors ligne", "Offline"), s.G, s.H + 18, s.L, Theme.WidgetLegende, Theme.Texte2);
                return;
            }
            string type = carte.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "WI-FI" : "ETHERNET";
            s.Texte(type, s.G, s.H - 2, 90, Theme.WidgetLegendeGras, Theme.Texte2);
            s.Texte(Tete(adresse, lien), s.G + 90, s.H - 2, s.L - 90, Theme.WidgetLegende, Theme.Texte3, DirectWrite.ALIGNE_FIN);
            var bas = Theme.Cyan;
            float fl = Scene.Largeur("↓ ", Theme.WidgetMoyen), mi = s.G + s.L / 2;
            s.Ecrire("↓", new RectF(s.G - 1, s.H + 12, s.G + fl, s.H + 40), Theme.WidgetMoyen, bas);
            s.Valeur(recus.Count == 0 ? null : Debit(recus.Last()), new RectF(s.G - 1 + fl, s.H + 12, mi, s.H + 40), Theme.WidgetMoyen, bas, DirectWrite.ALIGNE_DEBUT);
            s.Ecrire("↑", new RectF(mi, s.H + 12, mi + fl, s.H + 40), Theme.WidgetMoyen, Theme.Orange);
            s.Valeur(envoyes.Count == 0 ? null : Debit(envoyes.Last()), new RectF(mi + fl, s.H + 12, s.D, s.H + 40), Theme.WidgetMoyen, Theme.Orange, DirectWrite.ALIGNE_DEBUT);
            var z = new RectF(s.G, s.H + 50, s.D, s.B);
            float axe = z.H + (z.B - z.H) * .58f;
            float[] r = Echelle(recus), e = Echelle(envoyes);
            if (r.Length >= 2)
            {
                float[] xs, ys;
                Scene.Lisser(new RectF(z.G, z.H, z.D, axe), r, out xs, out ys);
                s.P.Aire(xs, ys, axe, z.H, bas.Opacite(.45f), axe, bas.Opacite(.05f));
                s.P.Trace(xs, ys, 1.6f, bas);
            }
            if (e.Length >= 2)
            {
                float[] xs, ys;
                Scene.Lisser(new RectF(z.G, axe, z.D, z.B), e, out xs, out ys);
                for (int i = 0; i < ys.Length; i++) ys[i] = axe + (z.B - ys[i]);   // l'envoi descend sous l'axe
                s.P.Aire(xs, ys, axe, axe, Theme.Orange.Opacite(.05f), z.B, Theme.Orange.Opacite(.45f));
                s.P.Trace(xs, ys, 1.6f, Theme.Orange);
            }
            s.P.Segment(z.G, axe, z.D, axe, 1, Theme.Texte.Opacite(.25f));
        }
    }
}
