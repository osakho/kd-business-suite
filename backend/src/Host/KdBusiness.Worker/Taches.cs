using KdBusiness.Infrastructure.Audit;
using KdBusiness.Infrastructure.Planification;
using KdBusiness.SharedKernel;

namespace KdBusiness.Worker;

/// <summary>RM-303 / D3 : ouverture de la clôture journalière à 18 h 30 (Nouakchott). Le traitement réel arrive en phase 4.</summary>
public sealed class TacheOuvertureClotureJournaliere(IServiceScopeFactory scopes, IHorloge horloge, ILogger<TacheOuvertureClotureJournaliere> logger)
    : TachePlanifiee(scopes, horloge, logger)
{
    protected override string Nom => "Ouverture clôture journalière";
    protected override TimeOnly HeureLocale => new(18, 30);

    protected override Task ExecuterAsync(IServiceProvider services, DateTimeOffset prevueLeUtc, CancellationToken ct)
    {
        logger.LogInformation("Ouverture de la clôture journalière prévue à {Prevue:O} (phase 4 : sessions de caisse).", prevueLeUtc);
        return Task.CompletedTask;
    }
}

/// <summary>RM-305 / D4 : clôture hebdomadaire consolidée le samedi à 20 h (Nouakchott).</summary>
public sealed class TacheClotureHebdomadaire(IServiceScopeFactory scopes, IHorloge horloge, ILogger<TacheClotureHebdomadaire> logger)
    : TachePlanifiee(scopes, horloge, logger)
{
    protected override string Nom => "Clôture hebdomadaire";
    protected override TimeOnly HeureLocale => new(20, 0);
    protected override IReadOnlySet<DayOfWeek>? Jours { get; } = new HashSet<DayOfWeek> { DayOfWeek.Saturday };

    protected override Task ExecuterAsync(IServiceProvider services, DateTimeOffset prevueLeUtc, CancellationToken ct)
    {
        logger.LogInformation("Clôture hebdomadaire prévue à {Prevue:O} (phase 4).", prevueLeUtc);
        return Task.CompletedTask;
    }
}

/// <summary>RM-704 : vérification nocturne de la chaîne d'audit ; une rupture est une alerte critique.</summary>
public sealed class TacheVerificationAudit(IServiceScopeFactory scopes, IHorloge horloge, ILogger<TacheVerificationAudit> logger)
    : TachePlanifiee(scopes, horloge, logger)
{
    protected override string Nom => "Vérification chaîne d'audit";
    protected override TimeOnly HeureLocale => new(2, 0);

    protected override async Task ExecuterAsync(IServiceProvider services, DateTimeOffset prevueLeUtc, CancellationToken ct)
    {
        var resultat = await services.GetRequiredService<VerificateurChaineAudit>().VerifierAsync(ct);
        if (!resultat.EstIntegre)
        {
            // Phase 4 : création d'une alerte critique PDG + dossier d'enquête (RM-705).
            logger.LogCritical("CHAÎNE D'AUDIT ALTÉRÉE à la ligne {Ligne} : {Detail}", resultat.PremiereLigneAlteree, resultat.Detail);
        }
        else
        {
            logger.LogInformation("Chaîne d'audit intègre ({Lignes} lignes).", resultat.LignesVerifiees);
        }
    }
}
