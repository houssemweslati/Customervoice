using System.Text.Json;
using System.Text.Json.Nodes;
using Enquetes.Domain.Invitations;
using Enquetes.Domain.Variables;
using Enquetes.Service.Crm;

namespace Enquetes.Service.Portail;

public enum EtatLien { Introuvable, Expire, DejaRepondu, Valide }

/// <summary>Ce qu'il faut pour afficher une enquête : définition (variables appliquées), langue, thème.</summary>
public sealed record EnqueteAAfficher(EtatLien Etat, string? Definition, string Langue, IReadOnlyList<string> Langues, string? Titre,
    string? Logo, string? Couleur, Guid? InvitationId = null, Guid? ContactId = null, Guid? VersionId = null);

public enum ResultatEnvoi { Enregistree, MiseEnFile, Robot, Invalide, Expire, DejaRepondu, Introuvable }

public sealed record Envoi(ResultatEnvoi Resultat, string? Message = null);

/// <summary>
/// Portail public : lecture du lien (jeton haché, jamais stocké en clair), ouverture, réponse, désinscription, lien permanent.
/// Une réponse qui ne peut pas être écrite dans le CRM est gardée dans la file locale et rejouée plus tard.
/// </summary>
public sealed class PortailService
{
    public const int TailleMaxFichier = 5 * 1024 * 1024;
    static readonly Dictionary<string, string> TypesPermis = new(StringComparer.OrdinalIgnoreCase)
    {
        ["application/pdf"] = ".pdf", ["image/jpeg"] = ".jpg", ["image/png"] = ".png",
    };

    readonly IEnquetesStore _store;
    readonly FileAttente _file;
    readonly Func<DateTime> _maintenant;
    readonly ILogger<PortailService> _log;

    public PortailService(IEnquetesStore store, FileAttente file, Func<DateTime> maintenant, ILogger<PortailService> log)
    { _store = store; _file = file; _maintenant = maintenant; _log = log; }

    static bool JetonPlausible(string? jeton) => !string.IsNullOrEmpty(jeton) && jeton.Length is >= 20 and <= 100
        && jeton.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    async Task<InvitationInfo?> Invitation(string jeton, CancellationToken ct) =>
        JetonPlausible(jeton) ? await _store.InvitationParHash(TokenService.Hash(jeton), ct) : null;

    EtatLien Etat(InvitationInfo? i)
    {
        if (i == null || i.VersionId == null || i.Statut is Statuts.InvIgnoree or Statuts.InvRefus or Statuts.InvInjoignable) return EtatLien.Introuvable;
        if (i.Statut == Statuts.InvRepondue) return EtatLien.DejaRepondu;
        if (i.Statut == Statuts.InvExpiree || (i.ExpirationUtc.HasValue && i.ExpirationUtc.Value <= _maintenant())) return EtatLien.Expire;
        return EtatLien.Valide;
    }

    /// <summary>GET /r/{jeton} : enregistre le clic et prépare l'affichage.</summary>
    public async Task<EnqueteAAfficher> Ouvrir(string jeton, string? langueDemandee, IEnumerable<string> languesNavigateur, CancellationToken ct)
    {
        var i = await Invitation(jeton, ct);
        var etat = Etat(i);
        if (etat != EtatLien.Valide) return new EnqueteAAfficher(etat, null, Choisir(null, langueDemandee, null, languesNavigateur), ["fr", "ar", "en"], null, null, null);
        var version = await _store.Version(i!.VersionId!.Value, ct);
        var enquete = await _store.Enquete(i.EnqueteId, ct);
        if (version == null || enquete == null) return new EnqueteAAfficher(EtatLien.Introuvable, null, "fr", ["fr"], null, null, null);
        try { await _store.MarquerVue(i.Id, clic: true, _maintenant(), ct); }
        catch (Exception e) { _log.LogWarning(e, "Clic non enregistré pour l'invitation {Id}", i.Id); }
        var langues = Langues(enquete.Langues);
        var langueContact = i.ContactId.HasValue ? await _store.LangueContact(i.ContactId.Value, ct) : null;
        var variables = InvitationVariables.FromJson(i.Variables);
        return new EnqueteAAfficher(EtatLien.Valide, VariablesSurvey.Appliquer(version.Definition, variables),
            Choisir(langues, langueDemandee, langueContact, languesNavigateur), langues, enquete.Nom, enquete.Logo, enquete.Couleur, i.Id, i.ContactId, version.Id);
    }

    /// <summary>GET /o/{jeton}.gif : ouverture de l'e-mail. Ne lève jamais d'exception (le pixel est toujours servi).</summary>
    public async Task Pixel(string jeton, CancellationToken ct)
    {
        try
        {
            var i = await Invitation(jeton, ct);
            if (i != null && Etat(i) == EtatLien.Valide && i.OuvertLe == null) await _store.MarquerVue(i.Id, clic: false, _maintenant(), ct);
        }
        catch (Exception e) { _log.LogWarning(e, "Ouverture non enregistrée"); }
    }

    /// <summary>POST /r/{jeton}.</summary>
    public async Task<Envoi> Repondre(string jeton, string corps, CancellationToken ct)
    {
        if (!Lire(corps, out var donnees, out var robot)) return new(ResultatEnvoi.Invalide, "Réponse illisible.");
        if (robot) return new(ResultatEnvoi.Robot);
        InvitationInfo? i;
        try { i = await Invitation(jeton, ct); }
        catch (Exception e) when (Indisponible(e))
        {
            // Le CRM est injoignable : on ne peut pas vérifier le jeton maintenant ; il le sera au rejeu.
            _file.Deposer(new ElementFile(Guid.NewGuid().ToString("N"), jeton, null, null, null, Statuts.CanalEmail, donnees!.ToJsonString(), _maintenant()));
            return new(ResultatEnvoi.MiseEnFile);
        }
        var etat = Etat(i);
        if (etat == EtatLien.Introuvable) return new(ResultatEnvoi.Introuvable);
        if (etat == EtatLien.Expire) return new(ResultatEnvoi.Expire);
        if (etat == EtatLien.DejaRepondu) return new(ResultatEnvoi.DejaRepondu);
        var enquete = await _store.Enquete(i!.EnqueteId, ct);
        return await Enregistrer(new ElementFile(i.Id.ToString("N"), null, i.Id, i.VersionId, i.ContactId, Statuts.CanalEmail,
            donnees!.ToJsonString(), _maintenant()), enquete?.Nom, ct);
    }

    /// <summary>GET /q/{code} : enquête publiée, réponse anonyme.</summary>
    public async Task<EnqueteAAfficher> OuvrirPermanent(string code, string? langueDemandee, IEnumerable<string> languesNavigateur, CancellationToken ct)
    {
        var e = CodeValide(code) ? await _store.EnqueteParCode(code, ct) : null;
        if (e == null || e.Statut != Statuts.EnqPubliee || e.VersionPubliee == null)
            return new EnqueteAAfficher(EtatLien.Introuvable, null, Choisir(null, langueDemandee, null, languesNavigateur), ["fr", "ar", "en"], null, null, null);
        var v = await _store.Version(e.VersionPubliee.Value, ct);
        if (v == null) return new EnqueteAAfficher(EtatLien.Introuvable, null, "fr", ["fr"], null, null, null);
        var langues = Langues(e.Langues);
        return new EnqueteAAfficher(EtatLien.Valide, VariablesSurvey.Appliquer(v.Definition, new Dictionary<string, string> { ["enquete.nom"] = e.Nom }),
            Choisir(langues, langueDemandee, null, languesNavigateur), langues, e.Nom, e.Logo, e.Couleur, VersionId: v.Id);
    }

    public async Task<Envoi> RepondrePermanent(string code, string corps, CancellationToken ct)
    {
        if (!Lire(corps, out var donnees, out var robot)) return new(ResultatEnvoi.Invalide, "Réponse illisible.");
        if (robot) return new(ResultatEnvoi.Robot);
        var e = CodeValide(code) ? await _store.EnqueteParCode(code, ct) : null;
        if (e == null || e.Statut != Statuts.EnqPubliee || e.VersionPubliee == null) return new(ResultatEnvoi.Introuvable);
        return await Enregistrer(new ElementFile(Guid.NewGuid().ToString("N"), null, null, e.VersionPubliee, null, Statuts.CanalEmail,
            donnees!.ToJsonString(), _maintenant()), e.Nom, ct);
    }

    /// <summary>GET /d/{jeton} : la page de confirmation. POST : désinscription.</summary>
    public async Task<bool> LienDesinscriptionValide(string jeton, CancellationToken ct) => (await Invitation(jeton, ct))?.ContactId != null;

    public async Task<bool> Desinscrire(string jeton, CancellationToken ct)
    {
        var i = await Invitation(jeton, ct);
        if (i?.ContactId == null) return false;
        await _store.Desinscrire(i.ContactId.Value, _maintenant(), ct);
        return true;
    }

    async Task<Envoi> Enregistrer(ElementFile e, string? nomEnquete, CancellationToken ct)
    {
        string erreur;
        if (!ExtraireFichiers(e.Donnees, out _, out _, out erreur)) return new(ResultatEnvoi.Invalide, erreur);
        try
        {
            await Ecrire(e with { NomEnquete = nomEnquete }, ct);
            return new(ResultatEnvoi.Enregistree);
        }
        catch (Exception ex) when (Indisponible(ex))
        {
            _log.LogWarning(ex, "CRM indisponible : réponse mise en file ({Cle})", e.Cle);
            _file.Deposer(e with { NomEnquete = nomEnquete });
            return new(ResultatEnvoi.MiseEnFile);
        }
    }

    /// <summary>Écrit une réponse (directe ou rejouée). Sans doublon : une invitation déjà répondue n'en reçoit pas d'autre.</summary>
    async Task Ecrire(ElementFile e, CancellationToken ct)
    {
        if (e.InvitationId.HasValue && await _store.ReponseExiste(e.InvitationId.Value, ct)) return;
        ExtraireFichiers(e.Donnees, out var sansFichiers, out var fichiers, out _);
        var id = await _store.CreerReponse(new ReponseACreer(e.InvitationId, e.VersionId!.Value, e.ContactId, e.Canal, sansFichiers,
            Tronquer((e.NomEnquete ?? "Réponse") + " — " + e.RecuLe.ToString("yyyy-MM-dd HH:mm"), 100)), ct);
        foreach (var f in fichiers)
        {
            try { await _store.AjouterFichier(id, f, ct); }
            catch (Exception ex) { _log.LogError(ex, "Fichier joint {Nom} non enregistré sur la réponse {Id}", f.Nom, id); }
        }
    }

    /// <summary>Rejoue la file locale. Renvoie le nombre d'éléments restants.</summary>
    public async Task<int> Rejouer(CancellationToken ct)
    {
        foreach (var e in _file.Lister())
        {
            try
            {
                var element = e;
                if (element.Jeton != null)
                {
                    // Reçu pendant une panne avant toute vérification : on vérifie le jeton maintenant.
                    var i = await Invitation(element.Jeton, ct);
                    if (i == null || i.VersionId == null || i.Statut is Statuts.InvIgnoree or Statuts.InvRefus or Statuts.InvInjoignable)
                    { _log.LogWarning("Réponse en file abandonnée : lien invalide ({Cle})", element.Cle); _file.Retirer(element.Cle); continue; }
                    // Le lien a pu expirer entre-temps : la réponse avait été donnée à temps.
                    element = element with { Jeton = null, InvitationId = i.Id, VersionId = i.VersionId, ContactId = i.ContactId };
                }
                await Ecrire(element, ct);
                _file.Retirer(e.Cle);
            }
            catch (Exception ex) when (Indisponible(ex)) { break; }
            catch (Exception ex) { _log.LogError(ex, "Réponse en file {Cle} non rejouée", e.Cle); }
        }
        return _file.Nombre;
    }

    static bool Lire(string corps, out JsonObject? donnees, out bool robot)
    {
        donnees = null; robot = false;
        try
        {
            var n = JsonNode.Parse(corps) as JsonObject;
            if (n == null || n["data"] is not JsonObject d) return false;
            // Champ piège : invisible pour un humain, rempli par les robots.
            robot = !string.IsNullOrEmpty(n["site"]?.GetValue<string>());
            donnees = (JsonObject)d.DeepClone();
            return true;
        }
        catch (Exception) { return false; }
    }

    /// <summary>
    /// Sépare les fichiers joints (format SurveyJS : [{name, type, content: "data:…;base64,…"}]) des données.
    /// Dans les données ne restent que le nom et le type. 5 Mo maximum par fichier ; pdf, jpg et png seulement.
    /// </summary>
    public static bool ExtraireFichiers(string donnees, out string sansFichiers, out List<FichierJoint> fichiers, out string erreur)
    {
        fichiers = new(); erreur = ""; sansFichiers = donnees;
        var racine = JsonNode.Parse(donnees) as JsonObject;
        if (racine == null) { erreur = "Réponse illisible."; return false; }
        foreach (var (cle, valeur) in racine.ToList())
        {
            if (valeur is not JsonArray a || a.Count == 0 || a.Any(x => x is not JsonObject o || o["content"] is null)) continue;
            var resume = new JsonArray();
            foreach (JsonObject o in a.Cast<JsonObject>())
            {
                var nom = Path.GetFileName(o["name"]?.GetValue<string>() ?? "fichier");
                var contenu = o["content"]!.GetValue<string>();
                var virgule = contenu.IndexOf(',');
                var entete = virgule > 0 ? contenu[..virgule] : "";
                var mime = entete.StartsWith("data:") ? entete[5..].Split(';')[0] : (o["type"]?.GetValue<string>() ?? "");
                if (!TypesPermis.TryGetValue(mime, out var ext)) { erreur = "Type de fichier refusé : " + nom + " (pdf, jpg ou png seulement)."; return false; }
                byte[] octets;
                try { octets = Convert.FromBase64String(contenu[(virgule + 1)..]); }
                catch (FormatException) { erreur = "Fichier illisible : " + nom + "."; return false; }
                if (octets.Length > TailleMaxFichier) { erreur = "Fichier trop volumineux : " + nom + " (5 Mo maximum)."; return false; }
                if (!SignatureValide(octets, mime)) { erreur = "Le contenu de " + nom + " ne correspond pas à son type."; return false; }
                if (!nom.EndsWith(ext, StringComparison.OrdinalIgnoreCase) && !(ext == ".jpg" && nom.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase))) nom += ext;
                fichiers.Add(new FichierJoint(nom, mime, octets));
                resume.Add(new JsonObject { ["name"] = nom, ["type"] = mime });
            }
            racine[cle] = resume;
        }
        sansFichiers = racine.ToJsonString();
        return true;
    }

    static bool SignatureValide(byte[] b, string mime) => mime switch
    {
        "application/pdf" => b.Length > 4 && b[0] == 0x25 && b[1] == 0x50 && b[2] == 0x44 && b[3] == 0x46,
        "image/png" => b.Length > 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47,
        "image/jpeg" => b.Length > 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF,
        _ => false,
    };

    public static IReadOnlyList<string> Langues(string? s)
    {
        var l = (s ?? "fr").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Where(x => x is "fr" or "ar" or "en").ToList();
        if (!l.Contains("fr")) l.Insert(0, "fr");
        return l.Distinct().ToList();
    }

    /// <summary>Langue : demandée (?lang), sinon celle du contact, sinon celle du navigateur, sinon français.</summary>
    public static string Choisir(IReadOnlyList<string>? langues, string? demandee, string? contact, IEnumerable<string> navigateur)
    {
        langues ??= ["fr", "ar", "en"];
        foreach (var c in new[] { demandee, contact }.Concat(navigateur.Select(x => x.Length >= 2 ? x[..2].ToLowerInvariant() : x)))
            if (c != null && langues.Contains(c)) return c;
        return "fr";
    }

    static bool CodeValide(string code) => code.Length is >= 2 and <= 20 && code.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    public static bool Indisponible(Exception e) => e is HttpRequestException or TaskCanceledException or CrmIndisponibleException
        || (e is AggregateException a && a.InnerExceptions.Any(Indisponible));

    static string Tronquer(string s, int max) => s.Length <= max ? s : s[..(max - 1)] + "…";
}

public sealed class CrmIndisponibleException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Variables CRM dans la définition SurveyJS : texte tel quel, encodé en HTML dans les propriétés HTML.</summary>
public static class VariablesSurvey
{
    public static string Appliquer(string definition, IReadOnlyDictionary<string, string> valeurs)
    {
        var n = JsonNode.Parse(definition);
        return Marcher(n, false, valeurs)?.ToJsonString() ?? definition;
    }

    static readonly HashSet<string> Expressions = ["visibleIf", "expression", "enableIf", "requiredIf"];

    static JsonNode? Marcher(JsonNode? n, bool html, IReadOnlyDictionary<string, string> v)
    {
        switch (n)
        {
            case JsonValue val when val.TryGetValue<string>(out var s):
                var t = html ? VariableTemplate.ApplyToHtml(s, v) : VariableTemplate.ApplyToText(s, v);
                return JsonValue.Create(t);
            case JsonArray a:
                return new JsonArray(a.Select(x => Marcher(x, html, v)).ToArray());
            case JsonObject o:
                var r = new JsonObject();
                foreach (var (k, x) in o)
                    r[k] = Expressions.Contains(k) ? x?.DeepClone() : Marcher(x, html || k.Contains("html", StringComparison.OrdinalIgnoreCase), v);
                return r;
            default:
                return n?.DeepClone();
        }
    }
}
