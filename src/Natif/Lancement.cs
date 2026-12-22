using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace Design.Natif
{
    // Ouvre applications, documents, adresses et pages des Paramètres. ShellExecute peut prendre plus d'une
    // demi-seconde et figerait la barre, le dock et l'île : il tourne sur un fil STA à part, dans l'ordre des
    // demandes. Le droit de passer au premier plan appartient au processus, donc l'application lancée le
    // reçoit quand même.
    public static class Lancement
    {
        static readonly BlockingCollection<KeyValuePair<ProcessStartInfo, string>> file = new BlockingCollection<KeyValuePair<ProcessStartInfo, string>>();
        static readonly object verrou = new object();
        static Thread fil;

        public static void Ouvrir(ProcessStartInfo demande, string quoi)
        {
            lock (verrou)
            {
                if (fil == null)
                {
                    fil = new Thread(Boucle) { IsBackground = true, Name = "Lancements" };
                    fil.SetApartmentState(ApartmentState.STA);
                    fil.Start();
                }
            }
            demande.FileName = Complet(demande.FileName);
            file.Add(new KeyValuePair<ProcessStartInfo, string>(demande, quoi));
        }

        // Un nom seul (« notepad.exe ») serait cherché d'abord dans le dossier courant, où un téléchargement peut
        // avoir laissé un programme du même nom : ceux de Windows sont donnés par leur chemin complet.
        public static string Complet(string nom)
        {
            if (nom.IndexOfAny(new[] { '\\', '/', ':' }) >= 0 || !nom.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return nom;
            foreach (var d in new[] { Environment.SystemDirectory, Environment.GetFolderPath(Environment.SpecialFolder.Windows) })
            {
                string chemin = System.IO.Path.Combine(d, nom);
                if (System.IO.File.Exists(chemin)) return chemin;
            }
            return nom;
        }

        static void Boucle()
        {
            foreach (var d in file.GetConsumingEnumerable())
            {
                PremierPlan.Transmettre();
                try { using (Process.Start(d.Key)) { } }
                catch (Exception e) { Journal.Echouer(d.Value + Langue.T(" impossible", " failed"), e.Message); }
            }
        }
    }
}
