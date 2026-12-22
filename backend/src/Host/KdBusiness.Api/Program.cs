using System.Text.Json.Serialization;
using KdBusiness.Api;
using KdBusiness.Api.Demo;
using KdBusiness.Infrastructure.Persistence;
using KdBusiness.Infrastructure.Web;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((ctx, cfg) => cfg.ReadFrom.Configuration(ctx.Configuration).Enrich.FromLogContext().WriteTo.Console(formatProvider: System.Globalization.CultureInfo.InvariantCulture));

builder.Services.AjouterSocleApi(builder.Configuration, Composition.Modules);
var modeDemo = builder.AjouterModeDemo();

var app = builder.Build();

// « --migrer » : tâche unique de déploiement (migrer, amorcer, quitter), lancée avant de démarrer la nouvelle version.
var migrerPuisQuitter = args.Contains("--migrer");
if (migrerPuisQuitter || app.Configuration.GetValue<bool>("Base:MigrerAuDemarrage"))
{
    await EnregistrementPersistence.AppliquerMigrationsAsync(app.Services);
    await Composition.AmorcerAsync(app.Services);
    if (modeDemo)
    {
        await AmorceurDemo.AmorcerAsync(app.Services);
    }
}

if (migrerPuisQuitter)
{
    return;
}

app.UtiliserSocleApi(Composition.Modules);
await app.RunAsync();

/// <summary>Exposé pour les tests d'intégration (WebApplicationFactory).</summary>
public partial class Program;

namespace KdBusiness.Api
{
    using KdBusiness.Catalog.Api;
    using KdBusiness.Catalog.Persistence;
    using KdBusiness.Configuration.Api;
    using KdBusiness.Contracts.Identity;
    using KdBusiness.Infrastructure.Audit;
    using KdBusiness.Inventory.Api;
    using KdBusiness.Procurement.Api;
    using KdBusiness.Sales.Api;
    using KdBusiness.Payments.Api;
    using KdBusiness.Organization.Api;
    using KdBusiness.Organization.Domain;
    using KdBusiness.Organization.Persistence;
    using Microsoft.AspNetCore.Authentication.JwtBearer;
    using Microsoft.AspNetCore.Authorization;
    using Microsoft.AspNetCore.Http.Json;
    using OpenTelemetry.Trace;

    /// <summary>Composition de l'application : la liste des modules est le seul endroit à modifier pour en ajouter un.</summary>
    public static class Composition
    {
        public static IReadOnlyList<IModule> Modules { get; } = [new ModuleConfiguration(), new ModuleOrganisation(), new ModuleCatalogue(), new ModuleStock(), new ModuleAchats(), new ModuleVentes(), new ModulePaiements()];

        public static async Task AmorcerAsync(IServiceProvider services)
        {
            await AmorceurOrganisation.AmorcerAsync(services);
            await AmorceurCatalogue.AmorcerAsync(services, IdentifiantsReference.KdMarket);
        }

        public static IServiceCollection AjouterSocleApi(this IServiceCollection services, IConfiguration configuration, IReadOnlyList<IModule> modules)
        {
            services.AjouterContexteExecution();
            services.AjouterSocleTransverse(configuration);
            foreach (var module in modules)
            {
                module.AjouterServices(services, configuration);
            }

            // Authentification OIDC (Keycloak par défaut, D10) : l'API ne gère aucun mot de passe.
            services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
            {
                o.Authority = configuration["Authentification:Autorite"];
                o.Audience = configuration["Authentification:Audience"];
                o.RequireHttpsMetadata = configuration.GetValue("Authentification:ExigerHttps", true);
                o.MapInboundClaims = false;
            });

            // Refus par défaut : un endpoint sans exigence explicite exige au moins un utilisateur authentifié.
            services.AddSingleton<IAuthorizationPolicyProvider, FournisseurPoliciesPermission>();
            services.AddAuthorizationBuilder().SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

            services.Configure<JsonOptions>(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
            services.AddProblemDetails();
            services.AddExceptionHandler<GestionnaireErreursKd>();
            services.AddOpenApi();
            services.AddHealthChecks().AddDbContextCheck<AuditDbContext>("sqlserver");
            services.AddOpenTelemetry().WithTracing(t => t.AddAspNetCoreInstrumentation());
            return services;
        }

        public static WebApplication UtiliserSocleApi(this WebApplication app, IReadOnlyList<IModule> modules)
        {
            app.UseExceptionHandler();
            app.UseMiddleware<MiddlewareCorrelation>();
            app.UseSerilogRequestLogging();
            app.UseAuthentication();
            app.UseAuthorization();

            app.MapHealthChecks("/health").AllowAnonymous();
            if (app.Environment.IsDevelopment())
            {
                app.MapOpenApi().AllowAnonymous();
            }

            app.MapGet("/api/v1/audit/verification", async (VerificateurChaineAudit verificateur, CancellationToken ct) => Results.Ok(await verificateur.VerifierAsync(ct)))
                .WithTags("Audit")
                .ExigerPermission(CodesPermission.AuditVerifier);

            app.MapGet("/api/v1/audit/societes/{societeId:guid}/journal", async (Guid societeId, string? domaine, string? action, Guid? utilisateurId, long? avant, LecteurJournalAudit lecteur, CancellationToken ct)
                    => (await lecteur.LireAsync(societeId, new FiltreJournal(domaine, action, utilisateurId, avant), ct)).VersHttp(Results.Ok))
                .WithTags("Audit")
                .ExigerPermission(CodesPermission.AuditLire);

            foreach (var module in modules)
            {
                module.MapperEndpoints(app);
            }

            return app;
        }
    }
}
