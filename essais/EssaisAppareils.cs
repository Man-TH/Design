using System;
using System.Collections.Generic;
using System.IO.Pipes;
using System.Threading;
using Design.Natif;

namespace Design.Essais
{
    // Questions à un récepteur sans fil, joué ici par deux tubes : l'un pour les rapports longs, l'autre pour
    // les courts.
    public static partial class Lanceur
    {
        static void AppareilsLents()
        {
            // Appareil au repos : il répond bien après la question.
            Egal(25, Interroger(delegate(byte[] q, Action<byte[]> longs, Action<byte[]> courts) { Thread.Sleep(1300); longs(Reponse(q, 25)); }), "appareil lent : sa réponse est attendue");
            // Place vide : le refus arrive en rapport court. La réponse qui suit ne doit plus être écoutée.
            Egal(-1, Interroger(delegate(byte[] q, Action<byte[]> longs, Action<byte[]> courts) { courts(new byte[] { 0x10, q[1], 0x8F, q[2], q[3], 9, 0 }); Thread.Sleep(300); longs(Reponse(q, 25)); }), "place vide : le refus du récepteur est entendu");
            // Refus et réponses qui concernent une autre question, ou un autre appareil.
            Egal(25, Interroger(delegate(byte[] q, Action<byte[]> longs, Action<byte[]> courts)
            {
                byte autre = (byte)(q[3] ^ 1);
                courts(new byte[] { 0x10, q[1], 0x8F, q[2], autre, 9, 0 });
                courts(new byte[] { 0x10, 2, 0x8F, q[2], q[3], 9, 0 });
                var retard = Reponse(q, 90); retard[3] = autre; longs(retard);
                var voisin = Reponse(q, 80); voisin[1] = 2; longs(voisin);
                Thread.Sleep(100); longs(Reponse(q, 25));
            }), "réponses mêlées : seule celle de la question compte");
            Verifier(Hid.Racine(@"\\?\hid#vid_046d&pid_c548&mi_02&col01#7&300a&0&0000#{4d1e55b2}") == Hid.Racine(@"\\?\hid#vid_046d&pid_c548&mi_02&col02#7&300a&0&0001#{4d1e55b2}"), "récepteur : ses deux collections sont reconnues");
            Verifier(Hid.Racine(@"\\?\hid#vid_046d&pid_c548&mi_02&col01#7&300a&0&0000#{4d1e55b2}") != Hid.Racine(@"\\?\hid#vid_046d&pid_c548&mi_02&col02#7&400b&0&0001#{4d1e55b2}"), "deux récepteurs identiques : jamais confondus");

            // Réveil annoncé pendant une relecture.
            var eveille = new Peripherique { Nom = "Souris", Pourcent = 80 };
            var muet = new Peripherique { Nom = "Clavier", Pourcent = 30, Releve = new DateTime(2026, 12, 21, 19, 2, 0) };
            Verifier(SuiviAppareils.Reprendre(new List<Peripherique> { eveille, muet }, false), "réveil pendant une relecture : un appareil était muet, on relit");
            Verifier(!SuiviAppareils.Reprendre(new List<Peripherique> { eveille, muet }, true), "réveil pendant une relecture : une seule reprise");
            Verifier(!SuiviAppareils.Reprendre(new List<Peripherique> { eveille }, false) && !SuiviAppareils.Reprendre(null, false), "réveil pendant une relecture : tous ont répondu, rien à reprendre");
        }

        static byte[] Reponse(byte[] question, byte valeur)
        {
            var r = new byte[20];
            Array.Copy(question, r, 4);
            r[4] = valeur;
            return r;
        }

        // Valeur rendue à une question par un récepteur qui se conduit ainsi ; -1 : refusée ou sans réponse.
        static int Interroger(Action<byte[], Action<byte[]>, Action<byte[]>> recepteur)
        {
            string nom = "essai_appareils_" + Guid.NewGuid().ToString("N");
            using (var longs = Tube(nom + "_l")) using (var courts = Tube(nom + "_c"))
            using (var a = Client(nom + "_l")) using (var b = Client(nom + "_c"))
            {
                longs.WaitForConnection(); courts.WaitForConnection();
                var fil = new Thread(delegate()
                {
                    var q = new byte[20];
                    try { if (longs.Read(q, 0, 20) == 20) recepteur(q, r => longs.Write(r, 0, r.Length), r => courts.Write(r, 0, r.Length)); }
                    catch (System.IO.IOException) { }   // la question a déjà sa réponse, le client est parti
                });
                fil.Start();
                byte[] lu;
                using (var d = new DialogueLogitech(a, b)) lu = d.Demander(1, 8, 1, null);
                fil.Join();
                return lu == null ? -1 : lu[4];
            }
        }

        static NamedPipeServerStream Tube(string nom) { return new NamedPipeServerStream(nom, PipeDirection.InOut, 1, PipeTransmissionMode.Message, PipeOptions.Asynchronous, 256, 256); }
        static NamedPipeClientStream Client(string nom)
        {
            var c = new NamedPipeClientStream(".", nom, PipeDirection.InOut, PipeOptions.Asynchronous);
            c.Connect(5000); c.ReadMode = PipeTransmissionMode.Message;
            return c;
        }
    }
}
