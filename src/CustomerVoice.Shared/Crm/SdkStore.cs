using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security;
using System.Xml.Linq;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace CustomerVoice.Crm
{
    /// <summary>
    /// IEnquetesStore par le SDK CRM (IOrganizationService) : utilisé par les workflows (dans le CRM) et par le portail
    /// (connexion CrmServiceClient). Requêtes en FetchXML, noms logiques de docs/schema.md.
    /// </summary>
    public sealed class SdkStore : IEnquetesStore
    {
        readonly IOrganizationService _s;
        public SdkStore(IOrganizationService service) { _s = service; }

        static string X(string s) { return SecurityElement.Escape(s ?? ""); }
        static string D(DateTime d) { return d.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture); }
        static Guid? Ref(Entity e, string k) { var r = e.GetAttributeValue<EntityReference>(k); return r == null ? (Guid?)null : r.Id; }
        static int Opt(Entity e, string k, int def) { var o = e.GetAttributeValue<OptionSetValue>(k); return o == null ? def : o.Value; }
        static DateTime? Dt(Entity e, string k) { return e.Contains(k) ? e.GetAttributeValue<DateTime?>(k) : null; }

        List<Entity> Fetch(string xml) { return _s.RetrieveMultiple(new FetchExpression(xml)).Entities.ToList(); }

        static string Attrs(params string[] noms) { return string.Concat(noms.Select(n => "<attribute name=\"" + n + "\"/>")); }

        const string AttrsInvitation = "inet_invitationid,inet_enquete,inet_version,inet_contact,inet_statut,inet_canal,inet_expiration,inet_variables,inet_ouvertle,inet_cliquele,inet_campagne,createdon,inet_nbrelances,inet_derniererelance,inet_motifignore";

        static InvitationInfo Invitation(Entity e)
        {
            return new InvitationInfo(e.Id, Ref(e, "inet_enquete") ?? Guid.Empty, Ref(e, "inet_version"), Ref(e, "inet_contact"), Opt(e, "inet_statut", 1), Opt(e, "inet_canal", 1),
                Dt(e, "inet_expiration"), e.GetAttributeValue<string>("inet_variables"), Dt(e, "inet_ouvertle"), Dt(e, "inet_cliquele"), Ref(e, "inet_campagne"),
                Dt(e, "createdon") ?? DateTime.UtcNow, e.GetAttributeValue<int?>("inet_nbrelances") ?? 0, Dt(e, "inet_derniererelance"),
                e.GetAttributeValue<OptionSetValue>("inet_motifignore") == null ? (int?)null : e.GetAttributeValue<OptionSetValue>("inet_motifignore").Value);
        }

        const string AttrsEnquete = "inet_enqueteid,inet_name,inet_langues,inet_statut,inet_versionpubliee,inet_code,inet_logo,inet_couleur";

        static EnqueteInfo Enquete(Entity e)
        {
            return new EnqueteInfo(e.Id, e.GetAttributeValue<string>("inet_name") ?? "", e.GetAttributeValue<string>("inet_langues") ?? "fr", Opt(e, "inet_statut", 1),
                Ref(e, "inet_versionpubliee"), e.GetAttributeValue<string>("inet_code"), e.GetAttributeValue<string>("inet_logo"), e.GetAttributeValue<string>("inet_couleur"));
        }

        Entity Lire(string table, Guid id, string colonnes)
        {
            var r = Fetch("<fetch top=\"1\"><entity name=\"" + table + "\">" + Attrs(colonnes.Split(',')) + "<filter><condition attribute=\"" + table + "id\" operator=\"eq\" value=\"" + id + "\"/></filter></entity></fetch>");
            return r.FirstOrDefault();
        }

        public InvitationInfo InvitationParHash(string h)
        {
            var hex = new string((h ?? "").Where(Uri.IsHexDigit).ToArray());
            var r = Fetch("<fetch top=\"1\"><entity name=\"inet_invitation\">" + Attrs(AttrsInvitation.Split(',')) + "<filter><condition attribute=\"inet_jetonhash\" operator=\"eq\" value=\"" + hex + "\"/></filter></entity></fetch>");
            return r.Select(Invitation).FirstOrDefault();
        }

        public EnqueteInfo Enquete(Guid id) { var e = Lire("inet_enquete", id, AttrsEnquete); return e == null ? null : Enquete(e); }

        public EnqueteInfo EnqueteParCode(string code)
        {
            return Fetch("<fetch top=\"1\"><entity name=\"inet_enquete\">" + Attrs(AttrsEnquete.Split(',')) + "<filter><condition attribute=\"statecode\" operator=\"eq\" value=\"0\"/>"
                + "<condition attribute=\"inet_code\" operator=\"eq\" value=\"" + X(code) + "\"/></filter></entity></fetch>").Select(Enquete).FirstOrDefault();
        }

        public VersionInfo Version(Guid id)
        {
            var e = Lire("inet_enqueteversion", id, "inet_enqueteversionid,inet_enquete,inet_definition");
            return e == null ? null : new VersionInfo(id, Ref(e, "inet_enquete") ?? Guid.Empty, e.GetAttributeValue<string>("inet_definition") ?? "{}");
        }

        public string LangueContact(Guid contactId)
        {
            var e = Lire("contact", contactId, "contactid,inet_langue");
            if (e == null) return null;
            switch (Opt(e, "inet_langue", 0)) { case 1: return "fr"; case 2: return "ar"; case 3: return "en"; default: return null; }
        }

        public void MarquerVue(Guid id, bool clic, DateTime maintenant)
        {
            var e = Lire("inet_invitation", id, "inet_invitationid,inet_statut,inet_ouvertle,inet_cliquele");
            if (e == null) return;
            var m = new Entity("inet_invitation", id);
            if (!e.Contains("inet_ouvertle")) m["inet_ouvertle"] = maintenant;
            if (clic && !e.Contains("inet_cliquele")) m["inet_cliquele"] = maintenant;
            if (Opt(e, "inet_statut", 0) == Statuts.InvEnvoyee) m["inet_statut"] = new OptionSetValue(Statuts.InvOuverte);
            if (m.Attributes.Count > 0) _s.Update(m);
        }

        public bool ReponseExiste(Guid invitationId)
        {
            return Fetch("<fetch top=\"1\"><entity name=\"inet_reponse\"><attribute name=\"inet_reponseid\"/><filter><condition attribute=\"inet_invitation\" operator=\"eq\" value=\"" + invitationId + "\"/>"
                + "<condition attribute=\"inet_statut\" operator=\"eq\" value=\"2\"/></filter></entity></fetch>").Count > 0;
        }

        public Guid CreerReponse(ReponseACreer r)
        {
            var e = new Entity("inet_reponse");
            e["inet_name"] = r.Nom;
            e["inet_version"] = new EntityReference("inet_enqueteversion", r.VersionId);
            e["inet_canal"] = new OptionSetValue(r.Canal);
            e["inet_donnees"] = r.Donnees;
            e["inet_statut"] = new OptionSetValue(Statuts.RepTerminee);
            if (r.InvitationId.HasValue) e["inet_invitation"] = new EntityReference("inet_invitation", r.InvitationId.Value);
            if (r.ContactId.HasValue) e["inet_contact"] = new EntityReference("contact", r.ContactId.Value);
            return _s.Create(e);
        }

        public void AjouterFichier(Guid reponseId, FichierJoint f)
        {
            var n = new Entity("annotation");
            n["subject"] = "Fichier joint"; n["filename"] = f.Nom; n["mimetype"] = f.Mime; n["documentbody"] = Convert.ToBase64String(f.Contenu);
            n["objectid"] = new EntityReference("inet_reponse", reponseId);
            _s.Create(n);
        }

        public void Desinscrire(Guid contactId, DateTime maintenant)
        {
            var c = new Entity("contact", contactId);
            c["inet_desinscrit"] = true; c["inet_desinscritle"] = maintenant;
            _s.Update(c);
        }

        public ConfigurationInfo Configuration()
        {
            var e = Fetch("<fetch top=\"1\"><entity name=\"inet_configuration\">" + Attrs("inet_configurationid", "inet_urlportail", "inet_heuredebut", "inet_heurefin", "inet_conservationmois", "inet_anonymisationauto", "inet_couleur")
                + "<filter><condition attribute=\"statecode\" operator=\"eq\" value=\"0\"/></filter></entity></fetch>").FirstOrDefault();
            if (e == null) return new ConfigurationInfo(null, null, 9, 19, 24, true);
            return new ConfigurationInfo(e.Id, e.GetAttributeValue<string>("inet_urlportail"), e.GetAttributeValue<int?>("inet_heuredebut") ?? 9, e.GetAttributeValue<int?>("inet_heurefin") ?? 19,
                e.GetAttributeValue<int?>("inet_conservationmois") ?? 24, !e.Contains("inet_anonymisationauto") || e.GetAttributeValue<bool>("inet_anonymisationauto"),
                e.GetAttributeValue<string>("inet_couleur"));
        }

        public LogoInfo Logo(Guid objetId)
        {
            // Seulement les notes « inet_logo » des enquêtes et de la configuration : le portail ne sert aucune autre pièce jointe.
            var e = Fetch("<fetch top=\"1\"><entity name=\"annotation\">" + Attrs("documentbody", "modifiedon")
                + "<filter><condition attribute=\"objectid\" operator=\"eq\" value=\"" + objetId.ToString("D") + "\"/>"
                + "<condition attribute=\"subject\" operator=\"eq\" value=\"inet_logo\"/><condition attribute=\"isdocument\" operator=\"eq\" value=\"1\"/>"
                + "<condition attribute=\"objecttypecode\" operator=\"in\"><value>inet_enquete</value><value>inet_configuration</value></condition></filter>"
                + "<order attribute=\"modifiedon\" descending=\"true\"/></entity></fetch>").FirstOrDefault();
            var b64 = e == null ? null : e.GetAttributeValue<string>("documentbody");
            if (string.IsNullOrEmpty(b64)) return null;
            byte[] contenu;
            try { contenu = Convert.FromBase64String(b64); } catch (FormatException) { return null; }
            return new LogoInfo(contenu, e.GetAttributeValue<DateTime?>("modifiedon") ?? DateTime.MinValue);
        }

        public void Supervision(Guid id, DateTime vu, string version, int file, string erreur)
        {
            var c = new Entity("inet_configuration", id);
            c["inet_servicevu"] = vu; c["inet_serviceversion"] = version; c["inet_fileattente"] = file;
            if (erreur != null) c["inet_derniereerreur"] = vu.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC — " + (erreur.Length > 3900 ? erreur.Substring(0, 3900) : erreur);
            _s.Update(c);
        }

        public IList<CampagneInfo> CampagnesActives()
        {
            return Fetch("<fetch><entity name=\"inet_campagne\">" + Attrs("inet_campagneid", "inet_name", "inet_enquete", "inet_statut", "inet_envoile", "inet_canaux", "inet_heuredebut", "inet_heurefin", "inet_relance1jours", "inet_relance2jours", "inet_fetchxml")
                + "<filter type=\"or\"><condition attribute=\"inet_statut\" operator=\"eq\" value=\"2\"/><condition attribute=\"inet_statut\" operator=\"eq\" value=\"3\"/></filter></entity></fetch>")
                .Select(e => new CampagneInfo(e.Id, e.GetAttributeValue<string>("inet_name") ?? "", Ref(e, "inet_enquete") ?? Guid.Empty, Opt(e, "inet_statut", 1), Dt(e, "inet_envoile"),
                    e.GetAttributeValue<string>("inet_canaux") ?? "email", e.GetAttributeValue<int?>("inet_heuredebut") ?? 9, e.GetAttributeValue<int?>("inet_heurefin") ?? 19,
                    e.GetAttributeValue<int?>("inet_relance1jours") ?? 0, e.GetAttributeValue<int?>("inet_relance2jours") ?? 0, e.GetAttributeValue<string>("inet_fetchxml"))).ToList();
        }

        public void MajCampagne(Guid id, IDictionary<string, object> colonnes)
        {
            var c = new Entity("inet_campagne", id);
            foreach (var kv in colonnes) c[kv.Key] = kv.Key == "inet_statut" ? (object)new OptionSetValue((int)kv.Value) : kv.Value;
            _s.Update(c);
        }

        public IList<ContactCible> Cibles(string fetchXml)
        {
            var r = new Dictionary<Guid, ContactCible>();
            for (int page = 1; page <= 20; page++)
            {
                var lignes = Fetch(PreparerFetch(fetchXml, page));
                foreach (var e in lignes)
                {
                    if (e.LogicalName == "account")
                    {
                        // Contact principal du compte (colonnes liées « pc. ») ; un contact principal de plusieurs comptes n'est invité qu'une fois.
                        var id = Alias<Guid?>(e, "pc.contactid");
                        if (!id.HasValue || r.ContainsKey(id.Value)) continue;
                        r[id.Value] = new ContactCible(id.Value, Alias<string>(e, "pc.emailaddress1"), Alias<string>(e, "pc.mobilephone") ?? Alias<string>(e, "pc.telephone1"), e.Id);
                    }
                    else r[e.Id] = new ContactCible(e.Id, e.GetAttributeValue<string>("emailaddress1"), e.GetAttributeValue<string>("mobilephone") ?? e.GetAttributeValue<string>("telephone1"));
                }
                if (lignes.Count < 5000) break;
            }
            return r.Values.ToList();
        }

        public string DiagnosticCible()
        {
            string compte = "?", vus;
            try
            {
                var moi = ((Microsoft.Crm.Sdk.Messages.WhoAmIResponse)_s.Execute(new Microsoft.Crm.Sdk.Messages.WhoAmIRequest())).UserId;
                var u = _s.Retrieve("systemuser", moi, new ColumnSet("domainname", "fullname"));
                compte = u.GetAttributeValue<string>("domainname") ?? u.GetAttributeValue<string>("fullname") ?? moi.ToString();
            }
            catch (Exception) { /* compte inconnu */ }
            try
            {
                var r = Fetch("<fetch aggregate=\"true\"><entity name=\"contact\"><attribute name=\"contactid\" alias=\"n\" aggregate=\"count\"/>"
                    + "<filter><condition attribute=\"statecode\" operator=\"eq\" value=\"0\"/></filter></entity></fetch>");
                var n = r.Count == 0 ? null : r[0].GetAttributeValue<AliasedValue>("n");
                vus = (n == null ? 0 : Convert.ToInt32(n.Value)).ToString();
            }
            catch (Exception) { vus = "plus de 50 000"; }
            return "le compte du portail « " + compte + " » voit " + vus + " contact(s) actif(s) dans le CRM";
        }

        static readonly string[] ColonnesContact = { "contactid", "emailaddress1", "mobilephone", "telephone1" };

        /// <summary>
        /// Requête figée de la vue, page par page (5 000), colonnes utiles forcées, enregistrements actifs.
        /// Vue de contacts : les contacts. Vue de comptes : le contact principal (actif) de chaque compte, lié en « pc ».
        /// </summary>
        public static string PreparerFetch(string fetchXml, int page)
        {
            var doc = XDocument.Parse(fetchXml);
            var fetch = doc.Root;
            var entite = fetch.Element("entity");
            if (entite == null) throw new InvalidOperationException("Requête de cible invalide.");
            var table = (string)entite.Attribute("name");
            if (table != "contact" && table != "account") throw new InvalidOperationException("La vue de la campagne doit porter sur les contacts ou les comptes.");
            fetch.SetAttributeValue("count", 5000);
            fetch.SetAttributeValue("page", page);
            fetch.SetAttributeValue("aggregate", null);
            fetch.SetAttributeValue("top", null);
            fetch.SetAttributeValue("distinct", "true");
            entite.Elements("all-attributes").Remove();
            Func<XElement, string, XElement> actif = (e, a) => new XElement("filter", new XElement("condition", new XAttribute("attribute", "statecode"), new XAttribute("operator", "eq"), new XAttribute("value", "0")));
            if (table == "contact")
            {
                foreach (var a in ColonnesContact)
                    if (!entite.Elements("attribute").Any(e => (string)e.Attribute("name") == a)) entite.AddFirst(new XElement("attribute", new XAttribute("name", a)));
            }
            else
            {
                if (!entite.Elements("attribute").Any(e => (string)e.Attribute("name") == "accountid")) entite.AddFirst(new XElement("attribute", new XAttribute("name", "accountid")));
                entite.Add(new XElement("link-entity", new XAttribute("name", "contact"), new XAttribute("from", "contactid"), new XAttribute("to", "primarycontactid"),
                    new XAttribute("link-type", "inner"), new XAttribute("alias", "pc"),
                    ColonnesContact.Select(a => new XElement("attribute", new XAttribute("name", a))), actif(null, null)));
            }
            entite.Add(actif(null, null));
            return doc.ToString(SaveOptions.DisableFormatting);
        }

        public IList<InvitationInfo> InvitationsDeCampagne(Guid campagneId)
        {
            var r = new List<InvitationInfo>();
            for (int page = 1; page <= 20; page++)
            {
                var l = Fetch("<fetch count=\"5000\" page=\"" + page + "\"><entity name=\"inet_invitation\">" + Attrs(AttrsInvitation.Split(',')) + "<order attribute=\"inet_invitationid\"/>"
                    + "<filter><condition attribute=\"inet_campagne\" operator=\"eq\" value=\"" + campagneId + "\"/></filter></entity></fetch>");
                r.AddRange(l.Select(Invitation));
                if (l.Count < 5000) break;
            }
            return r;
        }

        static T Alias<T>(Entity e, string nom)
        {
            var a = e.GetAttributeValue<AliasedValue>(nom);
            return a == null || a.Value == null ? default(T) : (T)a.Value;
        }

        public void CreerInvitation(Guid enqueteId, Guid contactId, int canal, Guid campagneId, Guid? compteId = null)
        {
            var i = new Entity("inet_invitation");
            i["inet_enquete"] = new EntityReference("inet_enquete", enqueteId);
            i["inet_contact"] = new EntityReference("contact", contactId);
            i["inet_canal"] = new OptionSetValue(canal);
            i["inet_campagne"] = new EntityReference("inet_campagne", campagneId);
            if (compteId.HasValue) i["inet_compte"] = new EntityReference("account", compteId.Value);
            _s.Create(i);
        }

        public void DemanderRelance(Guid id) { var i = new Entity("inet_invitation", id); i["inet_demanderelance"] = true; _s.Update(i); }

        public int ReponsesPartielles(Guid campagneId)
        {
            var r = Fetch("<fetch aggregate=\"true\"><entity name=\"inet_reponse\"><attribute name=\"inet_reponseid\" alias=\"n\" aggregate=\"count\"/>"
                + "<filter><condition attribute=\"inet_statut\" operator=\"eq\" value=\"1\"/></filter><link-entity name=\"inet_invitation\" from=\"inet_invitationid\" to=\"inet_invitation\" link-type=\"inner\">"
                + "<filter><condition attribute=\"inet_campagne\" operator=\"eq\" value=\"" + campagneId + "\"/></filter></link-entity></entity></fetch>");
            return Agregat(r);
        }

        public int DesinscritsDepuis(Guid campagneId, DateTime depuis)
        {
            var r = Fetch("<fetch aggregate=\"true\"><entity name=\"contact\"><attribute name=\"contactid\" alias=\"n\" aggregate=\"countcolumn\" distinct=\"true\"/>"
                + "<filter><condition attribute=\"inet_desinscritle\" operator=\"ge\" value=\"" + D(depuis) + "\"/></filter><link-entity name=\"inet_invitation\" from=\"inet_contact\" to=\"contactid\" link-type=\"inner\">"
                + "<filter><condition attribute=\"inet_campagne\" operator=\"eq\" value=\"" + campagneId + "\"/></filter></link-entity></entity></fetch>");
            return Agregat(r);
        }

        int Compter(string entite, string cle, string filtre)
        {
            return Agregat(Fetch("<fetch aggregate=\"true\"><entity name=\"" + entite + "\"><attribute name=\"" + cle + "\" alias=\"n\" aggregate=\"count\"/>"
                + "<filter>" + filtre + "</filter></entity></fetch>"));
        }

        public ActivitePeriode Activite(DateTime depuisUtc)
        {
            var d = D(depuisUtc);
            return new ActivitePeriode
            {
                // Créées sur la période et parties (Envoyée, Ouverte, Répondue).
                Invitations = Compter("inet_invitation", "inet_invitationid", "<condition attribute=\"createdon\" operator=\"ge\" value=\"" + d + "\"/>"
                    + "<condition attribute=\"inet_statut\" operator=\"in\"><value>2</value><value>3</value><value>4</value></condition>"),
                Ouvertures = Compter("inet_invitation", "inet_invitationid", "<condition attribute=\"inet_ouvertle\" operator=\"ge\" value=\"" + d + "\"/>"),
                Reponses = Compter("inet_reponse", "inet_reponseid", "<condition attribute=\"createdon\" operator=\"ge\" value=\"" + d + "\"/><condition attribute=\"inet_statut\" operator=\"eq\" value=\"2\"/>"),
            };
        }

        public IList<CampagneActive> CampagnesEnCours()
        {
            return Fetch("<fetch top=\"50\"><entity name=\"inet_campagne\">" + Attrs("inet_name", "inet_nbcibles", "inet_nbenvoyes", "inet_nbtermines")
                + "<filter><condition attribute=\"inet_statut\" operator=\"eq\" value=\"3\"/></filter><order attribute=\"inet_envoile\" descending=\"true\"/></entity></fetch>")
                .Select(e => new CampagneActive(e.GetAttributeValue<string>("inet_name"), e.GetAttributeValue<int?>("inet_nbcibles") ?? 0,
                    e.GetAttributeValue<int?>("inet_nbenvoyes") ?? 0, e.GetAttributeValue<int?>("inet_nbtermines") ?? 0)).ToList();
        }

        public bool AccesSupervision(Guid utilisateurId)
        {
            // Rôle Administrateur système (reconnu par son modèle, quelle que soit la langue) ou « Enquêtes – Responsable ».
            const string roles = "<filter type=\"or\"><condition attribute=\"roletemplateid\" operator=\"eq\" value=\"627090ff-40a3-4053-8790-584edc5be201\"/>"
                + "<condition attribute=\"name\" operator=\"eq\" value=\"Enquêtes – Responsable\"/></filter>";
            var direct = Fetch("<fetch top=\"1\"><entity name=\"role\"><attribute name=\"roleid\"/>" + roles
                + "<link-entity name=\"systemuserroles\" from=\"roleid\" to=\"roleid\" intersect=\"true\"><filter><condition attribute=\"systemuserid\" operator=\"eq\" value=\""
                + utilisateurId.ToString("D") + "\"/></filter></link-entity></entity></fetch>");
            if (direct.Count > 0) return true;
            return Fetch("<fetch top=\"1\"><entity name=\"role\"><attribute name=\"roleid\"/>" + roles
                + "<link-entity name=\"teamroles\" from=\"roleid\" to=\"roleid\" intersect=\"true\"><link-entity name=\"teammembership\" from=\"teamid\" to=\"teamid\" intersect=\"true\">"
                + "<filter><condition attribute=\"systemuserid\" operator=\"eq\" value=\"" + utilisateurId.ToString("D") + "\"/></filter></link-entity></link-entity></entity></fetch>").Count > 0;
        }

        static int Agregat(List<Entity> r)
        {
            var e = r.FirstOrDefault();
            if (e == null || !e.Contains("n")) return 0;
            var v = e["n"];
            var av = v as AliasedValue;
            return Convert.ToInt32(av != null ? av.Value : v, CultureInfo.InvariantCulture);
        }

        public IList<Guid> InvitationsAvecEmailEchoue(DateTime depuis)
        {
            // E-mail au statut Échec (statuscode 8) rattaché à une invitation encore Envoyée ou Ouverte.
            return Fetch("<fetch distinct=\"true\"><entity name=\"inet_invitation\"><attribute name=\"inet_invitationid\"/>"
                + "<filter><condition attribute=\"inet_statut\" operator=\"in\"><value>2</value><value>3</value></condition></filter>"
                + "<link-entity name=\"email\" from=\"regardingobjectid\" to=\"inet_invitationid\" link-type=\"inner\"><filter><condition attribute=\"statuscode\" operator=\"eq\" value=\"8\"/>"
                + "<condition attribute=\"modifiedon\" operator=\"ge\" value=\"" + D(depuis) + "\"/></filter></link-entity></entity></fetch>").Select(e => e.Id).ToList();
        }

        public IList<Guid> InvitationsExpirees(DateTime maintenant)
        {
            return Fetch("<fetch top=\"500\"><entity name=\"inet_invitation\"><attribute name=\"inet_invitationid\"/><filter>"
                + "<condition attribute=\"inet_statut\" operator=\"in\"><value>2</value><value>3</value></condition>"
                + "<condition attribute=\"inet_expiration\" operator=\"lt\" value=\"" + D(maintenant) + "\"/></filter></entity></fetch>").Select(e => e.Id).ToList();
        }

        public void ChangerStatutInvitation(Guid id, int statut) { var i = new Entity("inet_invitation", id); i["inet_statut"] = new OptionSetValue(statut); _s.Update(i); }

        public IList<RetourInfo> RetoursOuvertsNonEscalades()
        {
            return Fetch("<fetch><entity name=\"inet_retour\">" + Attrs("inet_retourid", "inet_name", "inet_statut", "inet_echeance", "inet_escalade", "inet_reponse")
                + "<filter><condition attribute=\"inet_statut\" operator=\"ne\" value=\"4\"/><condition attribute=\"inet_echeance\" operator=\"not-null\"/>"
                + "<filter type=\"or\"><condition attribute=\"inet_escalade\" operator=\"eq\" value=\"0\"/><condition attribute=\"inet_escalade\" operator=\"null\"/></filter></filter></entity></fetch>")
                .Select(e => new RetourInfo(e.Id, e.GetAttributeValue<string>("inet_name") ?? "", Opt(e, "inet_statut", 1), Dt(e, "inet_echeance").Value, e.GetAttributeValue<bool>("inet_escalade"), Ref(e, "inet_reponse"))).ToList();
        }

        public EscaladeRegle RegleEscalade(Guid reponseId)
        {
            // La règle « retour à traiter » qui a créé ce retour : journal d'exécution de la réponse → règle de type 4.
            var e = Fetch("<fetch top=\"1\"><entity name=\"inet_regle\">" + Attrs("inet_escaladeheures", "inet_escaladeutilisateur")
                + "<filter><condition attribute=\"inet_typeaction\" operator=\"eq\" value=\"4\"/></filter><link-entity name=\"inet_regleexecution\" from=\"inet_regle\" to=\"inet_regleid\" link-type=\"inner\">"
                + "<filter><condition attribute=\"inet_reponse\" operator=\"eq\" value=\"" + reponseId + "\"/></filter></link-entity></entity></fetch>").FirstOrDefault();
            return e == null ? null : new EscaladeRegle(e.GetAttributeValue<int?>("inet_escaladeheures"), Ref(e, "inet_escaladeutilisateur"));
        }

        public void Escalader(Guid retourId, Guid? utilisateurId)
        {
            var r = new Entity("inet_retour", retourId);
            r["inet_escalade"] = true;
            if (utilisateurId.HasValue) r["ownerid"] = new EntityReference("systemuser", utilisateurId.Value);
            _s.Update(r);
        }

        public void Notifier(Guid utilisateurId, Guid retourId, string sujet, string texte)
        {
            var cfg = Fetch("<fetch top=\"1\"><entity name=\"inet_configuration\"><attribute name=\"inet_fileexpeditrice\"/><filter><condition attribute=\"statecode\" operator=\"eq\" value=\"0\"/></filter></entity></fetch>").FirstOrDefault();
            var file = cfg == null ? null : cfg.GetAttributeValue<EntityReference>("inet_fileexpeditrice");
            Func<EntityReference, EntityCollection> parties = p => { var a = new Entity("activityparty"); a["partyid"] = p; return new EntityCollection(new List<Entity> { a }); };
            var email = new Entity("email");
            email["subject"] = sujet.Length > 200 ? sujet.Substring(0, 199) + "…" : sujet;
            email["description"] = "<p>" + System.Net.WebUtility.HtmlEncode(texte) + "</p>";
            email["to"] = parties(new EntityReference("systemuser", utilisateurId));
            if (file != null) email["from"] = parties(file);
            email["regardingobjectid"] = new EntityReference("inet_retour", retourId);
            var id = _s.Create(email);
            _s.Execute(new Microsoft.Crm.Sdk.Messages.SendEmailRequest { EmailId = id, IssueSend = true, TrackingToken = "" });
        }

        public IList<Guid> ReponsesAAnonymiser(DateTime avant, int max)
        {
            return Fetch("<fetch top=\"" + max + "\"><entity name=\"inet_reponse\"><attribute name=\"inet_reponseid\"/><filter><condition attribute=\"createdon\" operator=\"lt\" value=\"" + D(avant) + "\"/>"
                + "<filter type=\"or\"><condition attribute=\"inet_contact\" operator=\"not-null\"/><condition attribute=\"inet_donnees\" operator=\"not-null\"/></filter></filter></entity></fetch>").Select(e => e.Id).ToList();
        }

        public void Anonymiser(Guid reponseId)
        {
            foreach (var l in Fetch("<fetch><entity name=\"inet_reponsequestion\">" + Attrs("inet_reponsequestionid", "inet_valeurnombre") + "<filter><condition attribute=\"inet_reponse\" operator=\"eq\" value=\"" + reponseId + "\"/></filter></entity></fetch>"))
                if (!l.Contains("inet_valeurnombre")) { var m = new Entity("inet_reponsequestion", l.Id); m["inet_valeurtexte"] = null; _s.Update(m); }
            foreach (var n in Fetch("<fetch><entity name=\"annotation\"><attribute name=\"annotationid\"/><filter><condition attribute=\"objectid\" operator=\"eq\" value=\"" + reponseId + "\"/></filter></entity></fetch>"))
                _s.Delete("annotation", n.Id);
            var r = Lire("inet_reponse", reponseId, "inet_reponseid,inet_invitation");
            if (r == null) return;
            var inv = Ref(r, "inet_invitation");
            if (inv.HasValue) { var i = new Entity("inet_invitation", inv.Value); i["inet_variables"] = null; _s.Update(i); }
            var rep = new Entity("inet_reponse", reponseId);
            rep["inet_donnees"] = null; rep["inet_name"] = "Anonymisée"; rep["inet_contact"] = null;
            _s.Update(rep);
        }
    }
}
