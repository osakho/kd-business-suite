using KdBusiness.SharedKernel;

namespace KdBusiness.SharedKernel.Tests;

public class HeureMetierTests
{
    private static readonly TimeZoneInfo Nouakchott = HeureMetier.Fuseau();
    private static readonly TimeOnly H1830 = new(18, 30);

    [Fact]
    public void ClotureJournaliere_AvantDixHuitTrente_DeclencheLeJourMeme()
    {
        var prochaine = HeureMetier.ProchaineOccurrence(new DateTimeOffset(2027, 3, 10, 12, 0, 0, TimeSpan.Zero), H1830, Nouakchott);
        Assert.Equal(new DateTimeOffset(2027, 3, 10, 18, 30, 0, TimeSpan.Zero), prochaine);
    }

    [Fact]
    public void ClotureJournaliere_ApresDixHuitTrente_DeclencheLeLendemain()
    {
        var prochaine = HeureMetier.ProchaineOccurrence(new DateTimeOffset(2027, 3, 10, 18, 30, 0, TimeSpan.Zero), H1830, Nouakchott);
        Assert.Equal(new DateTimeOffset(2027, 3, 11, 18, 30, 0, TimeSpan.Zero), prochaine);
    }

    [Fact]
    public void ClotureHebdomadaire_SamediVingtHeures()
    {
        // Mercredi 10 mars 2027 → samedi 13 mars 2027 à 20 h.
        var prochaine = HeureMetier.ProchaineOccurrence(new DateTimeOffset(2027, 3, 10, 9, 0, 0, TimeSpan.Zero), new TimeOnly(20, 0), Nouakchott,
            new HashSet<DayOfWeek> { DayOfWeek.Saturday });
        Assert.Equal(new DateTimeOffset(2027, 3, 13, 20, 0, 0, TimeSpan.Zero), prochaine);
        Assert.Equal(DayOfWeek.Saturday, prochaine.DayOfWeek);
    }

    [Fact]
    public void FuseauAvecHeureEte_EstRespecte()
    {
        // Si une société s'installe dans un fuseau à heure d'été, 18 h 30 locale reste 18 h 30 locale.
        var paris = HeureMetier.Fuseau("Europe/Paris");
        var ete = HeureMetier.ProchaineOccurrence(new DateTimeOffset(2027, 7, 1, 0, 0, 0, TimeSpan.Zero), H1830, paris);
        Assert.Equal(new DateTimeOffset(2027, 7, 1, 16, 30, 0, TimeSpan.Zero), ete);
        var hiver = HeureMetier.ProchaineOccurrence(new DateTimeOffset(2027, 1, 5, 0, 0, 0, TimeSpan.Zero), H1830, paris);
        Assert.Equal(new DateTimeOffset(2027, 1, 5, 17, 30, 0, TimeSpan.Zero), hiver);
    }

    [Fact]
    public void JourneeLocale_DeNouakchott()
        => Assert.Equal(new DateOnly(2027, 3, 10), HeureMetier.JourneeLocale(new DateTimeOffset(2027, 3, 10, 23, 59, 0, TimeSpan.Zero), Nouakchott));
}
