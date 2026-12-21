using System;
using System.Collections.Generic;
using Design.Interface;
using Design.Natif;

namespace Design.Widgets
{
    // Carte qui suit le curseur quand on glisse un widget depuis la galerie. Transparente à la souris, pour
    // que la galerie garde le geste.
    public sealed class FantomeWidget : Surface
    {
        Widget widget;
        Format format;
        RectF cadre;
        int marge;

        public FantomeWidget() : base("Design.WidgetGlisse", false, true, true) { }

        public void Montrer(Widget w, Format f, int x, int y)
        {
            widget = w; format = f; marge = OmbreCarte.Marge;
            int l = (int)Grille.Largeur(f), h = (int)Grille.Hauteur(f);
            cadre = new RectF(marge, marge, marge + l, marge + h);
            Placer(x - marge, y - marge, l + 2 * marge, h + 2 * marge + Theme.WidgetOmbreDecalage);
            if (!Visible) Afficher(false); else RemettreDevant();
        }

        public void Suivre(int x, int y) { Deplacer(x - marge, y - marge); }

        // Place de la carte à l'écran, sans l'ombre.
        public Win32.RECT Carte
        {
            get { return new Win32.RECT(X + marge, Y + marge, X + marge + (int)(cadre.D - cadre.G), Y + marge + (int)(cadre.B - cadre.H)); }
        }

        protected override float RayonVerre { get { return Theme.WidgetRayon; } }
        protected override void FormesVerre(List<RectF> formes) { formes.Add(cadre); }

        protected override void Dessiner(Pinceau p)
        {
            var w = widget;
            if (w == null) return;
            p.Ombre(cadre, Theme.WidgetRayon, Theme.WidgetOmbreDecalage, Theme.WidgetOmbreFlou, Theme.WidgetOmbre);
            var s = new Scene(p, cadre, format, w.Cle, c => false, (c, z, a) => { });
            s.Commencer();
            try { w.Peindre(s); }
            catch (Exception e) { Journal.Erreur("Widget " + w.Cle + " : " + e.Message); }
            s.Finir();
        }
    }
}
