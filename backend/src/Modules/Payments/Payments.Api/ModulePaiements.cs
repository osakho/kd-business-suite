using KdBusiness.Contracts.Identity;
using KdBusiness.Infrastructure.Web;
using KdBusiness.Payments.Application;
using KdBusiness.Payments.Domain;
using KdBusiness.Payments.Persistence;
using KdBusiness.SharedKernel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace KdBusiness.Payments.Api;

/// <summary>V-11 : encaissements, passerelles mobiles simulées, webhooks signés, idempotence (RM-301, RM-307, RM-010).</summary>
public sealed class ModulePaiements : IModule
{
    public const string EnteteSignature = "X-Signature";

    public string Nom => "Paiements";

    public void AjouterServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AjouterPersistencePaiements(configuration);
        services.AddScoped<ServicePaiements>();
    }

    public void MapperEndpoints(IEndpointRouteBuilder endpoints)
    {
        var societe = endpoints.MapGroup("/api/v1/paiements/societes/{societeId:guid}").WithTags(Nom);

        societe.MapGet("/encaissements", async (Guid societeId, string? document, ServicePaiements s, CancellationToken ct) => (await s.ListerAsync(societeId, document, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.PaiementsLire);

        societe.MapGet("/encaissements/{id:guid}", async (Guid societeId, Guid id, ServicePaiements s, CancellationToken ct) => (await s.TrouverAsync(societeId, id, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.PaiementsLire);

        // RM-307 : la clé d'idempotence empêche qu'un double clic ou une reprise réseau crée deux encaissements.
        societe.MapPost("/encaissements", async (Guid societeId, EncaisserRequete r, ServicePaiements s, CancellationToken ct)
                => (await s.EncaisserAsync(new EncaisserCommande(societeId, r.Moyen, r.Montant, r.DocumentType, r.DocumentReference, r.TelephonePayeur), ct))
                    .VersHttp(e => Results.Created($"/api/v1/paiements/societes/{societeId}/encaissements/{e.Id}", e)))
            .ExigerPermission(CodesPermission.PaiementsEncaisser)
            .ExigerIdempotence();

        societe.MapPost("/encaissements/{id:guid}/interrogation", async (Guid societeId, Guid id, ServicePaiements s, CancellationToken ct)
                => (await s.InterrogerAsync(societeId, id, ct)).VersHttp(Results.Ok))
            .ExigerPermission(CodesPermission.PaiementsEncaisser)
            .ExigerIdempotence();

        // Webhook : appelé par le fournisseur, sans utilisateur. Authentifié par la signature du corps, exécuté sous un
        // contexte système limité à la société de l'URL (filtre société et RLS restent actifs).
        endpoints.MapPost("/api/v1/paiements/webhooks/{fournisseur}/{societeId:guid}", async (string fournisseur, Guid societeId, HttpRequest requete, IServiceProvider services, CancellationToken ct) =>
            {
                if (!Enum.TryParse<MoyenPaiement>(fournisseur, ignoreCase: true, out var moyen))
                {
                    return Results.NotFound();
                }

                using var lecteur = new StreamReader(requete.Body);
                var corps = await lecteur.ReadToEndAsync(ct);
                var contexte = new ContexteSysteme([societeId], $"webhook-{moyen}") { Motif = $"Notification {moyen}" };
                await using var scope = services.CreerPorteeAvecContexte(contexte);
                var service = scope.ServiceProvider.GetRequiredService<ServicePaiements>();
                return (await service.TraiterWebhookAsync(societeId, moyen, corps, requete.Headers[EnteteSignature].ToString(), ct)).VersHttp(Results.Ok);
            })
            .WithTags(Nom)
            .AutoriserWebhookSigne();

        // Simulateur (RM-010) : « le client valide sur son téléphone ». N'existe que si la configuration l'active
        // (développement, tests) : jamais en production.
        var configuration = endpoints.ServiceProvider.GetRequiredService<IConfiguration>();
        if (configuration.GetValue<bool>("Paiements:Simulation:Actif"))
        {
            societe.MapPost("/simulateur/encaissements/{id:guid}/paiement", async (Guid societeId, Guid id, SimulationRequete r, ServicePaiements s, EtatSimulateur etat, CancellationToken ct) =>
                {
                    var encaissement = await s.TrouverAsync(societeId, id, ct);
                    if (!encaissement.EstSucces || encaissement.Valeur!.ReferenceExterne is not { } reference)
                    {
                        return Results.NotFound();
                    }

                    var ok = r.Refuser ? etat.Refuser(reference) : etat.Payer(reference, r.MontantPaye);
                    return ok ? Results.Ok(new { reference, etat = etat.Etat(reference).Etat.ToString() }) : Results.NotFound();
                })
                .ExigerPermission(CodesPermission.PaiementsSimuler);
        }
    }
}

/// <param name="TelephonePayeur">Obligatoire pour un paiement mobile.</param>
public sealed record EncaisserRequete(MoyenPaiement Moyen, decimal Montant, string? DocumentType, string? DocumentReference, string? TelephonePayeur);

public sealed record SimulationRequete(decimal? MontantPaye = null, bool Refuser = false);
