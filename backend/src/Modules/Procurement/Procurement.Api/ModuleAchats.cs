using KdBusiness.Contracts.Identity;
using KdBusiness.Infrastructure.Web;
using KdBusiness.Procurement.Application;
using KdBusiness.Procurement.Domain;
using KdBusiness.Procurement.Persistence;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace KdBusiness.Procurement.Api;

/// <summary>V-06 : fournisseurs, bons de commande, réceptions, factures fournisseurs et rapprochement à trois voies.</summary>
public sealed class ModuleAchats : IModule
{
    public string Nom => "Achats";

    public void AjouterServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AjouterPersistenceAchats(configuration);
        services.AddScoped<ServiceAchats>();
    }

    public void MapperEndpoints(IEndpointRouteBuilder endpoints)
    {
        var societe = endpoints.MapGroup("/api/v1/achats/societes/{societeId:guid}").WithTags(Nom);

        societe.MapGet("/fournisseurs", async (Guid societeId, ServiceAchats s, CancellationToken ct) => (await s.ListerFournisseursAsync(societeId, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.AchatsLire);

        societe.MapPost("/fournisseurs", async (Guid societeId, CreerFournisseurRequete r, ServiceAchats s, CancellationToken ct)
                => (await s.CreerFournisseurAsync(new CreerFournisseurCommande(societeId, r.Code, r.RaisonSociale, r.Nif, r.Telephone, r.CoordonneesBancaires), ct))
                    .VersHttp(f => Results.Created($"/api/v1/achats/societes/{societeId}/fournisseurs/{f.Id}", f)))
            .ExigerPermission(CodesPermission.FournisseursGerer)
            .ExigerIdempotence();

        societe.MapPut("/fournisseurs/{fournisseurId:guid}/coordonnees-bancaires", async (Guid societeId, Guid fournisseurId, CoordonneesRequete r, ServiceAchats s, CancellationToken ct)
                => (await s.ModifierCoordonneesBancairesAsync(societeId, fournisseurId, r.CoordonneesBancaires, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.FournisseursGerer)
            .ExigerIdempotence();

        societe.MapPost("/fournisseurs/{fournisseurId:guid}/validation", async (Guid societeId, Guid fournisseurId, ServiceAchats s, CancellationToken ct)
                => (await s.ValiderFournisseurAsync(societeId, fournisseurId, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.FournisseursValider)
            .ExigerIdempotence();

        societe.MapGet("/bons-commande", async (Guid societeId, ServiceAchats s, CancellationToken ct) => (await s.ListerBonsCommandeAsync(societeId, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.AchatsLire);

        societe.MapGet("/bons-commande/{id:guid}", async (Guid societeId, Guid id, ServiceAchats s, CancellationToken ct) => (await s.TrouverBonCommandeAsync(societeId, id, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.AchatsLire);

        societe.MapPost("/bons-commande", async (Guid societeId, CreerBonCommandeRequete r, ServiceAchats s, CancellationToken ct)
                => (await s.CreerBonCommandeAsync(new CreerBonCommandeCommande(societeId, r.FournisseurId, r.SiteLivraisonId, r.Lignes), ct))
                    .VersHttp(b => Results.Created($"/api/v1/achats/societes/{societeId}/bons-commande/{b.Id}", b)))
            .ExigerPermission(CodesPermission.CommandesCreer)
            .ExigerIdempotence();

        societe.MapPost("/bons-commande/{id:guid}/validation", async (Guid societeId, Guid id, ServiceAchats s, CancellationToken ct)
                => (await s.ValiderBonCommandeAsync(societeId, id, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.CommandesValider)
            .ExigerIdempotence();

        societe.MapPost("/bons-commande/{id:guid}/annulation", async (Guid societeId, Guid id, ServiceAchats s, CancellationToken ct)
                => (await s.AnnulerBonCommandeAsync(societeId, id, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.CommandesValider)
            .ExigerIdempotence();

        societe.MapPost("/bons-commande/{id:guid}/receptions", async (Guid societeId, Guid id, RecevoirRequete r, ServiceAchats s, CancellationToken ct)
                => (await s.RecevoirAsync(societeId, id, r.Lignes, ct))
                    .VersHttp(rec => Results.Created($"/api/v1/achats/societes/{societeId}/receptions/{rec.Id}", rec)))
            .ExigerPermission(CodesPermission.ReceptionsEnregistrer)
            .ExigerIdempotence();

        societe.MapPost("/factures", async (Guid societeId, SaisirFactureRequete r, ServiceAchats s, CancellationToken ct)
                => (await s.SaisirFactureAsync(new SaisirFactureCommande(societeId, r.BonCommandeId, r.NumeroFournisseur, r.DateFacture, r.Lignes), ct))
                    .VersHttp(f => Results.Created($"/api/v1/achats/societes/{societeId}/factures/{f.Id}", f)))
            .ExigerPermission(CodesPermission.FacturesFournisseursSaisir)
            .ExigerIdempotence();

        societe.MapGet("/factures/{id:guid}", async (Guid societeId, Guid id, ServiceAchats s, CancellationToken ct) => (await s.TrouverFactureAsync(societeId, id, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.AchatsLire);

        societe.MapPost("/factures/{id:guid}/autorisation-paiement", async (Guid societeId, Guid id, ServiceAchats s, CancellationToken ct)
                => (await s.AutoriserPaiementAsync(societeId, id, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.PaiementsFournisseursValider)
            .ExigerIdempotence();
    }
}

public sealed record CreerFournisseurRequete(string Code, string RaisonSociale, string? Nif, string? Telephone, string? CoordonneesBancaires);

public sealed record CoordonneesRequete(string? CoordonneesBancaires);

public sealed record CreerBonCommandeRequete(Guid FournisseurId, Guid SiteLivraisonId, IReadOnlyList<LigneCommandeSaisie> Lignes);

public sealed record RecevoirRequete(IReadOnlyList<QuantiteLigne> Lignes);

public sealed record SaisirFactureRequete(Guid BonCommandeId, string NumeroFournisseur, DateOnly DateFacture, IReadOnlyList<LigneFactureSaisie> Lignes);
