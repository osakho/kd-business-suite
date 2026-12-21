namespace KdBusiness.Contracts.Organization;

/// <summary>Publié quand une société est créée : les autres modules (plan comptable, séquences…) s'initialisent.</summary>
public sealed record SocieteCreeeIntegration(Guid SocieteId, string Code, string RaisonSociale) : EvenementIntegration;

/// <summary>Lecture publiée par le module Organisation pour les autres modules.</summary>
public interface ILectureSocietes
{
    Task<SocieteResume?> TrouverAsync(Guid societeId, CancellationToken ct);
}

public sealed record SocieteResume(Guid Id, string Code, string RaisonSociale, string DeviseParDefaut, string Fuseau);

/// <summary>Lecture des sites d'une société (magasins, dépôts, usines) pour les modules qui y rattachent des données (stock).</summary>
public interface ILectureSites
{
    Task<SiteResume?> TrouverAsync(Guid societeId, Guid siteId, CancellationToken ct);
}

public sealed record SiteResume(Guid Id, Guid SocieteId, string Type, string Nom, bool Actif);
