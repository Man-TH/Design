using System;
using System.Diagnostics;
using System.IO;

namespace Design.Natif
{
    // Suit la fenêtre au premier plan avec SetWinEventHook, hors processus : nom de l'application à afficher
    // et passage en plein écran.
    public sealed class ApplicationActive
    {
        const int OBJID_WINDOW = 0;
        public IntPtr Fenetre { get; private set; }
        public string Nom { get; private set; }
        public string Exe { get; private set; }
        public bool PleinEcran { get; private set; }
        // Zone de l'écran surveillée (celle de l'île) et fenêtre au premier plan qui la recouvre.
        public event Action Change;
        // L'ordre des fenêtres a changé pendant que le bureau est au premier plan.
        public event Action BureauReordonne;
        // L'Explorateur a donné le premier plan à sa barre cachée ; rend vrai si Design s'en charge.
        public Func<bool> BarreCachee;

        Win32.WinEventProc rappelPremierPlan, rappelPosition, rappelDisparition;
        IntPtr crochetPremierPlan, crochetPosition, crochetDisparition;
        int pidSuivi;

        // Nom montré quand aucune application n'est devant.
        public static readonly string Bureau = Langue.T("Bureau", "Desktop");

        public ApplicationActive() { Nom = Bureau; Exe = ""; }

        public void Demarrer()
        {
            // Windows annonce parfois au premier plan une fenêtre qui ne l'a pas encore. Si elle l'obtient
            // ensuite en se rattachant à la file d'entrée d'une autre, aucun événement ne suit. Quand la
            // fenêtre annoncée n'est pas celle du premier plan réel, on relit donc quelques fois, puis on
            // arrête.
            rappelPremierPlan = delegate(IntPtr hk, uint evt, IntPtr h, int obj, int enf, uint fil, uint t)
            {
                IntPtr p = Win32.GetForegroundWindow();
                Evaluer(p);
                if (h != IntPtr.Zero && h != p) Reverifier(h); else Arreter(ref relecture);
            };
            rappelPosition = delegate(IntPtr hk, uint evt, IntPtr h, int obj, int enf, uint fil, uint t)
            {
                if (obj == OBJID_WINDOW && h == Fenetre && h != IntPtr.Zero) RejugerPleinEcran();
            };
            // Une fenêtre qui se ferme ou se cache peut ne laisser personne au premier plan, donc aucun
            // événement : on relit, et on revient au bureau s'il n'y a rien. Si elle réapparaît (un jeu qui
            // change de mode d'affichage), on la reprend.
            rappelDisparition = delegate(IntPtr hk, uint evt, IntPtr h, int obj, int enf, uint fil, uint t)
            {
                // Win+D quand le bureau est déjà au premier plan : il passe devant toutes les fenêtres, widgets compris,
                // sans annonce de premier plan. Seul le nouvel ordre des fenêtres est annoncé, au nom de leur racine.
                if (evt == EVENT_OBJECT_REORDER) { if (Nom == Bureau && h == GetDesktopWindow() && BureauReordonne != null) BureauReordonne(); return; }
                if (obj != OBJID_WINDOW || h == IntPtr.Zero) return;
                IntPtr p = Win32.GetForegroundWindow();
                if (evt == EVENT_OBJECT_SHOW) { if (h == oubliee && p == h) Evaluer(h); return; }
                if (h != Fenetre) return;
                if (p == IntPtr.Zero || p == h) { oubliee = evt == EVENT_OBJECT_HIDE ? h : IntPtr.Zero; Oublier(); }
                else Evaluer(p);
            };
            crochetPremierPlan = Win32.SetWinEventHook(Win32.EVENT_SYSTEM_FOREGROUND, Win32.EVENT_SYSTEM_FOREGROUND, IntPtr.Zero,
                rappelPremierPlan, 0, 0, Win32.WINEVENT_OUTOFCONTEXT | Win32.WINEVENT_SKIPOWNPROCESS);
            Evaluer(Win32.GetForegroundWindow());
        }

        // ---------- relectures après une annonce de premier plan sans effet ----------

        public static readonly uint[] DelaisRelecture = { 100, 400, 1500 };   // ms, chacun compté depuis le précédent
        delegate void ProcMinuterie(IntPtr h, int msg, IntPtr id, uint temps);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SetTimer(IntPtr h, IntPtr id, uint ms, ProcMinuterie f);
        ProcMinuterie rappelRelecture;
        IntPtr relecture;
        IntPtr annoncee;
        int rangRelecture;

        void Reverifier(IntPtr h)
        {
            annoncee = h; rangRelecture = 0;
            Armer();
        }

        void Armer()
        {
            Arreter(ref relecture);
            if (rangRelecture >= DelaisRelecture.Length) return;
            if (rappelRelecture == null) rappelRelecture = delegate(IntPtr h, int msg, IntPtr id, uint temps)
            {
                Arreter(ref relecture);
                IntPtr p = Win32.GetForegroundWindow();
                if (p != Fenetre) Evaluer(p);
                rangRelecture++;
                if (p != annoncee) Armer();
            };
            relecture = SetTimer(IntPtr.Zero, IntPtr.Zero, DelaisRelecture[rangRelecture], rappelRelecture);
        }

        static void Arreter(ref IntPtr minuterie)
        {
            if (minuterie != IntPtr.Zero) { Win32.KillTimer(IntPtr.Zero, minuterie); minuterie = IntPtr.Zero; }
        }

        public void Arreter()
        {
            Arreter(ref relecture);
            if (crochetPremierPlan != IntPtr.Zero) Win32.UnhookWinEvent(crochetPremierPlan);
            if (crochetPosition != IntPtr.Zero) Win32.UnhookWinEvent(crochetPosition);
            if (crochetDisparition != IntPtr.Zero) Win32.UnhookWinEvent(crochetDisparition);
            crochetPremierPlan = crochetPosition = crochetDisparition = IntPtr.Zero;
        }

        const uint EVENT_OBJECT_DESTROY = 0x8001, EVENT_OBJECT_SHOW = 0x8002, EVENT_OBJECT_HIDE = 0x8003, EVENT_OBJECT_REORDER = 0x8004;
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetDesktopWindow();
        IntPtr oubliee;

        void Oublier()
        {
            if (PleinEcran) Journal.Info("Plein écran : non (fenêtre fermée ou cachée)");
            bool change = Nom != Bureau || PleinEcran;
            Fenetre = IntPtr.Zero; Nom = Bureau; Exe = ""; PleinEcran = false;
            if (change) Annoncer();
        }

        void Evaluer(IntPtr h)
        {
            if (h == IntPtr.Zero) return;
            int pid; Win32.GetWindowThreadProcessId(h, out pid);
            if (pid == Process.GetCurrentProcess().Id) return;   // nos menus ne changent pas l'application active
            string classe = Win32.Classe(h);
            if (classe == "Shell_TrayWnd" && BarreCachee != null && BarreCachee()) return;
            string chemin = Win32.CheminProcessus(pid);
            string exe = chemin == null ? "" : Path.GetFileName(chemin).ToLowerInvariant();
            bool bureau = EstBureau(classe);
            bool plein = !bureau && Couvre(h, exe);
            string nom = bureau ? Bureau : NomConnu(chemin, exe);
            SuivrePosition(pid);
            bool change = h != Fenetre || nom != Nom || plein != PleinEcran;
            Fenetre = h; Nom = nom; Exe = bureau ? "" : exe; PleinEcran = plein;
            if (change) Annoncer();
        }

        // Une fenêtre qu'on déplace annonce sa position des dizaines de fois par seconde : ni son nom ni son programme
        // n'ont changé, on ne relit que le plein écran.
        void RejugerPleinEcran()
        {
            bool plein = Nom != Bureau && Couvre(Fenetre, Exe);
            if (plein == PleinEcran) return;
            PleinEcran = plein;
            Annoncer();
        }

        bool Couvre(IntPtr h, string exe)
        {
            Win32.RECT r; Win32.GetWindowRect(h, out r);
            long style = (long)Win32.GetWindowLongPtr(h, Win32.GWL_STYLE);
            bool plein = EstPleinEcran(r, Win32.EcranPrincipal(), Win32.Montree(h), Win32.IsZoomed(h), style, Win32.GetProp(h, "NonRudeHWND") != IntPtr.Zero);
            if (plein != PleinEcran) Journal.Info("Plein écran : " + (plein ? "oui (" + exe + " " + r + " style " + style.ToString("X8") + ")" : "non (" + exe + ")"));
            return plein;
        }

        // Le nom d'un programme se lit dans son fichier : une fois par programme suffit.
        static readonly System.Collections.Generic.Dictionary<string, string> noms = new System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public static string NomConnu(string chemin, string exe)
        {
            string n;
            if (chemin == null) return NomAffiche(null, exe);
            if (!noms.TryGetValue(chemin, out n)) { n = NomAffiche(chemin, exe); noms[chemin] = n; }
            return n;
        }

        // La position n'est suivie que pour le processus au premier plan : un seul abonnement à la fois.
        void SuivrePosition(int pid)
        {
            if (pid == pidSuivi) return;
            if (crochetPosition != IntPtr.Zero) Win32.UnhookWinEvent(crochetPosition);
            if (crochetDisparition != IntPtr.Zero) Win32.UnhookWinEvent(crochetDisparition);
            pidSuivi = pid;
            crochetPosition = Win32.SetWinEventHook(Win32.EVENT_OBJECT_LOCATIONCHANGE, Win32.EVENT_OBJECT_LOCATIONCHANGE, IntPtr.Zero,
                rappelPosition, pid, 0, Win32.WINEVENT_OUTOFCONTEXT);
            // Fermeture, apparition, masquage et ordre des fenêtres de l'application suivie.
            crochetDisparition = Win32.SetWinEventHook(EVENT_OBJECT_DESTROY, EVENT_OBJECT_REORDER, IntPtr.Zero,
                rappelDisparition, pid, 0, Win32.WINEVENT_OUTOFCONTEXT);
        }

        // ---------- règles ----------

        // Deux rectangles se croisent s'ils partagent au moins un pixel ; un rectangle vide ne croise rien.
        void Annoncer()
        {
            if (Change == null) return;
            long debut = System.Diagnostics.Stopwatch.GetTimestamp();
            Change();
            Journal.SiLent(debut, "changement d'application (" + Nom + ")", 0);
        }

        public static bool EstBureau(string classe)
        {
            return classe == "Progman" || classe == "WorkerW" || classe == "Shell_TrayWnd" || classe == "Shell_SecondaryTrayWnd";
        }

        // Plein écran (jeu, vidéo, présentation, F11) : la fenêtre couvre tout l'écran de la barre. Deux
        // exceptions : une fenêtre agrandie sans barre de titre, que Windows étend à tout l'écran mais qui
        // garde son cadre redimensionnable (un vrai plein écran le retire), et une fenêtre marquée
        // « NonRudeHWND », la convention de la barre des tâches pour ne pas être traitée comme un plein écran.
        public static bool EstPleinEcran(Win32.RECT f, Win32.RECT ecran, bool montree, bool agrandie, long style, bool nonEnvahissante)
        {
            if (!montree || nonEnvahissante) return false;
            if (agrandie && (style & Win32.WS_THICKFRAME) != 0) return false;
            return CouvreEcran(f, ecran);
        }

        public static bool CouvreEcran(Win32.RECT f, Win32.RECT ecran)
        {
            return f.Left <= ecran.Left && f.Top <= ecran.Top && f.Right >= ecran.Right && f.Bottom >= ecran.Bottom;
        }

        public static string NomAffiche(string chemin, string exe)
        {
            string description = null;
            try { if (chemin != null) description = FileVersionInfo.GetVersionInfo(chemin).FileDescription; }
            catch (Exception) { }
            return NomDepuis(description, exe);
        }

        // « Microsoft Excel » devient « Excel », « Explorateur Windows » devient « Explorateur ». Sans
        // description, on prend le nom du fichier, avec une majuscule.
        public static string NomDepuis(string description, string exe)
        {
            string n = (description ?? "").Trim();
            if (n.StartsWith("Microsoft ", StringComparison.Ordinal) && n.Length > 10) n = n.Substring(10);
            if (n.EndsWith(" Windows", StringComparison.Ordinal) && n.Length > 8) n = n.Substring(0, n.Length - 8);
            if (n.Length == 0)
            {
                n = Path.GetFileNameWithoutExtension(exe ?? "");
                if (n.Length > 0) n = char.ToUpperInvariant(n[0]) + n.Substring(1);
            }
            return n.Length == 0 ? "Application" : n;
        }
    }
}
