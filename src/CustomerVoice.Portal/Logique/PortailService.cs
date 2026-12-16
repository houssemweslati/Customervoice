using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CustomerVoice.Crm;
using CustomerVoice.Domain.Invitations;
using CustomerVoice.Domain.Variables;

namespace CustomerVoice.Portal.Logique
{
    public enum EtatLien { Introuvable, Expire, DejaRepondu, Valide }

    /// <summary>Ce qu'il faut pour afficher une enquête : définition (variables appliquées), langue, thème.</summary>
    public sealed class EnqueteAAfficher
    {
        public EtatLien Etat; public string Definition; public string Langue; public IList<string> Langues; public string Titre; public string Logo; public string Couleur;
        public Guid? InvitationId; public Guid? ContactId; public Guid? VersionId;
    }

    /// <summary>Logo et couleur de l'organisation, pour les pages sans enquête (accueil, lien expiré, désinscription…).</summary>
    public sealed class ThemePortail { public string Logo; public string Couleur; }

    /// <summary>Image de logo vérifiée, prête à servir.</summary>
    public sealed class LogoImage
    {
        public LogoImage(byte[] contenu, string mime, string version) { Contenu = contenu; Mime = mime; Version = version; }
        public byte[] Contenu { get; }
        public string Mime { get; }
        /// <summary>Change quand le logo change : mis dans l'adresse pour que les navigateurs ne gardent pas l'ancien.</summary>
        public string Version { get; }
    }

    /// <summary>Petit cache en mémoire (logos, configuration) : évite une lecture CRM à chaque page. Partagé par les requêtes.</summary>
    public sealed class CacheTheme
    {
        public static readonly TimeSpan Duree = TimeSpan.FromMinutes(5);
        readonly Dictionary<string, KeyValuePair<DateTime, object>> _d = new Dictionary<string, KeyValuePair<DateTime, object>>();

        public int Nombre { get { lock (_d) return _d.Count; } }
        public void Vider() { lock (_d) _d.Clear(); }

        public T Obtenir<T>(string cle, DateTime maintenantUtc, Func<T> lire) where T : class
        {
            lock (_d)
            {
                KeyValuePair<DateTime, object> v;
                if (_d.TryGetValue(cle, out v) && v.Key > maintenantUtc) return (T)v.Value;
            }
            var r = lire();
            lock (_d) { if (_d.Count > 2000) _d.Clear(); _d[cle] = new KeyValuePair<DateTime, object>(maintenantUtc + Duree, r); }
            return r;
        }
    }

    public enum ResultatEnvoi { Enregistree, MiseEnFile, Robot, Invalide, Expire, DejaRepondu, Introuvable }

    public sealed class Envoi
    {
        public Envoi(ResultatEnvoi r, string message = null) { Resultat = r; Message = message; }
        public ResultatEnvoi Resultat { get; }
        public string Message { get; }
    }

    /// <summary>
    /// Portail public : lecture du lien (jeton haché, jamais stocké en clair), ouverture, réponse, désinscription, lien permanent.
    /// Une réponse qui ne peut pas être écrite dans le CRM est gardée dans la file locale et rejouée plus tard, sans doublon.
    /// </summary>
    public sealed class PortailService
    {
        public const int TailleMaxFichier = 5 * 1024 * 1024;
        /// <summary>Taille maximale d'un logo servi (l'éditeur refuse déjà au-delà de 512 Ko).</summary>
        public const int TailleMaxLogo = 1024 * 1024;
        static readonly Dictionary<string, string> TypesPermis = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        { { "application/pdf", ".pdf" }, { "image/jpeg", ".jpg" }, { "image/png", ".png" } };

        readonly IEnquetesStore _store;
        readonly FileAttente _file;
        readonly Func<DateTime> _maintenant;
        readonly Action<string, Exception> _log;
        readonly CacheTheme _cache;

        public PortailService(IEnquetesStore store, FileAttente file, Func<DateTime> maintenant, Action<string, Exception> journal = null, CacheTheme cache = null)
        { _store = store; _file = file; _maintenant = maintenant; _log = journal ?? ((m, e) => { }); _cache = cache ?? new CacheTheme(); }

        // ---------- Thème et logo (stockés dans le CRM) ----------

        sealed class Absent { public static readonly Absent Valeur = new Absent(); }

        ConfigurationInfo Config() { return _cache.Obtenir("config", _maintenant(), () => _store.Configuration()); }

        /// <summary>Note « inet_logo » d'un enregistrement, vérifiée : PNG, JPEG ou GIF réel, 1 Mo au plus.</summary>
        LogoImage LogoDe(Guid objet)
        {
            var r = _cache.Obtenir<object>("logo:" + objet.ToString("N"), _maintenant(), () =>
            {
                var l = _store.Logo(objet);
                var mime = l == null ? null : Pages.TypeImage(l.Contenu);
                if (mime == null || l.Contenu.Length > TailleMaxLogo) return Absent.Valeur;
                return new LogoImage(l.Contenu, mime, l.ModifieLeUtc.Ticks.ToString("x"));
            });
            return r as LogoImage;
        }

        LogoImage LogoOrganisation()
        {
            var cfg = Config();
            return cfg == null || !cfg.Id.HasValue ? null : LogoDe(cfg.Id.Value);
        }

        /// <summary>GET /survey/logo/{id} : id = enquête (son logo, à défaut celui de l'organisation) ou « organisation ». Null si aucun.</summary>
        public LogoImage Logo(string id)
        {
            if (id == "organisation") return LogoOrganisation();
            Guid g;
            if (!Guid.TryParseExact(id ?? "", "N", out g)) return null;
            return LogoDe(g) ?? LogoOrganisation();
        }

        /// <summary>Priorité : logo de l'enquête dans le CRM, ancienne adresse https, logo de l'organisation.</summary>
        string UrlLogo(EnqueteInfo e)
        {
            try
            {
                var propre = LogoDe(e.Id);
                if (propre != null) return "/survey/logo/" + e.Id.ToString("N") + "?v=" + propre.Version;
                if (!string.IsNullOrEmpty(e.Logo) && e.Logo.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return e.Logo;
                var org = LogoOrganisation();
                return org == null ? null : "/survey/logo/" + e.Id.ToString("N") + "?v=" + org.Version;
            }
            catch (Exception x) { _log("Logo non lu", x); return null; }
        }

        string CouleurDe(EnqueteInfo e)
        {
            if (Pages.CouleurValide(e.Couleur)) return e.Couleur;
            try { var c = Config(); return c != null && Pages.CouleurValide(c.Couleur) ? c.Couleur : null; }
            catch (Exception x) { _log("Configuration non lue", x); return null; }
        }

        /// <summary>Thème des pages sans enquête ; jamais d'exception (thème par défaut si le CRM ne répond pas).</summary>
        public ThemePortail ThemeOrganisation()
        {
            try
            {
                var c = Config();
                var l = LogoOrganisation();
                return new ThemePortail { Couleur = c != null && Pages.CouleurValide(c.Couleur) ? c.Couleur : null, Logo = l == null ? null : "/survey/logo/organisation?v=" + l.Version };
            }
            catch (Exception x) { _log("Thème non lu", x); return new ThemePortail(); }
        }

        public static bool JetonPlausible(string jeton)
        {
            return !string.IsNullOrEmpty(jeton) && jeton.Length >= 20 && jeton.Length <= 100 && jeton.All(c => (c < 128 && char.IsLetterOrDigit(c)) || c == '-' || c == '_');
        }

        InvitationInfo Invitation(string jeton) { return JetonPlausible(jeton) ? _store.InvitationParHash(TokenService.Hash(jeton)) : null; }

        EtatLien Etat(InvitationInfo i)
        {
            if (i == null || i.VersionId == null || i.Statut == Statuts.InvIgnoree || i.Statut == Statuts.InvRefus || i.Statut == Statuts.InvInjoignable) return EtatLien.Introuvable;
            if (i.Statut == Statuts.InvRepondue) return EtatLien.DejaRepondu;
            if (i.Statut == Statuts.InvExpiree || (i.ExpirationUtc.HasValue && i.ExpirationUtc.Value <= _maintenant())) return EtatLien.Expire;
            return EtatLien.Valide;
        }

        static EnqueteAAfficher Vide(EtatLien e, string langue) { return new EnqueteAAfficher { Etat = e, Langue = langue, Langues = new[] { "fr", "ar", "en" } }; }

        /// <summary>GET /survey/{jeton} : enregistre le clic et prépare l'affichage.</summary>
        public EnqueteAAfficher Ouvrir(string jeton, string langueDemandee, IEnumerable<string> navigateur)
        {
            var i = Invitation(jeton);
            var etat = Etat(i);
            if (etat != EtatLien.Valide) return Vide(etat, Choisir(null, langueDemandee, null, navigateur));
            var version = _store.Version(i.VersionId.Value);
            var enquete = _store.Enquete(i.EnqueteId);
            if (version == null || enquete == null) return Vide(EtatLien.Introuvable, "fr");
            try { _store.MarquerVue(i.Id, true, _maintenant()); }
            catch (Exception e) { _log("Clic non enregistré", e); }
            var langues = Langues(enquete.Langues);
            var langueContact = i.ContactId.HasValue ? _store.LangueContact(i.ContactId.Value) : null;
            return new EnqueteAAfficher
            {
                Etat = EtatLien.Valide, Definition = VariablesSurvey.Appliquer(version.Definition, InvitationVariables.FromJson(i.Variables)),
                Langue = Choisir(langues, langueDemandee, langueContact, navigateur), Langues = langues, Titre = enquete.Nom, Logo = UrlLogo(enquete), Couleur = CouleurDe(enquete),
                InvitationId = i.Id, ContactId = i.ContactId, VersionId = version.Id,
            };
        }

        /// <summary>Pixel d'ouverture de l'e-mail : ne lève jamais d'exception.</summary>
        public void Pixel(string jeton)
        {
            try
            {
                var i = Invitation(jeton);
                if (i != null && Etat(i) == EtatLien.Valide && i.OuvertLe == null) _store.MarquerVue(i.Id, false, _maintenant());
            }
            catch (Exception e) { _log("Ouverture non enregistrée", e); }
        }

        /// <summary>POST /survey/{jeton} — corps : {"data": {…}, "site": ""} (site = champ piège).</summary>
        public Envoi Repondre(string jeton, string corps)
        {
            Dictionary<string, object> donnees; bool robot;
            if (!Lire(corps, out donnees, out robot)) return new Envoi(ResultatEnvoi.Invalide, "Réponse illisible.");
            if (robot) return new Envoi(ResultatEnvoi.Robot);
            InvitationInfo i;
            try { i = Invitation(jeton); }
            catch (Exception e) when (Indisponible(e))
            {
                // CRM injoignable : le jeton sera vérifié au rejeu.
                _file.Deposer(new ElementFile { Cle = Guid.NewGuid().ToString("N"), Jeton = jeton, Canal = Statuts.CanalEmail, Donnees = Json.Ecrire(donnees), RecuLe = _maintenant() });
                return new Envoi(ResultatEnvoi.MiseEnFile);
            }
            var etat = Etat(i);
            if (etat == EtatLien.Introuvable) return new Envoi(ResultatEnvoi.Introuvable);
            if (etat == EtatLien.Expire) return new Envoi(ResultatEnvoi.Expire);
            if (etat == EtatLien.DejaRepondu) return new Envoi(ResultatEnvoi.DejaRepondu);
            var enquete = _store.Enquete(i.EnqueteId);
            return Enregistrer(new ElementFile
            {
                Cle = i.Id.ToString("N"), InvitationId = i.Id, VersionId = i.VersionId, ContactId = i.ContactId, Canal = Statuts.CanalEmail,
                Donnees = Json.Ecrire(donnees), RecuLe = _maintenant(), NomEnquete = enquete == null ? null : enquete.Nom,
            });
        }

        /// <summary>GET /survey/q/{code} : enquête publiée, réponse anonyme.</summary>
        public EnqueteAAfficher OuvrirPermanent(string code, string langueDemandee, IEnumerable<string> navigateur)
        {
            var e = CodeValide(code) ? _store.EnqueteParCode(code) : null;
            if (e == null || e.Statut != Statuts.EnqPubliee || e.VersionPubliee == null) return Vide(EtatLien.Introuvable, Choisir(null, langueDemandee, null, navigateur));
            var v = _store.Version(e.VersionPubliee.Value);
            if (v == null) return Vide(EtatLien.Introuvable, "fr");
            var langues = Langues(e.Langues);
            return new EnqueteAAfficher
            {
                Etat = EtatLien.Valide, Definition = VariablesSurvey.Appliquer(v.Definition, new Dictionary<string, string> { { "enquete.nom", e.Nom } }),
                Langue = Choisir(langues, langueDemandee, null, navigateur), Langues = langues, Titre = e.Nom, Logo = UrlLogo(e), Couleur = CouleurDe(e), VersionId = v.Id,
            };
        }

        public Envoi RepondrePermanent(string code, string corps)
        {
            Dictionary<string, object> donnees; bool robot;
            if (!Lire(corps, out donnees, out robot)) return new Envoi(ResultatEnvoi.Invalide, "Réponse illisible.");
            if (robot) return new Envoi(ResultatEnvoi.Robot);
            var e = CodeValide(code) ? _store.EnqueteParCode(code) : null;
            if (e == null || e.Statut != Statuts.EnqPubliee || e.VersionPubliee == null) return new Envoi(ResultatEnvoi.Introuvable);
            return Enregistrer(new ElementFile { Cle = Guid.NewGuid().ToString("N"), VersionId = e.VersionPubliee, Canal = Statuts.CanalEmail, Donnees = Json.Ecrire(donnees), RecuLe = _maintenant(), NomEnquete = e.Nom });
        }

        public bool LienDesinscriptionValide(string jeton) { var i = Invitation(jeton); return i != null && i.ContactId != null; }

        public bool Desinscrire(string jeton)
        {
            var i = Invitation(jeton);
            if (i == null || i.ContactId == null) return false;
            _store.Desinscrire(i.ContactId.Value, _maintenant());
            return true;
        }

        Envoi Enregistrer(ElementFile e)
        {
            string sans, erreur; List<FichierJoint> fichiers;
            if (!ExtraireFichiers(e.Donnees, out sans, out fichiers, out erreur)) return new Envoi(ResultatEnvoi.Invalide, erreur);
            try { Ecrire(e); return new Envoi(ResultatEnvoi.Enregistree); }
            catch (Exception ex) when (Indisponible(ex))
            {
                _log("CRM indisponible : réponse mise en file " + e.Cle, ex);
                _file.Deposer(e);
                return new Envoi(ResultatEnvoi.MiseEnFile);
            }
        }

        /// <summary>Écrit une réponse (directe ou rejouée). Une invitation déjà répondue n'en reçoit pas d'autre.</summary>
        void Ecrire(ElementFile e)
        {
            if (e.InvitationId.HasValue && _store.ReponseExiste(e.InvitationId.Value)) return;
            string sans, erreur; List<FichierJoint> fichiers;
            if (!ExtraireFichiers(e.Donnees, out sans, out fichiers, out erreur)) { sans = e.Donnees; fichiers = new List<FichierJoint>(); }
            var nom = (e.NomEnquete ?? "Réponse") + " — " + e.RecuLe.ToString("yyyy-MM-dd HH:mm");
            var id = _store.CreerReponse(new ReponseACreer(e.InvitationId, e.VersionId.Value, e.ContactId, e.Canal, sans, nom.Length > 100 ? nom.Substring(0, 99) + "…" : nom));
            foreach (var f in fichiers)
            {
                try { _store.AjouterFichier(id, f); }
                catch (Exception ex) { _log("Fichier joint " + f.Nom + " non enregistré", ex); }
            }
        }

        /// <summary>Rejoue la file locale ; renvoie le nombre d'éléments restants.</summary>
        public int Rejouer()
        {
            foreach (var e in _file.Lister())
            {
                try
                {
                    var element = e;
                    if (element.Jeton != null)
                    {
                        var i = Invitation(element.Jeton);
                        if (i == null || i.VersionId == null || i.Statut == Statuts.InvIgnoree || i.Statut == Statuts.InvRefus || i.Statut == Statuts.InvInjoignable)
                        { _log("Réponse en file abandonnée : lien invalide " + element.Cle, null); _file.Retirer(element.Cle); continue; }
                        // Le lien a pu expirer entre-temps : la réponse avait été donnée à temps.
                        element = element.Copie(); element.Jeton = null; element.InvitationId = i.Id; element.VersionId = i.VersionId; element.ContactId = i.ContactId;
                    }
                    Ecrire(element);
                    _file.Retirer(e.Cle);
                }
                catch (Exception ex) when (Indisponible(ex)) { break; }
                catch (Exception ex) { _log("Réponse en file non rejouée " + e.Cle, ex); }
            }
            return _file.Nombre;
        }

        static bool Lire(string corps, out Dictionary<string, object> donnees, out bool robot)
        {
            donnees = null; robot = false;
            try
            {
                var o = Json.Objet(corps ?? "");
                donnees = o.O("data");
                if (donnees == null) return false;
                robot = !string.IsNullOrEmpty(o.S("site"));
                return true;
            }
            catch (FormatException) { return false; }
            catch (Exception) { return false; }
        }

        /// <summary>
        /// Sépare les fichiers joints (format SurveyJS : [{name, type, content: "data:…;base64,…"}]) des données :
        /// dans les données ne restent que le nom et le type. 5 Mo par fichier ; pdf, jpg et png ; contenu réel vérifié.
        /// </summary>
        public static bool ExtraireFichiers(string donnees, out string sansFichiers, out List<FichierJoint> fichiers, out string erreur)
        {
            fichiers = new List<FichierJoint>(); erreur = ""; sansFichiers = donnees;
            Dictionary<string, object> racine;
            try { racine = Json.Lire(donnees) as Dictionary<string, object>; } catch (FormatException) { racine = null; }
            if (racine == null) { erreur = "Réponse illisible."; return false; }
            foreach (var cle in racine.Keys.ToList())
            {
                var a = racine[cle] as List<object>;
                if (a == null || a.Count == 0 || a.Any(x => !(x is Dictionary<string, object>) || !((Dictionary<string, object>)x).ContainsKey("content"))) continue;
                var resume = new List<object>();
                foreach (Dictionary<string, object> o in a)
                {
                    var nom = Path.GetFileName(o.S("name") ?? "fichier");
                    var contenu = o.S("content") ?? "";
                    var virgule = contenu.IndexOf(',');
                    var entete = virgule > 0 ? contenu.Substring(0, virgule) : "";
                    var mime = entete.StartsWith("data:", StringComparison.Ordinal) ? entete.Substring(5).Split(';')[0] : (o.S("type") ?? "");
                    string ext;
                    if (!TypesPermis.TryGetValue(mime, out ext)) { erreur = "Type de fichier refusé : " + nom + " (pdf, jpg ou png seulement)."; return false; }
                    byte[] octets;
                    try { octets = Convert.FromBase64String(contenu.Substring(virgule + 1)); }
                    catch (FormatException) { erreur = "Fichier illisible : " + nom + "."; return false; }
                    if (octets.Length > TailleMaxFichier) { erreur = "Fichier trop volumineux : " + nom + " (5 Mo maximum)."; return false; }
                    if (!SignatureValide(octets, mime)) { erreur = "Le contenu de " + nom + " ne correspond pas à son type."; return false; }
                    if (!nom.EndsWith(ext, StringComparison.OrdinalIgnoreCase) && !(ext == ".jpg" && nom.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase))) nom += ext;
                    fichiers.Add(new FichierJoint(nom, mime, octets));
                    resume.Add(new Dictionary<string, object> { { "name", nom }, { "type", mime } });
                }
                racine[cle] = resume;
            }
            sansFichiers = Json.Ecrire(racine);
            return true;
        }

        static bool SignatureValide(byte[] b, string mime)
        {
            switch (mime.ToLowerInvariant())
            {
                case "application/pdf": return b.Length > 4 && b[0] == 0x25 && b[1] == 0x50 && b[2] == 0x44 && b[3] == 0x46;
                case "image/png": return b.Length > 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47;
                case "image/jpeg": return b.Length > 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF;
                default: return false;
            }
        }

        public static IList<string> Langues(string s)
        {
            var l = (s ?? "fr").Split(',').Select(x => x.Trim()).Where(x => x == "fr" || x == "ar" || x == "en").ToList();
            if (!l.Contains("fr")) l.Insert(0, "fr");
            return l.Distinct().ToList();
        }

        /// <summary>Langue : demandée (?lang), sinon celle du contact, sinon celle du navigateur, sinon français.</summary>
        public static string Choisir(IList<string> langues, string demandee, string contact, IEnumerable<string> navigateur)
        {
            langues = langues ?? new[] { "fr", "ar", "en" };
            foreach (var c in new[] { demandee, contact }.Concat((navigateur ?? new string[0]).Select(x => x != null && x.Length >= 2 ? x.Substring(0, 2).ToLowerInvariant() : x)))
                if (c != null && langues.Contains(c)) return c;
            return "fr";
        }

        static bool CodeValide(string code)
        {
            return code != null && code.Length >= 2 && code.Length <= 20 && code.All(c => (c < 128 && char.IsLetterOrDigit(c)) || c == '-' || c == '_');
        }

        /// <summary>Erreurs « réessayer plus tard » : réseau, délai, service CRM indisponible.</summary>
        public static bool Indisponible(Exception e)
        {
            if (e == null) return false;
            if (e is CrmIndisponibleException || e is TimeoutException || e is System.Net.WebException || e is System.Net.Http.HttpRequestException) return true;
            var n = e.GetType().Name;
            if (n == "CommunicationException" || n == "EndpointNotFoundException" || n == "ServerTooBusyException") return true;
            var a = e as AggregateException;
            return (a != null && a.InnerExceptions.Any(Indisponible)) || Indisponible(e.InnerException);
        }
    }
}
