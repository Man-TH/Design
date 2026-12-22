using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Design.Barre;
using Design.Interface;
using Design.Natif;

namespace Design.Essais
{
    // Arrêt de Windows (drapeaux, privilège, boîte d'arrêt au clavier) et lectures hors du fil de
    // l'interface. Les constantes sont recopiées de la documentation de Windows, pas du programme. L'arrêt
    // n'est jamais exécuté.
    public static partial class Lanceur
    {
        static void ArretEtLectures()
        {
            DrapeauxArret();
            DroitArreterReel();
            StructuresNatives();
            EchecsVisibles();
            ToucheBoiteArret();
            LectureHorsFil();
        }

        // Le privilège est relu avec GetTokenInformation. On le désactive d'abord, sinon un passage précédent
        // pourrait l'avoir laissé actif et l'essai réussirait pour rien.
        static void DroitArreterReel()
        {
            long luid;
            Verifier(LookupPrivilegeValueW(null, "SeShutdownPrivilege", out luid), "droit d'arrêt : identifiant lu");
            IntPtr jeton;
            Verifier(OpenProcessToken(GetCurrentProcess(), 0x28, out jeton), "droit d'arrêt : jeton ouvert");
            try
            {
                var off = new DROIT { Nombre = 1, LuidBas = (uint)luid, LuidHaut = (int)(luid >> 32), Attributs = 0 };
                AdjustTokenPrivileges(jeton, false, ref off, 0, IntPtr.Zero, IntPtr.Zero);
                Egal(0, DroitActif(jeton, luid), "droit d'arrêt : désactivé avant l'essai");
                Verifier(Alimentation.DroitArreter(), "droit d'arrêt : Alimentation.DroitArreter rend vrai");
                Egal(1, DroitActif(jeton, luid), "droit d'arrêt : activé dans le jeton par le programme");
            }
            finally { Win32.CloseHandle(jeton); }
        }

        // 1 : présent et activé ; 0 : présent, désactivé ; -1 : absent ou illisible.
        static int DroitActif(IntPtr jeton, long luid)
        {
            int taille;
            GetTokenInformation(jeton, 3, IntPtr.Zero, 0, out taille);   // TokenPrivileges
            IntPtr b = System.Runtime.InteropServices.Marshal.AllocHGlobal(taille);
            try
            {
                if (!GetTokenInformation(jeton, 3, b, taille, out taille)) return -1;
                int n = System.Runtime.InteropServices.Marshal.ReadInt32(b);
                for (int i = 0; i < n; i++)
                {
                    int o = 4 + i * 12;   // LUID_AND_ATTRIBUTES : 12 octets, aligné sur 4
                    long l = (uint)System.Runtime.InteropServices.Marshal.ReadInt32(b, o) | ((long)System.Runtime.InteropServices.Marshal.ReadInt32(b, o + 4) << 32);
                    if (l == luid) return (System.Runtime.InteropServices.Marshal.ReadInt32(b, o + 8) & 2) != 0 ? 1 : 0;
                }
                return -1;
            }
            finally { System.Runtime.InteropServices.Marshal.FreeHGlobal(b); }
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct DROIT { public int Nombre; public uint LuidBas; public int LuidHaut; public int Attributs; }
        [System.Runtime.InteropServices.DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(IntPtr p, uint a, out IntPtr j);
        [System.Runtime.InteropServices.DllImport("advapi32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern bool LookupPrivilegeValueW(string s, string n, out long l);
        [System.Runtime.InteropServices.DllImport("advapi32.dll")] static extern bool AdjustTokenPrivileges(IntPtr j, bool tout, ref DROIT n, int z, IntPtr a, IntPtr b);
        [System.Runtime.InteropServices.DllImport("advapi32.dll")] static extern bool GetTokenInformation(IntPtr j, int classe, IntPtr b, int taille, out int rendu);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();

        // Taille de chaque structure passée à Windows, en 64 bits, d'après ses en-têtes. Une structure sans
        // taille attendue fait échouer l'essai.
        static readonly Dictionary<string, int> TaillesWindows = new Dictionary<string, int>
        {
            { "Alimentation+PRIVILEGES", 16 }, { "Applications+CleProp", 20 }, { "Applications+Valeur", 24 },
            { "Peripheriques+ETAT", 12 }, { "Peripheriques+SP_DEVINFO_DATA", 32 }, { "Peripheriques+DEVPROPKEY", 20 },
            { "Peripheriques+XINPUT_STATE", 16 }, { "Peripheriques+XINPUT_BATTERY_INFORMATION", 2 },
            { "Hid+SP_DEVICE_INTERFACE_DATA", 32 }, { "Hid+HIDD_ATTRIBUTES", 12 }, { "Hid+HIDP_CAPS", 64 },
            { "Coeurs+PERF", 48 }, { "CorbeilleWindows+INFO", 24 }, { "CorbeilleWindows+OPERATION", 56 },
            { "PointDepot", 8 }, { "MatriceDW", 24 }, { "MesuresTexte", 36 }, { "PlageTexte", 8 }, { "FonctionPolice", 8 },
            { "DossiersConnus+Definition", 112 }, { "Miniature+Proprietes", 48 }, { "Plaque+OPTIONS", 12 },
            { "Poste+ETATMEMOIRE", 64 }, { "Poste+DESCRIPTION", 312 }, { "Poste+OUVERTURE", 12 }, { "Poste+FERMETURE", 4 },
            { "Poste+REQUETE", 24 }, { "Poste+PERFORMANCES", 64 }, { "CleePropriete", 20 },
            { "Win32+RECT", 16 }, { "Win32+POINT", 8 }, { "Win32+MONITORINFO", 40 }, { "Win32+WNDCLASSEX", 80 },
            { "Win32+COPYDATASTRUCT", 24 }, { "Win32+APPBARDATA", 48 }, { "Win32+ACCENTPOLICY", 16 }, { "Win32+WINCOMPATTRDATA", 24 },
            { "Win32+INPUT", 40 }, { "Win32+KEYBDINPUT", 24 }, { "Win32+MSG", 48 }, { "Win32+TRACKMOUSEEVENT", 24 }, { "Win32+SIZE", 8 }, { "Transparence+HIGHCONTRAST", 16 },
            { "Win32+BLENDFUNCTION", 4 }, { "Win32+BITMAPINFOHEADER", 40 }, { "Win32+ICONINFO", 32 }, { "Win32+BITMAP", 32 },
            { "ZoneNotification+NOTIFYICONDATA32", 956 }, { "ZoneNotification+SHELLTRAYDATA", 964 }, { "ZoneNotification+IDENTIFIANTICONE", 40 }, { "Design.Widgets.TempsEcran+ENTREE", 8 },
        };

        static void StructuresNatives()
        {
            var programme = typeof(Alimentation).Assembly;
            const string ns = "Design.Natif.";
            foreach (var p in TaillesWindows)
            {
                var t = programme.GetType(p.Key.StartsWith("Design.") ? p.Key : ns + p.Key);
                if (t == null) { Verifier(false, "structure native " + p.Key + " : introuvable"); continue; }
                Egal(p.Value, System.Runtime.InteropServices.Marshal.SizeOf(t), "structure native " + p.Key + " : taille de Windows");
            }
            // Toute structure utilisée par un appel natif ou une interface COM a une taille attendue.
            var vues = new HashSet<Type>();
            var pile = new Stack<Type>();
            const System.Reflection.BindingFlags tout = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly;
            foreach (var t in programme.GetTypes())
                if (t.Namespace != "Design.Essais") foreach (var m in t.GetMethods(tout))
                {
                    bool natif = (m.Attributes & System.Reflection.MethodAttributes.PinvokeImpl) != 0 || (t.IsInterface && t.IsImport);
                    if (!natif) continue;
                    foreach (var prm in m.GetParameters()) pile.Push(prm.ParameterType);
                }
            while (pile.Count > 0)
            {
                var t = pile.Pop();
                while (t.HasElementType) t = t.GetElementType();
                if (!t.IsValueType || t.IsPrimitive || t.IsEnum || t == typeof(Guid) || t == typeof(IntPtr) || t == typeof(UIntPtr) || t == typeof(decimal) || t == typeof(DateTime)) continue;
                if (t.Assembly != programme || t.Namespace == "Design.Essais" || !vues.Add(t)) continue;
                foreach (var f in t.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)) pile.Push(f.FieldType);
            }
            foreach (var t in vues)
            {
                string cle = t.FullName.StartsWith(ns) ? t.FullName.Substring(ns.Length) : t.FullName;
                Verifier(TaillesWindows.ContainsKey(cle), "structure native " + cle + " : passe un appel de Windows sans taille attendue dans l'essai");
            }
            Verifier(vues.Count >= 20, "structures natives : relevé des appels plausible (" + vues.Count + ")");
        }

        // Échecs montrés à l'utilisateur : notés au journal et remis à l'abonné, une fois chacun. On simule
        // un arrêt refusé.
        static void EchecsVisibles()
        {
            var recus = new List<string>();
            Action<string, string> abonne = (titre, detail) => recus.Add(titre + "|" + detail);
            Journal.Echec += abonne;
            try
            {
                Journal.Echouer("Essai refusé", "détail");
                Egal("Essai refusé|détail", string.Join(";", recus), "échec visible : remis une fois à l'abonné");
                string j = File.ReadAllText(Path.Combine(Journal.Dossier, "journal.txt"));
                Verifier(j.Contains("erreur Essai refusé : détail"), "échec visible : noté au journal");
                recus.Clear();
                Verifier(!CorbeilleWindows.VidageEchoue(0) && !CorbeilleWindows.VidageEchoue(unchecked((int)0x8000FFFF)) && !CorbeilleWindows.VidageEchoue(unchecked((int)0x800704C7)) && !CorbeilleWindows.VidageEchoue(unchecked((int)0x80270000)),
                         "corbeille : vide, annulée ou réussie n'est pas un échec");
                Verifier(CorbeilleWindows.VidageEchoue(unchecked((int)0x80070005)), "corbeille : accès refusé est un échec montré");
            }
            finally { Journal.Echec -= abonne; }
            Journal.Echouer("Essai sans abonné", "rien");
            Egal(0, recus.Count, "échec visible : désabonné, plus rien n'est remis");
        }

        static void DrapeauxArret()
        {
            // InitiateShutdownW : SHUTDOWN_RESTART 0x4, SHUTDOWN_POWEROFF 0x8, SHUTDOWN_RESTARTAPPS 0x80, SHUTDOWN_HYBRID 0x200.
            foreach (var r in new[] { false, true })
                foreach (var h in new[] { false, true })
                {
                    string cas = " (rouvrir " + r + ", hybride " + h + ")";
                    Egal(0u, Alimentation.Drapeaux(Arret.Veille, r, h), "arrêt : la veille ne passe pas par l'appel d'arrêt" + cas);
                    Egal(0u, Alimentation.Drapeaux(Arret.FermerSession, r, h), "arrêt : la session ne passe pas par l'appel d'arrêt" + cas);
                    Egal(0x4u | (r ? 0x80u : 0), Alimentation.Drapeaux(Arret.Redemarrer, r, h), "arrêt : redémarrage, jamais hybride" + cas);
                    Egal(0x8u | (h ? 0x200u : 0) | (r ? 0x80u : 0), Alimentation.Drapeaux(Arret.Eteindre, r, h), "arrêt : extinction" + cas);
                }
        }

        static void ToucheBoiteArret()
        {
            var faits = new List<string>();
            string reglages = System.IO.Path.Combine(Journal.Dossier, "reglages.txt");
            Reglages.Ecrire("arret.rouvrir", 1);
            var boite = new BoiteArret();
            boite.Executer = (a, r) => { faits.Add(a + (r ? "+" : "-")); return true; };
            // Ouvre la boîte, envoie les touches, rend le choix exécuté et dit si la boîte est restée
            // ouverte.
            Func<int[], string> jouer = touches =>
            {
                faits.Clear();
                boite.Ouvrir();
                foreach (int vk in touches) Win32.SendMessage(boite.Hwnd, Win32.WM_KEYDOWN, new IntPtr(vk), IntPtr.Zero);
                string r = string.Join(",", faits) + (boite.Ouvert ? "|ouverte" : "|fermée");
                boite.Fermer();
                return r;
            };
            const int ENTREE = 0x0D, ECHAP = 0x1B, GAUCHE = 0x25, DROITE = 0x27, TAB = 0x09, ESPACE = 0x20;
            try
            {
                Egal("Eteindre+|fermée", jouer(new[] { ENTREE }), "boîte d'arrêt : Entrée éteint par défaut, applications rouvertes");
                const int BAS = 0x28;
                Egal("FermerSession+|fermée", jouer(new[] { BAS, BAS, ENTREE }), "boîte d'arrêt : ↓ ↓ Entrée ferme la session");
                Egal("|fermée", jouer(new[] { BAS, BAS, DROITE, ENTREE }), "boîte d'arrêt : « Annuler » s'atteint au clavier et n'arrête rien");
                Egal("|ouverte", jouer(new[] { BAS, ENTREE, ENTREE }), "boîte d'arrêt : Entrée sur la case ne ferme pas la boîte");
                Egal("FermerSession+|fermée", jouer(new[] { BAS, BAS, ESPACE }), "boîte d'arrêt : Espace active « Fermer la session »");
                Egal("|fermée", jouer(new[] { BAS, BAS, DROITE, ESPACE }), "boîte d'arrêt : Espace active « Annuler »");
                Egal("FermerSession+|fermée", jouer(new[] { BAS, TAB, ENTREE }), "boîte d'arrêt : Tab passe de la case à « Fermer la session »");
                Egal(2, BoiteArret.Voisine(0, TAB, true), "boîte d'arrêt : Maj+Tab recule d'une tuile, en boucle");
                Egal(5, BoiteArret.Voisine(3, TAB, true), "boîte d'arrêt : Maj+Tab recule aussi en bas");
                Egal(3, BoiteArret.Voisine(5, TAB, false), "boîte d'arrêt : Tab boucle en bas");
                Egal("Redemarrer+|fermée", jouer(new[] { GAUCHE, ENTREE }), "boîte d'arrêt : ← puis Entrée redémarre");
                Egal("Veille+|fermée", jouer(new[] { GAUCHE, GAUCHE, GAUCHE, GAUCHE, ENTREE }), "boîte d'arrêt : ← s'arrête à la première tuile");
                Egal("Veille+|fermée", jouer(new[] { DROITE, ENTREE }), "boîte d'arrêt : → depuis la dernière tuile revient à la première");
                Egal("Redemarrer+|fermée", jouer(new[] { TAB, TAB, ENTREE }), "boîte d'arrêt : Tab avance comme →");
                Egal("Eteindre-|fermée", jouer(new[] { ESPACE, ENTREE }), "boîte d'arrêt : Espace décoche « rouvrir les applications »");
                Egal("Eteindre-|fermée", jouer(new[] { ENTREE }), "boîte d'arrêt : la case décochée le reste à l'ouverture suivante");
                using (var autre = new BoiteArret())
                {
                    string recu = null;
                    autre.Executer = (a, r) => { recu = a + (r ? "+" : "-"); return true; };
                    autre.Ouvrir(); Win32.SendMessage(autre.Hwnd, Win32.WM_KEYDOWN, new IntPtr(ENTREE), IntPtr.Zero);
                    Egal("Eteindre-", recu, "boîte d'arrêt : une autre boîte lit le même choix");
                }
                Egal("Eteindre-|fermée", jouer(new[] { ESPACE, ESPACE, ENTREE }), "boîte d'arrêt : Espace deux fois rend le choix d'avant");
                // Un antivirus tient le fichier pendant que l'utilisateur recoche et éteint : l'arrêt attend l'écriture.
                Sauvegarde.Vider(5000);
                bool ecrit = false;
                boite.Executer = (a, r) => { ecrit = new List<string>(System.IO.File.ReadAllLines(reglages)).Contains("arret.rouvrir=1"); faits.Add(a + (r ? "+" : "-")); return true; };
                var tenu = System.IO.File.Open(reglages, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.Read);
                System.Threading.ThreadPool.QueueUserWorkItem(delegate { System.Threading.Thread.Sleep(120); tenu.Dispose(); });
                Egal("Eteindre+|fermée", jouer(new[] { ESPACE, ENTREE }), "boîte d'arrêt : recochée, elle sert aussitôt");
                Verifier(ecrit, "boîte d'arrêt : le choix est sur le disque avant l'arrêt de Windows");
                Egal("|fermée", jouer(new[] { GAUCHE, ECHAP }), "boîte d'arrêt : Échap ferme sans rien exécuter");
                Egal("|ouverte", jouer(new[] { 0x41, 0x70 }), "boîte d'arrêt : une autre touche ne fait rien");
                Egal("Eteindre+|fermée", jouer(new[] { ENTREE }), "boîte d'arrêt : rouverte, elle revient à « Éteindre »");
            }
            finally { boite.Dispose(); }
        }

        sealed class Receveur : Surface
        {
            public const int MESSAGE = Win32.WM_USER + 77;
            public int Recus;
            public Receveur() : base("Design.Essai.Lecture", false, false) { }
            protected override void Dessiner(Pinceau p) { }
            protected override IntPtr Message(int msg, IntPtr w, IntPtr l, ref bool traite)
            {
                if (msg == MESSAGE) { Recus++; traite = true; }
                return IntPtr.Zero;
            }
        }

        static void LectureHorsFil()
        {
            var fenetre = new Receveur();
            try
            {
                // Sans délai : une lecture, un message, un résultat pris une seule fois.
                int lus = 0;
                using (var l = new LectureAPart<int>(fenetre.Hwnd, Receveur.MESSAGE, () => Interlocked.Increment(ref lus), 0))
                {
                    l.Demander();
                    Attendre(() => fenetre.Recus == 1, 2000);
                    int r;
                    Verifier(fenetre.Recus == 1 && l.Prendre(out r) && r == 1, "lecture à part : un résultat, un message (" + fenetre.Recus + ")");
                    Verifier(!l.Prendre(out r), "lecture à part : le résultat ne se prend qu'une fois");
                }

                // Cinq demandes pendant une lecture bloquée n'en donnent qu'une de plus.
                fenetre.Recus = 0; lus = 0;
                var debloquer = new ManualResetEvent(false);
                using (var l = new LectureAPart<int>(fenetre.Hwnd, Receveur.MESSAGE, () => { int n = Interlocked.Increment(ref lus); debloquer.WaitOne(5000); return n; }, 0))
                {
                    l.Demander();
                    Attendre(() => Volatile.Read(ref lus) == 1, 2000);
                    for (int i = 0; i < 5; i++) l.Demander();
                    debloquer.Set();
                    Attendre(() => fenetre.Recus == 2, 3000);
                    Pomper(150);
                    int r;
                    Verifier(lus == 2 && fenetre.Recus == 2, "lecture à part : demandes pendant une lecture regroupées en une seule de plus (" + lus + " lectures, " + fenetre.Recus + " messages)");
                    Verifier(l.Prendre(out r) && r == 2, "lecture à part : le dernier résultat est gardé (" + r + ")");
                }

                // Avec un délai, une rafale donne une seule lecture.
                fenetre.Recus = 0; lus = 0;
                using (var l = new LectureAPart<int>(fenetre.Hwnd, Receveur.MESSAGE, () => Interlocked.Increment(ref lus), 120))
                {
                    for (int i = 0; i < 6; i++) { l.Demander(); Thread.Sleep(10); }
                    Attendre(() => fenetre.Recus >= 1, 2000);
                    Pomper(300);
                    Verifier(lus == 1 && fenetre.Recus == 1, "lecture à part : rafale regroupée par le calme (" + lus + " lecture(s))");
                }

                // Une erreur ne donne ni message ni résultat ; la demande suivante relit.
                fenetre.Recus = 0; lus = 0;
                using (var l = new LectureAPart<int>(fenetre.Hwnd, Receveur.MESSAGE, () => { if (Interlocked.Increment(ref lus) == 1) throw new InvalidOperationException("essai"); return 7; }, 0))
                {
                    l.Demander();
                    Attendre(() => Volatile.Read(ref lus) == 1, 2000);
                    Pomper(150);
                    int r;
                    Verifier(fenetre.Recus == 0 && !l.Prendre(out r), "lecture à part : une erreur ne rend aucun résultat");
                    l.Demander();
                    Attendre(() => fenetre.Recus == 1, 2000);
                    Verifier(l.Prendre(out r) && r == 7, "lecture à part : après une erreur, la demande suivante relit");
                }

                // Après Dispose, plus aucune lecture, même déjà en attente.
                fenetre.Recus = 0; lus = 0;
                var fin = new LectureAPart<int>(fenetre.Hwnd, Receveur.MESSAGE, () => Interlocked.Increment(ref lus), 80);
                fin.Demander();
                fin.Dispose();
                fin.Demander();
                Pomper(300);
                Verifier(lus == 0 && fenetre.Recus == 0, "lecture à part : rien n'est lu après Dispose (" + lus + ")");
            }
            finally { fenetre.Dispose(); }
        }
    }
}
