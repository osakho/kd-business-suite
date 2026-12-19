using KdBusiness.SharedKernel;

namespace KdBusiness.Contracts;

/// <summary>Événement publié par un module et consommable par les autres (via l'outbox).</summary>
public interface IEvenementIntegration : IEvenement;

public abstract record EvenementIntegration : IEvenementIntegration
{
    public Guid Id { get; init; } = Identifiant.Nouveau();
    public DateTimeOffset SurvenuLeUtc { get; init; } = DateTimeOffset.UtcNow;
}

/// <summary>Gestionnaire d'un événement (domaine ou intégration). Doit être idempotent : l'outbox garantit « au moins une fois ».</summary>
public interface IGestionnaireEvenement<in TEvenement> where TEvenement : IEvenement
{
    Task TraiterAsync(TEvenement evenement, CancellationToken ct);
}
