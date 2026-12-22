using System;
using System.Collections.Generic;
using Design.Interface;
using Design.Natif;

namespace Design.Widgets
{
    // Petit : une unité. Moyen : deux de large. Grand : deux sur deux.
    public enum Format { Petit, Moyen, Grand }

    // Un widget. Il est relu à son rythme quand le bureau est visible, ou quand il appelle Change lui-même.
    // Une lecture lente doit se faire hors du fil de l'interface.
    public abstract class Widget
    {
        public abstract string Cle { get; }
        public abstract string Nom { get; }                      // nom dans la galerie
        public virtual Format[] Formats { get { return new[] { Format.Moyen }; } }   // le premier est la taille par défaut
        public virtual TimeSpan Rythme { get { return TimeSpan.Zero; } }   // zéro : pas de relevé périodique
        public virtual bool Lent { get { return false; } }
        public virtual bool SuitLHeure { get { return false; } }  // son dessin lit l'heure : repeint chaque minute entre deux relevés
        public virtual Action Ouvrir { get { return null; } }
        public virtual bool ADroite { get { return false; } }    // côté du bureau
        public virtual void PremierPlan(string application) { }  // application passée au premier plan

        // Fourni par Tableau. À appeler, depuis n'importe quel fil, quand le contenu a changé.
        public Action Signaler;

        public abstract void Relire(DateTime maintenant);
        public abstract void Peindre(Scene s);
        public virtual void Demarrer() { }
        public virtual void Arreter() { }

        protected void Change() { var s = Signaler; if (s != null) s(); }
    }

    // Range les widgets en grille : un petit occupe une demi-rangée, un moyen ou un grand une rangée entière.
    // Une rangée qui dépasse la hauteur ouvre la colonne suivante.
    public static class Grille
    {
        public static float Largeur(Format f) { return f == Format.Petit ? Theme.WidgetUnite : Theme.WidgetLargeur; }
        public static float Hauteur(Format f) { return f == Format.Grand ? 2 * Theme.WidgetUnite + Theme.WidgetEcart : Theme.WidgetUnite; }

        // Rectangle de chaque widget dans sa colonne, et numéro de la colonne.
        public static void Poser(IList<Format> formats, float hauteurMax, List<RectF> places, List<int> rangs)
        {
            places.Clear(); rangs.Clear();
            int rang = 0;
            float y = 0;              // bas de la dernière rangée
            bool moitieLibre = false; // la dernière rangée est un petit widget seul à gauche
            foreach (var f in formats)
            {
                if (f == Format.Petit && moitieLibre)
                {
                    var g = places[places.Count - 1];
                    places.Add(new RectF(Theme.WidgetUnite + Theme.WidgetEcart, g.H, Theme.WidgetLargeur, g.B));
                    rangs.Add(rang);
                    moitieLibre = false;
                    continue;
                }
                float h = Hauteur(f), haut = y > 0 ? y + Theme.WidgetEcart : 0;
                if (haut > 0 && haut + h > hauteurMax) { rang++; haut = 0; }
                places.Add(new RectF(0, haut, Largeur(f), haut + h));
                rangs.Add(rang);
                y = haut + h;
                moitieLibre = f == Format.Petit;
            }
        }

        // « meteo=G,calendrier=P ». Une taille que le widget n'offre pas est ignorée.
        public static Format Choisie(string reglage, Widget w)
        {
            foreach (var p in (reglage ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = p.Split('=');
                if (kv.Length != 2 || kv[0].Trim() != w.Cle) continue;
                Format f;
                switch (kv[1].Trim()) { case "P": f = Format.Petit; break; case "M": f = Format.Moyen; break; case "G": f = Format.Grand; break; default: continue; }
                if (Array.IndexOf(w.Formats, f) >= 0) return f;
            }
            return w.Formats[0];
        }

        public static string Ecrire(string reglage, string cle, Format f)
        {
            var l = new List<string>();
            foreach (var p in (reglage ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                if (p.Split('=')[0].Trim() != cle) l.Add(p.Trim());
            l.Add(cle + "=" + (f == Format.Petit ? "P" : f == Format.Grand ? "G" : "M"));
            return string.Join(",", l);
        }
    }
}
