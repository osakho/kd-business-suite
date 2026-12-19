using KdBusiness.Contracts.Identity;
using KdBusiness.Infrastructure.Web;
using KdBusiness.Organization.Application;
using KdBusiness.Organization.Domain;
using KdBusiness.Organization.Persistence;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace KdBusiness.Organization.Api;

public sealed class ModuleOrganisation : IModule
{
    public string Nom => "Organisation";

    public void AjouterServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AjouterPersistenceOrganisation(configuration);
        services.AddScoped<ServiceOrganisation>();
    }

    public void MapperEndpoints(IEndpointRouteBuilder endpoints)
    {
        var groupe = endpoints.MapGroup("/api/v1/organisation").WithTags(Nom);

        groupe.MapGet("/societes", async (ServiceOrganisation service, CancellationToken ct) => Results.Ok(await service.ListerSocietesAsync(ct)))
            .ExigerPermission(CodesPermission.OrganisationLire);

        groupe.MapGet("/societes/{societeId:guid}/sites", async (Guid societeId, ServiceOrganisation service, CancellationToken ct)
                => (await service.ListerSitesAsync(societeId, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.OrganisationLire);

        groupe.MapPost("/societes/{societeId:guid}/sites", async (Guid societeId, CreerSiteRequete requete, ServiceOrganisation service, CancellationToken ct)
                => (await service.CreerSiteAsync(new CreerSiteCommande(societeId, requete.Type, requete.Nom, requete.Adresse), ct))
                    .VersHttp(site => Results.Created($"/api/v1/organisation/societes/{societeId}/sites/{site.Id}", site)))
            .ExigerPermission(CodesPermission.OrganisationModifier)
            .ExigerIdempotence();
    }
}

public sealed record CreerSiteRequete(TypeSite Type, string Nom, string? Adresse);
