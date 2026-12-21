using System;
using System.Collections.Generic;
using Design.Interface;
using Design.Natif;

namespace Design.Widgets
{
    // Saisie d'un calcul, ouverte au-dessus du widget. Le résultat s'affiche pendant la frappe ; Entrée le
    // garde et le copie, Échap ferme.
    public sealed class VoletCalcul : Volet
    {
        const int WM_CHAR = 0x0102, VK_BACK = 0x08, VK_RETURN = 0x0D, VK_ESCAPE = 0x1B, L = 340, H = 96;
        string saisie = "";
        Saisie frappe;
        public Action<string, string> Garde;   // calcul, résultat

        public VoletCalcul() : base("Design.Calcul") { }

        protected override float Rayon { get { return Theme.WidgetRayon; } }

        public void Ouvrir(int x, int y) { frappe.Reinitialiser(); saisie = ""; OuvrirVolet(x, y, L, H, null); }

        string Resultat() { var v = Calculs.Evaluer(saisie); return v == null ? "" : "= " + Calculs.Ecrire(v.Value); }

        protected override IntPtr Message(int msg, IntPtr w, IntPtr l, ref bool traite)
        {
            if (msg != WM_CHAR) return IntPtr.Zero;
            traite = true;
            string c = frappe.Recevoir((char)(long)w);
            if (c != null && saisie.Length + c.Length <= 80) { saisie += c; Redessiner(); }
            return IntPtr.Zero;
        }

        protected override void Touche(int vk)
        {
            frappe.Reinitialiser();
            if (vk == VK_ESCAPE) { Fermer(); return; }
            if (vk == VK_BACK && saisie.Length > 0) { saisie = Texte.SansDernier(saisie); Redessiner(); return; }
            if (vk == VK_RETURN)
            {
                var v = Calculs.Evaluer(saisie);
                if (v == null) return;
                string r = Calculs.Ecrire(v.Value);
                PressePapiers.Ecrire(Hwnd, r);
                if (Garde != null) Garde(saisie, r);
                saisie = ""; Redessiner();
            }
        }

        protected override void DessinerContenu(Pinceau p)
        {
            var c = Cadre;
            float g = c.G + 18, d = c.D - 18;
            p.Ecrire(saisie.Length == 0 ? Langue.T("Calcul ou conversion (12 km en mi)", "Calculate or convert (12 km to mi)") : Pinceau.Tronquer(saisie, Theme.CalculSaisie, d - g, true), new RectF(g, c.H + 16, d, c.H + 44), Theme.CalculSaisie, saisie.Length == 0 ? Theme.Texte2 : Theme.Texte);
            p.Ecrire(Resultat(), new RectF(g, c.H + 48, d, c.H + 80), Theme.CalculResultat, Theme.Texte, DirectWrite.ALIGNE_FIN, true);
        }
    }

    // Calculs et conversions. L'historique est gardé dans « calcul.historique ».
    public sealed class Calculatrice : Widget
    {
        const int MAX = 3;
        readonly VoletCalcul volet = new VoletCalcul();
        internal readonly List<KeyValuePair<string, string>> historique = new List<KeyValuePair<string, string>>();

        public Calculatrice()
        {
            volet.Garde = (calcul, r) =>
            {
                historique.Insert(0, new KeyValuePair<string, string>(calcul, r));
                while (historique.Count > MAX) historique.RemoveAt(historique.Count - 1);
                var t = new List<string>();
                foreach (var h in historique) t.Add(h.Key.Replace("␞", " ") + "␞" + h.Value);
                Reglages.Ecrire("calcul.historique", string.Join("␟", t));
                Change();
            };
            foreach (var e in Reglages.Texte("calcul.historique", "").Split(new[] { '␟' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var p = e.Split('␞');
                if (p.Length == 2) historique.Add(new KeyValuePair<string, string>(p[0], p[1]));
            }
        }

        public override string Cle { get { return "calcul"; } }
        public override string Nom { get { return Langue.T("Calculs", "Calculator"); } }
        public override Action Ouvrir { get { return OuvrirSaisie; } }
        void OuvrirSaisie()
        {
            Win32.POINT c; Win32.GetCursorPos(out c);
            volet.Ouvrir(c.X - 40, c.Y + 12);
        }

        public override void Relire(DateTime t) { }

        public static readonly string[] Exemples = { Langue.T("12 km en mi", "12 km to mi"), Langue.T("15 % de 240", "15% of 240") };

        // Un ruban de calcul : le calcul à gauche, son résultat dans la colonne de droite, le dernier en bas
        // et en grand. Un clic sur un résultat le copie. Sans historique, deux exemples en gris.
        public override void Peindre(Scene s)
        {
            var orange = Theme.Orange;
            s.Fond(new Couleur(0x1C, 0x1C, 0x1E, .9f), new Couleur(0x06, 0x06, 0x07, .94f), 0);
            s.Halo(1, 1, .6f, .8f, orange.Opacite(.12f));
            s.Texte(Langue.T("CALCULS", "CALCULATOR"), s.G, s.H - 2, 100, Theme.WidgetLegendeGras, orange);
            s.BoutonRond("nouveau", s.D - 11, s.H + 5, 11, "=", OuvrirSaisie, orange, Scene.Nuance(orange, .2f), Theme.Texte, Theme.WidgetGras);
            float colonne = s.D - 112;
            s.P.Remplir(new RectF(colonne, s.H + 20, colonne + 1, s.Cadre.B), Theme.Texte.Opacite(.10f));
            bool exemples = historique.Count == 0;
            var lignes = new List<KeyValuePair<string, string>>();
            if (exemples)
                foreach (var e in Exemples) { var v = Calculs.Evaluer(e); lignes.Add(new KeyValuePair<string, string>(e, v == null ? "" : Calculs.Ecrire(v.Value))); }
            else for (int i = historique.Count - 1; i >= 0; i--) lignes.Add(historique[i]);   // du plus ancien au plus récent
            // Du bas vers le haut : la dernière ligne en grand, puis les précédentes.
            float y = exemples ? s.H + 22 : s.B;
            if (exemples)
            {
                foreach (var l in lignes)
                {
                    s.Texte(l.Key, s.G, y, colonne - s.G - 8, Theme.WidgetTexte, Theme.Texte3);
                    s.Texte(Calculs.Lisible(l.Value), colonne + 8, y, s.D - colonne - 8, Theme.WidgetGras, Theme.Texte3, DirectWrite.ALIGNE_FIN);
                    y += 20;
                }
                s.Consigne(new RectF(s.G, y + 4, colonne - 8, s.B), orange, Langue.T("Calcul ou conversion", "Calculate or convert"), Langue.T("Cliquer pour taper", "Click to type"), null, null);
                return;
            }
            for (int i = lignes.Count - 1; i >= 0; i--)
            {
                bool dernier = i == lignes.Count - 1;
                var police = dernier ? Theme.WidgetGrand : Theme.WidgetGras;
                float h = dernier ? 36 : 20;
                y -= h;
                if (y < s.H + 18) break;
                string r = lignes[i].Value;
                s.Ecrire(lignes[i].Key, new RectF(s.G, y + (dernier ? 14 : 2), colonne - 8, y + h), Theme.WidgetTexte, dernier ? Theme.Texte2 : Theme.Texte3);
                s.Ecrire(Calculs.Lisible(r), new RectF(colonne + 8, y, s.D, y + h), police, dernier ? orange : Theme.Texte2, DirectWrite.ALIGNE_FIN);
                s.Zone("r" + i + ":" + r, new RectF(colonne, y, s.D, y + h), delegate { PressePapiers.Ecrire(s.Fenetre, r); });
            }
        }
    }
}
