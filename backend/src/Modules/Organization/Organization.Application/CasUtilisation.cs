using KdBusiness.Contracts.Organization;
using KdBusiness.Organization.Domain;
using KdBusiness.SharedKernel;

namespace KdBusiness.Organization.Application;

/// <summary>Port de persistance du module (implémenté dans Organization.Persistence) : l'Application ne connaît pas EF Core.</summary>
public interface IDepotOrganisation
{
    Task<Societe?> TrouverSocieteAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<SocieteDto>> ListerSocietesAsync(CancellationToken ct);
    Task<IReadOnlyList<SiteDto>> ListerSitesAsync(Guid societeId, CancellationToken ct);
    void Ajouter(Site site);
    void PublierIntegration(SocieteCreeeIntegration evenement);
    Task EnregistrerAsync(CancellationToken ct);
}

public sealed record SocieteDto(Guid Id, string Code, string RaisonSociale, string DeviseParDefaut, string Fuseau, bool Actif);

public sealed record SiteDto(Guid Id, Guid SocieteId, string Type, string Nom, string? Adresse, bool Actif);

public sealed record CreerSiteCommande(Guid SocieteId, TypeSite Type, string Nom, string? Adresse);

/// <summary>Cas d'utilisation du module Organisation. Pas de MediatR : de simples classes, faciles à lire et à tester.</summary>
public sealed class ServiceOrganisation(IDepotOrganisation depot)
{
    public Task<IReadOnlyList<SocieteDto>> ListerSocietesAsync(CancellationToken ct) => depot.ListerSocietesAsync(ct);

    public async Task<Resultat<IReadOnlyList<SiteDto>>> ListerSitesAsync(Guid societeId, CancellationToken ct)
    {
        // Le filtre société s'applique : une société non autorisée est « introuvable » (on ne révèle pas son existence).
        if (await depot.TrouverSocieteAsync(societeId, ct) is null)
        {
            return Erreur.Introuvable("Société");
        }

        return Resultat<IReadOnlyList<SiteDto>>.Succes(await depot.ListerSitesAsync(societeId, ct));
    }

    public async Task<Resultat<SiteDto>> CreerSiteAsync(CreerSiteCommande commande, CancellationToken ct)
    {
        var societe = await depot.TrouverSocieteAsync(commande.SocieteId, ct);
        if (societe is null)
        {
            return Erreur.Introuvable("Société");
        }

        var site = Site.Creer(societe, commande.Type, commande.Nom, commande.Adresse);
        depot.Ajouter(site);
        await depot.EnregistrerAsync(ct);
        return new SiteDto(site.Id, site.SocieteId, site.Type.ToString(), site.Nom, site.Adresse, site.Actif);
    }
}

/// <summary>Traduit l'événement de domaine en événement d'intégration publié aux autres modules (via l'outbox).</summary>
public static class TraductionEvenements
{
    public static SocieteCreeeIntegration VersIntegration(SocieteCreee e) => new(e.SocieteId, e.Code, e.RaisonSociale);
}
