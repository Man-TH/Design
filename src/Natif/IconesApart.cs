using System;
using System.Collections.Generic;
using Design.Interface;

namespace Design.Natif
{
    // Icônes d'applications gardées par identifiant et lues hors du fil de l'interface. Windows peut mettre des
    // secondes à en rendre une : celui qui la demande la reçoit quand elle est prête.
    public sealed class IconesApart
    {
        readonly Dictionary<string, ImagePixels> connues = new Dictionary<string, ImagePixels>();
        readonly Dictionary<string, List<Action<ImagePixels>>> attentes = new Dictionary<string, List<Action<ImagePixels>>>();
        readonly LectureEnFile<KeyValuePair<string, ImagePixels>> file;
        readonly Func<string, ImagePixels> lire;

        // « signaler » est appelé d'un autre fil ; l'interface appelle alors Recevoir.
        public IconesApart(Action signaler, Func<string, ImagePixels> lire)
        {
            this.lire = lire;
            file = new LectureEnFile<KeyValuePair<string, ImagePixels>>(signaler);
        }

        // Donne l'icône à « recevoir », tout de suite si elle est connue. Une icône que Windows n'a pas su rendre
        // n'est pas donnée ; la demande suivante la relit.
        public void Demander(string id, Action<ImagePixels> recevoir)
        {
            if (string.IsNullOrEmpty(id)) return;
            ImagePixels i;
            if (connues.TryGetValue(id, out i)) { recevoir(i); return; }
            List<Action<ImagePixels>> l;
            if (attentes.TryGetValue(id, out l)) { l.Add(recevoir); return; }
            attentes[id] = new List<Action<ImagePixels>> { recevoir };
            file.Ajouter(() =>
            {
                ImagePixels lue = null;
                try { lue = lire(id); }
                catch (Exception e) { Journal.Erreur("Icône de " + id + " : " + e.Message); }
                return new KeyValuePair<string, ImagePixels>(id, lue);
            });
        }

        // Vrai si une icône a été donnée : il faut redessiner.
        public bool Recevoir()
        {
            KeyValuePair<string, ImagePixels> lue;
            bool donnee = false;
            while (file.Prendre(out lue))
            {
                var l = attentes[lue.Key];
                attentes.Remove(lue.Key);
                if (lue.Value == null) continue;
                connues[lue.Key] = lue.Value;
                foreach (var recevoir in l) recevoir(lue.Value);
                donnee = true;
            }
            return donnee;
        }
    }
}
