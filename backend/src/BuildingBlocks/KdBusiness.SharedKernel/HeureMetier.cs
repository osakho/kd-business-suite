namespace KdBusiness.SharedKernel;

/// <summary>Horloge injectable : la date d'une opération vient toujours du serveur (RM-001), jamais du client.</summary>
public interface IHorloge
{
    DateTimeOffset MaintenantUtc { get; }
}

public sealed class HorlogeSysteme : IHorloge
{
    public DateTimeOffset MaintenantUtc => DateTimeOffset.UtcNow;
}

/// <summary>
/// Heure métier : stockage en UTC, raisonnement en heure de Nouakchott (RM-006).
/// Nouakchott est à UTC+0 sans heure d'été, mais on passe quand même par le fuseau IANA :
/// si une société s'installe ailleurs, seul le paramètre de fuseau change.
/// </summary>
public static class HeureMetier
{
    public const string FuseauNouakchott = "Africa/Nouakchott";

    public static TimeZoneInfo Fuseau(string idFuseau = FuseauNouakchott) => TimeZoneInfo.FindSystemTimeZoneById(idFuseau);

    public static DateTimeOffset VersLocal(DateTimeOffset utc, TimeZoneInfo fuseau) => TimeZoneInfo.ConvertTime(utc, fuseau);

    /// <summary>Journée de caisse (date locale) correspondant à un instant UTC.</summary>
    public static DateOnly JourneeLocale(DateTimeOffset utc, TimeZoneInfo fuseau) => DateOnly.FromDateTime(VersLocal(utc, fuseau).DateTime);

    /// <summary>
    /// Prochaine occurrence (strictement après <paramref name="apresUtc"/>) d'une heure locale donnée,
    /// éventuellement limitée à certains jours de la semaine (ex. samedi 20 h pour la clôture hebdomadaire).
    /// </summary>
    public static DateTimeOffset ProchaineOccurrence(DateTimeOffset apresUtc, TimeOnly heureLocale, TimeZoneInfo fuseau, IReadOnlySet<DayOfWeek>? jours = null)
    {
        var local = VersLocal(apresUtc, fuseau);
        var date = DateOnly.FromDateTime(local.DateTime);
        for (var i = 0; i < 8; i++)
        {
            var candidatLocal = date.AddDays(i).ToDateTime(heureLocale, DateTimeKind.Unspecified);
            if (jours is not null && !jours.Contains(candidatLocal.DayOfWeek))
            {
                continue;
            }

            var decalage = fuseau.GetUtcOffset(candidatLocal);
            var candidat = new DateTimeOffset(candidatLocal, decalage).ToUniversalTime();
            if (candidat > apresUtc)
            {
                return candidat;
            }
        }

        throw new InvalidOperationException("Aucune occurrence trouvée sur 8 jours : planification invalide.");
    }
}
