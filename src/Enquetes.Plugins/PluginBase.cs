using System;
using Microsoft.Xrm.Sdk;

namespace Enquetes.Plugins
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
            try
            {
                Run(context, service, tracing);
            }
            catch (InvalidPluginExecutionException) { throw; }
            catch (Exception ex)
            {
                tracing.Trace("{0}: {1}", GetType().Name, ex);
                throw new InvalidPluginExecutionException(GetType().Name + " : " + ex.Message, ex);
            }
        }

        protected abstract void Run(IPluginExecutionContext context, IOrganizationService service, ITracingService tracing);
    }
}
