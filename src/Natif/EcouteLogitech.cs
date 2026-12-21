using System;
using System.Collections.Generic;
using System.IO;

namespace Design.Natif
{
    // Écoute les récepteurs Logitech (collection fabricant, page 0xFF00) pour savoir quand un appareil
    // s'allume, se réveille ou annonce sa charge. Une lecture asynchrone reste en attente : ni fil ni
    // minuterie. On n'écrit rien, le récepteur envoie déjà ces avis.
    public sealed class EcouteLogitech : IDisposable
    {
        readonly Action avis;
        readonly List<FileStream> flux = new List<FileStream>();
        volatile bool fini;

        public readonly List<string> Chemins = new List<string>();

        public EcouteLogitech(Action avis)
        {
            this.avis = avis;
            foreach (var chemin in Hid.Chemins())
            {
                if (chemin.IndexOf("vid_046d", StringComparison.OrdinalIgnoreCase) < 0) continue;
                var h = Hid.Ouvrir(chemin);
                if (h == null) continue;
                ushort vid, pid, page, usage; int sortie;
                if (!Hid.Decrire(h, out vid, out pid, out page, out usage, out sortie) || vid != 0x046D || page != 0xFF00 || (sortie != 7 && sortie != 20)) { h.Dispose(); continue; }
                FileStream fs;
                try { fs = new FileStream(h, FileAccess.ReadWrite, sortie, true); }
                catch (Exception) { h.Dispose(); continue; }
                lock (flux) flux.Add(fs);
                Chemins.Add(chemin);
                Lire(fs, sortie);
            }
        }

        void Lire(FileStream fs, int taille)
        {
            if (fini) return;
            var b = new byte[taille];
            try
            {
                fs.BeginRead(b, 0, taille, delegate(IAsyncResult ar)
                {
                    int n;
                    try { n = fs.EndRead(ar); } catch (Exception) { return; }   // récepteur retiré, ou écoute fermée
                    if (fini || n <= 0) return;
                    if (Avis(b, n)) { try { avis(); } catch (Exception e) { Journal.Erreur("Appareils : avis Logitech : " + e.Message); } }
                    System.Threading.ThreadPool.QueueUserWorkItem(delegate { Lire(fs, taille); });
                }, null);
            }
            catch (Exception) { }
        }

        // Rapports qui méritent une relecture : connexion établie (HID++ 1.0, 0x41), ou événement spontané
        // d'un appareil HID++ 2.0. Dans ce second cas le numéro de logiciel est 0 ; sinon, c'est la réponse à
        // une question, la nôtre ou celle d'un autre logiciel.
        public static bool Avis(byte[] b, int n)
        {
            if (b == null || n < 7) return false;
            if (b[2] == 0x41 && (b[0] == 0x10 || b[0] == 0x11)) return (b[4] & 0x40) == 0;
            if (b[0] == 0x11 && n >= 20 && b[2] != 0xFF && b[2] != 0x8F && b[2] < 0x80 && (b[3] & 0x0F) == 0) return true;
            return false;
        }

        public void Dispose()
        {
            fini = true;
            lock (flux) { foreach (var f in flux) { try { f.Dispose(); } catch (Exception) { } } flux.Clear(); }
        }
    }
}
