using System;
using Design.Interface;
using Design.Natif;

namespace Design.Barre
{
    // Panneau des icônes de notification. Les clics sont transmis à l'application ; le nom de l'icône
    // survolée s'affiche en bas.
    public sealed class PanneauNotification : Volet
    {
        const int CELLULE = 32, ICONE = 16, MARGE = 8, LIGNE_BULLE = 26, PAR_LIGNE = 8;
        readonly ZoneNotification zone;
        string bulle = "";
        int ancreDroite, ancreHaut;
        Action fermeture;

        internal override string NomLu { get { return Langue.T("Icônes de notification", "Notification icons"); } }

        public PanneauNotification(ZoneNotification zone) : base("Design.Notifications")
        {
            this.zone = zone;
            zone.Change += Suivre;
        }

        public void Ouvrir(int droite, int haut, Action quandFerme)
        {
            zone.Nettoyer();
            Journal.Info("Notifications : " + Visibles() + " icône(s) visible(s) sur " + zone.Icones.Count);
            ancreDroite = droite; ancreHaut = haut; fermeture = quandFerme;
            bulle = "";
            Disposer();
        }

        void Disposer()
        {
            int l, h;
            Taille(Visibles(), out l, out h);
            OuvrirVolet(ancreDroite - l, ancreHaut, l, h, fermeture);
        }

        // Taille pour n icônes, PAR_LIGNE par ligne, une ligne au moins.
        public static void Taille(int visibles, out int l, out int h)
        {
            int n = Math.Max(1, visibles);
            int colonnes = Math.Min(n, PAR_LIGNE), lignes = (n + PAR_LIGNE - 1) / PAR_LIGNE;
            l = Math.Max(colonnes * CELLULE + MARGE * 2, 220); h = lignes * CELLULE + MARGE * 2 + LIGNE_BULLE;
        }

        // Une application a changé ses icônes pendant que le panneau est ouvert : il se met à jour.
        void Suivre()
        {
            if (!Ouvert) return;
            int l, h;
            Taille(Visibles(), out l, out h);
            if (l != (int)Cadre.D || h != (int)Cadre.B) Disposer(); else Redessiner();
        }

        int Visibles() { int n = 0; foreach (var i in zone.Icones) if (!i.Cachee) n++; return n; }

        protected override void Touche(int vk) { if (vk == 0x1B) Fermer(); }

        // ---------- menu d'une application ouvert par un clic droit ----------

        // Après un clic droit, l'application passe au premier plan pour montrer son menu. Le panneau reste
        // ouvert derrière et se ferme quand elle ouvre une vraie fenêtre ou qu'on passe ailleurs.
        int pidMenu;
        Win32.WinEventProc rappelPremierPlan;
        IntPtr crochet;

        void Transmettre(IconeNotification icone, bool droit, int x, int y)
        {
            if (droit)
            {
                int pid; Win32.GetWindowThreadProcessId(icone.Hwnd, out pid);
                pidMenu = pid;
                if (crochet == IntPtr.Zero)
                {
                    if (rappelPremierPlan == null)
                        rappelPremierPlan = delegate(IntPtr hk, uint evt, IntPtr h, int obj, int enf, uint fil, uint t) { Juger(h); };
                    crochet = Win32.SetWinEventHook(Win32.EVENT_SYSTEM_FOREGROUND, Win32.EVENT_SYSTEM_FOREGROUND, IntPtr.Zero,
                                                    rappelPremierPlan, 0, 0, Win32.WINEVENT_OUTOFCONTEXT);
                }
            }
            ZoneNotification.Cliquer(icone, droit, x, y);
        }

        void Juger(IntPtr h)
        {
            if (!Ouvert || pidMenu == 0) return;
            int pid = 0; if (h != IntPtr.Zero) Win32.GetWindowThreadProcessId(h, out pid);
            bool garder = GarderPourMenu(pidMenu, h == IntPtr.Zero, h == Hwnd, pid,
                                         h != IntPtr.Zero && Fenetres.DeLaBarre(h),
                                         h != IntPtr.Zero && ApplicationActive.EstBureau(Win32.Classe(h)));
            if (garder) return;
            Journal.Info("Notifications : panneau fermé après le menu (premier plan : " + Win32.Classe(h) + ", processus " + pid + ")");
            Fermer();
        }

        // Le panneau reste ouvert si le premier plan est lui-même, personne, ou une fenêtre de l'application
        // cliquée qui n'est pas dans la barre des tâches. Il se ferme dans tous les autres cas.
        public static bool GarderPourMenu(int pidMenu, bool aucune, bool panneau, int pid, bool vraieFenetre, bool bureau)
        {
            if (panneau || aucune) return true;
            return pidMenu != 0 && pid == pidMenu && !vraieFenetre && !bureau;
        }

        void Decrocher()
        {
            pidMenu = 0;
            if (crochet != IntPtr.Zero) { Win32.UnhookWinEvent(crochet); crochet = IntPtr.Zero; }
        }

        protected override void Desactivee()
        {
            if (pidMenu == 0) { Fermer(); return; }
            Juger(Win32.GetForegroundWindow());
        }

        // Un clic dans le panneau lui rend le focus : la règle ordinaire revient.
        protected override IntPtr Message(int msg, IntPtr w, IntPtr l, ref bool traite)
        {
            if (msg == Win32.WM_ACTIVATE && ((long)w & 0xFFFF) != Win32.WA_INACTIVE) Decrocher();
            return IntPtr.Zero;
        }

        protected override void AvantFermeture() { Decrocher(); }

        protected override void SurvolChange(string cle)
        {
            bulle = "";
            if (cle == null) return;
            int k = int.Parse(cle.Substring(1)), v = 0;
            foreach (var i in zone.Icones) { if (i.Cachee) continue; if (v++ == k) { bulle = i.Bulle; break; } }
        }

        protected override void DessinerContenu(Pinceau p)
        {
            int k = 0;
            foreach (var i in zone.Icones)
            {
                if (i.Cachee) continue;
                float x = Cadre.G + MARGE + (k % PAR_LIGNE) * CELLULE, y = Cadre.H + MARGE + (k / PAR_LIGNE) * CELLULE;
                var c = new RectF(x, y, x + CELLULE, y + CELLULE);
                string cle = "i" + k;
                if (EstSurvolee(cle)) p.RemplirArrondi(c, Theme.ItemRayon, Theme.Survol);
                float o = (CELLULE - ICONE) / 2f;
                p.Image(i.Image, new RectF(x + o, y + o, x + o + ICONE, y + o + ICONE), 1f);
                var icone = i;
                int cx = X + (int)(x + CELLULE / 2), cy = Y + (int)(y + CELLULE / 2);
                // Il faut donner à l'application le droit de passer au premier plan avant de transmettre le
                // clic, et tant que le panneau l'a encore. Sinon SetForegroundWindow échoue et les
                // applications Electron et Chromium abandonnent leur menu.
                DeclarerZone(cle, c, delegate { Transmettre(icone, false, cx, cy); },
                                     delegate { Transmettre(icone, true, cx, cy); }, icone);
                k++;
            }
            string texte = k == 0 ? Langue.T("Aucune icône pour l’instant", "No icons right now") : bulle;
            var zoneTexte = new RectF(Cadre.G + MARGE + 4, Cadre.B - LIGNE_BULLE - 4, Cadre.D - MARGE - 4, Cadre.B - 4);
            if (!string.IsNullOrEmpty(texte)) p.Ecrire(texte.Replace("\n", " "), zoneTexte, Theme.Raccourci, Theme.Texte2);
        }
    }
}
