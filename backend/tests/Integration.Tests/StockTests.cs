using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KdBusiness.Configuration.Domain;
using KdBusiness.Configuration.Persistence;
using KdBusiness.Contracts.Configuration;
using KdBusiness.Contracts.Identity;
using KdBusiness.Infrastructure.Audit;
using KdBusiness.Infrastructure.Web;
using KdBusiness.Inventory.Persistence;
using KdBusiness.Organization.Domain;
using KdBusiness.SharedKernel;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Integration.Tests;

/// <summary>Phase 3, lot 1 : catalogue (V-01), registre de stock (V-02) et vente simultanée du dernier article (V-03), sur un vrai SQL Server.</summary>
[Collection(CollectionSqlServer.Nom)]
public class StockTests(FixtureSqlServer fixture)
{
    private static readonly Guid Kdm = IdentifiantsReference.KdMarket;
    private static readonly Guid Kdb = IdentifiantsReference.KdBriqueterie;
    private ApplicationTest App => fixture.Application;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly string[] DroitsMagasinier =
        [CodesPermission.OrganisationLire, CodesPermission.CatalogueLire, CodesPermission.CatalogueModifier, CodesPermission.StocksLire, CodesPermission.StocksMouvementer];

    private HttpClient Magasinier(Guid? utilisateur = null, Guid? societe = null)
        => App.ClientPour(utilisateur ?? Guid.NewGuid(), [societe ?? Kdm], DroitsMagasinier);

    private static async Task<HttpResponseMessage> PosterAsync(HttpClient client, string url, object corps, string motif = "Test", string? cle = null)
    {
        using var requete = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(corps) };
        requete.Headers.Add(EntetesKd.Idempotence, cle ?? Guid.NewGuid().ToString());
        requete.Headers.Add(EntetesKd.Motif, Uri.EscapeDataString(motif));
        return await client.SendAsync(requete, Ct);
    }

    private static async Task<JsonElement> LireAsync(HttpResponseMessage reponse, HttpStatusCode attendu)
    {
        var corps = await reponse.Content.ReadAsStringAsync(Ct);
        Assert.True(reponse.StatusCode == attendu, $"Attendu {attendu}, reçu {reponse.StatusCode} : {corps}");
        return JsonDocument.Parse(corps).RootElement.Clone();
    }

    private async Task<Guid[]> SitesAsync(Guid societe)
    {
        var sites = await App.ClientPour(Guid.NewGuid(), [societe], CodesPermission.OrganisationLire)
            .GetFromJsonAsync<JsonElement[]>($"/api/v1/organisation/societes/{societe}/sites", Ct);
        return sites!.Select(s => s.GetProperty("id").GetGuid()).ToArray();
    }

    private async Task<Guid> CreerArticleAsync(Guid societe, string uniteBase = "KG", object[]? conversions = null)
    {
        var reponse = await PosterAsync(Magasinier(societe: societe), $"/api/v1/catalogue/societes/{societe}/articles", new
        {
            sku = $"ART-{Guid.NewGuid():N}"[..20],
            designation = "Fer à béton Ø12",
            uniteBase,
            conversions = conversions ?? [new { unite = "BAR", facteurVersBase = 10.66m }],
        });
        return (await LireAsync(reponse, HttpStatusCode.Created)).GetProperty("id").GetGuid();
    }

    private static Task<HttpResponseMessage> MouvementerAsync(HttpClient client, Guid societe, Guid article, Guid site, string type, decimal quantite,
        string? unite = null, decimal? cout = null, string motif = "Test", string? cle = null)
        => PosterAsync(client, $"/api/v1/stocks/societes/{societe}/mouvements",
            new { articleId = article, siteId = site, type, quantite, unite, coutUnitaire = cout, documentType = "Test", documentReference = "T-1" }, motif, cle);

    private async Task<decimal> SoldeAsync(Guid societe, Guid article, Guid site)
    {
        var soldes = await Magasinier(societe: societe).GetFromJsonAsync<JsonElement[]>($"/api/v1/stocks/societes/{societe}/soldes?articleId={article}&siteId={site}", Ct);
        return soldes!.Length == 0 ? 0m : Assert.Single(soldes).GetProperty("quantite").GetDecimal();
    }

    private async Task VerifierProjectionCoherenteAsync(Guid societe)
    {
        var verification = await Magasinier(societe: societe).GetFromJsonAsync<JsonElement>($"/api/v1/stocks/societes/{societe}/verification", Ct);
        Assert.True(verification.GetProperty("coherent").GetBoolean(), verification.ToString());
    }

    [Fact]
    public async Task Scenario_VenteSimultaneeDernierArticle_UneSeuleReussit_RM106()
    {
        var article = await CreerArticleAsync(Kdm);
        var magasin = (await SitesAsync(Kdm))[0];
        await LireAsync(await MouvementerAsync(Magasinier(), Kdm, article, magasin, "EntreeAchat", 1m, cout: 450m, motif: "Réception du dernier sac"), HttpStatusCode.Created);

        // 6 caisses vendent le même dernier article au même instant.
        using var depart = new SemaphoreSlim(0);
        var ventes = Enumerable.Range(0, 6).Select(async i =>
        {
            var client = Magasinier();
            await depart.WaitAsync(Ct);
            return await MouvementerAsync(client, Kdm, article, magasin, "SortieVente", 1m, motif: $"Vente caisse {i}");
        }).ToList();
        depart.Release(ventes.Count);
        var reponses = await Task.WhenAll(ventes);

        Assert.Single(reponses, r => r.StatusCode == HttpStatusCode.Created);
        foreach (var refusee in reponses.Where(r => r.StatusCode != HttpStatusCode.Created))
        {
            var probleme = await LireAsync(refusee, HttpStatusCode.UnprocessableEntity);
            Assert.Equal("RM-106", probleme.GetProperty("regle").GetString());
        }

        Assert.Equal(0m, await SoldeAsync(Kdm, article, magasin));
        var mouvements = await Magasinier().GetFromJsonAsync<JsonElement[]>($"/api/v1/stocks/societes/{Kdm}/articles/{article}/mouvements", Ct);
        Assert.Equal(2, mouvements!.Length); // l'entrée et UNE seule sortie
        await VerifierProjectionCoherenteAsync(Kdm);
    }

    [Fact]
    public async Task Mouvement_ConvertiEnUniteDeBase_AvecAuditEtEvenement_RM101_RM103_RM105()
    {
        var article = await CreerArticleAsync(Kdm);
        var magasin = (await SitesAsync(Kdm))[0];
        var utilisateur = Guid.NewGuid();
        var reponse = await MouvementerAsync(Magasinier(utilisateur), Kdm, article, magasin, "EntreeAchat", 3m, unite: "BAR", cout: 40m, motif: "Réception BC-0042");
        var mouvement = await LireAsync(reponse, HttpStatusCode.Created);

        Assert.Equal(31.98m, mouvement.GetProperty("quantite").GetDecimal()); // 3 barres × 10,66 kg
        Assert.Equal(utilisateur, mouvement.GetProperty("acteurId").GetGuid());
        Assert.Equal("Réception BC-0042", mouvement.GetProperty("motif").GetString());
        Assert.Equal(31.98m, await SoldeAsync(Kdm, article, magasin));

        await using var scope = App.Services.CreateAsyncScope();
        var audit = scope.ServiceProvider.GetRequiredService<AuditDbContext>();
        var ligne = await audit.Journal.SingleAsync(j => j.Entite == "inventory.MouvementStock" && j.EntiteId == mouvement.GetProperty("id").GetString(), Ct);
        Assert.Equal(utilisateur, ligne.UtilisateurId);
        Assert.Equal("Réception BC-0042", ligne.Motif);

        await using var scopeStock = App.Services.CreerPorteeAvecContexte(new ContexteSysteme([Kdm], "test"));
        var db = scopeStock.ServiceProvider.GetRequiredService<InventoryDbContext>();
        var outbox = await db.Set<KdBusiness.Infrastructure.Outbox.OutboxMessage>().AsNoTracking().ToListAsync(Ct);
        Assert.Contains(outbox, o => o.Type.Contains("MouvementStockEnregistreIntegration", StringComparison.Ordinal) && o.Contenu.Contains(mouvement.GetProperty("id").GetString()!, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Mouvement_SansMotif_OuUniteInconnue_EstRefuse()
    {
        var article = await CreerArticleAsync(Kdm);
        var magasin = (await SitesAsync(Kdm))[0];
        using var requete = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/stocks/societes/{Kdm}/mouvements")
        {
            Content = JsonContent.Create(new { articleId = article, siteId = magasin, type = "EntreeAchat", quantite = 1m, coutUnitaire = 1m }),
        };
        requete.Headers.Add(EntetesKd.Idempotence, Guid.NewGuid().ToString());
        Assert.Equal("RM-103", (await LireAsync(await Magasinier().SendAsync(requete, Ct), HttpStatusCode.UnprocessableEntity)).GetProperty("regle").GetString());

        var inconnue = await MouvementerAsync(Magasinier(), Kdm, article, magasin, "EntreeAchat", 1m, unite: "PAL", cout: 1m);
        Assert.Equal("RM-105", (await LireAsync(inconnue, HttpStatusCode.UnprocessableEntity)).GetProperty("regle").GetString());
    }

    [Fact]
    public async Task Mouvement_MemeCleIdempotence_UneSeuleEcriture_RM307()
    {
        var article = await CreerArticleAsync(Kdm);
        var magasin = (await SitesAsync(Kdm))[0];
        var client = Magasinier();
        var cle = Guid.NewGuid().ToString();
        var premiere = await MouvementerAsync(client, Kdm, article, magasin, "EntreeAchat", 5m, cout: 10m, cle: cle);
        var rejouee = await MouvementerAsync(client, Kdm, article, magasin, "EntreeAchat", 5m, cout: 10m, cle: cle);
        Assert.Equal(HttpStatusCode.Created, premiere.StatusCode);
        Assert.Equal(HttpStatusCode.Created, rejouee.StatusCode);
        Assert.True(rejouee.Headers.Contains(EntetesKd.Rejoue));
        Assert.Equal(5m, await SoldeAsync(Kdm, article, magasin));
    }

    [Fact]
    public async Task Transfert_SortieEtEntreeLiees_AuMemeCout()
    {
        var article = await CreerArticleAsync(Kdm);
        var sites = await SitesAsync(Kdm);
        await LireAsync(await MouvementerAsync(Magasinier(), Kdm, article, sites[0], "EntreeAchat", 100m, cout: 52.5m), HttpStatusCode.Created);

        var transfert = await LireAsync(await PosterAsync(Magasinier(), $"/api/v1/stocks/societes/{Kdm}/transferts",
            new { articleId = article, siteOrigineId = sites[0], siteDestinationId = sites[1], quantite = 40m, documentReference = "TR-1" }, "Réassort dépôt"), HttpStatusCode.Created);

        var (sortie, entree) = (transfert[0], transfert[1]);
        Assert.Equal(-40m, sortie.GetProperty("quantite").GetDecimal());
        Assert.Equal(40m, entree.GetProperty("quantite").GetDecimal());
        Assert.Equal(sortie.GetProperty("id").GetGuid(), entree.GetProperty("mouvementLieId").GetGuid());
        Assert.Equal(52.5m, entree.GetProperty("coutUnitaire").GetDecimal());
        Assert.Equal(60m, await SoldeAsync(Kdm, article, sites[0]));
        Assert.Equal(40m, await SoldeAsync(Kdm, article, sites[1]));
    }

    [Fact]
    public async Task Contrepassation_ParUnAutre_UneSeuleFois_RM002_RM007()
    {
        var article = await CreerArticleAsync(Kdm);
        var magasin = (await SitesAsync(Kdm))[0];
        var auteur = Guid.NewGuid();
        var erreur = await LireAsync(await MouvementerAsync(Magasinier(auteur), Kdm, article, magasin, "EntreeAchat", 50m, cout: 10m, motif: "Saisie en double"), HttpStatusCode.Created);
        var url = $"/api/v1/stocks/societes/{Kdm}/mouvements/{erreur.GetProperty("id").GetGuid()}/contrepassation";

        // L'auteur ne peut pas annuler son propre mouvement (RM-007).
        var parAuteur = App.ClientPour(auteur, [Kdm], [.. DroitsMagasinier, CodesPermission.StocksContrepasser]);
        Assert.Equal("RM-007", (await LireAsync(await PosterAsync(parAuteur, url, new { }), HttpStatusCode.UnprocessableEntity)).GetProperty("regle").GetString());

        // Sans la permission dédiée : 403.
        Assert.Equal(HttpStatusCode.Forbidden, (await PosterAsync(Magasinier(), url, new { })).StatusCode);

        var responsable = App.ClientPour(Guid.NewGuid(), [Kdm], CodesPermission.StocksContrepasser);
        var inverse = await LireAsync(await PosterAsync(responsable, url, new { }, "Doublon de saisie"), HttpStatusCode.Created);
        Assert.Equal(-50m, inverse.GetProperty("quantite").GetDecimal());
        Assert.Equal("Contrepassation", inverse.GetProperty("type").GetString());
        Assert.Equal(0m, await SoldeAsync(Kdm, article, magasin));

        Assert.Equal(HttpStatusCode.Conflict, (await PosterAsync(responsable, url, new { }, "Encore")).StatusCode);
        var mouvements = await Magasinier().GetFromJsonAsync<JsonElement[]>($"/api/v1/stocks/societes/{Kdm}/articles/{article}/mouvements", Ct);
        Assert.Equal(2, mouvements!.Length); // l'original n'a pas été modifié ni supprimé
        await VerifierProjectionCoherenteAsync(Kdm);
    }

    [Fact]
    public async Task Registre_UpdateOuDeleteSql_EstBloqueParLaBase_RM002()
    {
        var article = await CreerArticleAsync(Kdm);
        var magasin = (await SitesAsync(Kdm))[0];
        var mouvement = await LireAsync(await MouvementerAsync(Magasinier(), Kdm, article, magasin, "EntreeAchat", 5m, cout: 1m), HttpStatusCode.Created);
        var id = mouvement.GetProperty("id").GetGuid();

        await using var scope = App.Services.CreerPorteeAvecContexte(new ContexteSysteme([Kdm], "test"));
        var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
        var maj = await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync($"UPDATE inventory.MouvementStock SET Quantite = 500 WHERE Id = {id}", Ct));
        Assert.Contains("RM-002", maj.Message, StringComparison.Ordinal);
        var sup = await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM inventory.MouvementStock WHERE Id = {id}", Ct));
        Assert.Contains("RM-002", sup.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Scenario_AccesInterSocietes_StockEtCatalogueKdmInvisiblesPourKdb_RM003()
    {
        var article = await CreerArticleAsync(Kdm);
        var magasin = (await SitesAsync(Kdm))[0];
        await LireAsync(await MouvementerAsync(Magasinier(), Kdm, article, magasin, "EntreeAchat", 5m, cout: 1m), HttpStatusCode.Created);

        var kdb = Magasinier(societe: Kdb);
        Assert.Equal(HttpStatusCode.NotFound, (await kdb.GetAsync(new Uri($"/api/v1/catalogue/societes/{Kdm}/articles/{article}", UriKind.Relative), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await kdb.GetAsync(new Uri($"/api/v1/stocks/societes/{Kdm}/soldes", UriKind.Relative), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await MouvementerAsync(kdb, Kdm, article, magasin, "SortieVente", 1m)).StatusCode);

        // Même en désactivant le filtre EF, la Row-Level Security ne renvoie rien de KDM à un contexte KDB.
        await using var scope = App.Services.CreerPorteeAvecContexte(new ContexteSysteme([Kdb], "test"));
        var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
        Assert.Empty(await db.Mouvements.IgnoreQueryFilters().Where(m => m.SocieteId == Kdm).ToListAsync(Ct));
        Assert.Empty(await db.Soldes.IgnoreQueryFilters().Where(s => s.SocieteId == Kdm).ToListAsync(Ct));
    }

    [Fact]
    public async Task StockNegatif_AutoriseSeulementParParametreSociete_RM106()
    {
        var article = await CreerArticleAsync(Kdb);
        var usine = (await SitesAsync(Kdb))[0];
        var refus = await MouvementerAsync(Magasinier(societe: Kdb), Kdb, article, usine, "ConsommationInterne", 2m);
        Assert.Equal("RM-106", (await LireAsync(refus, HttpStatusCode.UnprocessableEntity)).GetProperty("regle").GetString());

        Assert.Equal(ClesParametres.StockNegatifAutorise, ParametresParDefaut.CleStockNegatifAutorise);
        await using (var scope = App.Services.CreerPorteeAvecContexte(new ContexteSysteme([Kdb], "test") { Motif = "Test RM-106" }))
        {
            var config = scope.ServiceProvider.GetRequiredService<ConfigurationDbContext>();
            config.Parametres.Add(new Parametre(Kdb, ParametresParDefaut.CleStockNegatifAutorise, "true", "Test"));
            await config.SaveChangesAsync(Ct);
        }

        try
        {
            await LireAsync(await MouvementerAsync(Magasinier(societe: Kdb), Kdb, article, usine, "ConsommationInterne", 2m), HttpStatusCode.Created);
            Assert.Equal(-2m, await SoldeAsync(Kdb, article, usine));
        }
        finally
        {
            await using var scope = App.Services.CreerPorteeAvecContexte(new ContexteSysteme([Kdb], "test") { Motif = "Fin du test RM-106" });
            var config = scope.ServiceProvider.GetRequiredService<ConfigurationDbContext>();
            var parametre = await config.Parametres.SingleAsync(p => p.SocieteId == Kdb && p.Cle == ParametresParDefaut.CleStockNegatifAutorise, Ct);
            parametre.Modifier("false", "Fin du test RM-106");
            await config.SaveChangesAsync(Ct);
        }
    }

    [Fact]
    public async Task Catalogue_PrixHistorises_EtPermissionFinanciereDistincte_V01()
    {
        var article = await CreerArticleAsync(Kdm);
        var url = $"/api/v1/catalogue/societes/{Kdm}/articles/{article}/prix";

        // Le magasinier gère la fiche article mais ne fixe pas les prix.
        Assert.Equal(HttpStatusCode.Forbidden, (await PosterAsync(Magasinier(), url, new { type = "VenteDetail", valeur = 45m })).StatusCode);

        var direction = App.ClientPour(Guid.NewGuid(), [Kdm], CodesPermission.PrixModifier, CodesPermission.CatalogueLire);
        await LireAsync(await PosterAsync(direction, url, new { type = "VenteDetail", valeur = 45m }, "Prix de lancement"), HttpStatusCode.OK);
        var apres = await LireAsync(await PosterAsync(direction, url, new { type = "VenteDetail", valeur = 48.5m }, "Hausse fournisseur"), HttpStatusCode.OK);

        var enVigueur = Assert.Single(apres.GetProperty("prixEnVigueur").EnumerateArray());
        Assert.Equal(48.5m, enVigueur.GetProperty("valeur").GetDecimal());
        var historique = await direction.GetFromJsonAsync<JsonElement[]>(url, Ct);
        Assert.Equal(2, historique!.Length);
        Assert.Single(historique, p => p.GetProperty("finUtc").ValueKind == JsonValueKind.Null);
        Assert.Contains(historique, p => p.GetProperty("valeur").GetDecimal() == 45m && p.GetProperty("finUtc").ValueKind != JsonValueKind.Null);

        var sansMotif = await direction.SendAsync(new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(new { type = "VenteGros", valeur = 40m }),
            Headers = { { EntetesKd.Idempotence, Guid.NewGuid().ToString() } },
        }, Ct);
        Assert.Equal("RM-001", (await LireAsync(sansMotif, HttpStatusCode.UnprocessableEntity)).GetProperty("regle").GetString());
    }

    [Fact]
    public async Task Catalogue_SkuUniqueParSociete_EtUnitesAmorcees()
    {
        var unites = await Magasinier().GetFromJsonAsync<JsonElement[]>("/api/v1/catalogue/unites", Ct);
        Assert.Contains(unites!, u => u.GetProperty("code").GetString() == "SAC");
        var categories = await Magasinier().GetFromJsonAsync<JsonElement[]>($"/api/v1/catalogue/societes/{Kdm}/categories", Ct);
        Assert.Contains(categories!, c => c.GetProperty("libelle").GetString() == "Ciment");

        var corps = new { sku = $"CIM-{Guid.NewGuid():N}"[..12], designation = "Ciment CPJ 45", uniteBase = "SAC" };
        await LireAsync(await PosterAsync(Magasinier(), $"/api/v1/catalogue/societes/{Kdm}/articles", corps), HttpStatusCode.Created);
        Assert.Equal(HttpStatusCode.Conflict, (await PosterAsync(Magasinier(), $"/api/v1/catalogue/societes/{Kdm}/articles", corps)).StatusCode);
        // Le même SKU est libre dans une autre société.
        await LireAsync(await PosterAsync(Magasinier(societe: Kdb), $"/api/v1/catalogue/societes/{Kdb}/articles", corps), HttpStatusCode.Created);
    }
}
