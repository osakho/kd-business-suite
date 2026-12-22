using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KdBusiness.Configuration.Persistence;
using KdBusiness.Contracts.Configuration;
using KdBusiness.Contracts.Identity;
using KdBusiness.Infrastructure.Audit;
using KdBusiness.Infrastructure.Outbox;
using KdBusiness.Infrastructure.Web;
using KdBusiness.Organization.Domain;
using KdBusiness.Organization.Persistence;
using KdBusiness.SharedKernel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Integration.Tests;

[Collection(CollectionSqlServer.Nom)]
public class ScenariosTests(FixtureSqlServer fixture)
{
    private static readonly Guid Kdm = IdentifiantsReference.KdMarket;
    private static readonly Guid Kdb = IdentifiantsReference.KdBriqueterie;
    private ApplicationTest App => fixture.Application;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient UtilisateurKdm(params string[] permissions) => App.ClientPour(Guid.NewGuid(), [Kdm], permissions);

    [Fact]
    public async Task Health_RepondOk_SansAuthentification()
    {
        var reponse = await App.CreateClient().GetAsync(new Uri("/health", UriKind.Relative), Ct);
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
    }

    [Fact]
    public void ToutEndpoint_ExigeUnePermission_SaufSante_F05()
    {
        var endpoints = App.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().ToList();
        Assert.NotEmpty(endpoints);
        var sansPermission = endpoints
            .Where(e => e.RoutePattern.RawText != "/health")
            // Webhooks de paiement : authentifiés par signature, pas par jeton (voir VentesPaiementsTests).
            .Where(e => e.Metadata.GetMetadata<WebhookSigneMetadata>() is null)
            .Where(e => !e.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(a => a.Policy?.StartsWith("perm:", StringComparison.Ordinal) == true))
            .Select(e => e.RoutePattern.RawText)
            .ToList();
        Assert.True(sansPermission.Count == 0, "Endpoints sans permission : " + string.Join(", ", sansPermission));
    }

    [Fact]
    public async Task SansAuthentification_401_SansPermission_403()
    {
        var anonyme = await App.CreateClient().GetAsync(new Uri("/api/v1/organisation/societes", UriKind.Relative), Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, anonyme.StatusCode);
        var sansDroit = await UtilisateurKdm().GetAsync(new Uri("/api/v1/organisation/societes", UriKind.Relative), Ct);
        Assert.Equal(HttpStatusCode.Forbidden, sansDroit.StatusCode);
    }

    [Fact]
    public async Task Amorcage_F04_DeuxSocietesSeedees()
    {
        var client = App.ClientPour(Guid.NewGuid(), [Kdm, Kdb], CodesPermission.OrganisationLire);
        var societes = await client.GetFromJsonAsync<JsonElement[]>("/api/v1/organisation/societes", Ct);
        Assert.Equal(["KDB", "KDM"], societes!.Select(s => s.GetProperty("code").GetString()!).Order().ToList());
    }

    [Fact]
    public async Task Scenario_AccesInterSocietes_UtilisateurKdmNeVoitRienDeKdb_RM003()
    {
        var client = UtilisateurKdm(CodesPermission.OrganisationLire, CodesPermission.OrganisationModifier);

        // 1. API : liste filtrée, société de l'autre groupe « introuvable », écriture impossible.
        var societes = await client.GetFromJsonAsync<JsonElement[]>("/api/v1/organisation/societes", Ct);
        Assert.Equal("KDM", Assert.Single(societes!).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(new Uri($"/api/v1/organisation/societes/{Kdb}/sites", UriKind.Relative), Ct)).StatusCode);
        using var requete = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/organisation/societes/{Kdb}/sites")
        {
            Content = JsonContent.Create(new { type = "Depot", nom = "Intrus" }),
        };
        requete.Headers.Add(EntetesKd.Idempotence, Guid.NewGuid().ToString());
        Assert.Equal(HttpStatusCode.NotFound, (await client.SendAsync(requete, Ct)).StatusCode);

        // 2. Base : même en désactivant le filtre EF (erreur de développeur), la Row-Level Security SQL ne renvoie rien de KDB.
        await using var scope = App.Services.CreerPorteeAvecContexte(new ContexteSysteme([Kdm], "test"));
        var db = scope.ServiceProvider.GetRequiredService<OrganizationDbContext>();
        var sites = await db.Sites.IgnoreQueryFilters().ToListAsync(Ct);
        Assert.NotEmpty(sites);
        Assert.All(sites, s => Assert.Equal(Kdm, s.SocieteId));

        // 3. Base : une insertion SQL directe pour KDB est bloquée par le prédicat BLOCK.
        var ex = await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO org.Site (Id, SocieteId, Type, Nom, Actif) VALUES ({Guid.NewGuid()}, {Kdb}, 'Depot', 'Intrus SQL', 1)", Ct));
        Assert.Contains("block predicate", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task EcritureAuditee_AvecAuteurCorrelationEtMotif_ChaineIntegre_RM001()
    {
        var utilisateur = Guid.NewGuid();
        var client = App.ClientPour(utilisateur, [Kdm], CodesPermission.OrganisationModifier);
        using var requete = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/organisation/societes/{Kdm}/sites")
        {
            Content = JsonContent.Create(new { type = "PointVente", nom = $"Point de vente {Guid.NewGuid():N}" }),
        };
        requete.Headers.Add(EntetesKd.Idempotence, Guid.NewGuid().ToString());
        requete.Headers.Add(EntetesKd.Motif, Uri.EscapeDataString("Ouverture du point de vente de Tevragh Zeina"));
        var reponse = await client.SendAsync(requete, Ct);
        Assert.Equal(HttpStatusCode.Created, reponse.StatusCode);
        var site = await reponse.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var correlation = Assert.Single(reponse.Headers.GetValues(EntetesKd.Correlation));

        await using var scope = App.Services.CreateAsyncScope();
        var audit = scope.ServiceProvider.GetRequiredService<AuditDbContext>();
        var ligne = await audit.Journal.SingleAsync(j => j.Entite == "org.Site" && j.EntiteId == site.GetProperty("id").GetString(), Ct);
        Assert.Equal(utilisateur, ligne.UtilisateurId);
        Assert.Equal(Kdm, ligne.SocieteId);
        Assert.Equal("Creation", ligne.Action);
        Assert.Equal("Ouverture du point de vente de Tevragh Zeina", ligne.Motif);
        Assert.Equal(correlation, ligne.CorrelationId); // F-13 : même identifiant du client à l'audit
        Assert.Equal("session-test", ligne.SessionId);

        var verification = await scope.ServiceProvider.GetRequiredService<VerificateurChaineAudit>().VerifierAsync(Ct);
        Assert.True(verification.EstIntegre, verification.Detail);
    }

    [Fact]
    public async Task JournalAudit_AjoutSeul_EtAlterationDetectee_RM704()
    {
        await using var scope = App.Services.CreateAsyncScope();
        var audit = scope.ServiceProvider.GetRequiredService<AuditDbContext>();
        var verificateur = scope.ServiceProvider.GetRequiredService<VerificateurChaineAudit>();
        var cible = await audit.Journal.AsNoTracking().OrderBy(j => j.Id).FirstAsync(Ct);

        // 1. UPDATE et DELETE refusés par le trigger.
        await Assert.ThrowsAsync<SqlException>(() => audit.Database.ExecuteSqlInterpolatedAsync($"UPDATE audit.JournalAudit SET Motif = N'falsifié' WHERE Id = {cible.Id}", Ct));
        await Assert.ThrowsAsync<SqlException>(() => audit.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM audit.JournalAudit WHERE Id = {cible.Id}", Ct));

        // 2. Un DBA malveillant désactive le trigger et falsifie : le chaînage le détecte.
        await audit.Database.ExecuteSqlRawAsync("DISABLE TRIGGER audit.TR_JournalAudit_AjoutSeul ON audit.JournalAudit", Ct);
        try
        {
            await audit.Database.ExecuteSqlInterpolatedAsync($"UPDATE audit.JournalAudit SET Motif = N'falsifié' WHERE Id = {cible.Id}", Ct);
            var resultat = await verificateur.VerifierAsync(Ct);
            Assert.False(resultat.EstIntegre);
            Assert.Equal(cible.Id, resultat.PremiereLigneAlteree);
        }
        finally
        {
            await audit.Database.ExecuteSqlInterpolatedAsync($"UPDATE audit.JournalAudit SET Motif = {cible.Motif} WHERE Id = {cible.Id}", Ct);
            await audit.Database.ExecuteSqlRawAsync("ENABLE TRIGGER audit.TR_JournalAudit_AjoutSeul ON audit.JournalAudit", Ct);
        }

        Assert.True((await verificateur.VerifierAsync(Ct)).EstIntegre);
    }

    [Fact]
    public async Task Idempotence_MemeCle_MemeReponse_UneSeuleEcriture_F08()
    {
        var client = UtilisateurKdm(CodesPermission.OrganisationModifier, CodesPermission.OrganisationLire);
        var cle = Guid.NewGuid().ToString();
        var nom = $"Dépôt idempotent {Guid.NewGuid():N}";

        async Task<HttpResponseMessage> Envoyer(string nomSite, string? cleIdem)
        {
            using var requete = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/organisation/societes/{Kdm}/sites")
            {
                Content = JsonContent.Create(new { type = "Depot", nom = nomSite }),
            };
            if (cleIdem is not null)
            {
                requete.Headers.Add(EntetesKd.Idempotence, cleIdem);
            }

            return await client.SendAsync(requete, Ct);
        }

        var premiere = await Envoyer(nom, cle);
        var seconde = await Envoyer(nom, cle);
        Assert.Equal(HttpStatusCode.Created, premiere.StatusCode);
        Assert.Equal(HttpStatusCode.Created, seconde.StatusCode);
        Assert.True(seconde.Headers.Contains(EntetesKd.Rejoue));
        Assert.Equal(await premiere.Content.ReadAsStringAsync(Ct), await seconde.Content.ReadAsStringAsync(Ct));

        var sites = await client.GetFromJsonAsync<JsonElement[]>($"/api/v1/organisation/societes/{Kdm}/sites", Ct);
        Assert.Single(sites!, s => s.GetProperty("nom").GetString() == nom);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Envoyer("Autre nom", cle)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Envoyer("Sans clé", null)).StatusCode);
    }

    [Fact]
    public async Task Numerotation_UniqueEtContinueSousConcurrence_F10()
    {
        var exercice = 2000 + Random.Shared.Next(100, 900);
        var taches = Enumerable.Range(0, 40).Select(async _ =>
        {
            await using var scope = App.Services.CreerPorteeAvecContexte(new ContexteSysteme([Kdm], "test"));
            return await scope.ServiceProvider.GetRequiredService<INumeroteurDocuments>().ProchainNumeroAsync(Kdm, "KDM", "FAC", exercice, Ct);
        });
        var numeros = await Task.WhenAll(taches);

        Assert.Equal(40, numeros.Distinct().Count());
        var attendus = Enumerable.Range(1, 40).Select(n => $"KDM-FAC-{exercice}-{n:000000}");
        Assert.Equal(attendus.Order(), numeros.Order());
    }

    [Fact]
    public async Task Numerotation_SocieteNonAutorisee_Refusee()
    {
        await using var scope = App.Services.CreerPorteeAvecContexte(new ContexteSysteme([Kdm], "test"));
        await Assert.ThrowsAsync<RegleMetierException>(() =>
            scope.ServiceProvider.GetRequiredService<INumeroteurDocuments>().ProchainNumeroAsync(Kdb, "KDB", "FAC", 2027, Ct));
    }

    [Fact]
    public async Task Outbox_ChaqueEvenementPublieUneSeuleFois_MemeAvecDeuxWorkers_F09()
    {
        async Task<int> Worker()
        {
            await using var scope = App.Services.CreerPorteeAvecContexte(new ContexteSysteme([], "outbox"));
            return await scope.ServiceProvider.GetRequiredService<ProcesseurOutbox<OrganizationDbContext>>().TraiterLotAsync(50, Ct);
        }

        var traites = await Task.WhenAll(Worker(), Worker());
        await Worker();
        var compteur = App.Services.GetRequiredService<CompteurEvenements>();
        Assert.Equal(2, compteur.Traitements.Count); // SocieteCreeeIntegration KDM + KDB (amorçage)
        Assert.All(compteur.Traitements.Values, n => Assert.Equal(1, n));
        Assert.True(traites.Sum() >= 2);

        await using var verif = App.Services.CreerPorteeAvecContexte(new ContexteSysteme([], "test"));
        var db = verif.ServiceProvider.GetRequiredService<OrganizationDbContext>();
        Assert.False(await db.Set<OutboxMessage>().AnyAsync(m => m.TraiteLeUtc == null, Ct));
    }

    [Fact]
    public async Task Parametres_ValeursProposeesD1aD12_ParDefaut()
    {
        var client = UtilisateurKdm(CodesPermission.ParametresLire);
        var parametres = await client.GetFromJsonAsync<JsonElement[]>($"/api/v1/configuration/societes/{Kdm}/parametres", Ct);
        var format = parametres!.Single(p => p.GetProperty("cle").GetString() == "numerotation.format");
        Assert.Equal("{SOCIETE}-{TYPE}-{ANNEE}-{NUMERO:6}", format.GetProperty("valeur").GetString());
        Assert.True(format.GetProperty("parDefaut").GetBoolean());
    }

    [Fact]
    public async Task RegleMetierViolee_Renvoie422AvecLaRegle()
    {
        var client = UtilisateurKdm(CodesPermission.OrganisationModifier);
        using var requete = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/organisation/societes/{Kdm}/sites")
        {
            Content = JsonContent.Create(new { type = "Depot", nom = "   " }),
        };
        requete.Headers.Add(EntetesKd.Idempotence, Guid.NewGuid().ToString());
        var reponse = await client.SendAsync(requete, Ct);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, reponse.StatusCode);
        var probleme = await reponse.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal("RM-000", probleme.GetProperty("regle").GetString());
    }
}
