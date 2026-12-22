using KdBusiness.Contracts.Organization;
using KdBusiness.Organization.Application;
using KdBusiness.Organization.Domain;
using Microsoft.EntityFrameworkCore;

namespace KdBusiness.Organization.Persistence;

internal sealed class DepotOrganisation(OrganizationDbContext db) : IDepotOrganisation
{
    public Task<Societe?> TrouverSocieteAsync(Guid id, CancellationToken ct) => db.Societes.FirstOrDefaultAsync(s => s.Id == id, ct);

    public async Task<IReadOnlyList<SocieteDto>> ListerSocietesAsync(CancellationToken ct) => await db.Societes.AsNoTracking()
        .OrderBy(s => s.Code)
        .Select(s => new SocieteDto(s.Id, s.Code, s.RaisonSociale, s.DeviseParDefaut, s.Fuseau, s.Actif))
        .ToListAsync(ct);

    public async Task<IReadOnlyList<SiteDto>> ListerSitesAsync(Guid societeId, CancellationToken ct) => await db.Sites.AsNoTracking()
        .Where(s => s.SocieteId == societeId)
        .OrderBy(s => s.Nom)
        .Select(s => new SiteDto(s.Id, s.SocieteId, s.Type.ToString(), s.Nom, s.Adresse, s.Actif))
        .ToListAsync(ct);

    public void Ajouter(Site site) => db.Sites.Add(site);

    public void PublierIntegration(SocieteCreeeIntegration evenement) => db.Publier(evenement);

    public Task EnregistrerAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

/// <summary>Lecture publiée aux autres modules (contrat <see cref="ILectureSocietes"/>).</summary>
internal sealed class LectureSocietes(OrganizationDbContext db) : ILectureSocietes
{
    public Task<SocieteResume?> TrouverAsync(Guid societeId, CancellationToken ct) => db.Societes.AsNoTracking()
        .Where(s => s.Id == societeId)
        .Select(s => new SocieteResume(s.Id, s.Code, s.RaisonSociale, s.DeviseParDefaut, s.Fuseau))
        .FirstOrDefaultAsync(ct);
}

/// <summary>Lecture publiée aux autres modules (contrat <see cref="ILectureSites"/>).</summary>
internal sealed class LectureSites(OrganizationDbContext db) : ILectureSites
{
    public Task<SiteResume?> TrouverAsync(Guid societeId, Guid siteId, CancellationToken ct) => db.Sites.AsNoTracking()
        .Where(s => s.SocieteId == societeId && s.Id == siteId)
        .Select(s => new SiteResume(s.Id, s.SocieteId, s.Type.ToString(), s.Nom, s.Actif))
        .FirstOrDefaultAsync(ct);
}
