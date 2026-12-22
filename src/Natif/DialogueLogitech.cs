using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace Design.Natif
{
    // Questions HID++ posées à un récepteur, ou à un appareil par son câble. Les réponses arrivent en rapports
    // longs, mais un récepteur refuse en rapports courts : on lit les deux, sinon chaque place vide ferait
    // attendre jusqu'au bout.
    public sealed class DialogueLogitech : IDisposable
    {
        // Un clavier au repos n'écoute son récepteur que par moments : il répond couramment en 0,7 s, parfois en
        // plus d'une seconde.
        public const int ATTENTE_MS = 2500;
        const byte LONG = 0x11, ERREUR_20 = 0xFF, ERREUR_10 = 0x8F;

        sealed class Voie { public Stream Flux; public byte[] Tampon; public IAsyncResult Lecture; }
        readonly List<Voie> voies = new List<Voie>();   // la longue d'abord, où partent les questions

        public DialogueLogitech(Stream longs, Stream courts)
        {
            voies.Add(new Voie { Flux = longs, Tampon = new byte[20] });
            if (courts != null) voies.Add(new Voie { Flux = courts, Tampon = new byte[7] });
        }

        // Le numéro change à chaque question. Un appareil qui se réveille répond en retard : sa réponse, gardée au même
        // numéro, passait pour celle de la question suivante.
        static int tour;
        public static byte Numero(int tour) { return (byte)(8 + (tour & 7)); }

        // Réponse à cette question, ou null : refusée, ou restée sans réponse.
        public byte[] Demander(byte idx, byte fonction, int appel, byte[] parametres)
        {
            byte numero = Numero(Interlocked.Increment(ref tour));
            var o = new byte[20];
            o[0] = LONG; o[1] = idx; o[2] = fonction; o[3] = (byte)(appel << 4 | numero);
            if (parametres != null) Array.Copy(parametres, 0, o, 4, Math.Min(16, parametres.Length));
            voies[0].Flux.Write(o, 0, 20);
            var fin = DateTime.UtcNow.AddMilliseconds(ATTENTE_MS);
            while (true)
            {
                foreach (var v in voies) if (v.Lecture == null) v.Lecture = v.Flux.BeginRead(v.Tampon, 0, v.Tampon.Length, null, null);
                var reste = fin - DateTime.UtcNow;
                if (reste <= TimeSpan.Zero) return null;
                int i = WaitHandle.WaitAny(voies.ConvertAll(v => v.Lecture.AsyncWaitHandle).ToArray(), reste);
                if (i == WaitHandle.WaitTimeout) return null;   // la lecture en cours servira à la question suivante
                var voie = voies[i];
                var b = voie.Tampon;
                int n = voie.Flux.EndRead(voie.Lecture);
                voie.Lecture = null; voie.Tampon = new byte[b.Length];
                if (n <= 0) return null;
                if (n < 7 || b[1] != idx) continue;
                if ((b[2] == ERREUR_20 || b[2] == ERREUR_10) && b[3] == fonction && (b[4] & 0x0F) == numero) return null;
                if (n == 20 && b[2] == fonction && (b[3] & 0x0F) == numero) return b;
            }
        }

        public void Dispose()
        {
            foreach (var v in voies)
            {
                var f = v.Flux as FileStream;
                if (f != null && v.Lecture != null) { Hid.Annuler(f.SafeFileHandle); try { f.EndRead(v.Lecture); } catch (Exception) { } }
                v.Flux.Dispose();
            }
        }
    }
}
