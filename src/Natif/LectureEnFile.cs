using System;
using System.Collections.Generic;
using System.Threading;

namespace Design.Natif
{
    // Lit des éléments l'un après l'autre hors du fil de l'interface : icônes, captures, téléchargements. L'ordre
    // des demandes est gardé, donc la dernière réponse est toujours la plus récente. « signaler » est appelé d'un
    // autre fil : il poste un message, et l'interface vide la file avec Prendre.
    public sealed class LectureEnFile<T>
    {
        readonly Queue<Func<T>> demandes = new Queue<Func<T>>();
        readonly Queue<T> reponses = new Queue<T>();
        readonly Action signaler;
        bool enCours;

        public LectureEnFile(Action signaler) { this.signaler = signaler; }

        // Appelable depuis n'importe quel fil.
        public void Ajouter(Func<T> lire)
        {
            lock (demandes)
            {
                demandes.Enqueue(lire);
                if (enCours) return;
                enCours = true;
            }
            ThreadPool.QueueUserWorkItem(delegate { Travailler(); });
        }

        void Travailler()
        {
            for (;;)
            {
                Func<T> lire;
                lock (demandes)
                {
                    if (demandes.Count == 0) { enCours = false; return; }
                    lire = demandes.Dequeue();
                }
                T r;
                try { r = lire(); }
                catch (Exception e) { Journal.Erreur("Lecture en file : " + e.Message); continue; }
                lock (reponses) reponses.Enqueue(r);
                signaler();
            }
        }

        public bool Prendre(out T r)
        {
            lock (reponses)
            {
                r = default(T);
                if (reponses.Count == 0) return false;
                r = reponses.Dequeue();
                return true;
            }
        }
    }
}
