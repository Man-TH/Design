using System;
using System.Collections.Generic;
using System.Numerics;
using Design.Interface;
using Windows.UI.Composition;
using Teinte = Windows.UI.Color;

namespace Design.Natif
{
    // Tout ce qui entoure le contenu d'une carte : ombre, fond, atmosphère, liseré, lumière sous la souris. Windows le
    // compose et l'anime dans son propre processus. Design ne paie que la description, quand elle change.
    public sealed class Decor : IDisposable
    {
        const float REPOS = 1.2f;            // épaisseur du liseré éclairé
        const int LUMIERE = 170;             // rayon de la lumière sous la souris
        readonly Compositor c;
        readonly ContainerVisual sous, dessus;   // sous le verre, et sur le verre
        LayerVisual porteur; DropShadow ombre; SpriteVisual corps;
        ContainerVisual fond, scene; ShapeVisual bords; SpriteVisual lumiere;
        CompositionRadialGradientBrush pinceauLumiere, pinceauBord;
        CompositionRoundedRectangleGeometry coupe, tour;
        readonly List<IDisposable> jetables = new List<IDisposable>();
        readonly List<Action> vies = new List<Action>();
        string posee = "";
        float l, h, rayon;

        // Un volet peint lui-même son bord de verre.
        public bool Lisere { set { bords.IsVisible = value; } }

        internal Decor(Compositor compositeur, ContainerVisual sous, ContainerVisual dessus)
        {
            c = compositeur; this.sous = sous; this.dessus = dessus;
            Batir();
        }

        internal static Teinte Vers(Couleur v)
        {
            return Teinte.FromArgb(Octet(v.A), Octet(v.R), Octet(v.G), Octet(v.B));
        }
        static byte Octet(float v) { return (byte)Math.Max(0, Math.Min(255, Math.Round(v * 255))); }

        void Batir()
        {
            corps = c.CreateSpriteVisual(); corps.Brush = c.CreateColorBrush(Teinte.FromArgb(255, 0, 0, 0));
            corps.Clip = c.CreateGeometricClip(c.CreateRoundedRectangleGeometry());
            porteur = c.CreateLayerVisual(); porteur.Children.InsertAtTop(corps);
            ombre = c.CreateDropShadow(); ombre.SourcePolicy = CompositionDropShadowSourcePolicy.InheritFromVisualContent;
            porteur.Shadow = ombre;
            sous.Children.InsertAtBottom(porteur);

            coupe = c.CreateRoundedRectangleGeometry(); tour = c.CreateRoundedRectangleGeometry();
            fond = c.CreateContainerVisual(); fond.Clip = c.CreateGeometricClip(coupe);
            scene = c.CreateContainerVisual();
            lumiere = c.CreateSpriteVisual(); lumiere.Opacity = 0;
            pinceauLumiere = Radial(new Couleur(255, 255, 255, .11f), LUMIERE); lumiere.Brush = pinceauLumiere;
            fond.Children.InsertAtTop(scene); fond.Children.InsertAtTop(lumiere);
            jauges = new Jauges(c); fond.Children.InsertAtTop(jauges.Visuel);

            bords = c.CreateShapeVisual();
            var lisere = c.CreateSpriteShape(tour); lisere.StrokeThickness = 1;
            var degrade = c.CreateLinearGradientBrush(); degrade.EndPoint = new Vector2(0, 1);
            degrade.ColorStops.Add(c.CreateColorGradientStop(0, Vers(Theme.WidgetLisereHaut)));
            degrade.ColorStops.Add(c.CreateColorGradientStop(1, Vers(Theme.WidgetLisereBas)));
            lisere.StrokeBrush = degrade; bords.Shapes.Add(lisere);
            var vif = c.CreateSpriteShape(tour); vif.StrokeThickness = REPOS;
            pinceauBord = Radial(new Couleur(255, 255, 255, .85f), LUMIERE * .8f); vif.StrokeBrush = pinceauBord;
            contourVif = c.CreateShapeVisual(); contourVif.Opacity = 0; contourVif.Shapes.Add(vif);
            foreach (var v in new Visual[] { fond, bords, contourVif }) dessus.Children.InsertAtTop(v);
        }
        ShapeVisual contourVif;
        Jauges jauges;

        CompositionRadialGradientBrush Radial(Couleur v, float rayon)
        {
            var b = c.CreateRadialGradientBrush();
            b.MappingMode = CompositionMappingMode.Absolute; b.EllipseRadius = new Vector2(rayon, rayon);
            for (int i = 0; i < 5; i++) b.ColorStops.Add(c.CreateColorGradientStop(i / 4f, Vers(v.Opacite(Fond.Chute(i / 4f)))));
            return b;
        }

        // Taille et rayon de la carte.
        public void Tailler(float l, float h, float rayon, Couleur ombreCouleur, float flou, float decalage)
        {
            if (l == this.l && h == this.h && rayon == this.rayon && flou == ombreFlou && decalage == ombreDecalage && ombreCouleur.A == ombreForce) return;
            this.l = l; this.h = h; this.rayon = rayon; posee = "";
            var t = new Vector2(l, h);
            // Un pixel en dedans : le bord adouci du verre ne doit pas laisser voir le noir.
            corps.Offset = new Vector3(1, 1, 0); corps.Size = new Vector2(l - 2, h - 2);
            var g = (CompositionRoundedRectangleGeometry)((CompositionGeometricClip)corps.Clip).Geometry;
            g.Size = corps.Size; g.CornerRadius = new Vector2(rayon - 1, rayon - 1);
            porteur.Size = t;
            ombre.Color = Vers(new Couleur(0, 0, 0, 1f)); ombreForce = ombreCouleur.A; ombreFlou = flou; ombreDecalage = decalage;
            ombre.Opacity = ombreForce; ombre.BlurRadius = flou; ombre.Offset = new Vector3(0, decalage, 0);
            fond.Size = scene.Size = lumiere.Size = bords.Size = contourVif.Size = jauges.Visuel.Size = t;
            coupe.Size = t; coupe.CornerRadius = new Vector2(rayon, rayon);
            tour.Offset = new Vector2(.5f, .5f); tour.Size = new Vector2(l - 1, h - 1); tour.CornerRadius = new Vector2(rayon - .5f, rayon - .5f);
        }
        float ombreForce, ombreFlou, ombreDecalage;

        public void Poser(Fond f)
        {
            jauges.Poser(f.Jauges);
            string s = f.Signature;
            if (s == posee) return;
            posee = s;
            Vider();
            foreach (var d in f.Couches) Ajouter(d);
            Atmosphere.Poser(this, f, l, h);
            if (f.Ambiance != Ambiance.Aucune) Vivre();
        }

        void Vider()
        {
            scene.Children.RemoveAll();
            foreach (var j in jetables) j.Dispose();
            jetables.Clear(); vies.Clear();
        }

        void Ajouter(Fond.Couche d)
        {
            CompositionGradientBrush b;
            if (d.Radiale)
            {
                var r = c.CreateRadialGradientBrush();
                r.EllipseCenter = new Vector2(d.X0, d.Y0); r.EllipseRadius = new Vector2(d.X1, d.Y1); b = r;
            }
            else
            {
                var r = c.CreateLinearGradientBrush();
                r.StartPoint = new Vector2(d.X0, d.Y0); r.EndPoint = new Vector2(d.X1, d.Y1); b = r;
            }
            b.MappingMode = CompositionMappingMode.Absolute;
            for (int i = 0; i < d.Couleurs.Length; i++) b.ColorStops.Add(c.CreateColorGradientStop(d.Positions[i], Vers(d.Couleurs[i])));
            var v = c.CreateSpriteVisual(); v.Size = new Vector2(l, h); v.Brush = b;
            scene.Children.InsertAtTop(v); jetables.Add(v); jetables.Add(b);
        }

        // ---------- pièces de l'atmosphère ----------

        internal Compositor Compositeur { get { return c; } }

        // Pastille douce, ou trait fondu vers le haut quand elle est étroite.
        internal SpriteVisual Lueur(float x, float y, float l, float h, Couleur t, bool trait)
        {
            CompositionGradientBrush b;
            if (trait)
            {
                var r = c.CreateLinearGradientBrush(); r.EndPoint = new Vector2(0, 1); b = r;
                b.ColorStops.Add(c.CreateColorGradientStop(0, Vers(t.Opacite(0)))); b.ColorStops.Add(c.CreateColorGradientStop(1, Vers(t)));
            }
            else
            {
                b = c.CreateRadialGradientBrush();
                for (int i = 0; i < 5; i++) b.ColorStops.Add(c.CreateColorGradientStop(i / 4f, Vers(t.Opacite(Fond.Chute(i / 4f)))));
            }
            var v = c.CreateSpriteVisual(); v.Size = new Vector2(l, h); v.Offset = new Vector3(x, y, 0); v.CenterPoint = new Vector3(l / 2, h / 2, 0); v.Brush = b;
            scene.Children.InsertAtTop(v); jetables.Add(v); jetables.Add(b);
            return v;
        }

        // Rejoue le mouvement à chaque réveil. Il part de l'image au repos et y revient : rien ne saute.
        internal void Animer(Action depart) { vies.Add(depart); }

        // ---------- vie ----------

        // Anime l'atmosphère quelques secondes. Elle s'arrête d'elle-même : un bureau laissé seul ne consomme rien.
        public void Vivre()
        {
            if (!Mouvement.Permis) return;
            foreach (var v in vies) v();
        }

        public void Eclairer(float x, float y) { pinceauLumiere.EllipseCenter = pinceauBord.EllipseCenter = new Vector2(x, y); }

        // Souris entrée ou sortie, carte saisie ou posée.
        public void Attention(bool survol, bool saisie)
        {
            Glisser(lumiere, "Opacity", survol ? 1 : 0, survol ? 120 : 260);
            Glisser(contourVif, "Opacity", survol ? 1 : 0, survol ? 120 : 260);
            Glisser(ombre, "BlurRadius", ombreFlou * (saisie ? 1.6f : 1), 180);
            Glisser(ombre, "Opacity", Math.Min(1, ombreForce * (saisie ? 1.5f : survol ? 1.2f : 1)), 180);
        }

        void Glisser(CompositionObject o, string propriete, float vers, int ms)
        {
            var a = c.CreateScalarKeyFrameAnimation();
            a.InsertKeyFrame(1, vers, c.CreateCubicBezierEasingFunction(new Vector2(.2f, 0), new Vector2(0, 1)));
            a.Duration = TimeSpan.FromMilliseconds(Mouvement.Permis ? ms : 1);
            o.StartAnimation(propriete, a);
        }

        public void Dispose()
        {
            Vider(); jauges.Dispose();
            foreach (var v in new Visual[] { fond, bords, contourVif, porteur }) v.Dispose();
        }
    }
}
