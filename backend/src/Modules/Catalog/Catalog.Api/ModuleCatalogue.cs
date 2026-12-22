using KdBusiness.Catalog.Application;
using KdBusiness.Catalog.Domain;
using KdBusiness.Catalog.Persistence;
using KdBusiness.Contracts.Identity;
using KdBusiness.Infrastructure.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace KdBusiness.Catalog.Api;

/// <summary>V-01 : catalogue, unités et conversions, prix historisés.</summary>
public sealed class ModuleCatalogue : IModule
{
    public string Nom => "Catalogue";

    public void AjouterServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AjouterPersistenceCatalogue(configuration);
        services.AddScoped<ServiceCatalogue>();
    }

    public void MapperEndpoints(IEndpointRouteBuilder endpoints)
    {
        var groupe = endpoints.MapGroup("/api/v1/catalogue").WithTags(Nom);
        var societe = groupe.MapGroup("/societes/{societeId:guid}");

        groupe.MapGet("/unites", async (ServiceCatalogue s, CancellationToken ct) => Results.Ok(await s.ListerUnitesAsync(ct)))
            .ExigerPermission(CodesPermission.CatalogueLire);

        societe.MapGet("/categories", async (Guid societeId, ServiceCatalogue s, CancellationToken ct)
                => (await s.ListerCategoriesAsync(societeId, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.CatalogueLire);

        societe.MapPost("/categories", async (Guid societeId, CreerCategorieRequete r, ServiceCatalogue s, CancellationToken ct)
                => (await s.CreerCategorieAsync(new CreerCategorieCommande(societeId, r.Libelle, r.ParentId), ct))
                    .VersHttp(c => Results.Created($"/api/v1/catalogue/societes/{societeId}/categories/{c.Id}", c)))
            .ExigerPermission(CodesPermission.CatalogueModifier)
            .ExigerIdempotence();

        societe.MapGet("/articles", async (Guid societeId, string? q, ServiceCatalogue s, CancellationToken ct)
                => (await s.ListerArticlesAsync(societeId, q, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.CatalogueLire);

        societe.MapGet("/articles/{articleId:guid}", async (Guid societeId, Guid articleId, ServiceCatalogue s, CancellationToken ct)
                => (await s.TrouverArticleAsync(societeId, articleId, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.CatalogueLire);

        societe.MapPost("/articles", async (Guid societeId, CreerArticleRequete r, ServiceCatalogue s, CancellationToken ct)
                => (await s.CreerArticleAsync(new CreerArticleCommande(societeId, r.Sku, r.Designation, r.UniteBase, r.CategorieId, r.CodeBarres,
                        r.TauxTaxe ?? 0m, r.SeuilAlerte, r.SeuilCritique, r.Conversions), ct))
                    .VersHttp(a => Results.Created($"/api/v1/catalogue/societes/{societeId}/articles/{a.Id}", a)))
            .ExigerPermission(CodesPermission.CatalogueModifier)
            .ExigerIdempotence();

        societe.MapPut("/articles/{articleId:guid}/conversions", async (Guid societeId, Guid articleId, ConversionDto r, ServiceCatalogue s, CancellationToken ct)
                => (await s.DefinirConversionAsync(societeId, articleId, r, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.CatalogueModifier)
            .ExigerIdempotence();

        // Un prix touche à l'argent : permission financière distincte de la fiche article (RM-008 : jamais pour l'admin technique).
        societe.MapPost("/articles/{articleId:guid}/prix", async (Guid societeId, Guid articleId, DefinirPrixRequete r, ServiceCatalogue s, CancellationToken ct)
                => (await s.DefinirPrixAsync(new DefinirPrixCommande(societeId, articleId, r.Type, r.Valeur, r.Devise, r.DebutUtc), ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.PrixModifier)
            .ExigerIdempotence();

        societe.MapGet("/articles/{articleId:guid}/prix", async (Guid societeId, Guid articleId, ServiceCatalogue s, CancellationToken ct)
                => (await s.HistoriquePrixAsync(societeId, articleId, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.CatalogueLire);
    }
}

public sealed record CreerCategorieRequete(string Libelle, Guid? ParentId);

public sealed record CreerArticleRequete(
    string Sku,
    string Designation,
    string UniteBase,
    Guid? CategorieId,
    string? CodeBarres,
    decimal? TauxTaxe,
    decimal? SeuilAlerte,
    decimal? SeuilCritique,
    IReadOnlyList<ConversionDto>? Conversions);

public sealed record DefinirPrixRequete(TypePrix Type, decimal Valeur, string? Devise, DateTime? DebutUtc);
