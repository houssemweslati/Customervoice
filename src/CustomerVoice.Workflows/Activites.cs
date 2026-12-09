using System;
using System.Activities;
using CustomerVoice.Crm;
using CustomerVoice.Workflows.Logique;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using Microsoft.Xrm.Sdk.Workflow;

namespace CustomerVoice.Workflows
{
    /// <summary>
    /// Base des activités : services du CRM, exécution sous l'identité du workflow (ses droits s'appliquent),
    /// toute erreur remontée comme InvalidPluginExecutionException (visible dans la tâche système du workflow).
    /// Le bac à sable limite une exécution à 2 minutes : les traitements de masse travaillent par lots.
    /// </summary>
    public abstract class ActiviteBase : CodeActivity
    {
        protected override void Execute(CodeActivityContext ctx)
        {
            var wf = ctx.GetExtension<IWorkflowContext>();
            var fabrique = ctx.GetExtension<IOrganizationServiceFactory>();
            var trace = ctx.GetExtension<ITracingService>();
            var service = fabrique.CreateOrganizationService(wf.UserId);
            try { Executer(ctx, service, wf, trace); }
            catch (InvalidPluginExecutionException) { throw; }
            catch (Exception e)
            {
                trace.Trace(e.ToString());
                throw new InvalidPluginExecutionException(e.Message, e);
            }
        }

        protected abstract void Executer(CodeActivityContext ctx, IOrganizationService service, IWorkflowContext wf, ITracingService trace);

        protected static DateTime Maintenant() { return DateTime.UtcNow; }
    }

    /// <summary>Envoie une enquête à un contact (ex. à la clôture d'une activité ou d'un incident). Les exclusions s'appliquent.</summary>
    public sealed class EnvoyerEnquete : ActiviteBase
    {
        [RequiredArgument, Input("Enquête"), ReferenceTarget("inet_enquete")] public InArgument<EntityReference> Enquete { get; set; }
        [RequiredArgument, Input("Contact"), ReferenceTarget("contact")] public InArgument<EntityReference> Contact { get; set; }
        [Input("Canal (1 e-mail, 2 téléphone)"), Default("1")] public InArgument<int> Canal { get; set; }
        [Input("Incident lié"), ReferenceTarget("incident")] public InArgument<EntityReference> Incident { get; set; }
        [Output("Invitation"), ReferenceTarget("inet_invitation")] public OutArgument<EntityReference> Invitation { get; set; }
        [Output("Statut (2 envoyée, 6 ignorée…)")] public OutArgument<int> Statut { get; set; }

        protected override void Executer(CodeActivityContext ctx, IOrganizationService service, IWorkflowContext wf, ITracingService trace)
        {
            var canal = Canal.Get(ctx);
            var i = new Entity("inet_invitation");
            i["inet_enquete"] = Enquete.Get(ctx);
            i["inet_contact"] = Contact.Get(ctx);
            i["inet_canal"] = new OptionSetValue(canal == 2 ? 2 : 1);
            var incident = Incident.Get(ctx);
            if (incident != null) i["inet_objetlie"] = incident;
            var id = service.Create(i); // le plugin d'invitation calcule le statut, le jeton, les variables et envoie l'e-mail
            var r = service.Retrieve("inet_invitation", id, new ColumnSet("inet_statut"));
            Invitation.Set(ctx, new EntityReference("inet_invitation", id));
            Statut.Set(ctx, r.GetAttributeValue<OptionSetValue>("inet_statut") == null ? 1 : r.GetAttributeValue<OptionSetValue>("inet_statut").Value);
        }
    }

    /// <summary>Relance une invitation (nouveau lien) si la relance est permise.</summary>
    public sealed class RelancerInvitation : ActiviteBase
    {
        [RequiredArgument, Input("Invitation"), ReferenceTarget("inet_invitation")] public InArgument<EntityReference> Invitation { get; set; }
        [Output("Relancée")] public OutArgument<bool> Relancee { get; set; }

        protected override void Executer(CodeActivityContext ctx, IOrganizationService service, IWorkflowContext wf, ITracingService trace)
        {
            var id = Invitation.Get(ctx).Id;
            var cols = new ColumnSet("inet_nbrelances");
            var avant = service.Retrieve("inet_invitation", id, cols).GetAttributeValue<int?>("inet_nbrelances") ?? 0;
            var m = new Entity("inet_invitation", id);
            m["inet_demanderelance"] = true;
            service.Update(m); // le plugin d'invitation décide et envoie
            Relancee.Set(ctx, (service.Retrieve("inet_invitation", id, cols).GetAttributeValue<int?>("inet_nbrelances") ?? 0) > avant);
        }
    }

    /// <summary>Expire les invitations dont le lien est dépassé et marque les rebonds (e-mails en échec).</summary>
    public sealed class ExpirerInvitations : ActiviteBase
    {
        [Output("Invitations modifiées")] public OutArgument<int> Nombre { get; set; }

        protected override void Executer(CodeActivityContext ctx, IOrganizationService service, IWorkflowContext wf, ITracingService trace)
        {
            Nombre.Set(ctx, new SuiviInvitations(new SdkStore(service), Maintenant).Executer());
        }
    }

    /// <summary>Clôture une campagne : statut Terminée (les invitations déjà envoyées restent valables jusqu'à expiration).</summary>
    public sealed class CloturerCampagne : ActiviteBase
    {
        [RequiredArgument, Input("Campagne"), ReferenceTarget("inet_campagne")] public InArgument<EntityReference> Campagne { get; set; }

        protected override void Executer(CodeActivityContext ctx, IOrganizationService service, IWorkflowContext wf, ITracingService trace)
        {
            var c = new Entity("inet_campagne", Campagne.Get(ctx).Id);
            c["inet_statut"] = new OptionSetValue(Statuts.CampTerminee);
            service.Update(c);
        }
    }

    /// <summary>
    /// Un passage du planificateur : campagnes (lancement, lot d'envoi dans la plage horaire, relances, compteurs, fin).
    /// À appeler toutes les 15 minutes par le workflow récurrent « Enquêtes · planificateur ».
    /// </summary>
    public sealed class TraiterCampagnes : ActiviteBase
    {
        [Input("Fuseau horaire Windows des plages d'envoi"), Default("W. Central Africa Standard Time")] public InArgument<string> Fuseau { get; set; }
        [Input("Invitations par campagne et par passage"), Default("50")] public InArgument<int> Lot { get; set; }
        [Output("Dernière erreur")] public OutArgument<string> Erreur { get; set; }

        protected override void Executer(CodeActivityContext ctx, IOrganizationService service, IWorkflowContext wf, ITracingService trace)
        {
            TimeZoneInfo fuseau;
            try { fuseau = TimeZoneInfo.FindSystemTimeZoneById(Fuseau.Get(ctx) ?? "W. Central Africa Standard Time"); }
            catch (TimeZoneNotFoundException) { fuseau = TimeZoneInfo.Utc; trace.Trace("Fuseau inconnu : UTC utilisé."); }
            var store = new SdkStore(service);
            var erreur = new CampagneRunner(store, Maintenant, fuseau, Math.Max(1, Lot.Get(ctx))).Executer();
            Erreur.Set(ctx, erreur ?? "");
            var cfg = store.Configuration();
            if (erreur != null && cfg.Id.HasValue)
            {
                var c = new Entity("inet_configuration", cfg.Id.Value);
                c["inet_derniereerreur"] = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm") + " UTC — " + (erreur.Length > 3900 ? erreur.Substring(0, 3900) : erreur);
                service.Update(c);
            }
        }
    }

    /// <summary>Escalade les retours à traiter en retard (une seule fois par retour) et notifie l'utilisateur d'escalade.</summary>
    public sealed class EscaladerRetours : ActiviteBase
    {
        [Output("Retours escaladés")] public OutArgument<int> Nombre { get; set; }

        protected override void Executer(CodeActivityContext ctx, IOrganizationService service, IWorkflowContext wf, ITracingService trace)
        {
            Nombre.Set(ctx, new EscaladeRunner(new SdkStore(service), Maintenant).Executer());
        }
    }

    /// <summary>Anonymise un lot de réponses plus anciennes que la durée de conservation (si l'anonymisation automatique est active).</summary>
    public sealed class AnonymiserReponses : ActiviteBase
    {
        [Input("Réponses par passage"), Default("200")] public InArgument<int> Lot { get; set; }
        [Output("Réponses anonymisées")] public OutArgument<int> Nombre { get; set; }

        protected override void Executer(CodeActivityContext ctx, IOrganizationService service, IWorkflowContext wf, ITracingService trace)
        {
            var store = new SdkStore(service);
            Nombre.Set(ctx, new AnonymisationRunner(store, Maintenant).Executer(store.Configuration(), Math.Max(1, Lot.Get(ctx))));
        }
    }
}
