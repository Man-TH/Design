using System;
using System.Runtime.InteropServices;

namespace Design.Interface
{
    // Dessin étirable en largeur : peint une fois à une largeur de référence, puis étiré par copie de la
    // colonne du milieu. Le fond du dock change de largeur presque à chaque image ; le recalculer prenait 5
    // ms sur les 7 disponibles.
    sealed class Tranches : IDisposable
    {
        IntPtr memoire;
        int octets;
        Toile reference;
        string signature;

        // Colonnes propres à chaque extrémité : marge, rayon et bande de lumière, plus de quoi lisser.
        public static int Bord(float marge, float rayon, float hauteurForme)
        {
            return (int)Math.Ceiling(marge + Math.Max(rayon, hauteurForme / 2)) + 4;
        }

        // « signature » : tout ce dont dépend le dessin, hors la largeur.
        public void Composer(Pinceau cible, int bord, string signature, Action<Pinceau, int> peindre)
        {
            var toile = cible.Toile;
            int l = toile.Largeur, h = toile.Hauteur, lr = 2 * bord + 1;
            if (l <= lr) { peindre(cible, l); return; }
            string s = signature + "|" + bord + "|" + h;
            if (s != this.signature || reference == null)
            {
                int n = lr * h * 4;
                if (n > octets) { Liberer(); memoire = Marshal.AllocHGlobal(n); octets = n; }
                reference = new Toile(memoire, lr, h);
                reference.Effacer();
                peindre(new Pinceau(reference), lr);
                this.signature = s;
            }
            toile.Etirer(reference, bord);
        }

        void Liberer()
        {
            if (memoire != IntPtr.Zero) { Marshal.FreeHGlobal(memoire); memoire = IntPtr.Zero; octets = 0; }
            reference = null; signature = null;
        }

        public void Dispose() { Liberer(); }
    }
}
