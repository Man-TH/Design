using System;
using System.Collections.Generic;

namespace Design.Interface
{
    // Curseur dans une ligne de menu : volume, taille du dock. Valeurs de 0 à 1.
    public sealed class Reglette
    {
        public Func<float> Lire; public Action<float> Ecrire;
        public Func<float, string> Dire;     // valeur affichée à droite
        public Func<float, string> Glyphe;   // pictogramme, qui peut suivre la valeur
        public float Pas = .05f;             // flèches et molette
        public float? Origine;               // valeur rendue par un double-clic
    }

    public sealed class ElementMenu
    {
        public string Libelle, Raccourci; public Action Action; public bool Trait, Titre, Inactif, Coche;
        public string Glyphe;                    // pictogramme de Segoe Fluent Icons, dans la colonne d'icônes
        public ImagePixels Image;                // ou image (icône d'un dossier, d'une application)
        public List<ElementMenu> SousMenu;       // sous-menu, ouvert au survol
        public bool ACocher;                     // coche à gauche
        public string Detail;                    // état en gris, à droite (nom du réseau, nombre d'éléments)
        public bool Danger;                      // action qui supprime : ligne choisie en rouge
        public Reglette Reglette;                // curseur à la place de l'action

        public static ElementMenu Ligne(string libelle, string raccourci, Action action)
        {
            return new ElementMenu { Libelle = libelle, Raccourci = raccourci, Action = action };
        }
        public static ElementMenu Ligne(string libelle, string raccourci, string glyphe, Action action)
        {
            return new ElementMenu { Libelle = libelle, Raccourci = raccourci, Glyphe = glyphe, Action = action };
        }
        public static ElementMenu Case(string libelle, bool coche, Action action)
        {
            return new ElementMenu { Libelle = libelle, Coche = coche, ACocher = true, Action = action };
        }
        public static ElementMenu Sous(string libelle, string glyphe, List<ElementMenu> elements)
        {
            return new ElementMenu { Libelle = libelle, Glyphe = glyphe, SousMenu = elements, Inactif = elements == null || elements.Count == 0 };
        }
        public static ElementMenu Curseur(string libelle, Reglette reglette) { return new ElementMenu { Libelle = libelle, Reglette = reglette }; }
        public string ADroite { get { return !string.IsNullOrEmpty(Raccourci) ? Langue.Touches(Raccourci) : null; } }
        public bool AIcone { get { return Glyphe != null || Image != null || ACocher; } }
        public bool Choisissable { get { return !Trait && !Titre && !Inactif; } }
        public static ElementMenu Separation() { return new ElementMenu { Trait = true }; }
        public static ElementMenu Entete(string libelle) { return new ElementMenu { Libelle = libelle, Titre = true }; }
    }
}
