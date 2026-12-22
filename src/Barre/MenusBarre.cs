using System;
using System.Collections.Generic;
using System.Diagnostics;
using Design.Interface;
using Design.Natif;

namespace Design.Barre
{
    // Contenu des menus de la barre. Une commande d'application est un raccourci clavier envoyé à la fenêtre
    // qui était active à l'ouverture.
    public static class MenusBarre
    {
        public sealed class Commande { public string Libelle, Raccourci; public bool Trait; }

        static Commande C(string francais, string anglais, string r) { return new Commande { Libelle = Langue.T(francais, anglais), Raccourci = r }; }
        static Commande T() { return new Commande { Trait = true }; }

        // Menus par exécutable ; « * » pour les applications sans menu propre.
        public static readonly Dictionary<string, Commande[]> Applications = new Dictionary<string, Commande[]>
        {
            { "explorer.exe", new[] { C("Nouvelle fenêtre", "New window", "Ctrl+N"), C("Nouvel onglet", "New tab", "Ctrl+T"), C("Nouveau dossier", "New folder", "Ctrl+Maj+N"), T(),
                C("Rechercher dans le dossier", "Search in folder", "Ctrl+E"), C("Volet de visualisation", "Preview pane", "Alt+P"), C("Volet des détails", "Details pane", "Alt+Maj+P"), T(),
                C("Propriétés", "Properties", "Alt+Entrée"), C("Copier le chemin", "Copy path", "Ctrl+Maj+C"), T(), C("Fermer la fenêtre", "Close window", "Alt+F4") } },
            { "chrome.exe", new[] { C("Nouvel onglet", "New tab", "Ctrl+T"), C("Nouvelle fenêtre", "New window", "Ctrl+N"), C("Nouvelle fenêtre privée", "New Incognito window", "Ctrl+Maj+N"),
                C("Rouvrir l’onglet fermé", "Reopen closed tab", "Ctrl+Maj+T"), T(), C("Historique", "History", "Ctrl+H"), C("Téléchargements", "Downloads", "Ctrl+J"), C("Favoris", "Bookmarks", "Ctrl+Maj+O"), T(),
                C("Rechercher dans la page", "Find in page", "Ctrl+F"), C("Plein écran", "Full screen", "F11"), T(), C("Fermer l’onglet", "Close tab", "Ctrl+W"), C("Fermer la fenêtre", "Close window", "Alt+F4") } },
            { "msedge.exe", new[] { C("Nouvel onglet", "New tab", "Ctrl+T"), C("Nouvelle fenêtre", "New window", "Ctrl+N"), C("Nouvelle fenêtre InPrivate", "New InPrivate window", "Ctrl+Maj+N"),
                C("Rouvrir l’onglet fermé", "Reopen closed tab", "Ctrl+Maj+T"), T(), C("Historique", "History", "Ctrl+H"), C("Téléchargements", "Downloads", "Ctrl+J"), T(),
                C("Rechercher dans la page", "Find in page", "Ctrl+F"), C("Plein écran", "Full screen", "F11"), T(), C("Fermer l’onglet", "Close tab", "Ctrl+W"), C("Fermer la fenêtre", "Close window", "Alt+F4") } },
            { "excel.exe", new[] { C("Nouveau classeur", "New workbook", "Ctrl+N"), C("Ouvrir", "Open", "Ctrl+O"), C("Enregistrer", "Save", "Ctrl+S"), C("Enregistrer sous", "Save as", "F12"), T(),
                C("Rechercher", "Find", "Ctrl+F"), C("Remplacer", "Replace", "Ctrl+H"), C("Atteindre", "Go to", "Ctrl+G"), T(), C("Insérer une fonction", "Insert function", "Maj+F3"),
                C("Recalculer", "Recalculate", "F9"), C("Filtrer", "Filter", "Ctrl+Maj+L"), T(), C("Imprimer", "Print", "Ctrl+P"), C("Fermer le classeur", "Close workbook", "Ctrl+W") } },
            { "winword.exe", new[] { C("Nouveau document", "New document", "Ctrl+N"), C("Ouvrir", "Open", "Ctrl+O"), C("Enregistrer", "Save", "Ctrl+S"), C("Enregistrer sous", "Save as", "F12"), T(),
                C("Rechercher", "Find", "Ctrl+F"), C("Remplacer", "Replace", "Ctrl+H"), T(), C("Gras", "Bold", Langue.T("Ctrl+G", "Ctrl+B")), C("Italique", "Italic", "Ctrl+I"), C("Souligné", "Underline", "Ctrl+U"), T(),
                C("Imprimer", "Print", "Ctrl+P"), C("Fermer le document", "Close document", "Ctrl+W") } },
            { "*", new[] { C("Nouvelle fenêtre", "New window", "Ctrl+N"), C("Ouvrir", "Open", "Ctrl+O"), C("Enregistrer", "Save", "Ctrl+S"), T(), C("Imprimer", "Print", "Ctrl+P"), T(),
                C("Fermer la fenêtre", "Close window", "Alt+F4") } },
        };

        public static Commande[] PourApplication(string exe)
        {
            Commande[] t;
            return Applications.TryGetValue(exe ?? "", out t) ? t : Applications["*"];
        }

        public static List<ElementMenu> Construire(IEnumerable<Commande> commandes, IntPtr cible)
        {
            var l = new List<ElementMenu>();
            foreach (var c in commandes)
            {
                if (c.Trait) { l.Add(ElementMenu.Separation()); continue; }
                string r = c.Raccourci;
                l.Add(ElementMenu.Ligne(c.Libelle, r, delegate { Envoyer(cible, r); }));
            }
            return l;
        }

        // Rend le focus à la fenêtre visée, puis lui envoie le raccourci.
        public static void Envoyer(IntPtr cible, string raccourci)
        {
            var vk = Raccourci.Touches(raccourci);
            if (vk == null) { Journal.Erreur("Raccourci illisible : " + raccourci); return; }
            // Refusée, la touche irait à une autre application.
            if (cible != IntPtr.Zero && Win32.IsWindow(cible) && !PremierPlan.Prendre(cible)) { Journal.Info("Premier plan : refusé, raccourci non envoyé"); return; }
            Win32.Touches(vk);
        }

        // Un réglage qui s'allume et s'éteint : son état réel, et ce que fait un clic.
        public sealed class Interrupteur { public Func<bool> Lire; public Action<bool> Ecrire; }

        // Réglages de Design proposés dans son sous-menu.
        public sealed class Options { public Interrupteur Notifications, Copie, Raccourci, Demarrage; public string Touches = ""; public RetourOrigine Origine; }

        static ElementMenu Case(string libelle, Interrupteur i) { return ElementMenu.Case(libelle, i.Lire(), delegate { i.Ecrire(!i.Lire()); }); }

        public static List<ElementMenu> Systeme(Action quitter, Func<bool> ileAffichee, Action<bool> afficherIle, Func<bool> widgetsAffiches, Action<bool> afficherWidgets, Action arreter, Action modifierWidgets, Options options = null)
        {
            // Menu système. Les réglages de Design sont dans son sous-menu, pour garder le reste court.
            var sousMenuDesign = new List<ElementMenu>
            {
                // Seul moyen de remontrer l'île après l'avoir masquée.
                ElementMenu.Case(Langue.T("Île active", "Live island"), ileAffichee != null && ileAffichee(), delegate { if (afficherIle != null && ileAffichee != null) afficherIle(!ileAffichee()); }),
                ElementMenu.Case(Langue.T("Widgets du bureau", "Desktop widgets"), widgetsAffiches != null && widgetsAffiches(), delegate { if (afficherWidgets != null && widgetsAffiches != null) afficherWidgets(!widgetsAffiches()); }),
                ElementMenu.Ligne(Langue.T("Modifier les widgets…", "Edit widgets…"), null, "\uE70F", delegate { if (modifierWidgets != null) modifierWidgets(); }),
                ElementMenu.Separation(),
            };
            if (options != null)
            {
                sousMenuDesign.Add(Case(Langue.T("Notifications dans l’île", "Notifications in the island"), options.Notifications));
                sousMenuDesign.Add(Case(Langue.T("Texte copié dans l’île", "Copied text in the island"), options.Copie));
                sousMenuDesign.Add(ElementMenu.Separation());
                sousMenuDesign.Add(Case(Langue.T("Ouvrir le lanceur avec ", "Open the launcher with ") + Langue.Touches(options.Touches), options.Raccourci));
                sousMenuDesign.Add(Case(Langue.T("Lancer à l’ouverture de session", "Start when I sign in"), options.Demarrage));
                sousMenuDesign.Add(ElementMenu.Separation());
                if (options.Origine != null) sousMenuDesign.Add(options.Origine.Ligne());
            }
            sousMenuDesign.Add(ElementMenu.Ligne(Langue.T("Quitter Design", "Quit Design"), null, "\uE711", quitter));
            return new List<ElementMenu>
            {
                ElementMenu.Ligne(Langue.T("À propos de ce PC", "About this PC"), null, "\uE946", delegate { Ouvrir("ms-settings:about"); }),
                ElementMenu.Ligne(Langue.T("Paramètres", "Settings"), "Win+I", "\uE713", delegate { Ouvrir("ms-settings:"); }),
                ElementMenu.Ligne(Langue.T("Gestionnaire des tâches", "Task Manager"), "Ctrl+Maj+Échap", "\uE9D9", delegate { Ouvrir("taskmgr.exe"); }),
                ElementMenu.Separation(),
                ElementMenu.Sous(Langue.T("Documents récents", "Recent documents"), "\uE81C", DocumentsRecents()),
                ElementMenu.Separation(),
                ElementMenu.Ligne(Langue.T("Mettre en veille", "Sleep"), null, "\uE708", delegate { Alimentation.Executer(Arret.Veille, false); }),
                ElementMenu.Ligne(Langue.T("Redémarrer ou arrêter…", "Restart or shut down…"), null, "\uE7E8", delegate { if (arreter != null) arreter(); }),
                ElementMenu.Ligne(Langue.T("Verrouiller l’écran", "Lock screen"), "Win+L", "\uE72E", delegate { Alimentation.Verrouiller(); }),
                ElementMenu.Separation(),
                ElementMenu.Sous("Design", "\uE7F4", sousMenuDesign),
            };
        }

        public const int RECENTS = 8;

        // Documents récents, lus à l'ouverture du menu.
        public static List<ElementMenu> DocumentsRecents()
        {
            var l = new List<ElementMenu>();
            foreach (var d in Recents.Lire(RECENTS))
            {
                string chemin = d.Chemin;
                l.Add(new ElementMenu { Libelle = d.Nom, Image = global::Design.Natif.Applications.Icone(chemin, Theme.MenuIcone), Glyphe = "\uE8A5", Action = delegate { Ouvrir(chemin); } });
            }
            if (l.Count > 0) { l.Add(ElementMenu.Separation()); l.Add(ElementMenu.Ligne(Langue.T("Tous les documents récents", "All recent documents"), null, "\uE838", delegate { Ouvrir(Recents.Dossier); })); }
            return l;
        }

        // ---------- clic droit sur les outils de droite ----------

        static ElementMenu Touches(string libelle, string raccourci, string glyphe)
        {
            return ElementMenu.Ligne(libelle, raccourci, glyphe, delegate { Envoyer(IntPtr.Zero, raccourci); });
        }

        static ElementMenu Page(string libelle, string adresse, string glyphe)
        {
            return ElementMenu.Ligne(libelle, null, glyphe, delegate { Ouvrir(adresse); });
        }

        const int ETAT_LARGEUR = 180;   // un nom de sortie audio peut être très long
        static ElementMenu Avec(ElementMenu e, string etat) { if (!string.IsNullOrEmpty(etat)) e.Detail = Pinceau.Tronquer(etat, Theme.Raccourci, ETAT_LARGEUR); return e; }

        // Menu d'un outil de la barre, ou null. « etat » : la liaison du réseau, la sortie du son.
        public static List<ElementMenu> ClicDroit(string cle, bool sonCoupe, Reglette volume = null, string etat = null)
        {
            switch (cle)
            {
                case "reseau": return new List<ElementMenu> {
                    Touches(Langue.T("Paramètres rapides", "Quick settings"), "Win+A", "\uE9E9"), Avec(Page(Langue.T("Réseaux disponibles", "Available networks"), "ms-availablenetworks:", "\uE701"), etat), ElementMenu.Separation(),
                    Page(Langue.T("Paramètres réseau et Internet", "Network & internet settings"), "ms-settings:network", "\uE713"), Page(Langue.T("Mode Avion", "Airplane mode"), "ms-settings:network-airplanemode", "\uE709") };
                case "volume":
                    var son = new List<ElementMenu> {
                    ElementMenu.Ligne(sonCoupe ? Langue.T("Rétablir le son", "Unmute") : Langue.T("Couper le son", "Mute"), null, sonCoupe ? "\uE767" : "\uE74F", delegate { Win32.Touches(Win32.VK_VOLUME_MUET); }),
                    Touches(Langue.T("Mélangeur de volume", "Volume mixer"), "Win+Ctrl+V", "\uE9E9"), ElementMenu.Separation(),
                    Avec(Page(Langue.T("Paramètres du son", "Sound settings"), "ms-settings:sound", "\uE713"), etat) };
                    if (volume != null) son.Insert(1, ElementMenu.Curseur(Langue.T("Volume", "Volume"), volume));
                    return son;
                case "reglages": return new List<ElementMenu> {
                    Touches(Langue.T("Paramètres rapides", "Quick settings"), "Win+A", "\uE9E9"), Touches(Langue.T("Paramètres", "Settings"), "Win+I", "\uE713") };
                case "heure": return new List<ElementMenu> {
                    Touches(Langue.T("Notifications et calendrier", "Notifications and calendar"), "Win+N", "\uEA8F"), ElementMenu.Separation(),
                    Page(Langue.T("Paramètres des notifications", "Notification settings"), "ms-settings:notifications", "\uE713"), Page(Langue.T("Date et heure", "Date & time"), "ms-settings:dateandtime", "\uE787") };
                case "rechercher": return new List<ElementMenu> { Touches(Langue.T("Rechercher", "Search"), "Win+S", "\uE721"), Touches(Langue.T("Exécuter", "Run"), "Win+R", "\uE756") };
                default: return null;
            }
        }

        public static void Ouvrir(string cible)
        {
            Lancement.Ouvrir(new ProcessStartInfo(cible) { UseShellExecute = true }, Langue.T("Ouverture de ", "Opening ") + cible);
        }
    }
}
