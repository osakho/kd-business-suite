using System.Collections.Concurrent;
using System.Security.Claims;
using System.Text.Encodings.Web;
using KdBusiness.Contracts;
using KdBusiness.Contracts.Organization;
using KdBusiness.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Testcontainers.MsSql;

namespace Integration.Tests;

/// <summary>
/// Un vrai SQL Server (Testcontainers) : la concurrence, la RLS, les verrous et les triggers ne se testent pas en mémoire.
/// Une base pour toute la collection ; tests exécutés séquentiellement.
/// </summary>
public sealed class FixtureSqlServer : IAsyncLifetime
{
    private readonly MsSqlContainer _conteneur = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    public ApplicationTest Application { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        await _conteneur.StartAsync();
        var builder = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(_conteneur.GetConnectionString()) { InitialCatalog = "KdBusiness_Tests" };
        Application = new ApplicationTest(builder.ConnectionString);
        await EnregistrementPersistence.AppliquerMigrationsAsync(Application.Services);
        await KdBusiness.Api.Composition.AmorcerAsync(Application.Services);
    }

    public async ValueTask DisposeAsync()
    {
        await Application.DisposeAsync();
        await _conteneur.DisposeAsync();
    }
}

[CollectionDefinition(Nom)]
public sealed class CollectionSqlServer : ICollectionFixture<FixtureSqlServer>
{
    public const string Nom = "SQL Server";
}

public sealed class ApplicationTest(string chaineConnexion) : WebApplicationFactory<Program>
{
    public const string SecretWebhookTest = "secret-webhook-tests-uniquement";

    public string ChaineConnexion { get; } = chaineConnexion;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:KdBusiness", ChaineConnexion);
        builder.UseSetting("Base:MigrerAuDemarrage", "false");
        // Simulateur de paiement mobile (RM-010) et secret de signature des webhooks propres aux tests (pas un vrai secret).
        builder.UseSetting("Paiements:Simulation:Actif", "true");
        builder.UseSetting("Paiements:Simulation:SecretWebhook", SecretWebhookTest);
        builder.ConfigureLogging(l => l.SetMinimumLevel(LogLevel.Warning));
        builder.ConfigureTestServices(services =>
        {
            services.AddAuthentication(AuthentificationTest.Schema)
                .AddScheme<AuthenticationSchemeOptions, AuthentificationTest>(AuthentificationTest.Schema, _ => { });
            services.PostConfigure<AuthenticationOptions>(o =>
            {
                o.DefaultAuthenticateScheme = AuthentificationTest.Schema;
                o.DefaultChallengeScheme = AuthentificationTest.Schema;
                o.DefaultScheme = AuthentificationTest.Schema;
            });
            services.AddSingleton<CompteurEvenements>();
            services.AddScoped<IGestionnaireEvenement<SocieteCreeeIntegration>, GestionnaireTest>();
        });
    }

    public HttpClient ClientPour(Guid utilisateur, IEnumerable<Guid> societes, params string[] permissions)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add(AuthentificationTest.EnteteUtilisateur, utilisateur.ToString());
        client.DefaultRequestHeaders.Add(AuthentificationTest.EnteteSocietes, string.Join(',', societes));
        client.DefaultRequestHeaders.Add(AuthentificationTest.EntetePermissions, string.Join(',', permissions));
        return client;
    }
}

/// <summary>Remplace le jeton OIDC par des en-têtes de test : les claims produits sont les mêmes que ceux du vrai jeton.</summary>
public sealed class AuthentificationTest(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string Schema = "Test";
    public const string EnteteUtilisateur = "X-Test-Utilisateur";
    public const string EnteteSocietes = "X-Test-Societes";
    public const string EntetePermissions = "X-Test-Permissions";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(EnteteUtilisateur, out var utilisateur))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var claims = new List<Claim> { new("sub", utilisateur.ToString()), new("sid", "session-test") };
        claims.AddRange(Request.Headers[EnteteSocietes].ToString().Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => new Claim("societe", s)));
        claims.AddRange(Request.Headers[EntetePermissions].ToString().Split(',', StringSplitOptions.RemoveEmptyEntries).Select(p => new Claim("permission", p)));
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Schema));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Schema)));
    }
}

public sealed class CompteurEvenements
{
    public ConcurrentDictionary<Guid, int> Traitements { get; } = new();
}

public sealed class GestionnaireTest(CompteurEvenements compteur) : IGestionnaireEvenement<SocieteCreeeIntegration>
{
    public async Task TraiterAsync(SocieteCreeeIntegration evenement, CancellationToken ct)
    {
        await Task.Delay(50, ct); // élargit la fenêtre de concurrence
        compteur.Traitements.AddOrUpdate(evenement.Id, 1, (_, n) => n + 1);
    }
}
