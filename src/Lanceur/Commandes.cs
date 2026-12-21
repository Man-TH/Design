using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Design.Barre;
using Design.Natif;
using Design.Widgets;

namespace Design.Lanceur
{
    // Ce que le lanceur sait faire sans rien ouvrir : aller à une fenêtre, calculer, exécuter une commande.
    public sealed class Commandes
    {
        public const int FENETRES_MAX = 5, COMMANDES_MAX = 3;
        // Une seule lettre conviendrait à presque toutes les fenêtres et à toutes les commandes.
        public const int LETTRES_MIN = 2;

        readonly Dictionary<string, Action> actions = new Dictionary<string, Action>();
        readonly Dictionary<string, string> glyphes = new Dictionary<string, string>();
        readonly List<EntreeLanceur> entrees = new List<EntreeLanceur>();
        public List<EntreeLanceur> Entrees { get { return entrees; } }

        public Commandes()
        {
            Ajouter("verrou", Langue.T("Verrouiller l’écran", "Lock screen"), Langue.T("session", "session"), "\uE72E", Alimentation.Verrouiller);
            Ajouter("corbeille", Langue.T("Vider la corbeille…", "Empty Recycle Bin…"), Langue.T("nettoyer supprimer", "trash clean delete"), "\uE74D", CorbeilleWindows.Vider);
            Ajouter("son", Langue.T("Couper ou rétablir le son", "Mute or unmute"), Langue.T("muet silence volume", "silence volume sound"), "\uE74F", delegate { Win32.Touches(Win32.VK_VOLUME_MUET); });
            Ajouter("bureau", Langue.T("Afficher le bureau", "Show desktop"), Langue.T("reduire fenetres", "minimize windows"), "\uE7F4", delegate { Win32.Touches(Raccourci.Touches("Win+D")); });
            Ajouter("capture", Langue.T("Capturer l’écran", "Take a screenshot"), Langue.T("capture image", "capture snip"), "\uE722", delegate { Win32.Touches(Raccourci.Touches("Win+Maj+S")); });
        }

        // Commandes qui passent par les autres surfaces de Design.
        public void AjouterDesign(Action arreter, Action ile, Action widgets, Action modifier, Action quitter)
        {
            Ajouter("arret", Langue.T("Redémarrer, arrêter ou mettre en veille…", "Restart, shut down or sleep…"), Langue.T("eteindre redemarrage", "power off reboot"), "\uE7E8", arreter);
            Ajouter("ile", Langue.T("Afficher ou masquer l’île active", "Show or hide the live island"), "Design", "\uE7F4", ile);
            Ajouter("widgets", Langue.T("Afficher ou masquer les widgets", "Show or hide the widgets"), "Design", "\uE7F4", widgets);
            Ajouter("modifier", Langue.T("Modifier les widgets…", "Edit widgets…"), Langue.T("Design galerie ajouter", "Design gallery add"), "\uE70F", modifier);
            Ajouter("quitter", Langue.T("Quitter Design", "Quit Design"), "", "\uE711", quitter);
        }

        public void Ajouter(string cle, string libelle, string mots, string glyphe, Action faire)
        {
            entrees.Add(new EntreeLanceur(cle, libelle, mots));
            actions[cle] = faire; glyphes[cle] = glyphe;
        }

        // Lignes placées avant les réglages et les fichiers : résultat, fenêtres, commandes.
        public List<PanneauLanceur.Ligne> Lignes(string recherche, List<EntreeLanceur> fenetres, Action<string> copier, Action<string> montrer)
        {
            var l = new List<PanneauLanceur.Ligne>();
            double? v = Resultat(recherche);
            if (v.HasValue)
            {
                string brut = Calculs.Brut(v.Value);
                l.Add(new PanneauLanceur.Ligne { Id = brut, Nom = Calculs.Ecrire(v.Value), Detail = Langue.T("Entrée pour copier", "Enter to copy"), Glyphe = "\uE8EF", Rubrique = Langue.T("Résultat", "Result"), Faire = delegate { copier(brut); } });
            }
            if (Recherche.Cle(recherche).Length < LETTRES_MIN) return l;
            foreach (var f in Premieres(fenetres, recherche, FENETRES_MAX))
            {
                string id = f.Id;
                l.Add(new PanneauLanceur.Ligne { Id = id, Nom = f.Nom, Detail = f.Application, Icone = f.Icone, Glyphe = "\uE7C4", Rubrique = Langue.T("Fenêtres ouvertes", "Open windows"), Faire = delegate { montrer(id); } });
            }
            foreach (var c in Premieres(entrees, recherche, COMMANDES_MAX))
                l.Add(new PanneauLanceur.Ligne { Id = c.Id, Nom = c.Nom, Glyphe = glyphes[c.Id], Rubrique = Langue.T("Commandes", "Commands"), Faire = actions[c.Id] });
            return l;
        }

        static List<EntreeLanceur> Premieres(List<EntreeLanceur> toutes, string recherche, int nombre)
        {
            var l = Recherche.Filtrer(toutes, recherche);
            return l.Count > nombre ? l.GetRange(0, nombre) : l;
        }

        static readonly Regex Nombre = new Regex(@"^[\s\d.,\u00A0\u202F+-]*$"), Date = new Regex(@"^\s*((19|20)\d\d-(0?[1-9]|1[0-2])(-\d{1,2})?|\d{1,2}([-/])\d{1,2}\5(19|20)\d\d)\s*$");

        // Résultat d'un calcul, ou null. Un nombre seul n'est pas un calcul ; « 2026-12 » et
        // « 12-05-2026 » cherchent plutôt un fichier daté.
        public static double? Resultat(string texte)
        {
            if (string.IsNullOrWhiteSpace(texte) || Date.IsMatch(texte)) return null;
            string t = texte.Trim();
            if (Nombre.IsMatch(t) && t.IndexOfAny(new[] { '+', '-' }, 1 < t.Length ? 1 : 0) < 1) return null;
            return Calculs.Evaluer(t.TrimEnd('=', ' '));
        }

        // Fenêtres du moment, de la plus récente à la plus ancienne, avec le nom de leur application.
        public static List<EntreeLanceur> FenetresOuvertes(Dictionary<string, string> noms)
        {
            var l = new List<EntreeLanceur>();
            foreach (var f in Fenetres.Ouvertes())
            {
                string titre = Win32.Titre(f.Hwnd), id = f.Id ?? f.Exe, nom = "";
                if (titre.Length == 0) continue;
                if (id != null && !noms.TryGetValue(id, out nom)) noms[id] = nom = Applications.Nom(id);
                l.Add(new EntreeLanceur(f.Hwnd.ToInt64().ToString(), titre, nom) { Application = nom, Icone = id });
            }
            return l;
        }

        public static void Montrer(string id)
        {
            var h = new IntPtr(long.Parse(id));
            if (Win32.IsWindow(h)) Fenetres.Montrer(new List<FenetreApp> { new FenetreApp { Hwnd = h } });
        }
    }
}
