using System;

namespace Design.Natif
{
    public static class Chemins
    {
        // Égalité de chemins sous Windows, sans tenir compte de la casse ni de la barre finale.
        public static bool MemeChemin(string a, string b)
        {
            if (a == null || b == null) return false;
            char[] barres = { '\\', '/' };
            string x = a.Length > 3 ? a.TrimEnd(barres) : a, y = b.Length > 3 ? b.TrimEnd(barres) : b;
            return string.Equals(x.Replace('/', '\\'), y.Replace('/', '\\'), StringComparison.OrdinalIgnoreCase);
        }
    }
}
