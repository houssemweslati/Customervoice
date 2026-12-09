namespace CustomerVoice.Domain.Model
{
    /// <summary>Texte multilingue (français, arabe, anglais).</summary>
    public sealed class Libelle
    {
        public Libelle(string fr, string ar, string en) { Fr = fr; Ar = ar; En = en; }

        public string Fr { get; }
        public string Ar { get; }
        public string En { get; }

        /// <summary>Texte dans la langue demandée (<c>fr</c>, <c>ar</c>, <c>en</c>) ; le français pour toute autre langue.</summary>
        public string Get(string langue)
        {
            switch (langue)
            {
                case "ar": return Ar;
                case "en": return En;
                default: return Fr;
            }
        }
    }
}
