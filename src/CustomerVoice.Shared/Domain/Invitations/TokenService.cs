using System;
using System.Security.Cryptography;
using System.Text;

namespace CustomerVoice.Domain.Invitations
{
    /// <summary>Jetons d'invitation : 32 octets aléatoires en base64url (43 caractères). Seul le hash SHA-256 est stocké.</summary>
    public static class TokenService
    {
        public static string NewToken()
        {
            var bytes = new byte[32];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        /// <summary>SHA-256 du jeton (UTF-8), en hexadécimal minuscule (64 caractères).</summary>
        public static string Hash(string token)
        {
            byte[] hash;
            using (var sha = SHA256.Create()) hash = sha.ComputeHash(Encoding.UTF8.GetBytes(token ?? ""));
            var sb = new StringBuilder(64);
            foreach (var b in hash) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }
    }
}
