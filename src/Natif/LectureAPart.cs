using System;
using System.Threading;

namespace Design.Natif
{
    // Lit hors du fil de l'interface un état qui peut bloquer (service Wi-Fi, corbeille). Une seule lecture à
    // la fois : les demandes arrivées pendant une lecture n'en déclenchent qu'une de plus. Un délai de calme
    // regroupe les rafales. Le résultat revient par un message posté à la fenêtre, qui le récupère avec
    // Prendre.
    public sealed class LectureAPart<T> : IDisposable
    {
        readonly IntPtr fenetre;
        readonly int message;
        readonly Func<T> lire;
        readonly int calmeMs;
        readonly object verrou = new object();
        Timer calme;
        bool enCours, redemandee, pret, fini;
        T resultat;

        public LectureAPart(IntPtr fenetre, int message, Func<T> lire, int calmeMs)
        {
            this.fenetre = fenetre; this.message = message; this.lire = lire; this.calmeMs = calmeMs;
            calme = new Timer(delegate { Lancer(); }, null, Timeout.Infinite, Timeout.Infinite);
        }

        // Appelable depuis n'importe quel fil.
        public void Demander()
        {
            lock (verrou)
            {
                if (fini) return;
                if (enCours) { redemandee = true; return; }
                if (calmeMs <= 0) { enCours = true; ThreadPool.QueueUserWorkItem(delegate { Lire(); }); return; }
                calme.Change(calmeMs, Timeout.Infinite);
            }
        }

        void Lancer()
        {
            lock (verrou)
            {
                if (fini) return;
                if (enCours) { redemandee = true; return; }
                enCours = true;
            }
            Lire();
        }

        void Lire()
        {
            T r = default(T); bool lu = false;
            try { r = lire(); lu = true; }
            catch (Exception e) { Journal.Erreur("Lecture à part : " + e.Message); }
            bool encore;
            lock (verrou)
            {
                if (lu) { resultat = r; pret = true; }
                enCours = false;
                encore = redemandee && !fini; redemandee = false;
                if (encore) enCours = true;
            }
            if (lu) Win32.PostMessage(fenetre, message, IntPtr.Zero, IntPtr.Zero);
            if (encore) Lire();
        }

        // À appeler sur le fil de l'interface, à réception du message. Rend le dernier résultat, une seule
        // fois.
        public bool Prendre(out T r)
        {
            lock (verrou)
            {
                r = resultat;
                if (!pret) return false;
                pret = false;
                return true;
            }
        }

        public void Dispose()
        {
            lock (verrou) { fini = true; }
            var c = calme; calme = null;
            if (c != null) c.Dispose();
        }
    }
}
