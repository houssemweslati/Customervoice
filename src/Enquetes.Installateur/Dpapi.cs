using System;
using System.Security.Cryptography;
using System.Text;
using Enquetes.Installateur.Core;

namespace Enquetes.Installateur
{
    /// <summary>Protège les secrets des profils pour l'utilisateur Windows courant (DPAPI).</summary>
    public sealed class Dpapi : IProtecteur
    {
        static readonly byte[] Entropie = Encoding.UTF8.GetBytes("EnquetesCRM.Installateur");
        public string Proteger(string clair) { return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(clair), Entropie, DataProtectionScope.CurrentUser)); }
        public string Deproteger(string protege) { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(protege), Entropie, DataProtectionScope.CurrentUser)); }
    }
}
