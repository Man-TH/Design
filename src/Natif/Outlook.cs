using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Design.Natif
{
    // Rendez-vous du jour et courriels non lus, lus par COM dans Outlook classique s'il est déjà ouvert ;
    // null sinon. On ne le lance jamais. La liaison est tardive, pour ne pas dépendre de sa bibliothèque. À
    // appeler hors du fil de l'interface.
    public static class Outlook
    {
        public sealed class RendezVous { public DateTime Debut, Fin; public bool JourneeEntiere; public string Sujet = "", Lieu = ""; }
        public sealed class Courriel { public DateTime Recu; public string Expediteur = "", Sujet = ""; }
        public sealed class Boite { public int NonLus; public List<Courriel> Derniers = new List<Courriel>(); }

        const int CALENDRIER = 9, RECEPTION = 6;

        static object Lire(object o, string nom, params object[] args) { return o.GetType().InvokeMember(nom, BindingFlags.GetProperty, null, o, args); }
        static object Appeler(object o, string nom, params object[] args) { return o.GetType().InvokeMember(nom, BindingFlags.InvokeMethod, null, o, args); }
        static void Poser(object o, string nom, object v) { o.GetType().InvokeMember(nom, BindingFlags.SetProperty, null, o, new[] { v }); }

        static object Espace()
        {
            object app;
            try { app = Marshal.GetActiveObject("Outlook.Application"); }
            catch (COMException) { return null; }
            return Appeler(app, "GetNamespace", "MAPI");
        }

        public static List<RendezVous> Jour(DateTime jour, int max)
        {
            try
            {
                var ns = Espace();
                if (ns == null) return null;
                var dossier = Appeler(ns, "GetDefaultFolder", CALENDRIER);
                var items = Lire(dossier, "Items");
                Appeler(items, "Sort", "[Start]", false);
                Poser(items, "IncludeRecurrences", true);
                // Outlook lit les dates d'un filtre au format court de la région.
                var c = CultureInfo.CurrentCulture;
                string filtre = "[Start] < '" + jour.Date.AddDays(1).ToString("g", c) + "' AND [End] > '" + jour.Date.ToString("g", c) + "'";
                var choisis = Appeler(items, "Restrict", filtre);
                var l = new List<RendezVous>();
                for (var i = Appeler(choisis, "GetFirst"); i != null && l.Count < max; i = Appeler(choisis, "GetNext"))
                {
                    l.Add(new RendezVous
                    {
                        Debut = (DateTime)Lire(i, "Start"), Fin = (DateTime)Lire(i, "End"), JourneeEntiere = (bool)Lire(i, "AllDayEvent"),
                        Sujet = (string)Lire(i, "Subject") ?? "", Lieu = (string)Lire(i, "Location") ?? ""
                    });
                    Marshal.ReleaseComObject(i);
                }
                return l;
            }
            catch (Exception e) { Journal.Erreur("Outlook : agenda illisible : " + Cause(e)); return null; }
        }

        public static Boite Reception(int max)
        {
            try
            {
                var ns = Espace();
                if (ns == null) return null;
                var boites = new List<Boite>();
                foreach (var dossier in Receptions(ns)) boites.Add(NonLus(dossier, max));
                return Fusionner(boites, max);
            }
            catch (Exception e) { Journal.Erreur("Outlook : boîte de réception illisible : " + Cause(e)); return null; }
        }

        // Boîte de réception de chaque compte, chaque magasin une seule fois ; à défaut, la boîte par défaut.
        static List<object> Receptions(object ns)
        {
            var r = new List<object>();
            var vus = new HashSet<string>();
            var comptes = Lire(ns, "Accounts");
            int n = (int)Lire(comptes, "Count");
            for (int i = 1; i <= n; i++)
            {
                try
                {
                    var magasin = Lire(Appeler(comptes, "Item", i), "DeliveryStore");
                    if (vus.Add((string)Lire(magasin, "StoreID"))) r.Add(Appeler(magasin, "GetDefaultFolder", RECEPTION));
                }
                catch (Exception e) { Journal.Erreur("Outlook : réception d'un compte illisible : " + Cause(e)); }
            }
            if (r.Count == 0) r.Add(Appeler(ns, "GetDefaultFolder", RECEPTION));
            return r;
        }

        static Boite NonLus(object dossier, int max)
        {
            var b = new Boite { NonLus = (int)Lire(dossier, "UnReadItemCount") };
            var items = Appeler(Lire(dossier, "Items"), "Restrict", "[UnRead] = True");
            Appeler(items, "Sort", "[ReceivedTime]", true);
            for (var i = Appeler(items, "GetFirst"); i != null && b.Derniers.Count < max; i = Appeler(items, "GetNext"))
            {
                try { b.Derniers.Add(new Courriel { Recu = (DateTime)Lire(i, "ReceivedTime"), Expediteur = (string)Lire(i, "SenderName") ?? "", Sujet = (string)Lire(i, "Subject") ?? "" }); }
                catch (Exception) { }   // rapport ou invitation : pas d'expéditeur
                Marshal.ReleaseComObject(i);
            }
            return b;
        }

        // Tous les comptes en une boîte : non-lus additionnés, les plus récents d'abord.
        public static Boite Fusionner(List<Boite> boites, int max)
        {
            var b = new Boite();
            foreach (var x in boites) { b.NonLus += x.NonLus; b.Derniers.AddRange(x.Derniers); }
            b.Derniers.Sort((p, q) => q.Recu.CompareTo(p.Recu));
            if (b.Derniers.Count > max) b.Derniers.RemoveRange(max, b.Derniers.Count - max);
            return b;
        }

        static string Cause(Exception e) { return e is TargetInvocationException && e.InnerException != null ? e.InnerException.Message : e.Message; }
    }
}
