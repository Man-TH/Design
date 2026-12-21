using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Web.Script.Serialization;

namespace Design.Natif
{
    // Prévisions d'Open-Meteo, un service gratuit sans clé ni compte pour un usage non commercial (données CC
    // BY 4.0, d'où la source citée dans le widget). C'est la seule connexion réseau du programme : au plus
    // une requête par demi-heure, quand le bureau est visible.
    public sealed class Prevision
    {
        public double Temperature, Max, Min;
        public int Code;
        public bool Jour = true;
        public readonly List<KeyValuePair<DateTime, double>> Heures = new List<KeyValuePair<DateTime, double>>();
        public readonly List<int> CodesHeures = new List<int>();
        public readonly List<bool> JoursHeures = new List<bool>();
        public readonly List<int> PluiesHeures = new List<int>();   // probabilité de pluie en %, -1 si non fournie
        public readonly List<JourMeteo> Jours = new List<JourMeteo>();   // aujourd'hui puis les jours suivants
    }

    public struct JourMeteo { public DateTime Date; public int Code; public double Min, Max; }

    // Coordonnées arrondies au centième, environ 1 km : assez pour une prévision, et plus discret dans les
    // journaux du service.
    public static class Meteo
    {
        public const string Source = "Open-Meteo";

        public static string Adresse(double latitude, double longitude)
        {
            return "https://api.open-meteo.com/v1/forecast?latitude=" + latitude.ToString("0.##", CultureInfo.InvariantCulture)
                + "&longitude=" + longitude.ToString("0.##", CultureInfo.InvariantCulture)
                + "&current=temperature_2m,weather_code,is_day&hourly=temperature_2m,weather_code,is_day,precipitation_probability"
                + "&daily=weather_code,temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=6";
        }

        // Null si le service ne répond pas ; le widget le dit.
        public static Prevision Lire(double latitude, double longitude)
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                var r = (HttpWebRequest)WebRequest.Create(Adresse(latitude, longitude));
                r.Timeout = 10000; r.ReadWriteTimeout = 10000;
                r.UserAgent = "Design";
                // gzip seulement : beaucoup de serveurs répondent à « deflate » avec un flux zlib, que le
                // Framework ne lit pas.
                r.AutomaticDecompression = DecompressionMethods.GZip;
                using (var reponse = (HttpWebResponse)r.GetResponse())
                using (var lu = new StreamReader(reponse.GetResponseStream()))
                    return Analyser(lu.ReadToEnd());
            }
            catch (Exception e) { Journal.Erreur("Météo : " + e.Message); return null; }
        }

        public static Prevision Analyser(string json)
        {
            var d = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
            if (d == null || !d.ContainsKey("current")) return null;
            var p = new Prevision();
            var cur = (Dictionary<string, object>)d["current"];
            p.Temperature = Nombre(cur["temperature_2m"]);
            p.Code = (int)Nombre(cur["weather_code"]);
            p.Jour = Nombre(cur["is_day"]) != 0;
            DateTime maintenant = Date(cur["time"]);
            var j = (Dictionary<string, object>)d["daily"];
            IList jmax = (IList)j["temperature_2m_max"], jmin = (IList)j["temperature_2m_min"];
            IList jcode = j.ContainsKey("weather_code") ? (IList)j["weather_code"] : null, jdate = j.ContainsKey("time") ? (IList)j["time"] : null;
            p.Max = Nombre(jmax[0]);
            p.Min = Nombre(jmin[0]);
            for (int i = 0; jdate != null && i < jdate.Count && i < jmax.Count && i < jmin.Count; i++)
                p.Jours.Add(new JourMeteo
                {
                    Date = DateTime.ParseExact((string)jdate[i], "yyyy-MM-dd", CultureInfo.InvariantCulture),
                    Code = jcode != null && i < jcode.Count ? (int)Nombre(jcode[i]) : 0, Min = Nombre(jmin[i]), Max = Nombre(jmax[i]),
                });
            var h = (Dictionary<string, object>)d["hourly"];
            IList temps = (IList)h["time"], t = (IList)h["temperature_2m"], c = (IList)h["weather_code"], jour = (IList)h["is_day"];
            IList pluie = h.ContainsKey("precipitation_probability") ? (IList)h["precipitation_probability"] : null;
            for (int i = 0; i < temps.Count; i++)
            {
                var quand = Date(temps[i]);
                if (quand <= maintenant) continue;
                p.Heures.Add(new KeyValuePair<DateTime, double>(quand, Nombre(t[i])));
                p.CodesHeures.Add((int)Nombre(c[i]));
                p.JoursHeures.Add(Nombre(jour[i]) != 0);
                p.PluiesHeures.Add(pluie != null && i < pluie.Count && pluie[i] != null ? (int)Math.Round(Nombre(pluie[i])) : -1);
            }
            return p;
        }

        static double Nombre(object o) { return o == null ? 0 : Convert.ToDouble(o, CultureInfo.InvariantCulture); }
        static DateTime Date(object o) { return DateTime.ParseExact((string)o, "yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture); }

        // Codes météo WMO, dans la version simplifiée d'Open-Meteo.
        public static string Libelle(int code)
        {
            if (code == 0) return Langue.T("Ciel dégagé", "Clear sky");
            if (code <= 2) return Langue.T("Peu nuageux", "Partly cloudy");
            if (code == 3) return Langue.T("Couvert", "Overcast");
            if (code <= 48) return Langue.T("Brouillard", "Fog");
            if (code <= 57) return Langue.T("Bruine", "Drizzle");
            if (code <= 67) return Langue.T("Pluie", "Rain");
            if (code <= 77) return Langue.T("Neige", "Snow");
            if (code <= 82) return Langue.T("Averses", "Showers");
            if (code <= 86) return Langue.T("Averses de neige", "Snow showers");
            return Langue.T("Orage", "Thunderstorm");
        }

        // Numéro de l'icône dessinée par Pictos : 0 soleil, 1 lune, 2 soleil voilé, 3 lune voilée, 4 nuages,
        // 5 brouillard, 6 pluie, 7 neige, 8 orage.
        public static int Icone(int code, bool jour)
        {
            if (code == 0) return jour ? 0 : 1;
            if (code <= 2) return jour ? 2 : 3;
            if (code == 3) return 4;
            if (code <= 48) return 5;
            if (code <= 67 || (code >= 80 && code <= 82)) return 6;
            if (code <= 77 || code == 85 || code == 86) return 7;
            return 8;
        }
    }
}
