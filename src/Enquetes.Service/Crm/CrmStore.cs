using System.Text.Json.Nodes;
using System.Xml.Linq;

namespace Enquetes.Service.Crm;

/// <summary>Implémentation de IEnquetesStore par la Web API (noms logiques : docs/schema.md).</summary>
public sealed class CrmStore(WebApiClient api) : IEnquetesStore
{
    const string ColsInvitation = "inet_invitationid,_inet_enquete_value,_inet_version_value,_inet_contact_value,inet_statut,inet_canal,inet_expiration,"
        + "inet_variables,inet_ouvertle,inet_cliquele,_inet_campagne_value,createdon,inet_nbrelances,inet_derniererelance,inet_motifignore";

    static Guid? G(JsonObject o, string k) => o[k] is JsonNode n && Guid.TryParse(n.GetValue<string>(), out var g) ? g : null;
    static string? S(JsonObject o, string k) => o[k]?.GetValue<string>();
    static int I(JsonObject o, string k, int def = 0) => o[k] is JsonNode n ? n.GetValue<int>() : def;
    static bool B(JsonObject o, string k) => o[k] is JsonNode n && n.GetValue<bool>();
    static DateTime? D(JsonObject o, string k) => o[k] is JsonNode n ? DateTime.Parse(n.GetValue<string>(), null, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal) : null;
    static string Hex(string s) => new(s.Where(Uri.IsHexDigit).ToArray());

    static InvitationInfo Invitation(JsonObject o) => new(G(o, "inet_invitationid")!.Value, G(o, "_inet_enquete_value") ?? Guid.Empty, G(o, "_inet_version_value"),
        G(o, "_inet_contact_value"), I(o, "inet_statut", 1), I(o, "inet_canal", 1), D(o, "inet_expiration"), S(o, "inet_variables"), D(o, "inet_ouvertle"),
        D(o, "inet_cliquele"), G(o, "_inet_campagne_value"), D(o, "createdon") ?? DateTime.UtcNow, I(o, "inet_nbrelances"), D(o, "inet_derniererelance"),
        o["inet_motifignore"] is JsonNode m ? m.GetValue<int>() : null);

    static EnqueteInfo Enquete(JsonObject o) => new(G(o, "inet_enqueteid")!.Value, S(o, "inet_name") ?? "", S(o, "inet_langues") ?? "fr", I(o, "inet_statut", 1),
        G(o, "_inet_versionpubliee_value"), S(o, "inet_code"), S(o, "inet_logo"), S(o, "inet_couleur"));

    const string ColsEnquete = "inet_enqueteid,inet_name,inet_langues,inet_statut,_inet_versionpubliee_value,inet_code,inet_logo,inet_couleur";

    public async Task<InvitationInfo?> InvitationParHash(string h, CancellationToken ct) =>
        (await api.Lister("inet_invitation", "$select=" + ColsInvitation + "&$filter=inet_jetonhash eq '" + Hex(h) + "'&$top=1", ct)).Select(Invitation).FirstOrDefault();

    public async Task<EnqueteInfo?> Enquete(Guid id, CancellationToken ct) { var o = await api.Lire("inet_enquete", id, ColsEnquete, ct); return o == null ? null : Enquete(o); }

    public async Task<EnqueteInfo?> EnqueteParCode(string code, CancellationToken ct) =>
        (await api.Lister("inet_enquete", "$select=" + ColsEnquete + "&$filter=statecode eq 0 and inet_code eq '" + code.Replace("'", "''") + "'&$top=1", ct)).Select(Enquete).FirstOrDefault();

    public async Task<VersionInfo?> Version(Guid id, CancellationToken ct)
    {
        var o = await api.Lire("inet_enqueteversion", id, "inet_enqueteversionid,_inet_enquete_value,inet_definition", ct);
        return o == null ? null : new VersionInfo(id, G(o, "_inet_enquete_value") ?? Guid.Empty, S(o, "inet_definition") ?? "{}");
    }

    public async Task<string?> LangueContact(Guid contactId, CancellationToken ct)
    {
        var o = await api.Lire("contact", contactId, "inet_langue", ct);
        // Choix fr/ar/en : la valeur formatée donne le libellé ; on accepte aussi le code.
        var v = o?["inet_langue@OData.Community.Display.V1.FormattedValue"]?.GetValue<string>() ?? o?["inet_langue"]?.ToString();
        return v?.ToLowerInvariant() switch { "1" or "fr" or "français" => "fr", "2" or "ar" or "arabe" or "العربية" => "ar", "3" or "en" or "anglais" or "english" => "en", _ => null };
    }

    public async Task MarquerVue(Guid id, bool clic, DateTime maintenant, CancellationToken ct)
    {
        var o = await api.Lire("inet_invitation", id, "inet_statut,inet_ouvertle,inet_cliquele", ct);
        if (o == null) return;
        var cols = new Dictionary<string, object?>();
        if (o["inet_ouvertle"] == null) cols["inet_ouvertle"] = maintenant;
        if (clic && o["inet_cliquele"] == null) cols["inet_cliquele"] = maintenant;
        if (I(o, "inet_statut") == Statuts.InvEnvoyee) cols["inet_statut"] = Statuts.InvOuverte;
        if (cols.Count > 0) await api.MettreAJour("inet_invitation", id, cols, ct);
    }

    public async Task<bool> ReponseExiste(Guid invitationId, CancellationToken ct) =>
        (await api.Lister("inet_reponse", "$select=inet_reponseid&$filter=_inet_invitation_value eq " + invitationId + " and inet_statut eq 2&$top=1", ct)).Count > 0;

    public Task<Guid> CreerReponse(ReponseACreer r, CancellationToken ct)
    {
        var c = new Dictionary<string, object?>
        {
            ["inet_name"] = r.Nom, ["inet_version"] = new CrmRef("inet_enqueteversion", r.VersionId), ["inet_canal"] = r.Canal,
            ["inet_donnees"] = r.Donnees, ["inet_statut"] = Statuts.RepTerminee,
        };
        if (r.InvitationId.HasValue) c["inet_invitation"] = new CrmRef("inet_invitation", r.InvitationId.Value);
        if (r.ContactId.HasValue) c["inet_contact"] = new CrmRef("contact", r.ContactId.Value);
        return api.Creer("inet_reponse", c, ct);
    }

    public Task AjouterFichier(Guid reponseId, FichierJoint f, CancellationToken ct) => api.Creer("annotation", new Dictionary<string, object?>
    {
        ["subject"] = "Fichier joint", ["filename"] = f.Nom, ["mimetype"] = f.Mime, ["documentbody"] = Convert.ToBase64String(f.Contenu),
        ["objectid"] = new CrmRef("inet_reponse", reponseId),
    }, ct);

    public Task Desinscrire(Guid contactId, DateTime maintenant, CancellationToken ct) =>
        api.MettreAJour("contact", contactId, new Dictionary<string, object?> { ["inet_desinscrit"] = true, ["inet_desinscritle"] = maintenant }, ct);

    public async Task<ConfigurationInfo> Configuration(CancellationToken ct)
    {
        var o = (await api.Lister("inet_configuration", "$select=inet_configurationid,inet_urlportail,inet_heuredebut,inet_heurefin,inet_conservationmois,inet_anonymisationauto&$filter=statecode eq 0&$top=1", ct)).FirstOrDefault();
        if (o == null) return new ConfigurationInfo(null, null, 9, 19, 24, true);
        return new ConfigurationInfo(G(o, "inet_configurationid"), S(o, "inet_urlportail"), I(o, "inet_heuredebut", 9), I(o, "inet_heurefin", 19),
            I(o, "inet_conservationmois", 24), o["inet_anonymisationauto"] == null || B(o, "inet_anonymisationauto"));
    }

    public Task Supervision(Guid id, DateTime vu, string version, int file, string? erreur, CancellationToken ct)
    {
        var c = new Dictionary<string, object?> { ["inet_servicevu"] = vu, ["inet_serviceversion"] = version, ["inet_fileattente"] = file };
        if (erreur != null) c["inet_derniereerreur"] = vu.ToString("yyyy-MM-dd HH:mm") + " UTC — " + (erreur.Length > 3900 ? erreur[..3900] : erreur);
        return api.MettreAJour("inet_configuration", id, c, ct);
    }

    public async Task<IReadOnlyList<CampagneInfo>> CampagnesActives(CancellationToken ct) =>
        (await api.Lister("inet_campagne", "$select=inet_campagneid,inet_name,_inet_enquete_value,inet_statut,inet_envoile,inet_canaux,inet_heuredebut,inet_heurefin,"
            + "inet_relance1jours,inet_relance2jours,inet_fetchxml,inet_nbcibles&$filter=inet_statut eq 2 or inet_statut eq 3", ct))
        .Select(o => new CampagneInfo(G(o, "inet_campagneid")!.Value, S(o, "inet_name") ?? "", G(o, "_inet_enquete_value") ?? Guid.Empty, I(o, "inet_statut"),
            D(o, "inet_envoile"), S(o, "inet_canaux") ?? "email", I(o, "inet_heuredebut", 9), I(o, "inet_heurefin", 19), I(o, "inet_relance1jours"),
            I(o, "inet_relance2jours"), S(o, "inet_fetchxml"), I(o, "inet_nbcibles"))).ToList();

    public Task MajCampagne(Guid id, IDictionary<string, object?> c, CancellationToken ct) => api.MettreAJour("inet_campagne", id, c, ct);

    /// <summary>Exécute la requête figée de la vue, en forçant les colonnes utiles, page par page.</summary>
    public async Task<IReadOnlyList<ContactCible>> Cibles(string fetchXml, CancellationToken ct)
    {
        var res = new Dictionary<Guid, ContactCible>();
        for (var page = 1; page <= 20; page++)
        {
            var x = PreparerFetch(fetchXml, page);
            var lignes = await api.FetchXml("contact", x, ct);
            foreach (var o in lignes)
                if (G(o, "contactid") is Guid id) res[id] = new ContactCible(id, S(o, "emailaddress1"), S(o, "mobilephone") ?? S(o, "telephone1"));
            if (lignes.Count < 5000) break;
        }
        return res.Values.ToList();
    }

    public static string PreparerFetch(string fetchXml, int page)
    {
        var doc = XDocument.Parse(fetchXml);
        var fetch = doc.Root!;
        var entite = fetch.Element("entity") ?? throw new InvalidOperationException("Requête de cible invalide.");
        if (entite.Attribute("name")?.Value != "contact") throw new InvalidOperationException("La vue de la campagne doit porter sur les contacts.");
        fetch.SetAttributeValue("count", 5000);
        fetch.SetAttributeValue("page", page);
        fetch.SetAttributeValue("aggregate", null);
        fetch.SetAttributeValue("distinct", "true");
        entite.Elements("all-attributes").Remove();
        foreach (var a in new[] { "contactid", "emailaddress1", "mobilephone", "telephone1" })
            if (!entite.Elements("attribute").Any(e => e.Attribute("name")?.Value == a)) entite.AddFirst(new XElement("attribute", new XAttribute("name", a)));
        // Contacts actifs seulement.
        entite.Add(new XElement("filter", new XElement("condition", new XAttribute("attribute", "statecode"), new XAttribute("operator", "eq"), new XAttribute("value", "0"))));
        return doc.ToString(SaveOptions.DisableFormatting);
    }

    public async Task<IReadOnlyList<InvitationInfo>> InvitationsDeCampagne(Guid campagneId, CancellationToken ct) =>
        (await api.Lister("inet_invitation", "$select=" + ColsInvitation + "&$filter=_inet_campagne_value eq " + campagneId, ct)).Select(Invitation).ToList();

    public Task CreerInvitation(Guid enqueteId, Guid contactId, int canal, Guid campagneId, CancellationToken ct) => api.Creer("inet_invitation", new Dictionary<string, object?>
    {
        ["inet_enquete"] = new CrmRef("inet_enquete", enqueteId), ["inet_contact"] = new CrmRef("contact", contactId),
        ["inet_canal"] = canal, ["inet_campagne"] = new CrmRef("inet_campagne", campagneId),
    }, ct);

    public Task DemanderRelance(Guid id, CancellationToken ct) => api.MettreAJour("inet_invitation", id, new Dictionary<string, object?> { ["inet_demanderelance"] = true }, ct);

    public async Task<int> ReponsesPartielles(Guid campagneId, CancellationToken ct)
    {
        var x = "<fetch aggregate=\"true\"><entity name=\"inet_reponse\"><attribute name=\"inet_reponseid\" alias=\"n\" aggregate=\"count\"/>"
            + "<filter><condition attribute=\"inet_statut\" operator=\"eq\" value=\"1\"/></filter>"
            + "<link-entity name=\"inet_invitation\" from=\"inet_invitationid\" to=\"inet_invitation\" link-type=\"inner\"><filter>"
            + "<condition attribute=\"inet_campagne\" operator=\"eq\" value=\"" + campagneId + "\"/></filter></link-entity></entity></fetch>";
        return (await api.FetchXml("inet_reponse", x, ct)).Select(o => I(o, "n")).FirstOrDefault();
    }

    public async Task<int> DesinscritsDepuis(Guid campagneId, DateTime depuis, CancellationToken ct)
    {
        var x = "<fetch aggregate=\"true\"><entity name=\"contact\"><attribute name=\"contactid\" alias=\"n\" aggregate=\"countcolumn\" distinct=\"true\"/>"
            + "<filter><condition attribute=\"inet_desinscritle\" operator=\"ge\" value=\"" + depuis.ToString("yyyy-MM-ddTHH:mm:ssZ") + "\"/></filter>"
            + "<link-entity name=\"inet_invitation\" from=\"inet_contact\" to=\"contactid\" link-type=\"inner\"><filter>"
            + "<condition attribute=\"inet_campagne\" operator=\"eq\" value=\"" + campagneId + "\"/></filter></link-entity></entity></fetch>";
        return (await api.FetchXml("contact", x, ct)).Select(o => I(o, "n")).FirstOrDefault();
    }

    public async Task<IReadOnlyList<Guid>> InvitationsAvecEmailEchoue(DateTime depuis, CancellationToken ct)
    {
        // E-mail au statut Échec (statuscode 8) rattaché à une invitation encore Envoyée ou Ouverte.
        var x = "<fetch distinct=\"true\"><entity name=\"inet_invitation\"><attribute name=\"inet_invitationid\"/>"
            + "<filter><condition attribute=\"inet_statut\" operator=\"in\"><value>2</value><value>3</value></condition></filter>"
            + "<link-entity name=\"email\" from=\"regardingobjectid\" to=\"inet_invitationid\" link-type=\"inner\"><filter>"
            + "<condition attribute=\"statuscode\" operator=\"eq\" value=\"8\"/><condition attribute=\"modifiedon\" operator=\"ge\" value=\"" + depuis.ToString("yyyy-MM-ddTHH:mm:ssZ") + "\"/>"
            + "</filter></link-entity></entity></fetch>";
        return (await api.FetchXml("inet_invitation", x, ct)).Select(o => G(o, "inet_invitationid")!.Value).ToList();
    }

    public async Task<IReadOnlyList<Guid>> InvitationsExpirees(DateTime maintenant, CancellationToken ct) =>
        (await api.Lister("inet_invitation", "$select=inet_invitationid&$filter=(inet_statut eq 2 or inet_statut eq 3) and inet_expiration lt " + maintenant.ToString("yyyy-MM-ddTHH:mm:ssZ") + "&$top=1000", ct))
        .Select(o => G(o, "inet_invitationid")!.Value).ToList();

    public Task ChangerStatutInvitation(Guid id, int statut, CancellationToken ct) =>
        api.MettreAJour("inet_invitation", id, new Dictionary<string, object?> { ["inet_statut"] = statut }, ct);

    public async Task<IReadOnlyList<RetourInfo>> RetoursOuvertsNonEscalades(CancellationToken ct) =>
        (await api.Lister("inet_retour", "$select=inet_retourid,inet_name,inet_statut,inet_echeance,inet_escalade,_inet_reponse_value&$filter=inet_statut ne 4 and (inet_escalade eq false or inet_escalade eq null) and inet_echeance ne null", ct))
        .Select(o => new RetourInfo(G(o, "inet_retourid")!.Value, S(o, "inet_name") ?? "", I(o, "inet_statut", 1), D(o, "inet_echeance")!.Value, B(o, "inet_escalade"), G(o, "_inet_reponse_value"))).ToList();

    public async Task<EscaladeRegle?> RegleEscalade(Guid reponseId, CancellationToken ct)
    {
        // La règle « retour à traiter » qui a créé ce retour : journal d'exécution de la réponse → règle de type 4.
        var x = "<fetch top=\"1\"><entity name=\"inet_regle\"><attribute name=\"inet_escaladeheures\"/><attribute name=\"inet_escaladeutilisateur\"/>"
            + "<filter><condition attribute=\"inet_typeaction\" operator=\"eq\" value=\"4\"/></filter>"
            + "<link-entity name=\"inet_regleexecution\" from=\"inet_regle\" to=\"inet_regleid\" link-type=\"inner\"><filter>"
            + "<condition attribute=\"inet_reponse\" operator=\"eq\" value=\"" + reponseId + "\"/></filter></link-entity></entity></fetch>";
        var o = (await api.FetchXml("inet_regle", x, ct)).FirstOrDefault();
        return o == null ? null : new EscaladeRegle(o["inet_escaladeheures"] is JsonNode n ? n.GetValue<int>() : null, G(o, "_inet_escaladeutilisateur_value"));
    }

    public Task Escalader(Guid retourId, Guid? utilisateurId, CancellationToken ct)
    {
        var c = new Dictionary<string, object?> { ["inet_escalade"] = true };
        if (utilisateurId.HasValue) c["ownerid"] = new CrmRef("systemuser", utilisateurId.Value);
        return api.MettreAJour("inet_retour", retourId, c, ct);
    }

    public async Task Notifier(Guid utilisateurId, Guid retourId, string sujet, string texte, CancellationToken ct)
    {
        var cfg = (await api.Lister("inet_configuration", "$select=_inet_fileexpeditrice_value&$filter=statecode eq 0&$top=1", ct)).FirstOrDefault();
        var file = cfg == null ? null : G(cfg, "_inet_fileexpeditrice_value");
        var de = file.HasValue ? "/" + await api.Ensemble("queue", ct) + "(" + file + ")" : "/" + await api.Ensemble("systemuser", ct) + "(" + await api.MoiMeme(ct) + ")";
        var email = new JsonObject
        {
            ["subject"] = sujet.Length > 200 ? sujet[..199] + "…" : sujet,
            ["description"] = "<p>" + System.Net.WebUtility.HtmlEncode(texte) + "</p>",
            ["regardingobjectid_inet_retour@odata.bind"] = "/" + await api.Ensemble("inet_retour", ct) + "(" + retourId + ")",
            ["email_activity_parties"] = new JsonArray(
                new JsonObject { ["participationtypemask"] = 1, [(file.HasValue ? "partyid_queue" : "partyid_systemuser") + "@odata.bind"] = de },
                new JsonObject { ["participationtypemask"] = 2, ["partyid_systemuser@odata.bind"] = "/" + await api.Ensemble("systemuser", ct) + "(" + utilisateurId + ")" }),
        };
        var id = await CreerBrut("email", email, ct);
        await api.Action(await api.Ensemble("email", ct) + "(" + id + ")/Microsoft.Dynamics.CRM.SendEmail", new JsonObject { ["IssueSend"] = true }, ct);
    }

    async Task<Guid> CreerBrut(string entite, JsonObject corps, CancellationToken ct)
    {
        // Les liaisons sont déjà écrites (activity parties) : on passe les colonnes telles quelles.
        var cols = corps.ToDictionary(kv => kv.Key, kv => (object?)kv.Value?.DeepClone());
        return await api.Creer(entite, cols!, ct);
    }

    public async Task<IReadOnlyList<Guid>> ReponsesAAnonymiser(DateTime avant, int max, CancellationToken ct) =>
        (await api.Lister("inet_reponse", "$select=inet_reponseid&$filter=createdon lt " + avant.ToString("yyyy-MM-ddTHH:mm:ssZ")
            + " and (_inet_contact_value ne null or inet_donnees ne null)&$top=" + max, ct)).Select(o => G(o, "inet_reponseid")!.Value).ToList();

    public async Task Anonymiser(Guid reponseId, CancellationToken ct)
    {
        foreach (var l in await api.Lister("inet_reponsequestion", "$select=inet_reponsequestionid,inet_valeurnombre&$filter=_inet_reponse_value eq " + reponseId, ct))
            if (l["inet_valeurnombre"] == null) await api.MettreAJour("inet_reponsequestion", G(l, "inet_reponsequestionid")!.Value, new Dictionary<string, object?> { ["inet_valeurtexte"] = null }, ct);
        foreach (var n in await api.Lister("annotation", "$select=annotationid&$filter=_objectid_value eq " + reponseId, ct))
            await api.Supprimer("annotation", G(n, "annotationid")!.Value, ct);
        var r = await api.Lire("inet_reponse", reponseId, "_inet_invitation_value,_inet_contact_value", ct);
        if (r == null) return;
        if (G(r, "_inet_invitation_value") is Guid inv) await api.MettreAJour("inet_invitation", inv, new Dictionary<string, object?> { ["inet_variables"] = null }, ct);
        var cols = new Dictionary<string, object?> { ["inet_donnees"] = null, ["inet_name"] = "Anonymisée" };
        if (r["_inet_contact_value"] != null) cols["inet_contact"] = CrmEffacer.Valeur;
        await api.MettreAJour("inet_reponse", reponseId, cols, ct);
    }
}
