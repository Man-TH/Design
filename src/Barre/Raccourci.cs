using System;
using System.Collections.Generic;

namespace Design.Barre
{
    // Un raccourci s'écrit comme il s'affiche (« Ctrl+Maj+N ») ; les touches à envoyer en sont tirées.
    public static class Raccourci
    {
        static readonly Dictionary<string, ushort> noms = new Dictionary<string, ushort>(StringComparer.OrdinalIgnoreCase)
        {
            { "Ctrl", 0x11 }, { "Maj", 0x10 }, { "Alt", 0x12 }, { "Win", 0x5B }, { "Entrée", 0x0D }, { "Échap", 0x1B },
            { "Tab", 0x09 }, { "Suppr", 0x2E }, { "Gauche", 0x25 }, { "Haut", 0x26 }, { "Droite", 0x27 }, { "Bas", 0x28 },
            { "Espace", 0x20 }, { "Space", 0x20 }, { "Shift", 0x10 },   // noms anglais, pour le fichier de réglages
        };

        // Null si une touche est inconnue. Un essai vérifie que tous les raccourcis des menus se lisent.
        public static ushort[] Touches(string texte)
        {
            if (string.IsNullOrEmpty(texte)) return null;
            var parties = texte.Split('+');
            var vk = new ushort[parties.Length];
            for (int i = 0; i < parties.Length; i++)
            {
                string p = parties[i].Trim();
                ushort v; int f;
                if (noms.TryGetValue(p, out v)) vk[i] = v;
                else if (p.Length >= 2 && p[0] == 'F' && int.TryParse(p.Substring(1), out f) && f >= 1 && f <= 24) vk[i] = (ushort)(0x70 + f - 1);
                else if (p.Length == 1 && char.IsLetterOrDigit(p[0])) vk[i] = char.ToUpperInvariant(p[0]);
                else return null;
            }
            return vk;
        }
    }
}
