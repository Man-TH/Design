using System;
using System.Collections.Generic;
using Design.Interface;
using Design.Natif;

namespace Design.Capsule
{
    // Dessin de l'île : la forme, son contenu en fondu, les bulles et le point du micro.
    public sealed partial class Ile
    {
        const string PRECEDENT = "", SUIVANT = "", LIRE = "", PAUSE = "", NOTE = "", VIDEO = "";

        static float Borne(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        static float Entre(float a, float b, float t) { return a + (b - a) * t; }

        static float? lhTitre, lhArtiste, lhTemps, lhPetit, lhAlerteTitre, lhAlerteDetail;
        static float Ligne(ref float? cache, Police p) { if (!cache.HasValue) cache = Pinceau.HauteurLigne(p); return cache.Value; }

        protected override void Dessiner(Pinceau p)
        {
            float sx = centre - X;
            var r = new RectF(sx - l.Valeur / 2, haut.Valeur - (Y - hautEcran), sx + l.Valeur / 2, haut.Valeur - (Y - hautEcran) + h.Valeur);
            float rr = Math.Min(rayon.Valeur, Math.Min(r.D - r.G, r.B - r.H) / 2);
            // Ouverte : un clic hors de la forme la referme.
            DeclarerZone("dehors", new RectF(0, 0, Largeur, Hauteur), delegate { Fermer(); }, null);

            // L'ombre et le filet grandissent avec la forme : dans la barre, dépliée, ouverte.
            float q = Borne((h.Valeur - Theme.CapsuleRentreeH) / (float)(Theme.BarreHauteur - Theme.CapsuleRentreeH));
            float o = Borne((h.Valeur - Theme.CapsuleRentreeH) / (float)(Theme.CapsuleOuverteH - Theme.CapsuleRentreeH));
            Forme(p, r, rr, q, o);
            DeclarerZone("corps", r, ClicCorps, OuvrirMenuIle, Cible(pres.Principale));

            // Contenu, en fondu à la fin du changement de forme.
            float ecart = Math.Abs(depart - l.Cible), progres = ecart < 1 ? 1 : 1 - Math.Abs(l.Valeur - l.Cible) / ecart;
            float a = Borne((progres - .55f) / .45f);
            if (a > 0)
            {
                if (etat == EtatCapsule.Lecture || etat == EtatCapsule.Ouverte && onglet == Onglet.Musique) Reflet(p, r, rr, a);
                // Le contenu monte à sa place pendant que la forme finit de s'ouvrir.
                if (etat == EtatCapsule.Ouverte || etat == EtatCapsule.Alerte) { float d = (float)Math.Round((1 - a) * MONTEE); r = new RectF(r.G, r.H + d, r.D, r.B + d); }
                switch (etat)
                {
                    case EtatCapsule.Lecture: DessinerLecture(p, r, a); break;
                    case EtatCapsule.Compacte: DessinerCompacte(p, r, pres.Principale, a); break;
                    case EtatCapsule.Alerte: DessinerAlerte(p, r, pres.Principale, a); break;
                    case EtatCapsule.Ouverte:
                        if (onglet == Onglet.Musique) DessinerMusique(p, r, a);
                        else DessinerActivites(p, r, a);
                        if (onglet == Onglet.Musique) DessinerSources(p, r, r.D - Theme.CapsuleOngletsDroite, a);
                        break;
                }
                DessinerBulles(p, r, a);
            }
            DessinerMicro(p, r, rr);
        }

        const float MONTEE = 8;

        // La pochette éclaire l'île de sa couleur, du côté où elle est posée.
        void Reflet(Pinceau p, RectF r, float rr, float a)
        {
            if (!teinte.HasValue || pochetteMini == null) return;
            float h = r.B - r.H;
            p.Decouper(r, rr);
            p.Halo(r.G + h * .45f, (r.H + r.B) / 2, Math.Max(h * 1.6f, (r.D - r.G) * .5f), h * 1.1f, teinte.Value.Opacite(.30f * a));
            p.LibererDecoupe();
        }

        void Forme(Pinceau p, RectF r, float rr, float q, float o)
        {
            float dec = Entre(Entre(1, Theme.CapsuleOmbreDecalage, q), Theme.CapsuleOmbreOuverteDecalage, o);
            float flou = Entre(Entre(2, Theme.CapsuleOmbreFlou, q), Theme.CapsuleOmbreOuverteFlou, o);
            var ombre = Couleur.Entre(Couleur.Entre(new Couleur(0, 0, 0, .5f), Theme.CapsuleOmbre, q), Theme.CapsuleOmbreOuverte, o);
            p.Ombre(r, rr, dec, flou, ombre);
            p.RemplirArrondiDegrade(r, rr, Theme.CapsuleHaut, Theme.CapsuleMilieu, Theme.CapsuleMilieuPart, Theme.CapsuleBas, Theme.CapsuleReflet);
            float bord = q * (1 - o);
            if (bord > 0) p.ContourArrondi(r, rr, Theme.CapsuleBord.Opacite(bord), 1);
        }

        // ---------- présentations compactes ----------

        void DessinerLecture(Pinceau p, RectF r, float a)
        {
            float cy = (r.H + r.B) / 2, m = Theme.CapsuleMiniMarge, t = Theme.CapsuleMini;
            var art = new RectF(r.G + m, cy - t / 2f, r.G + m + t, cy + t / 2f);
            Pochette(p, art, pochetteMini ?? iconeSource, Theme.CapsuleMiniRayon, 12f, a);
            // Égaliseur : quatre barres de la couleur de la pochette, immobiles en pause.
            float[] fixes = { 7, 12, 9, 5 }, vitesses = { 7.1f, 9.3f, 5.7f, 8.2f }, phases = { 0, 1.3f, 2.1f, .7f };
            float bx = r.D - m - 4 - 18, bas = cy + 7;
            bool joue = media.Etat.EnLecture;
            for (int i = 0; i < 4; i++)
            {
                float hh = joue && animations ? 3 + 11 * (float)Math.Abs(Math.Sin(phase * vitesses[i] + phases[i])) : fixes[i];
                float x = bx + i * 5;
                p.RemplirArrondi(new RectF(x, bas - hh, x + 3, bas), 1.5f, (teinte ?? Theme.CapsuleEgaliseur).Opacite(a * (joue ? 1 : .45f)));
            }
        }

        // Activité compacte : son image ou son icône à gauche, et à droite ce qui la résume (anneau, niveau,
        // coche ou texte court).
        void DessinerCompacte(Pinceau p, RectF r, Activite act, float a)
        {
            if (act == null) return;
            float cy = (r.H + r.B) / 2, m = Theme.CapsuleMiniMarge, t = Theme.CapsuleMini;
            var tete = new RectF(r.G + m, cy - t / 2f, r.G + m + t, cy + t / 2f);
            Embleme(p, tete, act, a);
            float droite = r.D - m - 2;
            switch (act.Genre)
            {
                case Genre.Progression:
                case Genre.Installation:
                    if (act.Part >= 1) { p.Ecrire("", new RectF(droite - t, cy - t / 2, droite, cy + t / 2), Theme.Glyphe, Theme.CapsuleCamera.Opacite(a), DirectWrite.ALIGNE_CENTRE, false); break; }
                    AnneauProgression(p, droite - Theme.CapsuleAnneau / 2f, cy, act, a);
                    break;
                case Genre.Volume:
                {
                    float lb = 58, hb = 4, x0 = droite - lb;
                    p.RemplirArrondi(new RectF(x0, cy - hb / 2, droite, cy + hb / 2), hb / 2, Theme.CapsulePiste.Opacite(a));
                    if (act.Part > 0) p.RemplirArrondi(new RectF(x0, cy - hb / 2, x0 + Math.Max(hb, lb * act.Part), cy + hb / 2), hb / 2, Theme.CapsuleClair.Opacite(a));
                    break;
                }
                default:
                {
                    string texte = act.Genre == Genre.Attention ? act.Titre : act.Detail.Length > 0 ? act.Detail : act.Titre;
                    float x0 = tete.D + 8;
                    p.Ecrire(Pinceau.Tronquer(texte, Theme.CapsulePetit, droite - x0), new RectF(x0, r.H, droite, r.B), Theme.CapsulePetit, Theme.Texte.Opacite(a), DirectWrite.ALIGNE_FIN, false);
                    break;
                }
            }
        }

        // Anneau de progression : blanc, rouge en erreur, jaune en pause. Indéterminée : un quart d'arc fixe.
        void AnneauProgression(Pinceau p, float cx, float cy, Activite act, float a)
        {
            AnneauProgression(p, cx, cy, (Theme.CapsuleAnneau - Theme.CapsuleAnneauTrait) / 2f, act, a);
        }

        void AnneauProgression(Pinceau p, float cx, float cy, float rayonAnneau, Activite act, float a)
        {
            p.Anneau(cx, cy, rayonAnneau, Theme.CapsuleAnneauTrait, 1, Theme.CapsulePiste.Opacite(a));
            var c = act.Erreur ? Theme.ProgressionErreur : act.Pause ? Theme.ProgressionPause : Theme.CapsuleClair;
            p.Anneau(cx, cy, rayonAnneau, Theme.CapsuleAnneauTrait, act.Part < 0 ? .25f : Math.Max(.02f, act.Part), c.Opacite(a));
        }

        // Une couleur par genre d'activité ; rouge pour une erreur.
        public static Couleur TeinteDe(Activite act)
        {
            if (act.Erreur) return Theme.Rouge;
            switch (act.Genre)
            {
                case Genre.Telechargement: case Genre.Installation: case Genre.Progression: case Genre.Reseau: return Theme.Bleu;
                case Genre.Micro: return act.Barre ? Theme.Rouge : Theme.Orange;
                case Genre.Radio: return act.Barre ? Theme.Gris : Theme.Bleu;
                case Genre.Ecran: return Theme.Cyan;
                case Genre.Apparence: return Theme.Indigo;
                case Genre.Clavier: return Theme.Gris;
                case Genre.Systeme: return Theme.Orange;
                case Genre.Attention: case Genre.Notification: return Theme.Rouge;
                case Genre.Capture: return Theme.Violet;
                case Genre.Copie: return Theme.Sarcelle;
                case Genre.Disque: return Theme.Brun;
                case Genre.Alimentation: case Genre.Appareil: return Theme.Vert;
                case Genre.Sortie: case Genre.Volume: return Theme.Rose;
                default: return Theme.Gris;
            }
        }

        // Image de l'activité ou, à défaut, son icône sur une médaille de verre teinté, barrée si la chose
        // est coupée ou désactivée.
        void Embleme(Pinceau p, RectF b, Activite act, float a)
        {
            if (act.Image != null && !act.ImageLarge) { p.Image(act.Image, b, a); return; }
            float c = b.D - b.G, rc = c * .3f;
            var t = TeinteDe(act);
            p.ArrondiDegrade(b, rc, 0, b.H, 0, b.B, new[] { t.Opacite(.62f * a), t.Opacite(.30f * a) }, new[] { 0f, 1f });
            p.ContourDegrade(b, rc, 1, new Couleur(255, 255, 255, .34f * a), new Couleur(255, 255, 255, .04f * a));
            var police = new Police(Theme.ICONES, c * .52f, DirectWrite.GRAISSE_NORMALE);
            p.Ecrire(act.Glyphe ?? "", b, police, Theme.Texte.Opacite(a), DirectWrite.ALIGNE_CENTRE, false);
            if (act.Barre)
            {
                float m = c * .26f;
                p.Segment(b.G + m, b.H + m, b.D - m, b.B - m, Math.Max(2.4f, c * .1f), Theme.CapsuleSombre.Opacite(a));
                p.Segment(b.G + m, b.H + m, b.D - m, b.B - m, Math.Max(1.2f, c * .05f), Theme.Texte.Opacite(a));
            }
        }

        // ---------- bannière d'alerte ----------

        void DessinerAlerte(Pinceau p, RectF r, Activite act, float a)
        {
            if (act == null) return;
            float cy = (r.H + r.B) / 2, m = (r.B - r.H - Theme.CapsuleAlerteIcone) / 2, t = Theme.CapsuleAlerteIcone;
            var tete = new RectF(r.G + m, cy - t / 2f, r.G + m + t, cy + t / 2f);
            Embleme(p, tete, act, a);
            float droite = r.D - m - 4;
            if (act.Image != null && act.ImageLarge)
            {
                // Vignette de la capture, déjà arrondie, avec un filet autour.
                float vl, vh;
                FormesCapsule.TailleVignette(act.Image.Largeur, act.Image.Hauteur, out vl, out vh);
                var v = new RectF(droite - vl, cy - vh / 2, droite, cy + vh / 2);
                p.Image(act.Image, v, a);
                p.ContourArrondi(v, Theme.CapsuleVignetteRayon, Theme.CapsuleBord.Opacite(a), 1);
                droite = v.G - 10;
            }
            else if (act.Ouvrir != null && !act.SansBouton)
            {
                // Action principale à droite, seconde action à sa gauche.
                droite = BoutonAlerte(p, "ouvrir", Langue.T("Ouvrir", "Open"), droite, cy, act.Ouvrir, TeinteDe(act), a);
                if (act.Afficher != null) droite = BoutonAlerte(p, "afficher", Langue.T("Afficher", "Show"), droite, cy, act.Afficher, null, a);
            }
            float x0 = tete.D + 12, h1 = Ligne(ref lhAlerteTitre, Theme.CapsuleAlerteTitre), h2 = Ligne(ref lhAlerteDetail, Theme.CapsuleAlerteDetail);
            bool deux = act.Detail.Length > 0;
            float y = cy - (h1 + (deux ? 1 + h2 : 0)) / 2;
            p.Ecrire(Pinceau.Tronquer(act.Titre, Theme.CapsuleAlerteTitre, droite - x0), new RectF(x0, y, droite, y + h1), Theme.CapsuleAlerteTitre, Theme.Texte.Opacite(a));
            if (deux) p.Ecrire(Pinceau.Tronquer(act.Detail, Theme.CapsuleAlerteDetail, droite - x0), new RectF(x0, y + h1 + 1, droite, y + h1 + 1 + h2), Theme.CapsuleAlerteDetail, Theme.Texte2.Opacite(a));
        }

        // Bouton de la bannière, à gauche de « droite ». Rend la nouvelle limite du texte. L'alerte peut être
        // remplacée pendant le clic.
        static string Cible(Activite a)
        {
            if (a == null) return "";
            return a.Genre + ":" + a.Cle + (a.EstAlerte ? ":" + a.Debut.Ticks : "");
        }

        float BoutonAlerte(Pinceau p, string cle, string libelle, float droite, float cy, Action faire, Couleur? teinte, float a)
        {
            float lb = Pinceau.Largeur(libelle, Theme.CapsulePetit) + 22, hb = 26;
            var b = new RectF(droite - lb, cy - hb / 2, droite, cy + hb / 2);
            bool sur = EstSurvolee(cle);
            if (teinte.HasValue) p.ArrondiDegrade(b, hb / 2, 0, b.H, 0, b.B, new[] { teinte.Value.Opacite((sur ? .95f : .78f) * a), teinte.Value.Opacite((sur ? .75f : .58f) * a) }, new[] { 0f, 1f });
            else p.RemplirArrondi(b, hb / 2, (sur ? Theme.Ouvert : Theme.CapsulePuce).Opacite(a));
            p.Ecrire(libelle, b, Theme.CapsulePetit, Theme.Texte.Opacite(a), DirectWrite.ALIGNE_CENTRE, false);
            DeclarerZone(cle, b, delegate { sources.Effacer(); faire(); }, null, Cible(pres.Principale));
            return b.G - 8;
        }

        // ---------- bulles détachées, point du micro ----------

        // Autres activités en bulles rondes, la première à droite, la seconde à gauche.
        void DessinerBulles(Pinceau p, RectF r, float a)
        {
            if (etat != EtatCapsule.Lecture && etat != EtatCapsule.Compacte) return;
            float d = r.B - r.H, cy = (r.H + r.B) / 2;
            for (int i = 0; i < pres.Secondaires.Count; i++)
            {
                var act = pres.Secondaires[i];
                float x0 = i == 0 ? r.D + Theme.CapsuleBulleEcart : r.G - Theme.CapsuleBulleEcart - d;
                var b = new RectF(x0, r.H, x0 + d, r.B);
                Forme(p, b, d / 2, 1, 0);
                float t = Theme.CapsuleMini - 2;
                var dedans = new RectF(b.G + (d - t) / 2, cy - t / 2, b.G + (d + t) / 2, cy + t / 2);
                if (act.Genre == Genre.Progression || act.Genre == Genre.Installation)
                {
                    // La progression entoure la bulle, l'icône de l'application est au centre.
                    float cx = (b.G + b.D) / 2, ri = Theme.CapsuleBulleIcone / 2f;
                    AnneauProgression(p, cx, cy, d / 2 - Theme.CapsuleBulleAnneau, act, a);
                    if (act.Image != null) p.Image(act.Image, new RectF(cx - ri, cy - ri, cx + ri, cy + ri), a);
                }
                else Embleme(p, dedans, act, a);
                var choisie = act;
                DeclarerZone("bulle" + i, b, delegate { ClicBulle(choisie); }, null, Cible(choisie));
            }
        }

        // Point vert pour la caméra, orange pour le micro ; la caméra l'emporte. Dans la forme si elle est
        // vide, sinon à côté.
        void DessinerMicro(Pinceau p, RectF r, float rr)
        {
            bool camera = sources.Camera.Count > 0;
            if (sources.Micro.Count == 0 && !camera) return;
            float cy = (r.H + r.B) / 2, d = Theme.CapsulePoint;
            float x;
            if (etat == EtatCapsule.Vide) x = r.D - Math.Max(rr, d + 4);
            else
            {
                bool bulle = (etat == EtatCapsule.Lecture || etat == EtatCapsule.Compacte) && pres.Secondaires.Count > 0;
                x = r.D + (bulle ? Theme.CapsuleBulleEcart + (r.B - r.H) : 0) + 8 + d / 2;
            }
            p.Disque(x, cy, d / 2, camera ? Theme.CapsuleCamera : Theme.CapsuleMicro);
        }

        void Pochette(Pinceau p, RectF b, ImagePixels img, float rayonCoin, float glyphe, float a)
        {
            if (img != null) { p.Image(img, b, a); return; }
            p.RemplirArrondi(b, rayonCoin, Theme.CapsulePuce.Opacite(a));
            p.Ecrire(media.Etat.Video ? VIDEO : NOTE, b, new Police(Theme.ICONES, glyphe, DirectWrite.GRAISSE_NORMALE), Theme.Texte2.Opacite(a), DirectWrite.ALIGNE_CENTRE, false);
        }

        // ---------- île ouverte ----------

        void DessinerMusique(Pinceau p, RectF r, float a)
        {
            var m = media.Etat;
            var dedans = new RectF(r.G + Theme.CapsuleMargeH, r.H + Theme.CapsuleMargeV, r.D - Theme.CapsuleMargeH, r.B - Theme.CapsuleMargeV);
            float cy = (dedans.H + dedans.B) / 2, b = Theme.CapsuleBouton, e = Theme.CapsuleBoutonsEcart;
            float bx = dedans.D - (3 * b + 2 * e);
            Bouton(p, "precedent", new RectF(bx, cy - b / 2, bx + b, cy + b / 2), PRECEDENT, false, m.PeutPrecedent, a, delegate { media.Precedent(); });
            Bouton(p, "lecture", new RectF(bx + b + e, cy - b / 2, bx + 2 * b + e, cy + b / 2), m.EnLecture ? PAUSE : LIRE, true, m.PeutBasculer, a, delegate { media.Basculer(); });
            Bouton(p, "suivant", new RectF(bx + 2 * (b + e), cy - b / 2, bx + 3 * b + 2 * e, cy + b / 2), SUIVANT, false, m.PeutSuivant, a, delegate { media.Suivant(); });

            float t = Theme.CapsulePochette;
            var grande = pochetteGrande ?? (iconeSource == null ? null : iconeSource);
            Pochette(p, new RectF(dedans.G, cy - t / 2, dedans.G + t, cy + t / 2), pochetteGrande, Theme.CapsulePochetteRayon, 26f, a);
            if (pochetteGrande == null && grande != null) { float ti = t * .5f; p.Image(grande, new RectF(dedans.G + (t - ti) / 2, cy - ti / 2, dedans.G + (t + ti) / 2, cy + ti / 2), a); }
            float tx = dedans.G + t + Theme.CapsuleEcart, tl = bx - Theme.CapsuleEcart - tx;
            float h1 = Ligne(ref lhTitre, Theme.CapsuleTitre), h2 = Ligne(ref lhArtiste, Theme.CapsuleArtiste), h3 = Ligne(ref lhTemps, Theme.CapsuleTemps);
            bool duree = m.Present && m.Duree > TimeSpan.Zero;
            float total = h1 + 2 + h2 + (duree ? 10 + Theme.CapsuleProgression + 4 + h3 : 0);
            float y = cy - total / 2;
            // Cette vue suppose une session (Ile.Montree).
            string titre = m.Titre, artiste = m.Artiste.Length > 0 ? m.Artiste : m.Video ? Langue.T("Vidéo", "Video") : "";
            p.Ecrire(Pinceau.Tronquer(titre, Theme.CapsuleTitre, tl), new RectF(tx, y, tx + tl, y + h1), Theme.CapsuleTitre, Theme.Texte.Opacite(a));
            y += h1 + 2;
            p.Ecrire(Pinceau.Tronquer(artiste, Theme.CapsuleArtiste, tl), new RectF(tx, y, tx + tl, y + h2), Theme.CapsuleArtiste, Theme.Texte2.Opacite(a));
            if (!duree) return;
            y += h2 + 10;
            var pos = m.PositionA(DateTime.Now);
            float part = FormesCapsule.Part(pos, m.Duree), pr = Theme.CapsuleProgression;
            // Piste : un clic y avance la lecture, si l'application le permet. Elle s'épaissit au survol.
            bool survol = m.PeutAvancer && EstSurvolee("piste");
            float ep = survol ? pr + 2 : pr, yp = y + (pr - ep) / 2;
            p.RemplirArrondi(new RectF(tx, yp, tx + tl, yp + ep), ep / 2, Theme.CapsulePiste.Opacite(a));
            if (part > 0) p.RemplirArrondi(new RectF(tx, yp, tx + Math.Max(ep, tl * part), yp + ep), ep / 2, Theme.CapsuleClair.Opacite(a));
            if (survol) p.Disque(tx + tl * part, y + pr / 2, Theme.CapsuleTete / 2f, Theme.CapsuleClair.Opacite(a));
            if (m.PeutAvancer)
            {
                float g = tx, d = tx + tl;
                var longueur = m.Duree;
                DeclarerZone("piste", new RectF(g - 4, y - 7, d + 4, y + pr + 7), delegate { media.Avancer(FormesCapsule.PositionDe(ClicX, g, d, longueur)); }, null, m.Cle);
            }
            y += pr + 4;
            var boite = new RectF(tx, y, tx + tl, y + h3);
            p.Ecrire(FormesCapsule.Temps(pos), boite, Theme.CapsuleTemps, Theme.Texte2.Opacite(a), DirectWrite.ALIGNE_DEBUT, true);
            p.Ecrire("-" + FormesCapsule.Temps(m.Duree - pos), boite, Theme.CapsuleTemps, Theme.Texte2.Opacite(a), DirectWrite.ALIGNE_FIN, true);
        }

        // Liste des activités, trois lignes à la fois, la molette fait défiler. Un clic rouvre ce que
        // l'activité annonce, le clic du milieu oublie une récente.
        void DessinerActivites(Pinceau p, RectF r, float a)
        {
            var liste = Listees();
            var maintenant = DateTime.Now;
            var dedans = new RectF(r.G + Theme.CapsuleMargeH, r.H + Theme.CapsuleMargeV, r.D - Theme.CapsuleMargeH, r.B - Theme.CapsuleMargeV);
            float h1 = Ligne(ref lhAlerteTitre, Theme.CapsuleAlerteTitre), h2 = Ligne(ref lhAlerteDetail, Theme.CapsuleAlerteDetail);
            if (liste.Count == 0)
            {
                float cy0 = (dedans.H + dedans.B) / 2, t0 = 28;
                Embleme(p, new RectF(dedans.G, cy0 - t0 / 2, dedans.G + t0, cy0 + t0 / 2), new Activite { Genre = Genre.Systeme, Glyphe = "\uE81C" }, a * .7f);
                float xv = dedans.G + t0 + 12;
                p.Ecrire(Langue.T("Rien de récent", "Nothing recent"), new RectF(xv, cy0 - h1 - 1, dedans.D, cy0 - 1), Theme.CapsuleAlerteTitre, Theme.Texte.Opacite(a));
                p.Ecrire(Pinceau.Tronquer(Langue.T("Notifications, captures et téléchargements s’afficheront ici", "Notifications, screenshots and downloads will appear here"), Theme.CapsuleAlerteDetail, dedans.D - xv), new RectF(xv, cy0 + 1, dedans.D, cy0 + 1 + h2), Theme.CapsuleAlerteDetail, Theme.Texte2.Opacite(a));
                return;
            }
            int n = Math.Min(LIGNES_MAX, liste.Count - defile);
            if (n <= 0) return;
            bool defilable = liste.Count > LIGNES_MAX;
            float lh = (dedans.B - dedans.H) / Math.Min(LIGNES_MAX, liste.Count);
            for (int i = 0; i < n; i++)
            {
                var act = liste[defile + i];
                float y0 = dedans.H + i * lh, cy = y0 + lh / 2, t = 28;
                var ligne = new RectF(dedans.G - 6, y0 + 1, dedans.D + 6, y0 + lh - 1);
                if (EstSurvolee("activite" + i)) p.RemplirArrondi(ligne, 10, Theme.Survol.Opacite(a));
                Embleme(p, new RectF(dedans.G, cy - t / 2, dedans.G + t, cy + t / 2), act, a);
                float x0 = dedans.G + t + 12, droite = dedans.D - (defilable ? 6 : 0);
                bool progresse = !act.EstAlerte && (act.Genre == Genre.Progression || act.Genre == Genre.Installation);
                string pc = act.EstAlerte ? Activites.Age(act.Debut, maintenant)
                    : progresse ? (act.Part < 0 ? Langue.T("En cours", "In progress") : Activites.Pourcent(act.Part)) : act.Genre == Genre.Attention ? "Attention" : act.Genre == Genre.Systeme ? Langue.T("À faire", "To do")
                    : act.Genre == Genre.Micro ? (act.Barre ? Langue.T("Coupé", "Muted") : Langue.T("En écoute", "Listening")) : "";
                float lp = Pinceau.Largeur(pc, Theme.CapsulePetit);
                p.Ecrire(pc, new RectF(droite - lp - 2, cy - h1 / 2 - 6, droite, cy + h1 / 2 - 6), Theme.CapsulePetit, Theme.Texte2.Opacite(a), DirectWrite.ALIGNE_FIN, true);
                p.Ecrire(Pinceau.Tronquer(act.Titre, Theme.CapsuleAlerteTitre, droite - lp - 12 - x0), new RectF(x0, cy - h1 - 1, droite - lp - 12, cy - 1), Theme.CapsuleAlerteTitre, Theme.Texte.Opacite(a));
                if (progresse && act.Part >= 0)
                {
                    float pr = 4, yb = cy + 5;
                    p.RemplirArrondi(new RectF(x0, yb, droite, yb + pr), pr / 2, Theme.CapsulePiste.Opacite(a));
                    var c = act.Erreur ? Theme.ProgressionErreur : act.Pause ? Theme.ProgressionPause : Theme.CapsuleClair;
                    p.RemplirArrondi(new RectF(x0, yb, x0 + Math.Max(pr, (droite - x0) * act.Part), yb + pr), pr / 2, c.Opacite(a));
                }
                else p.Ecrire(Pinceau.Tronquer(act.Detail, Theme.CapsuleAlerteDetail, droite - x0), new RectF(x0, cy + 1, droite, cy + 1 + h2), Theme.CapsuleAlerteDetail, Theme.Texte2.Opacite(a));
                var choisie = act;
                // Zone déclarée même sans action, pour le clic du milieu.
                DeclarerZone("activite" + i, ligne, choisie.Ouvrir == null ? (Action)null : delegate { Fermer(); choisie.Ouvrir(); }, null, Cible(choisie));
            }
            if (defilable)
            {
                // Barre de défilement.
                float hh = dedans.B - dedans.H, lg = Math.Max(14, hh * LIGNES_MAX / liste.Count);
                float ya = dedans.H + (hh - lg) * defile / Math.Max(1, liste.Count - LIGNES_MAX);
                p.RemplirArrondi(new RectF(dedans.D + 1, ya, dedans.D + 4, ya + lg), 1.5f, Theme.CapsulePiste.Opacite(a));
            }
        }

        // Une puce par session de lecture, sous l'île. Un clic montre et commande l'autre.
        void DessinerSources(Pinceau p, RectF r, float limite, float a)
        {
            var m = media.Etat;
            if (m.Sources.Count < 2) return;
            float hp = Ligne(ref lhPetit, Theme.CapsulePetit) + Theme.CapsuleOngletMargeV * 2 + 2;
            float y1 = r.B + Theme.CapsuleOngletsBas, y0 = y1 - hp, ti = Theme.CapsuleMini, x0 = r.G + Theme.CapsuleOngletsDroite;
            var noms = m.Sources.ConvertAll(s => Applications.Nom(s.Source));
            float avecNoms = 0;
            for (int i = 0; i < noms.Count; i++) avecNoms += ti + 6 + Pinceau.Largeur(noms[i], Theme.CapsulePetit) + Theme.CapsuleOngletMargeH * 2 + (i > 0 ? 6 : 0);
            bool nommees = x0 + avecNoms <= limite;
            float x = x0;
            for (int i = 0; i < m.Sources.Count; i++)
            {
                var s = m.Sources[i];
                float w = ti + Theme.CapsuleOngletMargeH * 2 + (nommees ? 6 + Pinceau.Largeur(noms[i], Theme.CapsulePetit) : 0);
                if (x + w > limite) break;
                var b = new RectF(x, y0, x + w, y1);
                bool montree = s.Cle == m.Cle;
                string cle = "source:" + s.Cle;
                p.RemplirArrondi(b, Theme.CapsuleOngletRayon, (montree ? Theme.CapsuleClair : EstSurvolee(cle) ? Theme.Ouvert : Theme.CapsuleOnglet).Opacite(a));
                if (!montree) p.ContourArrondi(b, Theme.CapsuleOngletRayon, Theme.CapsuleOngletBord.Opacite(a), 1);
                float ix = b.G + Theme.CapsuleOngletMargeH, cy = (y0 + y1) / 2;
                var icone = IconeSource(s.Source);
                if (icone != null) p.Image(icone, new RectF(ix, cy - ti / 2, ix + ti, cy + ti / 2), a);
                if (s.EnLecture && !montree) p.Disque(ix + ti - 1, cy - ti / 2 + 1, 2.5f, Theme.CapsuleEgaliseur.Opacite(a));
                if (nommees) p.Ecrire(noms[i], new RectF(ix + ti + 6, y0, b.D - Theme.CapsuleOngletMargeH, y1), Theme.CapsulePetit, (montree ? Theme.CapsuleSombre : Theme.Texte).Opacite(a));
                string choisie = s.Cle;
                DeclarerZone(cle, b, delegate { media.Choisir(choisie); }, null);
                x += w + 6;
            }
        }

        readonly IconesApart iconesSources;
        readonly Dictionary<string, ImagePixels> reduites = new Dictionary<string, ImagePixels>();

        // Null tant que l'icône n'est pas lue ; l'île se redessine à son arrivée.
        ImagePixels IconeSource(string source)
        {
            ImagePixels i = null;
            if (string.IsNullOrEmpty(source) || reduites.TryGetValue(source, out i)) return i;
            iconesSources.Demander(source, lue => reduites[source] = lue.Reduite(Theme.CapsuleMini));
            reduites.TryGetValue(source, out i);
            return i;
        }

        // Bouton rond : blanc pour la lecture, les autres s'éclairent au survol.
        void Bouton(Pinceau p, string cle, RectF b, string glyphe, bool principal, bool actif, float a, Action action)
        {
            float k = a * (actif ? 1 : .35f), cx = (b.G + b.D) / 2, cy = (b.H + b.B) / 2;
            if (principal) p.Disque(cx, cy, (b.D - b.G) / 2, Theme.CapsuleClair.Opacite(k));
            else if (actif && EstSurvolee(cle)) p.Disque(cx, cy, (b.D - b.G) / 2, Theme.Survol.Opacite(a));
            p.Ecrire(glyphe, b, principal ? Theme.CapsuleGlypheLecture : Theme.CapsuleGlyphe, (principal ? Theme.CapsuleSombre : Theme.Texte).Opacite(k), DirectWrite.ALIGNE_CENTRE, false);
            if (actif) DeclarerZone(cle, b, action, null, media.Etat.Cle);
        }
    }
}
