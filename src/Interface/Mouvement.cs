using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Design.Natif;

namespace Design.Interface
{
    // Temps des animations. Environment.TickCount n'avance que toutes les 16 ms environ : à 144 images par
    // seconde, plus d'une image sur deux serait identique à la précédente.
    public static class Chrono
    {
        static readonly Stopwatch depuis = Stopwatch.StartNew();
        public static double Ms { get { return depuis.Elapsed.TotalMilliseconds; } }
    }

    // Élément animé par la cadence commune. Rend faux une fois au repos.
    public interface IAnimee { bool Avancer(float ms); }

    // Écart entre ce qui est montré et la place voulue, ramené à zéro par un ressort sans dépassement. On
    // change de cible en ajoutant la différence : la vitesse est gardée, donc rien ne saute.
    public struct Rattrapage
    {
        const float ARRIVEE = .3f, VITESSE_ARRIVEE = 20f;   // px, px/s
        public float Ecart, Vitesse;

        public bool AuRepos { get { return Ecart == 0 && Vitesse == 0; } }
        public void Decaler(float d) { Ecart += d; }
        public void Arreter() { Ecart = Vitesse = 0; }

        // omega : raideur en 1/s ; la moitié du chemin prend 1,68 / omega.
        public bool Avancer(float ms, float omega)
        {
            if (AuRepos) return false;
            float t = Math.Max(0, ms) / 1000f, a = Vitesse + omega * Ecart, f = (float)Math.Exp(-omega * t);
            Ecart = (Ecart + a * t) * f;
            Vitesse = (Vitesse - omega * a * t) * f;
            if (Math.Abs(Ecart) < ARRIVEE && Math.Abs(Vitesse) < VITESSE_ARRIVEE) { Arreter(); return false; }
            return true;
        }
    }

    // Une seule cadence pour tous les petits mouvements de l'interface : volets, menus, étiquettes, barre. Le
    // dock et l'île ont la leur. Le fil dort dès que plus rien ne bouge.
    public static class Mouvement
    {
        const float PAS_MAX = 32f;   // un premier dessin long ne doit pas avaler le début du mouvement
        static readonly IntPtr HWND_MESSAGE = new IntPtr(-3);
        static readonly List<IAnimee> actifs = new List<IAnimee>();
        static Cadence cadence;
        static Win32.WndProc procedure;
        static int message;
        static double dernier;
        static bool? permis;

        // Suit « Effets d'animation » de Windows, relu quand un réglage change.
        public static bool Permis { get { if (!permis.HasValue) permis = Cadence.AnimationsPermises(); return permis.Value; } }
        public static void RelirePreference() { if (!force) permis = null; }

        static bool force;
        internal static void Forcer(bool? animations) { force = animations.HasValue; permis = animations; }

        // Départ vif puis longue arrivée : la courbe de Bézier (0, 0, 0, 1), qui a une forme exacte.
        public static float Entree(float t)
        {
            if (t <= 0) return 0;
            if (t >= 1) return 1;
            return 3f * (float)Math.Pow(t, 2.0 / 3) - 2f * t;
        }

        public static void Suivre(IAnimee a)
        {
            if (!Permis || !Pret()) { a.Avancer(60000); return; }
            if (actifs.Contains(a)) return;
            if (actifs.Count == 0) dernier = Chrono.Ms;
            actifs.Add(a);
            cadence.Demarrer();
        }

        public static void Oublier(IAnimee a) { actifs.Remove(a); }

        static bool Pret()
        {
            if (cadence != null) return true;
            const string CLASSE = "Design.Mouvement";
            message = Win32.RegisterWindowMessage("Design.Mouvement.Image");
            procedure = delegate(IntPtr h, int m, IntPtr w, IntPtr l)
            {
                if (m != message) return Win32.DefWindowProc(h, m, w, l);
                cadence.Recu();
                Image();
                return IntPtr.Zero;
            };
            var wc = new Win32.WNDCLASSEX();
            wc.cbSize = Marshal.SizeOf(typeof(Win32.WNDCLASSEX));
            wc.lpfnWndProc = procedure; wc.hInstance = Win32.GetModuleHandle(null); wc.lpszClassName = CLASSE;
            if (Win32.RegisterClassEx(ref wc) == 0) return false;
            IntPtr hote = Win32.CreateWindowEx(0, CLASSE, "", 0, 0, 0, 0, 0, HWND_MESSAGE, IntPtr.Zero, Win32.GetModuleHandle(null), IntPtr.Zero);
            if (hote == IntPtr.Zero) return false;
            cadence = new Cadence(hote, message);
            return true;
        }

        static void Image()
        {
            double maintenant = Chrono.Ms;
            float ms = (float)Math.Min(PAS_MAX, maintenant - dernier);
            dernier = maintenant;
            foreach (var a in actifs.ToArray())
            {
                bool encore = false;
                try { encore = a.Avancer(ms); }
                catch (Exception e) { Journal.Erreur("Mouvement de " + a.GetType().Name + " : " + e); }
                if (!encore) actifs.Remove(a);
            }
            if (actifs.Count == 0) cadence.Arreter();
        }
    }
}
