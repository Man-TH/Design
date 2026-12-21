using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Win32;

namespace Design.Natif
{
    // Applications qui utilisent la caméra, lues là où Windows les note pour son propre témoin
    // (CapabilityAccessManager\ConsentStore\webcam). Une application filme tant qu'elle a un début d'usage
    // sans fin. Le registre prévient à chaque changement.
    public sealed class Capacites : IDisposable
    {
        const string CLE = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\webcam";
        readonly Action signaler;
        VeilleRegistre veille;

        public List<string> Camera { get; private set; }   // noms des applications qui filment

        public Capacites(Action signaler) { this.signaler = signaler; Camera = new List<string>(); }

        public void Demarrer() { veille = new VeilleRegistre(CLE, signaler); }

        // Relit la liste ; vrai si elle a changé.
        public bool Relire()
        {
            var l = new List<string>();
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(CLE))
                    if (k != null) Lire(k, l);
            }
            catch (Exception) { }
            l.Sort(StringComparer.OrdinalIgnoreCase);
            bool change = string.Join("|", l) != string.Join("|", Camera);
            Camera = l;
            return change;
        }

        static void Lire(RegistryKey k, List<string> l)
        {
            foreach (var nom in k.GetSubKeyNames())
                using (var s = k.OpenSubKey(nom))
                {
                    if (s == null) continue;
                    if (nom == "NonPackaged") { Lire(s, l); continue; }
                    if (EnUsage(s.GetValue("LastUsedTimeStart"), s.GetValue("LastUsedTimeStop"))) l.Add(NomLisible(nom));
                }
        }

        // Un début et pas encore de fin (zéro) : en cours.
        public static bool EnUsage(object debut, object fin)
        {
            long d = debut is long ? (long)debut : 0, f = fin is long ? (long)fin : 0;
            return d > 0 && f == 0;
        }

        // « C:#Program Files#Zoom#bin#Zoom.exe » → « Zoom » ; « Microsoft.WindowsCamera_8wekyb3d8bbwe » → « WindowsCamera ».
        public static string NomLisible(string cle)
        {
            if (cle.IndexOf('#') >= 0) return Path.GetFileNameWithoutExtension(cle.Replace('#', '\\'));
            string s = cle;
            int u = s.LastIndexOf('_'); if (u > 0) s = s.Substring(0, u);
            int p = s.LastIndexOf('.'); if (p >= 0 && p < s.Length - 1) s = s.Substring(p + 1);
            return s;
        }

        public void Dispose() { if (veille != null) { veille.Dispose(); veille = null; } }
    }
}
