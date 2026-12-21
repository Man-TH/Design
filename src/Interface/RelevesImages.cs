using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace Design.Interface
{
    // Mesure la fluidité d'une animation : pour chacune des 4096 dernières images, son début, sa durée, les
    // réductions d'icônes calculées et la durée de trois étapes. Écrit sur demande.
    public sealed class RelevesImages
    {
        const int TAILLE = 4096;
        readonly double[] debuts = new double[TAILLE], durees = new double[TAILLE], etapesA = new double[TAILLE], etapesB = new double[TAILLE], etapesC = new double[TAILLE];
        readonly int[] reductions = new int[TAILLE], curseurs = new int[TAILLE];
        int n;
        long debut;
        int reductionsAvant;

        static double Ms(long t) { return t * 1000.0 / Stopwatch.Frequency; }

        public void Debut() { debut = Stopwatch.GetTimestamp(); reductionsAvant = ImagePixels.ReductionsCalculees; etapeA = etapeB = etapeC = 0; }

        // Durée de l'étape « A », « B » ou « C », entre Marquer() et Etape().
        long marque; double etapeA, etapeB, etapeC;
        public void Marquer() { marque = Stopwatch.GetTimestamp(); }
        public void EtapeA() { etapeA += Ms(Stopwatch.GetTimestamp() - marque); }
        public void EtapeB() { etapeB += Ms(Stopwatch.GetTimestamp() - marque); }
        public void EtapeC() { etapeC += Ms(Stopwatch.GetTimestamp() - marque); }

        public void Fin(int curseur)
        {
            int i = n % TAILLE;
            debuts[i] = Ms(debut); durees[i] = Ms(Stopwatch.GetTimestamp() - debut);
            reductions[i] = ImagePixels.ReductionsCalculees - reductionsAvant; curseurs[i] = curseur; etapesA[i] = etapeA; etapesB[i] = etapeB; etapesC[i] = etapeC;
            n++;
        }

        // Une ligne par image : début et durée en ms, réductions, curseur, étapes A, B et C.
        public void Ecrire(string chemin)
        {
            var s = new StringBuilder();
            int premier = Math.Max(0, n - TAILLE);
            for (int k = premier; k < n; k++)
            {
                int i = k % TAILLE;
                s.Append(debuts[i].ToString("F3", System.Globalization.CultureInfo.InvariantCulture)).Append(' ')
                 .Append(durees[i].ToString("F3", System.Globalization.CultureInfo.InvariantCulture)).Append(' ')
                 .Append(reductions[i]).Append(' ').Append(curseurs[i]).Append(' ')
                 .Append(etapesA[i].ToString("F3", System.Globalization.CultureInfo.InvariantCulture)).Append(' ')
                 .Append(etapesB[i].ToString("F3", System.Globalization.CultureInfo.InvariantCulture)).Append(' ')
                 .Append(etapesC[i].ToString("F3", System.Globalization.CultureInfo.InvariantCulture)).Append('\n');
            }
            File.WriteAllText(chemin, s.ToString());
        }
    }
}
