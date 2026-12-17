using System;
using System.Collections.Generic;
using CustomerVoice.Crm;

namespace CustomerVoice.Portal.Logique
{
    /// <summary>Magasin utilisé quand la connexion au CRM n'a pas pu s'établir : toute lecture lève CrmIndisponibleException, la réponse part en file.</summary>
    public sealed class StoreIndisponible : IEnquetesStore
    {
        static T X<T>() { throw new CrmIndisponibleException("CRM injoignable."); }
        static void V() { throw new CrmIndisponibleException("CRM injoignable."); }
        public InvitationInfo InvitationParHash(string h) { return X<InvitationInfo>(); }
        public EnqueteInfo Enquete(Guid id) { return X<EnqueteInfo>(); }
        public EnqueteInfo EnqueteParCode(string code) { return X<EnqueteInfo>(); }
        public VersionInfo Version(Guid id) { return X<VersionInfo>(); }
        public string LangueContact(Guid c) { return X<string>(); }
        public void MarquerVue(Guid i, bool clic, DateTime m) { V(); }
        public bool ReponseExiste(Guid i) { return X<bool>(); }
        public Guid CreerReponse(ReponseACreer r) { return X<Guid>(); }
        public void AjouterFichier(Guid r, FichierJoint f) { V(); }
        public void Desinscrire(Guid c, DateTime m) { V(); }
        public ConfigurationInfo Configuration() { return X<ConfigurationInfo>(); }
        public LogoInfo Logo(Guid o) { return X<LogoInfo>(); }
        public ActivitePeriode Activite(DateTime d) { return X<ActivitePeriode>(); }
        public IList<CampagneActive> CampagnesEnCours() { return X<IList<CampagneActive>>(); }
        public bool AccesSupervision(Guid u) { return X<bool>(); }
        public void Supervision(Guid id, DateTime vu, string v, int f, string e) { V(); }
        public IList<CampagneInfo> CampagnesActives() { return X<IList<CampagneInfo>>(); }
        public void MajCampagne(Guid id, IDictionary<string, object> c) { V(); }
        public IList<ContactCible> Cibles(string f) { return X<IList<ContactCible>>(); }
        public string DiagnosticCible() { return X<string>(); }
        public IList<InvitationInfo> InvitationsDeCampagne(Guid c) { return X<IList<InvitationInfo>>(); }
        public void CreerInvitation(Guid e, Guid c, int canal, Guid camp, Guid? compte = null) { V(); }
        public void DemanderRelance(Guid i) { V(); }
        public int ReponsesPartielles(Guid c) { return X<int>(); }
        public int DesinscritsDepuis(Guid c, DateTime d) { return X<int>(); }
        public IList<Guid> InvitationsAvecEmailEchoue(DateTime d) { return X<IList<Guid>>(); }
        public IList<Guid> InvitationsExpirees(DateTime m) { return X<IList<Guid>>(); }
        public void ChangerStatutInvitation(Guid id, int s) { V(); }
        public IList<RetourInfo> RetoursOuvertsNonEscalades() { return X<IList<RetourInfo>>(); }
        public EscaladeRegle RegleEscalade(Guid r) { return X<EscaladeRegle>(); }
        public void Escalader(Guid r, Guid? u) { V(); }
        public void Notifier(Guid u, Guid r, string s, string t) { V(); }
        public IList<Guid> ReponsesAAnonymiser(DateTime a, int max) { return X<IList<Guid>>(); }
        public void Anonymiser(Guid r) { V(); }
    }
}
