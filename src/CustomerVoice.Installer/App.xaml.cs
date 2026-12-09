using CustomerVoice;
using System.Net;
using System.Windows;

namespace CustomerVoice.Installer
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            // .NET Framework 4.7.1 : TLS 1.2 obligatoire pour Dynamics 365 online et la plupart des serveurs on-prem.
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            base.OnStartup(e);
        }
    }
}
