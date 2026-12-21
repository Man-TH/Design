using System;
using System.Globalization;
using Windows.Devices.Geolocation;

namespace Design.Natif
{
    // Lieu de l'utilisateur, pour le Soleil, la Lune et la météo : le réglage « lieu » (« latitude,longitude
    // ») ou, à défaut, la position de Windows, demandée au plus une fois par jour et gardée dans
    // « lieu.windows ».
    public static class Lieu
    {
        static readonly object verrou = new object();

        public static bool Lire(out double latitude, out double longitude)
        {
            lock (verrou)
            {
                if (Analyser(Reglages.Texte("lieu", ""), out latitude, out longitude)) return true;
                string garde = Reglages.Texte("lieu.windows", "");
                int at = garde.IndexOf('@');
                DateTime jour;
                if (at > 0 && DateTime.TryParseExact(garde.Substring(at + 1), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out jour)
                    && jour == DateTime.Today && Analyser(garde.Substring(0, at), out latitude, out longitude)) return true;
                try
                {
                    var r = Asynchrone.Attendre(new Geolocator { DesiredAccuracy = PositionAccuracy.Default }.GetGeopositionAsync(), 15000);
                    if (r != null)
                    {
                        var p = r.Coordinate.Point.Position;
                        latitude = p.Latitude; longitude = p.Longitude;
                        Reglages.Ecrire("lieu.windows", Texte(latitude, longitude) + "@" + DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                        return true;
                    }
                }
                catch (Exception e) { Journal.Erreur("Lieu : position de Windows indisponible : " + e.Message); }
                // Position refusée ou absente : on garde la dernière connue, même ancienne.
                return at > 0 && Analyser(garde.Substring(0, at), out latitude, out longitude);
            }
        }

        public static string Texte(double latitude, double longitude)
        {
            return latitude.ToString("0.####", CultureInfo.InvariantCulture) + "," + longitude.ToString("0.####", CultureInfo.InvariantCulture);
        }

        public static bool Analyser(string t, out double latitude, out double longitude)
        {
            latitude = longitude = 0;
            var p = (t ?? "").Split(',');
            return p.Length == 2
                && double.TryParse(p[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out latitude)
                && double.TryParse(p[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out longitude)
                && Math.Abs(latitude) <= 90 && Math.Abs(longitude) <= 180;
        }
    }
}
