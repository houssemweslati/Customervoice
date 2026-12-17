using CustomerVoice.Crm;

namespace CustomerVoice.Tests.Portal
{
    /// <summary>CRM en mémoire ; Panne = true simule un CRM injoignable.</summary>
    public sealed class MemoryStore : IEnquetesStore
    {
        public bool Panne;
        public Dictionary<string, InvitationInfo> ParHash = new();
        public Dictionary<Guid, EnqueteInfo> Enquetes = new();
        public Dictionary<Guid, VersionInfo> Versions = new();
        public Dictionary<Guid, string> LanguesContacts = new();
        public List<(Guid id, ReponseACreer r)> Reponses = new();
        public List<(Guid reponse, FichierJoint f)> Fichiers = new();
        public List<Guid> Desinscrits = new();
        public List<(Guid id, bool clic)> Vues = new();
        public ConfigurationInfo Config = new(Guid.NewGuid(), "https://enq.exemple.tn", 9, 19, 24, true);
        public List<CampagneInfo> Campagnes = new();
        public Dictionary<Guid, Dictionary<string, object>> MajCampagnes = new();
        public List<ContactCible> CiblesListe = new();
        public List<InvitationInfo> Invitations = new();
        public List<Guid> Relances = new();
        public List<RetourInfo> Retours = new();
        public Dictionary<Guid, EscaladeRegle> Regles = new();
        public List<(Guid retour, Guid? user)> Escalades = new();
        public List<(Guid user, Guid retour)> Notifications = new();
        public List<Guid> AAnonymiser = new();
        public List<Guid> Anonymisees = new();
        public List<Guid> Echoues = new();
        public List<(Guid id, int statut)> Statuts = new();
        public Dictionary<Guid, LogoInfo> Logos = new();
        public List<Guid> LecturesLogo = new();

        void P() { if (Panne) throw new CrmIndisponibleException("panne simulée"); }

        public InvitationInfo InvitationParHash(string h) { P(); return ParHash.GetValueOrDefault(h); }
        public EnqueteInfo Enquete(Guid id) { P(); return Enquetes.GetValueOrDefault(id); }
        public EnqueteInfo EnqueteParCode(string code) { P(); return Enquetes.Values.FirstOrDefault(e => e.Code == code); }
        public VersionInfo Version(Guid id) { P(); return Versions.GetValueOrDefault(id); }
        public string LangueContact(Guid c) => LanguesContacts.GetValueOrDefault(c);
        public void MarquerVue(Guid id, bool clic, DateTime m) { P(); Vues.Add((id, clic)); }
        public bool ReponseExiste(Guid inv) { P(); return Reponses.Any(x => x.r.InvitationId == inv); }
        public Guid CreerReponse(ReponseACreer r) { P(); var id = Guid.NewGuid(); Reponses.Add((id, r)); return id; }
        public void AjouterFichier(Guid rep, FichierJoint f) => Fichiers.Add((rep, f));
        public void Desinscrire(Guid c, DateTime m) => Desinscrits.Add(c);
        public ConfigurationInfo Configuration() => Config;
        public ActivitePeriode ActiviteDemo = new ActivitePeriode();
        public List<CampagneActive> CampagnesSupervision = new();
        public HashSet<Guid> Admins = new();
        public ActivitePeriode Activite(DateTime depuis) { P(); return ActiviteDemo; }
        public IList<CampagneActive> CampagnesEnCours() { P(); return CampagnesSupervision; }
        public bool AccesSupervision(Guid u) { P(); return Admins.Contains(u); }
        public LogoInfo Logo(Guid objet) { P(); LecturesLogo.Add(objet); return Logos.GetValueOrDefault(objet); }
        public void Supervision(Guid id, DateTime vu, string v, int f, string e) { }
        public IList<CampagneInfo> CampagnesActives() => Campagnes.Where(c => c.Statut is 2 or 3).ToList();
        public void MajCampagne(Guid id, IDictionary<string, object> c)
        {
            if (!MajCampagnes.TryGetValue(id, out var d)) MajCampagnes[id] = d = new();
            foreach (var kv in c) d[kv.Key] = kv.Value;
            if (c.TryGetValue("inet_statut", out var s))
            {
                var i = Campagnes.FindIndex(x => x.Id == id); var o = Campagnes[i];
                Campagnes[i] = new CampagneInfo(o.Id, o.Nom, o.EnqueteId, (int)s, o.EnvoiLe, o.Canaux, o.HeureDebut, o.HeureFin, o.Relance1Jours, o.Relance2Jours, o.FetchXml);
            }
        }
        public IList<ContactCible> Cibles(string f) => CiblesListe;
        public string Diagnostic = "";
        public string DiagnosticCible() => Diagnostic;
        public IList<InvitationInfo> InvitationsDeCampagne(Guid c) => Invitations.Where(i => i.CampagneId == c).ToList();
        public List<(Guid Contact, Guid? Compte)> ComptesInvites = new();
        public void CreerInvitation(Guid e, Guid contact, int canal, Guid camp, Guid? compte = null)
        {
            ComptesInvites.Add((contact, compte));
            Invitations.Add(new InvitationInfo(Guid.NewGuid(), e, Guid.NewGuid(), contact, canal == 1 ? 2 : 1, canal, null, null, null, null, camp, DateTime.UtcNow, 0, null, null));
        }
        public void DemanderRelance(Guid id) => Relances.Add(id);
        public int ReponsesPartielles(Guid c) => 0;
        public int DesinscritsDepuis(Guid c, DateTime d) => 0;
        public IList<Guid> InvitationsAvecEmailEchoue(DateTime d) => Echoues;
        public IList<Guid> InvitationsExpirees(DateTime m) => new List<Guid>();
        public void ChangerStatutInvitation(Guid id, int s) => Statuts.Add((id, s));
        public IList<RetourInfo> RetoursOuvertsNonEscalades() => Retours.Where(r => r.Statut != 4 && !r.Escalade).ToList();
        public EscaladeRegle RegleEscalade(Guid rep) => Regles.GetValueOrDefault(rep);
        public void Escalader(Guid id, Guid? u)
        {
            Escalades.Add((id, u)); var i = Retours.FindIndex(r => r.Id == id); var o = Retours[i];
            Retours[i] = new RetourInfo(o.Id, o.Nom, o.Statut, o.EcheanceUtc, true, o.ReponseId);
        }
        public void Notifier(Guid u, Guid r, string s, string t) => Notifications.Add((u, r));
        public IList<Guid> ReponsesAAnonymiser(DateTime a, int max) => AAnonymiser.Take(max).ToList();
        public void Anonymiser(Guid id) => Anonymisees.Add(id);
    }
}
