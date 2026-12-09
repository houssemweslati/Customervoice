namespace CustomerVoice.Domain.Responses
{
    public static class Texte
    {
        /// <summary>Tronque à <paramref name="max"/> caractères, le dernier devenant « … ».</summary>
        public static string Tronquer(string s, int max)
        {
            if (s == null || s.Length <= max) return s;
            return max <= 1 ? s.Substring(0, max) : s.Substring(0, max - 1) + "…";
        }
    }
}
