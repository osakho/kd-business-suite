using KdBusiness.Contracts.Identity;
using KdBusiness.Infrastructure.Web;
using KdBusiness.Sales.Application;
using KdBusiness.Sales.Domain;
using KdBusiness.Sales.Persistence;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace KdBusiness.Sales.Api;

/// <summary>
/// V-07 et V-08 : clients, plafond de crédit, blocage, dérogations PDG, provisions. Le module Ventes accueillera
/// ensuite le POS (V-09) : les ventes à crédit et les consommations de provision s'y brancheront directement.
/// </summary>
public sealed class ModuleVentes : IModule
{
    public string Nom => "Ventes";

    public void AjouterServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AjouterPersistenceVentes(configuration);
        services.AddScoped<ServiceClients>();
        services.AddScoped<ServiceProvisions>();
        services.AddScoped<ServiceCaisse>();
    }

    public void MapperEndpoints(IEndpointRouteBuilder endpoints)
    {
        var societe = endpoints.MapGroup("/api/v1/ventes/societes/{societeId:guid}").WithTags(Nom);

        // --- Clients et crédit (V-07, RM-501) ---
        societe.MapGet("/clients", async (Guid societeId, string? recherche, ServiceClients s, CancellationToken ct) => (await s.ListerAsync(societeId, recherche, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.ClientsLire);

        societe.MapGet("/clients/{id:guid}", async (Guid societeId, Guid id, ServiceClients s, CancellationToken ct) => (await s.TrouverAsync(societeId, id, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.ClientsLire);

        societe.MapPost("/clients", async (Guid societeId, CreerClientRequete r, ServiceClients s, CancellationToken ct)
                => (await s.CreerAsync(new CreerClientCommande(societeId, r.Code, r.Nom, r.Type, r.Telephone, r.PlafondCredit), ct))
                    .VersHttp(c => Results.Created($"/api/v1/ventes/societes/{societeId}/clients/{c.Id}", c)))
            .ExigerPermission(CodesPermission.ClientsGerer)
            .ExigerIdempotence();

        societe.MapPut("/clients/{id:guid}/plafond", async (Guid societeId, Guid id, PlafondRequete r, ServiceClients s, CancellationToken ct)
                => (await s.ModifierPlafondAsync(societeId, id, r.PlafondCredit, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.ClientsGerer)
            .ExigerIdempotence();

        societe.MapPost("/clients/{id:guid}/plafond/validation", async (Guid societeId, Guid id, ServiceClients s, CancellationToken ct)
                => (await s.ValiderPlafondAsync(societeId, id, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.ClientsValiderPlafond)
            .ExigerIdempotence();

        societe.MapPost("/clients/{id:guid}/blocage", async (Guid societeId, Guid id, ServiceClients s, CancellationToken ct)
                => (await s.BloquerAsync(societeId, id, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.ClientsGerer)
            .ExigerIdempotence();

        societe.MapPost("/clients/{id:guid}/deblocage", async (Guid societeId, Guid id, ServiceClients s, CancellationToken ct)
                => (await s.DebloquerAsync(societeId, id, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.CreditDebloquer)
            .ExigerIdempotence();

        societe.MapGet("/clients/{id:guid}/controle-credit", async (Guid societeId, Guid id, decimal montant, ServiceClients s, CancellationToken ct)
                => (await s.ControlerCreditAsync(societeId, id, montant, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.ClientsLire);

        societe.MapPost("/clients/{id:guid}/derogations", async (Guid societeId, Guid id, MontantRequete r, ServiceClients s, CancellationToken ct)
                => (await s.DemanderDerogationAsync(societeId, id, r.Montant, ct)).VersHttp(d => Results.Created($"/api/v1/ventes/societes/{societeId}/derogations/{d.Id}", d)))
            .ExigerPermission(CodesPermission.ClientsGerer)
            .ExigerIdempotence();

        societe.MapGet("/derogations", async (Guid societeId, StatutDerogation? statut, Guid? clientId, ServiceClients s, CancellationToken ct)
                => (await s.ListerDerogationsAsync(societeId, statut, clientId, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.ClientsLire);

        societe.MapPost("/derogations/{id:guid}/decision", async (Guid societeId, Guid id, DecisionRequete r, ServiceClients s, CancellationToken ct)
                => (await s.DeciderDerogationAsync(societeId, id, r.Accorder, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.CreditDebloquer)
            .ExigerIdempotence();

        // --- Provisions (V-08, RM-502..504) ---
        societe.MapGet("/clients/{id:guid}/provision", async (Guid societeId, Guid id, ServiceProvisions s, CancellationToken ct)
                => (await s.ConsulterAsync(societeId, id, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.ProvisionsLire);

        societe.MapPost("/clients/{id:guid}/provision/depots", async (Guid societeId, Guid id, DepotRequete r, ServiceProvisions s, CancellationToken ct)
                => (await s.DeposerAsync(societeId, id, r.Montant, r.Reference, ct)).VersHttp(m => Results.Created($"/api/v1/ventes/societes/{societeId}/clients/{id}/provision", m)))
            .ExigerPermission(CodesPermission.ProvisionsDeposer)
            .ExigerIdempotence();

        societe.MapPost("/clients/{id:guid}/provision/consommations", async (Guid societeId, Guid id, ConsommationRequete r, ServiceProvisions s, CancellationToken ct)
                => (await s.ConsommerAsync(societeId, id, r.Montant, r.ReferenceVente, ct)).VersHttp(m => Results.Created($"/api/v1/ventes/societes/{societeId}/clients/{id}/provision", m)))
            .ExigerPermission(CodesPermission.ProvisionsConsommer)
            .ExigerIdempotence();

        societe.MapPost("/clients/{id:guid}/provision/remboursements", async (Guid societeId, Guid id, MontantRequete r, ServiceProvisions s, CancellationToken ct)
                => (await s.DemanderRemboursementAsync(societeId, id, r.Montant, ct))
                    .VersHttp(d => Results.Created($"/api/v1/ventes/societes/{societeId}/remboursements-provision/{d.Id}", d)))
            .ExigerPermission(CodesPermission.ProvisionsDemanderRemboursement)
            .ExigerIdempotence();

        societe.MapGet("/remboursements-provision", async (Guid societeId, StatutRemboursement? statut, ServiceProvisions s, CancellationToken ct)
                => (await s.ListerDemandesAsync(societeId, statut, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.ProvisionsLire);

        societe.MapPost("/remboursements-provision/{id:guid}/decision", async (Guid societeId, Guid id, ValidationRequete r, ServiceProvisions s, CancellationToken ct)
                => (await s.DeciderRemboursementAsync(societeId, id, r.Valider, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.ProvisionsValiderRemboursement)
            .ExigerIdempotence();

        // --- Caisse (V-09, RM-301, RM-302) ---
        societe.MapGet("/ventes", async (Guid societeId, StatutVente? statut, ServiceCaisse s, CancellationToken ct)
                => (await s.ListerAsync(societeId, statut, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.VentesLire);

        societe.MapPost("/ventes/{id:guid}/annulation", async (Guid societeId, Guid id, ServiceCaisse s, CancellationToken ct)
                => (await s.AnnulerAsync(societeId, id, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.VentesCreer)
            .ExigerIdempotence();

        societe.MapGet("/ventes/{id:guid}", async (Guid societeId, Guid id, ServiceCaisse s, CancellationToken ct) => (await s.TrouverAsync(societeId, id, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.VentesLire);

        societe.MapPost("/ventes", async (Guid societeId, CreerVenteRequete r, ServiceCaisse s, CancellationToken ct)
                => (await s.CreerAsync(new CreerVenteCommande(societeId, r.SiteId, r.ClientId, r.Type, r.Lignes, r.RemisePourcent), ct))
                    .VersHttp(v => Results.Created($"/api/v1/ventes/societes/{societeId}/ventes/{v.Id}", v)))
            .ExigerPermission(CodesPermission.VentesCreer)
            .ExigerIdempotence();

        societe.MapPost("/ventes/{id:guid}/remise/validation", async (Guid societeId, Guid id, ServiceCaisse s, CancellationToken ct)
                => (await s.ValiderRemiseAsync(societeId, id, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.RemisesValider)
            .ExigerIdempotence();

        societe.MapPost("/ventes/{id:guid}/finalisation", async (Guid societeId, Guid id, FinaliserRequete r, ServiceCaisse s, CancellationToken ct)
                => (await s.FinaliserAsync(societeId, id, r.Reglements, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.VentesCreer)
            .ExigerIdempotence();

        societe.MapGet("/ventes/{id:guid}/ticket", async (Guid societeId, Guid id, ServiceCaisse s, CancellationToken ct) => (await s.TicketAsync(societeId, id, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.VentesLire);

        societe.MapGet("/provisions/verification", async (Guid societeId, ServiceProvisions s, CancellationToken ct)
                => (await s.VerifierProjectionAsync(societeId, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.ProvisionsLire);
    }
}

public sealed record CreerClientRequete(string Code, string Nom, TypeClient Type, string? Telephone, decimal PlafondCredit = 0m);

public sealed record PlafondRequete(decimal PlafondCredit);

public sealed record MontantRequete(decimal Montant);

public sealed record DecisionRequete(bool Accorder);

public sealed record ValidationRequete(bool Valider);

/// <param name="Reference">Reçu de caisse ou référence du versement (justificatif du dépôt).</param>
public sealed record DepotRequete(decimal Montant, string? Reference);

public sealed record ConsommationRequete(decimal Montant, string ReferenceVente);

public sealed record CreerVenteRequete(Guid SiteId, Guid? ClientId, TypeVente Type, IReadOnlyList<LigneSaisie> Lignes, decimal RemisePourcent = 0m);

public sealed record FinaliserRequete(IReadOnlyList<ReglementDemande> Reglements);
