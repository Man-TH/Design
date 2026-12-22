using System;
using System.Collections.Generic;
using Design.Interface;

namespace Design
{
    // Retour aux réglages d'origine, et retour en arrière : la commande qui remet l'origine garde d'abord les choix de
    // l'utilisateur, puis les lui rend si on la rappelle.
    public sealed class RetourOrigine
    {
        public sealed class Choix
        {
            public Func<string> Lire; public Action<string> Poser; public string Origine;

            public static Choix Case(Func<bool> lire, Action<bool> poser, bool origine)
            {
                return new Choix { Lire = () => lire() ? "1" : "0", Poser = v => poser(v == "1"), Origine = origine ? "1" : "0" };
            }
        }

        const char ENTRE = '\u241F';
        readonly string cle;
        readonly List<Choix> choix;

        public Action Pose;   // après la pose de tous les choix

        // « nom » distingue ce que garde chaque commande.
        public RetourOrigine(string nom, params Choix[] choix) { cle = "origine." + nom; this.choix = new List<Choix>(choix); }

        public bool ALOrigine { get { return choix.TrueForAll(c => c.Lire() == c.Origine); } }

        string[] Gardes()
        {
            var v = Reglages.Texte(cle, "").Split(ENTRE);
            return v.Length == choix.Count && Reglages.Texte(cle, "").Length > 0 ? v : null;
        }

        // Vrai si la commande rendrait à l'utilisateur ses choix.
        public bool Reprise { get { return ALOrigine && Gardes() != null; } }
        public bool Possible { get { return !ALOrigine || Reprise; } }

        // À l'origine, ou retour aux choix gardés. Faux s'il n'y a rien à faire.
        public bool Basculer()
        {
            string[] cibles;
            if (!ALOrigine)
            {
                Reglages.Ecrire(cle, string.Join(ENTRE.ToString(), choix.ConvertAll(c => c.Lire())));
                cibles = choix.ConvertAll(c => c.Origine).ToArray();
            }
            else
            {
                cibles = Gardes();
                if (cibles == null) return false;
                Reglages.Ecrire(cle, "");
            }
            Journal.Info("Réglages : " + cle + " vers " + string.Join(" ; ", cibles));
            for (int i = 0; i < choix.Count; i++) if (choix[i].Lire() != cibles[i]) choix[i].Poser(cibles[i]);
            if (Pose != null) Pose();
            return true;
        }

        public ElementMenu Ligne(string versOrigine, string versMiens)
        {
            var e = ElementMenu.Ligne(Reprise ? versMiens : versOrigine, null, "\uE72C", delegate { Basculer(); });
            e.Inactif = !Possible;
            return e;
        }

        public ElementMenu Ligne()
        {
            return Ligne(Langue.T("Réglages d’origine", "Default settings"), Langue.T("Reprendre mes réglages", "Restore my settings"));
        }
    }
}
