namespace CustomerVoice.Domain.Scoring
{
    /// <summary>
    /// Scores d'une réponse. Les « contributions » sont conçues pour les graphiques CRM :
    /// moyenne des NpsContribution = NPS ; moyenne des CsatContribution = % de satisfaits.
    /// </summary>
    public sealed class Scores
    {
        public Scores(int? npsBrut, int? npsContribution, decimal? csatNote, int? csatContribution, decimal? ces)
        { NpsBrut = npsBrut; NpsContribution = npsContribution; CsatNote = csatNote; CsatContribution = csatContribution; Ces = ces; }

        public int? NpsBrut { get; }
        public int? NpsContribution { get; }
        public decimal? CsatNote { get; }
        public int? CsatContribution { get; }
        public decimal? Ces { get; }
    }
}
