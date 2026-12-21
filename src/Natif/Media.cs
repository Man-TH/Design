using System;
using System.Collections.Generic;
using System.Threading;
using Design.Interface;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Media.Control;

namespace Design.Natif
{
    // Une session de lecture. Cle distingue deux sessions de la même application, comme deux onglets d'un
    // navigateur.
    public sealed class SourceMedia { public string Cle, Source, Titre = ""; public bool EnLecture; }

    // Relevé immuable de la lecture en cours.
    public sealed class EtatMedia
    {
        public string Titre = "", Artiste = "", Source = "", Cle = "";
        public bool Present, EnLecture, PeutBasculer, PeutPrecedent, PeutSuivant, PeutAvancer;
        public List<SourceMedia> Sources = new List<SourceMedia>();   // toutes les sessions, dans l'ordre de Windows
        public bool Video;               // la source déclare une vidéo
        public TimeSpan Position, Duree;
        public DateTime Releve;          // instant où Windows a relevé la position (heure locale)
        public ImagePixels Pochette;     // carrée, BGRA prémultiplié, ou null

        public static readonly EtatMedia Aucun = new EtatMedia();

        // Position estimée à cet instant : celle de Windows, plus le temps écoulé si la lecture est en cours.
        public TimeSpan PositionA(DateTime maintenant)
        {
            if (!EnLecture || Releve == DateTime.MinValue) return Position;
            var p = Position + (maintenant - Releve);
            if (Duree > TimeSpan.Zero && p > Duree) return Duree;
            return p < TimeSpan.Zero ? TimeSpan.Zero : p;
        }
    }

    // Sessions de lecture du système (GlobalSystemMediaTransportControls), suivies sur un fil dédié qui
    // traite aussi les commandes. On montre la session choisie par l'utilisateur tant qu'elle existe, sinon
    // celle que Windows tient pour courante. Le choix tombe quand Windows passe à une session qui ne jouait
    // pas au moment du choix, donc à une lecture lancée depuis. Un avis en retard ou la fin d'une autre
    // session ne le défait pas.
    public sealed class Media : IDisposable
    {
        public const int POCHETTE = 64;
        const int ATTENTE_MS = 5000;

        readonly AutoResetEvent reveil = new AutoResetEvent(false);
        readonly Queue<Action<GlobalSystemMediaTransportControlsSession>> ordres = new Queue<Action<GlobalSystemMediaTransportControlsSession>>();
        readonly Action change;
        Thread fil;
        const int ARRET_MS = 2000;
        TypedEventHandler<GlobalSystemMediaTransportControlsSessionManager, CurrentSessionChangedEventArgs> surCourante;
        TypedEventHandler<GlobalSystemMediaTransportControlsSessionManager, SessionsChangedEventArgs> surSessions;
        volatile bool fin, aRelire, aRelirePochette;
        volatile EtatMedia etat = EtatMedia.Aucun;
        GlobalSystemMediaTransportControlsSessionManager gestion;
        GlobalSystemMediaTransportControlsSession session;
        readonly List<GlobalSystemMediaTransportControlsSession> abonnees = new List<GlobalSystemMediaTransportControlsSession>();
        readonly Dictionary<GlobalSystemMediaTransportControlsSession, string> titres = new Dictionary<GlobalSystemMediaTransportControlsSession, string>();
        volatile bool aRelireTitres;
        volatile string choixDemande;
        volatile bool aChoisir;
        string choix;
        // Sessions qui jouaient au moment du choix, et dernière session courante identifiée avec certitude.
        readonly List<string> enLectureAuChoix = new List<string>();
        string courantVu;
        string clePochette;
        ImagePixels pochette;

        // « change » est appelé depuis le fil des médias : à relayer vers celui de l'interface.
        public Media(Action change) { this.change = change; }

        public EtatMedia Etat { get { return etat; } }

        public void Demarrer()
        {
            fil = new Thread(Boucle) { IsBackground = true, Name = "Medias" };
            fil.SetApartmentState(ApartmentState.MTA);
            fil.Start();
        }

        public void Basculer() { Ordonner(s => { var op = s.TryTogglePlayPauseAsync(); }); }
        public void Precedent() { Ordonner(s => { var op = s.TrySkipPreviousAsync(); }); }
        public void Suivant() { Ordonner(s => { var op = s.TrySkipNextAsync(); }); }

        // Aller à une position de la piste (depuis son début).
        public void Avancer(TimeSpan position)
        {
            Ordonner(s =>
            {
                var t = s.GetTimelineProperties();
                if (t == null) return;
                var p = position < TimeSpan.Zero ? TimeSpan.Zero : position;
                Journal.Info("Médias : position demandée " + (int)p.TotalMinutes + ":" + p.Seconds.ToString("00"));
                var op = s.TryChangePlaybackPositionAsync((t.StartTime + p).Ticks);
            });
        }

        // Montre et commande la session de cette clé ; null pour suivre Windows.
        public void Choisir(string cle) { choixDemande = cle; aChoisir = true; reveil.Set(); }

        void Ordonner(Action<GlobalSystemMediaTransportControlsSession> a)
        {
            lock (ordres) ordres.Enqueue(a);
            reveil.Set();
        }

        const int REPRISES = 5, PREMIERE_PAUSE_MS = 2000;

        // À l'ouverture de session, Windows peut répondre trop tard : on redemande, en espaçant, pendant une minute.
        // Sans cela, l'île ne montrerait aucune lecture jusqu'au prochain lancement.
        internal static T Insister<T>(Func<T> demander, Func<int, bool> patienter) where T : class
        {
            for (int i = 0, pause = PREMIERE_PAUSE_MS; ; i++, pause *= 2)
            {
                var r = demander();
                if (r != null || i == REPRISES || !patienter(pause)) return r;
            }
        }

        void Boucle()
        {
            try
            {
                gestion = Insister(() => Attendre(GlobalSystemMediaTransportControlsSessionManager.RequestAsync()), ms => { reveil.WaitOne(ms); return !fin; });
                if (fin) return;
                if (gestion == null) { Journal.Erreur("Médias : sessions de lecture indisponibles"); return; }
                surCourante = delegate { aRelire = true; aRelirePochette = true; reveil.Set(); };
                surSessions = delegate { aRelire = true; reveil.Set(); };
                gestion.CurrentSessionChanged += surCourante;
                gestion.SessionsChanged += surSessions;
                aRelire = aRelirePochette = true;
                while (!fin)
                {
                    if (aChoisir) { aChoisir = false; choix = choixDemande; aRelire = true; Photographier(); }
                    if (aRelire) { aRelire = false; Relire(); }
                    while (true)
                    {
                        Action<GlobalSystemMediaTransportControlsSession> a;
                        lock (ordres) { if (ordres.Count == 0) break; a = ordres.Dequeue(); }
                        try { if (session != null) a(session); }
                        catch (Exception e) { Journal.Echouer(Langue.T("Commande de lecture refusée", "Playback command refused"), e.Message); }
                    }
                    if (!aRelire) reveil.WaitOne();
                }
            }
            catch (Exception e) { Journal.Erreur("Médias : " + e); }
            finally { Desabonner(); }
        }

        // Note les sessions qui jouent. Windows recrée ses objets à chaque changement de liste : on reconnaît
        // une session à son application et à son titre.
        void Photographier()
        {
            enLectureAuChoix.Clear();
            var toutes = new List<GlobalSystemMediaTransportControlsSession>();
            try { foreach (var x in gestion.GetSessions()) toutes.Add(x); }
            catch (Exception e) { Journal.Erreur("Médias : sessions illisibles : " + e.Message); }
            LireTitres(toutes);
            var sources = Sources(toutes);
            for (int k = 0; k < toutes.Count; k++)
            {
                try { var i = toutes[k].GetPlaybackInfo(); if (i != null && i.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing) enLectureAuChoix.Add(Identite(sources[k], toutes[k])); }
                catch (Exception) { }
            }
        }

        string Identite(string source, GlobalSystemMediaTransportControlsSession x)
        {
            string t;
            titres.TryGetValue(x, out t);
            return source + "\n" + t;
        }

        // Le choix cède à une session qui ne jouait pas quand il a été fait. Une session courante vide veut
        // dire qu'une lecture vient de finir, pas qu'une autre commence.
        void SuivreCourante(string courante, bool certain)
        {
            if (!certain || courante == courantVu) return;
            courantVu = courante;
            if (choix == null || courante.Length == 0) return;
            bool garde = enLectureAuChoix.Contains(courante);
            Journal.Info("Médias : Windows passe à « " + courante.Substring(courante.IndexOf('\n') + 1) + " » ; choix " + (garde ? "gardé (elle jouait déjà)" : "cédé"));
            if (!garde) choix = null;
        }

        // Titres lus pour les nouvelles sessions, et pour toutes quand l'une change de morceau.
        void LireTitres(List<GlobalSystemMediaTransportControlsSession> toutes)
        {
            bool tousTitres = aRelireTitres;
            aRelireTitres = false;
            foreach (var x in toutes)
            {
                if (!tousTitres && titres.ContainsKey(x)) continue;
                string titre = "";
                try { var pr = Attendre(x.TryGetMediaPropertiesAsync()); if (pr != null) titre = pr.Title ?? ""; }
                catch (Exception) { }
                titres[x] = titre;
            }
        }

        static List<string> Sources(List<GlobalSystemMediaTransportControlsSession> toutes)
        {
            return toutes.ConvertAll(x => { try { return x.SourceAppUserModelId ?? ""; } catch (Exception) { return ""; } });
        }

        // La session courante est un objet distinct de celui de la liste. On la retrouve par son application,
        // puis par son titre si l'application en a plusieurs.
        int IndiceCourant(List<GlobalSystemMediaTransportControlsSession> toutes, List<string> sources, out bool certain)
        {
            certain = false;
            GlobalSystemMediaTransportControlsSession c;
            string source = "", titre = null;
            try { c = gestion.GetCurrentSession(); if (c != null) source = c.SourceAppUserModelId ?? ""; }
            catch (Exception) { return -1; }
            if (c == null) { certain = true; return -1; }
            if (sources.FindAll(x => x == source).Count > 1)
            {
                try { var p = Attendre(c.TryGetMediaPropertiesAsync()); if (p != null) titre = p.Title ?? ""; }
                catch (Exception) { }
            }
            return IndiceCourant(sources, toutes.ConvertAll(x => { string t; return titres.TryGetValue(x, out t) ? t : null; }), source, titre, out certain);
        }

        // Index de la session courante dans la liste, -1 si aucune. « certain » est faux quand plusieurs
        // sessions correspondent.
        public static int IndiceCourant(IList<string> sources, IList<string> titresListe, string source, string titre, out bool certain)
        {
            int premiere = -1, nombre = 0, parTitre = -1, nombreParTitre = 0;
            for (int k = 0; k < sources.Count; k++)
            {
                if (sources[k] != source) continue;
                nombre++;
                if (premiere < 0) premiere = k;
                if (titre != null && titresListe[k] == titre) { nombreParTitre++; if (parTitre < 0) parTitre = k; }
            }
            certain = nombre == 1 || nombreParTitre == 1;
            if (nombre == 1) return premiere;
            return parTitre >= 0 ? parTitre : premiere;
        }

        // Windows livre ces avis sur ses propres fils. Sans désabonnement, l'un d'eux peut entrer dans le
        // programme pendant son arrêt et le faire planter (c0020001).
        void Desabonner()
        {
            foreach (var x in abonnees)
            {
                try
                {
                    x.MediaPropertiesChanged -= ProprietesChangent;
                    x.PlaybackInfoChanged -= LectureChange;
                    x.TimelinePropertiesChanged -= LectureChange;
                }
                catch (Exception) { }
            }
            abonnees.Clear();
            if (gestion == null) return;
            try
            {
                if (surCourante != null) gestion.CurrentSessionChanged -= surCourante;
                if (surSessions != null) gestion.SessionsChanged -= surSessions;
            }
            catch (Exception) { }
        }

        // Clé d'une session : l'application, plus un rang si elle en a plusieurs (« chrome », « chrome#2 »).
        public static List<string> Cles(IList<string> sources)
        {
            var l = new List<string>();
            var vus = new Dictionary<string, int>();
            foreach (var s in sources)
            {
                int n;
                vus.TryGetValue(s ?? "", out n);
                vus[s ?? ""] = ++n;
                l.Add(n == 1 ? (s ?? "") : (s ?? "") + "#" + n);
            }
            return l;
        }

        // Session à montrer : la choisie, sinon la courante, sinon la première ; -1 s'il n'y en a pas.
        public static int Montree(List<string> cles, string choix, int courante)
        {
            if (cles.Count == 0) return -1;
            int i = choix == null ? -1 : cles.IndexOf(choix);
            if (i >= 0) return i;
            return courante >= 0 && courante < cles.Count ? courante : 0;
        }

        // S'abonne aux sessions, relit celle qui est montrée et publie un nouveau relevé.
        void Relire()
        {
            var toutes = new List<GlobalSystemMediaTransportControlsSession>();
            try { foreach (var x in gestion.GetSessions()) toutes.Add(x); }
            catch (Exception e) { Journal.Erreur("Médias : sessions illisibles : " + e.Message); }
            foreach (var x in abonnees.ToArray())
            {
                if (toutes.Exists(y => ReferenceEquals(x, y))) continue;
                try
                {
                    x.MediaPropertiesChanged -= ProprietesChangent;
                    x.PlaybackInfoChanged -= LectureChange;
                    x.TimelinePropertiesChanged -= LectureChange;
                }
                catch (Exception) { }
                abonnees.Remove(x);
                titres.Remove(x);
            }
            foreach (var x in toutes)
            {
                if (abonnees.Exists(y => ReferenceEquals(x, y))) continue;
                x.MediaPropertiesChanged += ProprietesChangent;
                x.PlaybackInfoChanged += LectureChange;
                x.TimelinePropertiesChanged += LectureChange;
                abonnees.Add(x);
            }
            var sources = Sources(toutes);
            var cles = Cles(sources);
            LireTitres(toutes);
            bool certain;
            int ic = IndiceCourant(toutes, sources, out certain);
            SuivreCourante(ic < 0 ? "" : Identite(sources[ic], toutes[ic]), certain);
            int i = Montree(cles, choix, ic);
            var s = i < 0 ? null : toutes[i];
            if (!ReferenceEquals(s, session)) { session = s; aRelirePochette = true; }
            var n = new EtatMedia();
            for (int k = 0; k < toutes.Count; k++)
            {
                bool joue = false;
                try { var info = toutes[k].GetPlaybackInfo(); joue = info != null && info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing; }
                catch (Exception) { }
                string tk;
                titres.TryGetValue(toutes[k], out tk);
                n.Sources.Add(new SourceMedia { Cle = cles[k], Source = sources[k], Titre = tk ?? "", EnLecture = joue });
            }
            if (s != null)
            {
                try
                {
                    n.Cle = cles[i];
                    n.Source = s.SourceAppUserModelId ?? "";
                    var p = Attendre(s.TryGetMediaPropertiesAsync());
                    if (p != null)
                    {
                        n.Titre = p.Title ?? ""; n.Artiste = p.Artist ?? "";
                        n.Video = p.PlaybackType.HasValue && p.PlaybackType.Value == Windows.Media.MediaPlaybackType.Video;

                        if (string.IsNullOrEmpty(n.Artiste)) n.Artiste = p.AlbumArtist ?? "";
                        string cle = n.Source + "\n" + n.Titre + "\n" + n.Artiste;
                        if (aRelirePochette || cle != clePochette)
                        {
                            aRelirePochette = false; clePochette = cle;
                            pochette = p.Thumbnail != null ? LirePochette(p.Thumbnail) : null;
                        }
                    }
                    n.Pochette = pochette;
                    var l = s.GetPlaybackInfo();
                    if (l != null)
                    {
                        n.EnLecture = l.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                        n.PeutBasculer = l.Controls.IsPlayPauseToggleEnabled || l.Controls.IsPlayEnabled || l.Controls.IsPauseEnabled;
                        n.PeutPrecedent = l.Controls.IsPreviousEnabled;
                        n.PeutSuivant = l.Controls.IsNextEnabled;
                        n.PeutAvancer = l.Controls.IsPlaybackPositionEnabled;
                    }
                    var t = s.GetTimelineProperties();
                    if (t != null)
                    {
                        n.Duree = t.EndTime - t.StartTime;
                        n.Position = t.Position - t.StartTime;
                        n.Releve = t.LastUpdatedTime.Year > 2000 ? t.LastUpdatedTime.LocalDateTime : DateTime.Now;
                    }
                    n.Present = n.Titre != "" || n.EnLecture;
                }
                catch (Exception e) { Journal.Erreur("Médias : relevé impossible : " + e.Message); }
            }
            bool annonce = n.Present != etat.Present || n.EnLecture != etat.EnLecture || n.Titre != etat.Titre || n.Sources.Count != etat.Sources.Count;
            etat = n;
            if (annonce) Journal.Info("Médias : " + (n.Present ? (n.EnLecture ? "lecture" : "pause") + " de « " + n.Titre + " » (" + n.Source + ")" : "aucune lecture") + (n.Sources.Count > 1 ? ", " + n.Sources.Count + " sessions" : ""));
            if (change != null) change();
        }

        void ProprietesChangent(GlobalSystemMediaTransportControlsSession s, MediaPropertiesChangedEventArgs a) { aRelireTitres = true; aRelire = true; reveil.Set(); }
        void LectureChange(GlobalSystemMediaTransportControlsSession s, object a) { aRelire = true; reveil.Set(); }

        // Pochette recadrée au carré, ramenée à 64 pixels et prémultipliée.
        static ImagePixels LirePochette(Windows.Storage.Streams.IRandomAccessStreamReference r)
        {
            try
            {
                using (var flux = Attendre(r.OpenReadAsync()))
                {
                    if (flux == null) return null;
                    var dec = Attendre(BitmapDecoder.CreateAsync(flux));
                    if (dec == null) return null;
                    uint l = dec.OrientedPixelWidth, h = dec.OrientedPixelHeight, c = Math.Min(l, h);
                    if (c == 0) return null;
                    double k = (double)POCHETTE / c;
                    var tr = new BitmapTransform
                    {
                        ScaledWidth = (uint)Math.Max(POCHETTE, Math.Round(l * k)), ScaledHeight = (uint)Math.Max(POCHETTE, Math.Round(h * k)),
                        InterpolationMode = BitmapInterpolationMode.Fant,
                    };
                    tr.Bounds = new BitmapBounds { X = (tr.ScaledWidth - POCHETTE) / 2, Y = (tr.ScaledHeight - POCHETTE) / 2, Width = POCHETTE, Height = POCHETTE };
                    var px = Attendre(dec.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, tr,
                        ExifOrientationMode.RespectExifOrientation, ColorManagementMode.DoNotColorManage));
                    if (px == null) return null;
                    var octets = px.DetachPixelData();
                    return octets.Length == POCHETTE * POCHETTE * 4 ? new ImagePixels(POCHETTE, POCHETTE, octets) : null;
                }
            }
            catch (Exception e) { Journal.Erreur("Médias : pochette illisible : " + e.Message); return null; }
        }

        static T Attendre<T>(IAsyncOperation<T> op) { return Asynchrone.Attendre(op, ATTENTE_MS); }

        public void Dispose()
        {
            fin = true;
            reveil.Set();
            if (fil != null && !fil.Join(ARRET_MS)) Journal.Erreur("Médias : fil encore occupé à l'arrêt (" + ARRET_MS + " ms)");
        }
    }
}
