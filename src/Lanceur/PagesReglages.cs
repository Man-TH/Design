using System.Collections.Generic;

namespace Design.Lanceur
{
    // Pages des Paramètres trouvées par le lanceur : libellé, synonymes, adresse et icône. Une adresse
    // inconnue ouvre l'accueil des Paramètres.
    public static class PagesReglages
    {
        public sealed class Page { public string Libelle, Mots, Adresse, Glyphe; }

        static Page P(string libelle, string mots, string anglais, string motsAnglais, string adresse, string glyphe)
        {
            return new Page { Libelle = Langue.T(libelle, anglais), Mots = Langue.T(mots, motsAnglais), Adresse = adresse, Glyphe = glyphe };
        }

        public static readonly Page[] Toutes =
        {
            P("Wi-Fi", "sans fil reseau internet wlan", "Wi-Fi", "wireless network internet wlan", "ms-settings:network-wifi", "\uE701"),
            P("Ethernet", "cable reseau filaire", "Ethernet", "cable wired network", "ms-settings:network-ethernet", "\uE839"),
            P("VPN", "reseau prive", "VPN", "private network", "ms-settings:network-vpn", "\uE705"),
            P("Mode Avion", "avion radios", "Airplane mode", "flight radios", "ms-settings:network-airplanemode", "\uE709"),
            P("Réseau et Internet", "connexion proxy", "Network & internet", "connection proxy", "ms-settings:network", "\uE774"),
            P("Bluetooth et appareils", "casque souris clavier manette appairer", "Bluetooth & devices", "headphones mouse keyboard controller pair", "ms-settings:bluetooth", "\uE702"),
            P("Affichage", "ecran resolution echelle luminosite moniteur hdr", "Display", "screen resolution scale brightness monitor hdr", "ms-settings:display", "\uE7F4"),
            P("Éclairage nocturne", "veilleuse lumiere bleue nuit", "Night light", "blue light warm", "ms-settings:nightlight", "\uE706"),
            P("Son", "volume haut-parleur casque audio sortie entree micro", "Sound", "volume speaker headphones audio output input microphone", "ms-settings:sound", "\uE767"),
            P("Notifications", "alertes ne pas deranger concentration", "Notifications", "alerts do not disturb focus", "ms-settings:notifications", "\uEA8F"),
            P("Alimentation", "veille energie mise en veille ecran", "Power", "sleep energy battery screen", "ms-settings:powersleep", "\uE7E8"),
            P("Stockage", "disque espace nettoyage", "Storage", "disk drive space cleanup", "ms-settings:storagesense", "\uEDA2"),
            P("Multitâche", "ancrer fenetres disposition bureaux", "Multitasking", "snap windows layout desktops", "ms-settings:multitasking", "\uE7C4"),
            P("Presse-papiers", "copier coller historique", "Clipboard", "copy paste history", "ms-settings:clipboard", "\uE77F"),
            P("Arrière-plan", "fond d'ecran image papier peint personnalisation", "Background", "wallpaper desktop picture personalization", "ms-settings:personalization-background", "\uE771"),
            P("Couleurs", "mode sombre clair accent theme transparence", "Colors", "dark light mode accent theme transparency", "ms-settings:colors", "\uE771"),
            P("Écran de verrouillage", "verrou", "Lock screen", "lock", "ms-settings:lockscreen", "\uE72E"),
            P("Polices", "typographie caracteres", "Fonts", "typography typeface", "ms-settings:fonts", "\uE8D2"),
            P("Applications installées", "desinstaller programmes logiciels", "Installed apps", "uninstall programs software", "ms-settings:appsfeatures", "\uE71D"),
            P("Applications par défaut", "ouvrir avec navigateur defaut association", "Default apps", "open with browser association", "ms-settings:defaultapps", "\uE71D"),
            P("Applications au démarrage", "lancement ouverture de session", "Startup apps", "launch sign in", "ms-settings:startupapps", "\uE71D"),
            P("Vos informations", "compte utilisateur profil", "Your info", "account user profile", "ms-settings:yourinfo", "\uE77B"),
            P("Options de connexion", "mot de passe code pin hello empreinte visage", "Sign-in options", "password passcode pin hello fingerprint face", "ms-settings:signinoptions", "\uE77B"),
            P("Date et heure", "fuseau horaire horloge", "Date & time", "time zone clock", "ms-settings:dateandtime", "\uE787"),
            P("Langue et région", "format pays", "Language & region", "format country", "ms-settings:regionlanguage", "\uE774"),
            P("Saisie", "clavier correcteur orthographe", "Typing", "keyboard spelling autocorrect", "ms-settings:typing", "\uE765"),
            P("Souris", "pointeur curseur molette", "Mouse", "pointer cursor wheel", "ms-settings:mousetouchpad", "\uE962"),
            P("Imprimantes et scanners", "imprimer imprimante", "Printers & scanners", "print", "ms-settings:printers", "\uE749"),
            P("Windows Update", "mise a jour mises a jour", "Windows Update", "updates upgrade", "ms-settings:windowsupdate", "\uE895"),
            P("Sécurité Windows", "antivirus defender pare-feu protection", "Windows Security", "antivirus defender firewall protection", "windowsdefender:", "\uEA18"),
            P("Confidentialité et sécurité", "autorisations vie privee", "Privacy & security", "permissions", "ms-settings:privacy", "\uE72E"),
            P("Microphone", "micro autorisation", "Microphone", "mic permission", "ms-settings:privacy-microphone", "\uE720"),
            P("Caméra", "webcam autorisation", "Camera", "webcam permission", "ms-settings:privacy-webcam", "\uE722"),
            P("Localisation", "position gps", "Location", "position gps", "ms-settings:privacy-location", "\uE707"),
            P("Accessibilité", "loupe contraste narrateur sous-titres", "Accessibility", "magnifier contrast narrator captions", "ms-settings:easeofaccess", "\uE776"),
            P("À propos de ce PC", "systeme informations nom de l'appareil specifications processeur memoire", "About this PC", "system information device name specifications processor memory", "ms-settings:about", "\uE946"),
            P("Récupération", "reinitialiser restaurer", "Recovery", "reset restore", "ms-settings:recovery", "\uE777"),
            P("Jeux", "game bar mode jeu captures", "Gaming", "game bar game mode captures", "ms-settings:gaming-gamebar", "\uE7FC"),
        };

        // Les pages en entrées du lanceur ; l'adresse sert d'identifiant.
        public static List<EntreeLanceur> Entrees()
        {
            var l = new List<EntreeLanceur>();
            foreach (var p in Toutes) l.Add(new EntreeLanceur(p.Adresse, p.Libelle, p.Mots));
            return l;
        }

        public static string Glyphe(string adresse)
        {
            foreach (var p in Toutes) if (p.Adresse == adresse) return p.Glyphe;
            return "\uE713";
        }
    }
}
