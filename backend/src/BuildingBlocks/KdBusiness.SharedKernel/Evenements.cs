namespace KdBusiness.SharedKernel;

/// <summary>Fait survenu, enregistré dans l'outbox dans la même transaction que le changement qui l'a produit.</summary>
public interface IEvenement
{
    Guid Id { get; }
    DateTimeOffset SurvenuLeUtc { get; }
}

/// <summary>Événement interne à un module.</summary>
public interface IEvenementDomaine : IEvenement;

public abstract record EvenementDomaine : IEvenementDomaine
{
    public Guid Id { get; init; } = Identifiant.Nouveau();
    public DateTimeOffset SurvenuLeUtc { get; init; } = DateTimeOffset.UtcNow;
}
