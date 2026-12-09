using System;
using Microsoft.Xrm.Sdk;

namespace CustomerVoice.Plugins
{
    /// <summary>Résout les services du contexte et convertit les erreurs inattendues en message lisible.</summary>
    public abstract class PluginBase : IPlugin
    {
        public void Execute(IServiceProvider serviceProvider)
        {
            var context = (IPluginExecutionContext)serviceProvider.GetService(typeof(IPluginExecutionContext));
            var factory = (IOrganizationServiceFactory)serviceProvider.GetService(typeof(IOrganizationServiceFactory));
            var tracing = (ITracingService)serviceProvider.GetService(typeof(ITracingService));
            var service = factory.CreateOrganizationService(context.UserId);
            // Compte système : lectures transverses (anti-sollicitation) et actions des règles,
            // que l'appelant (agent, compte du portail) n'a pas le droit de faire lui-même.
            var system = factory.CreateOrganizationService(null);
            try
            {
                Run(context, service, system, tracing);
            }
            catch (InvalidPluginExecutionException) { throw; }
            catch (Exception ex)
            {
                tracing.Trace("{0}: {1}", GetType().Name, ex);
                throw new InvalidPluginExecutionException(GetType().Name + " : " + ex.Message, ex);
            }
        }

        /// <param name="service">Service au nom de l'utilisateur appelant.</param>
        /// <param name="system">Service au nom du compte système.</param>
        protected abstract void Run(IPluginExecutionContext context, IOrganizationService service, IOrganizationService system, ITracingService tracing);
    }
}
