using System;
using CustomerVoice.Domain.Retours;
using CustomerVoice.Domain.Scoring;
using Xunit;

namespace CustomerVoice.Tests
{
    public class RetourTests
    {
        static readonly DateTime T0 = new DateTime(2026, 12, 7, 9, 0, 0, DateTimeKind.Utc);
        [Fact] public void Echeance_par_defaut_24h() { Assert.Equal(T0.AddHours(24), RetourPolicy.Echeance(T0, null)); Assert.Equal(T0.AddHours(4), RetourPolicy.Echeance(T0, 4)); }
        [Fact] public void Escalade_une_seule_fois_apres_delai()
        {
            Assert.False(RetourPolicy.DoitEscalader(StatutRetour.Nouveau, T0, 2, false, T0.AddHours(1)));
            Assert.True(RetourPolicy.DoitEscalader(StatutRetour.EnCours, T0, 2, false, T0.AddHours(2)));
            Assert.False(RetourPolicy.DoitEscalader(StatutRetour.EnCours, T0, 2, true, T0.AddHours(5)));
            Assert.False(RetourPolicy.DoitEscalader(StatutRetour.Cloture, T0, 2, false, T0.AddHours(5)));
        }
        [Fact] public void Cloture_sans_cause_refusee() { Assert.Equal("La cause racine est obligatoire pour clôturer un retour.", RetourPolicy.ValiderCloture(null)); Assert.Null(RetourPolicy.ValiderCloture(Guid.NewGuid())); }   // Review Focus 4
        [Fact] public void Note_de_suivi_csat_sinon_nps() { Assert.Equal(4, RetourPolicy.NoteDeSuivi(new Scores(9, 100, 4m, 100, null))); Assert.Equal(9, RetourPolicy.NoteDeSuivi(new Scores(9, 100, null, null, null))); Assert.Null(RetourPolicy.NoteDeSuivi(new Scores(null, null, null, null, null))); }
    }
}
