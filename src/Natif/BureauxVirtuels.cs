using System;
using System.Collections.Generic;
using Microsoft.Win32;

namespace Design.Natif
{
    // Bureaux virtuels, lus dans le registre où l'Explorateur les range. Windows n'offre pas d'interface
    // publique pour en changer : on envoie Win+Ctrl+flèche.
    public static class BureauxVirtuels
    {
        const string CLE = @"Software\Microsoft\Windows\CurrentVersion\Explorer\VirtualDesktops";

        public sealed class Espace { public Guid Id; public string Nom; }

        public static List<Espace> Lire(out int courant)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(CLE))
                return Analyser(k == null ? null : k.GetValue("VirtualDesktopIDs") as byte[], (k == null ? null : k.GetValue("CurrentVirtualDesktop") as byte[]) ?? CourantDeSession(),
                    id => { if (k == null) return null; using (var n = k.OpenSubKey(@"Desktops\" + id.ToString("B"))) return n == null ? null : n.GetValue("Name") as string; },
                    out courant);
        }

        // Windows 10 range le bureau en cours par session (« SessionInfo\<numéro>\VirtualDesktops »), Windows
        // 11 à côté de la liste. On ne regarde ici que si la valeur manque.
        static byte[] CourantDeSession()
        {
            string cle = @"Software\Microsoft\Windows\CurrentVersion\Explorer\SessionInfo\" + System.Diagnostics.Process.GetCurrentProcess().SessionId + @"\VirtualDesktops";
            using (var k = Registry.CurrentUser.OpenSubKey(cle)) return k == null ? null : k.GetValue("CurrentVirtualDesktop") as byte[];
        }

        // Tant qu'il n'y a qu'un bureau, Windows n'écrit pas « VirtualDesktopIDs » : la liste se réduit alors
        // au bureau en cours.
        public static List<Espace> Analyser(byte[] ids, byte[] cour, Func<Guid, string> nomDe, out int courant)
        {
            courant = -1;
            var l = new List<Espace>();
            if (ids == null || ids.Length < 16) { courant = 0; l.Add(new Espace { Id = Guid.Empty, Nom = Langue.T("Bureau 1", "Desktop 1") }); return l; }
            for (int i = 0; i + 16 <= ids.Length; i += 16)
            {
                var b = new byte[16]; Array.Copy(ids, i, b, 0, 16);
                var id = new Guid(b);
                string nom = nomDe(id);
                l.Add(new Espace { Id = id, Nom = string.IsNullOrEmpty(nom) ? Langue.T("Bureau ", "Desktop ") + (l.Count + 1) : nom });
                if (cour != null && cour.Length == 16 && new Guid(cour) == id) courant = l.Count - 1;
            }
            return l;
        }

        // Va au bureau voulu, un pas après l'autre.
        public static void Aller(int depuis, int vers)
        {
            if (depuis < 0 || vers == depuis) return;
            var t = global::Design.Barre.Raccourci.Touches(vers > depuis ? "Win+Ctrl+Droite" : "Win+Ctrl+Gauche");
            for (int i = 0; i < Math.Abs(vers - depuis); i++) Win32.Touches(t);
        }
    }
}
