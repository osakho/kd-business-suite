using KdBusiness.Contracts.Identity;
using KdBusiness.Infrastructure.Web;
using KdBusiness.Inventory.Application;
using KdBusiness.Inventory.Domain;
using KdBusiness.Inventory.Persistence;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace KdBusiness.Inventory.Api;

/// <summary>V-02 / V-03 : registre de mouvements de stock, soldes projetés, transferts, contrepassations.</summary>
public sealed class ModuleStock : IModule
{
    public string Nom => "Stock";

    public void AjouterServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AjouterPersistenceStock(configuration);
        services.AddScoped<ServiceStock>();
    }

    public void MapperEndpoints(IEndpointRouteBuilder endpoints)
    {
        var societe = endpoints.MapGroup("/api/v1/stocks/societes/{societeId:guid}").WithTags(Nom);

        societe.MapGet("/soldes", async (Guid societeId, Guid? siteId, Guid? articleId, ServiceStock s, CancellationToken ct)
                => (await s.ListerSoldesAsync(societeId, siteId, articleId, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.StocksLire);

        societe.MapGet("/articles/{articleId:guid}/mouvements", async (Guid societeId, Guid articleId, Guid? siteId, ServiceStock s, CancellationToken ct)
                => (await s.ListerMouvementsAsync(societeId, articleId, siteId, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.StocksLire);

        societe.MapGet("/verification", async (Guid societeId, ServiceStock s, CancellationToken ct)
                => (await s.VerifierProjectionAsync(societeId, ct)).VersHttp(e => Results.Ok(new { Coherent = e.Count == 0, Ecarts = e })))
            .ExigerPermission(CodesPermission.StocksLire);

        // Idempotence obligatoire : un double clic ou une reprise réseau ne doit jamais sortir deux fois la marchandise.
        societe.MapPost("/mouvements", async (Guid societeId, EnregistrerMouvementRequete r, ServiceStock s, CancellationToken ct)
                => (await s.EnregistrerAsync(new EnregistrerMouvementCommande(societeId, r.ArticleId, r.SiteId, r.Type, r.Quantite, r.Unite, r.CoutUnitaire,
                        r.DocumentType, r.DocumentReference), ct))
                    .VersHttp(m => Results.Created($"/api/v1/stocks/societes/{societeId}/mouvements/{m.Id}", m)))
            .ExigerPermission(CodesPermission.StocksMouvementer)
            .ExigerIdempotence();

        societe.MapPost("/transferts", async (Guid societeId, TransfererRequete r, ServiceStock s, CancellationToken ct)
                => (await s.TransfererAsync(new TransfererCommande(societeId, r.ArticleId, r.SiteOrigineId, r.SiteDestinationId, r.Quantite, r.Unite, r.DocumentReference), ct))
                    .VersHttp(m => Results.Created($"/api/v1/stocks/societes/{societeId}/mouvements/{m[0].Id}", m)))
            .ExigerPermission(CodesPermission.StocksMouvementer)
            .ExigerIdempotence();

        societe.MapPost("/mouvements/{mouvementId:guid}/contrepassation", async (Guid societeId, Guid mouvementId, ServiceStock s, CancellationToken ct)
                => (await s.ContrepasserAsync(societeId, mouvementId, ct))
                    .VersHttp(m => Results.Created($"/api/v1/stocks/societes/{societeId}/mouvements/{m.Id}", m)))
            .ExigerPermission(CodesPermission.StocksContrepasser)
            .ExigerIdempotence();
    }
}

public sealed record EnregistrerMouvementRequete(
    Guid ArticleId,
    Guid SiteId,
    TypeMouvement Type,
    decimal Quantite,
    string? Unite,
    decimal? CoutUnitaire,
    string? DocumentType,
    string? DocumentReference);

public sealed record TransfererRequete(Guid ArticleId, Guid SiteOrigineId, Guid SiteDestinationId, decimal Quantite, string? Unite, string? DocumentReference);
