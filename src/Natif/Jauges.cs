using System;
using System.Collections.Generic;
using System.Numerics;
using Design.Interface;
using Windows.UI.Composition;

namespace Design.Natif
{
    // Barres et anneaux d'une carte. Une valeur qui change ne redessine rien : Windows allonge ou raccourcit le trait.
    sealed class Jauges : IDisposable
    {
        const float SEUIL = .015f;   // en dessous, l'œil ne suit pas un glissement : la valeur se pose d'un coup
        const int DUREE_MS = 420;

        sealed class Trace { public Fond.Jauge Vue; public CompositionGeometry Forme; public CompositionSpriteShape Piste, Part; }

        readonly Compositor c;
        readonly List<Trace> traces = new List<Trace>();
        public readonly ShapeVisual Visuel;

        public Jauges(Compositor c) { this.c = c; Visuel = c.CreateShapeVisual(); }

        public void Poser(IList<Fond.Jauge> l)
        {
            while (traces.Count > l.Count) Retirer(traces.Count - 1);
            for (int i = 0; i < l.Count; i++)
            {
                if (i < traces.Count && traces[i].Vue.MemeDessin(l[i])) { Aller(traces[i], traces[i].Vue.Part, l[i]); continue; }
                float avant = i < traces.Count ? traces[i].Vue.Part : 0;
                // Une forme changée emporte les suivantes : leur rang dans la liste est leur seule identité.
                while (traces.Count > i) Retirer(traces.Count - 1);
                var t = Creer(l[i]);
                traces.Add(t);
                Aller(t, avant, l[i]);
            }
        }

        Trace Creer(Fond.Jauge j)
        {
            var t = new Trace { Vue = j, Forme = Forme(j) };
            t.Piste = c.CreateSpriteShape(Forme(j)); Trait(t.Piste, j, c.CreateColorBrush(Decor.Vers(j.Piste)));
            var b = c.CreateLinearGradientBrush(); b.MappingMode = CompositionMappingMode.Absolute;
            if (j.Ronde) { b.StartPoint = new Vector2(j.X0, j.Y0 - j.X1); b.EndPoint = new Vector2(j.X0, j.Y0 + j.X1); }
            else { b.StartPoint = new Vector2(j.X0, j.Y0); b.EndPoint = new Vector2(j.X1, j.Y1); }
            b.ColorStops.Add(c.CreateColorGradientStop(0, Decor.Vers(j.C0))); b.ColorStops.Add(c.CreateColorGradientStop(1, Decor.Vers(j.C1)));
            t.Part = c.CreateSpriteShape(t.Forme); Trait(t.Part, j, b);
            Visuel.Shapes.Add(t.Piste); Visuel.Shapes.Add(t.Part);
            return t;
        }

        CompositionGeometry Forme(Fond.Jauge j)
        {
            if (j.Ronde) { var e = c.CreateEllipseGeometry(); e.Center = new Vector2(j.X0, j.Y0); e.Radius = new Vector2(j.X1, j.X1); return e; }
            var l = c.CreateLineGeometry(); l.Start = new Vector2(j.X0, j.Y0); l.End = new Vector2(j.X1, j.Y1); return l;
        }

        static void Trait(CompositionSpriteShape s, Fond.Jauge j, CompositionBrush b)
        {
            s.StrokeBrush = b; s.StrokeThickness = j.Trait; s.StrokeStartCap = s.StrokeEndCap = CompositionStrokeCap.Round;
        }

        // Un trait vide garderait ses bouts ronds, un point visible à zéro : il perd alors son épaisseur.
        void Aller(Trace t, float de, Fond.Jauge j)
        {
            t.Vue = j;
            t.Part.StrokeThickness = j.Part > 0 ? j.Trait : 0;
            if (Math.Abs(j.Part - de) < SEUIL || !Mouvement.Permis) { t.Forme.StopAnimation("TrimEnd"); t.Forme.TrimEnd = j.Part; return; }
            var a = c.CreateScalarKeyFrameAnimation();
            a.InsertKeyFrame(1, j.Part, c.CreateCubicBezierEasingFunction(new Vector2(.2f, 0), new Vector2(0, 1)));
            a.Duration = TimeSpan.FromMilliseconds(DUREE_MS);
            t.Forme.StartAnimation("TrimEnd", a);
        }

        void Retirer(int i)
        {
            var t = traces[i];
            Visuel.Shapes.Remove(t.Part); Visuel.Shapes.Remove(t.Piste);
            t.Part.Dispose(); t.Piste.Dispose(); t.Forme.Dispose();
            traces.RemoveAt(i);
        }

        public void Dispose() { while (traces.Count > 0) Retirer(traces.Count - 1); Visuel.Dispose(); }
    }
}
