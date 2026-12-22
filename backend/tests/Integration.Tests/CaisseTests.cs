using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KdBusiness.Contracts.Identity;
using KdBusiness.Infrastructure.Web;
using KdBusiness.Organization.Domain;

namespace Integration.Tests;

/// <summary>Phase 3, lot 5 : caisse POS (V-09, RM-301, RM-302, RM-106, RM-501, RM-503, RM-307) de bout en bout sur un vrai SQL Server.</summary>
[Collection(CollectionSqlServer.Nom)]
public class CaisseTests(FixtureSqlServer fixture)
{
    private static readonly Guid Kdm = IdentifiantsReference.KdMarket;
    private ApplicationTest App => fixture.Application;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly Guid _vendeur = Guid.NewGuid();
    private readonly Guid _directeur = Guid.NewGuid();
    private readonly Guid _pdg = Guid.NewGuid();

    private HttpClient Personne(Guid utilisateur, params string[] permissions) => App.ClientPour(utilisateur, [Kdm], permissions);

    private HttpClient Vendeur() => Personne(_vendeur, CodesPermission.VentesLire, CodesPermission.VentesCreer, CodesPermission.PaiementsLire,
        CodesPermission.PaiementsEncaisser, CodesPermission.PaiementsSimuler, CodesPermission.ClientsLire, CodesPermission.ClientsGerer, CodesPermission.ProvisionsLire,
        CodesPermission.ProvisionsDeposer, CodesPermission.OrganisationLire, CodesPermission.StocksLire);

    private HttpClient Caissier() => Personne(Guid.NewGuid(), CodesPermission.VentesLire, CodesPermission.VentesCreer, CodesPermission.PaiementsEncaisser, CodesPermission.PaiementsLire);

    private HttpClient Directeur() => Personne(_directeur, CodesPermission.VentesLire, CodesPermission.RemisesValider, CodesPermission.ClientsLire, CodesPermission.ClientsValiderPlafond);

    private HttpClient Pdg() => Personne(_pdg, CodesPermission.VentesLire, CodesPermission.RemisesValider, CodesPermission.RemisesValiderMajeur);

    private static async Task<HttpResponseMessage> PosterAsync(HttpClient client, string url, object corps, string motif = "Test")
    {
        using var requete = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(corps) };
        requete.Headers.Add(EntetesKd.Idempotence, Guid.NewGuid().ToString());
        requete.Headers.Add(EntetesKd.Motif, Uri.EscapeDataString(motif));
        return await client.SendAsync(requete, Ct);
    }

    private static async Task<JsonElement> LireAsync(HttpResponseMessage reponse, HttpStatusCode attendu)
    {
        var corps = await reponse.Content.ReadAsStringAsync(Ct);
        Assert.True(reponse.StatusCode == attendu, $"Attendu {attendu}, reçu {reponse.StatusCode} : {corps}");
        return JsonDocument.Parse(corps).RootElement.Clone();
    }

    private static async Task<string> RegleAsync(HttpResponseMessage reponse)
        => (await LireAsync(reponse, HttpStatusCode.UnprocessableEntity)).GetProperty("regle").GetString()!;

    private static string Ventes(string chemin) => $"/api/v1/ventes/societes/{Kdm}/{chemin}";

    private static string Paiements(string chemin) => $"/api/v1/paiements/societes/{Kdm}/{chemin}";

    private async Task<Guid> SiteAsync()
        => (await Vendeur().GetFromJsonAsync<JsonElement[]>($"/api/v1/organisation/societes/{Kdm}/sites", Ct))![0].GetProperty("id").GetGuid();

    /// <summary>Article « sac de ciment » au prix détail de 450, entré en stock à 400 l'unité.</summary>
    private async Task<(Guid Article, Guid Site)> ArticleEnStockAsync(decimal stock, decimal prixDetail = 450m, decimal prixGros = 430m)
    {
        var magasinier = Personne(Guid.NewGuid(), CodesPermission.CatalogueLire, CodesPermission.CatalogueModifier, CodesPermission.StocksLire, CodesPermission.StocksMouvementer);
        var article = (await LireAsync(await PosterAsync(magasinier, $"/api/v1/catalogue/societes/{Kdm}/articles",
            new { sku = $"CIM-{Guid.NewGuid():N}"[..16], designation = "Ciment CPJ 45", uniteBase = "SAC" }), HttpStatusCode.Created)).GetProperty("id").GetGuid();
        var direction = Personne(Guid.NewGuid(), CodesPermission.PrixModifier, CodesPermission.CatalogueLire);
        await LireAsync(await PosterAsync(direction, $"/api/v1/catalogue/societes/{Kdm}/articles/{article}/prix", new { type = "VenteDetail", valeur = prixDetail }, "Prix"), HttpStatusCode.OK);
        await LireAsync(await PosterAsync(direction, $"/api/v1/catalogue/societes/{Kdm}/articles/{article}/prix", new { type = "VenteGros", valeur = prixGros }, "Prix"), HttpStatusCode.OK);
        var site = await SiteAsync();
        await LireAsync(await PosterAsync(magasinier, $"/api/v1/stocks/societes/{Kdm}/mouvements",
            new { articleId = article, siteId = site, type = "EntreeAchat", quantite = stock, coutUnitaire = 400m, documentType = "Test", documentReference = "INIT" }), HttpStatusCode.Created);
        return (article, site);
    }

    private async Task<decimal> StockAsync(Guid article, Guid site)
    {
        var soldes = await Vendeur().GetFromJsonAsync<JsonElement[]>($"/api/v1/stocks/societes/{Kdm}/soldes?articleId={article}&siteId={site}", Ct);
        return soldes!.Length == 0 ? 0m : soldes[0].GetProperty("quantite").GetDecimal();
    }

    private async Task<JsonElement> CreerVenteAsync(HttpClient client, Guid article, Guid site, decimal quantite, decimal remise = 0m, Guid? clientId = null, string type = "Detail")
        => await LireAsync(await PosterAsync(client, Ventes("ventes"), new { siteId = site, clientId, type, remisePourcent = remise, lignes = new[] { new { articleId = article, quantite } } }),
            HttpStatusCode.Created);

    private async Task<Guid> EspecesAsync(HttpClient client, decimal montant, string numeroVente)
        => (await LireAsync(await PosterAsync(client, Paiements("encaissements"), new { moyen = "Especes", montant, documentType = "Vente", documentReference = numeroVente }),
            HttpStatusCode.Created)).GetProperty("id").GetGuid();

    private Task<HttpResponseMessage> FinaliserAsync(HttpClient client, Guid vente, params object[] reglements)
        => PosterAsync(client, Ventes($"ventes/{vente}/finalisation"), new { reglements });

    private async Task<Guid> ClientAvecProvisionEtCreditAsync(decimal provision, decimal plafond)
    {
        var client = (await LireAsync(await PosterAsync(Vendeur(), Ventes("clients"),
            new { code = $"C-{Guid.NewGuid():N}"[..12], nom = "Entreprise BTP Sahel", type = "Pro", plafondCredit = plafond }), HttpStatusCode.Created)).GetProperty("id").GetGuid();
        if (plafond > 0m)
        {
            await LireAsync(await PosterAsync(Directeur(), Ventes($"clients/{client}/plafond/validation"), new { }), HttpStatusCode.OK);
        }

        if (provision > 0m)
        {
            await LireAsync(await PosterAsync(Vendeur(), Ventes($"clients/{client}/provision/depots"), new { montant = provision, reference = "Reçu" }, "Versement"), HttpStatusCode.Created);
        }

        return client;
    }

    [Fact]
    public async Task Scenario_VenteComplete_PaiementMixte_StockProvisionCreditEtTicket_V09()
    {
        var (article, site) = await ArticleEnStockAsync(50m);
        var client = await ClientAvecProvisionEtCreditAsync(provision: 2_000m, plafond: 100_000m);
        var vendeur = Vendeur();

        var vente = await CreerVenteAsync(vendeur, article, site, 10m, clientId: client);
        var id = vente.GetProperty("id").GetGuid();
        var numero = vente.GetProperty("numero").GetString()!;
        Assert.Equal(4_500m, vente.GetProperty("totalTTC").GetDecimal()); // le prix vient du catalogue, pas de la requête
        Assert.Equal("Brouillon", vente.GetProperty("statut").GetString());

        // 1 000 en espèces, 1 000 par Bankily (confirmé par le fournisseur), 1 500 de provision, 1 000 à crédit.
        var especes = await EspecesAsync(vendeur, 1_000m, numero);
        var bankily = await LireAsync(await PosterAsync(vendeur, Paiements("encaissements"),
            new { moyen = "Bankily", montant = 1_000m, documentType = "Vente", documentReference = numero, telephonePayeur = "+222 44 00 00 00" }), HttpStatusCode.Created);
        var bankilyId = bankily.GetProperty("id").GetGuid();
        await LireAsync(await PosterAsync(vendeur, Paiements($"simulateur/encaissements/{bankilyId}/paiement"), new { }), HttpStatusCode.OK);
        await LireAsync(await PosterAsync(vendeur, Paiements($"encaissements/{bankilyId}/interrogation"), new { }), HttpStatusCode.OK);

        var validee = await LireAsync(await FinaliserAsync(Caissier(), id,
            new { moyen = "Especes", montant = 1_000m, encaissementId = especes },
            new { moyen = "Bankily", montant = 1_000m, encaissementId = bankilyId },
            new { moyen = "Provision", montant = 1_500m },
            new { moyen = "Credit", montant = 1_000m }), HttpStatusCode.OK);

        Assert.Equal("Validee", validee.GetProperty("statut").GetString());
        Assert.Equal(400m, validee.GetProperty("lignes")[0].GetProperty("coutUnitaire").GetDecimal()); // CMP figé : marge connue
        Assert.Equal(40m, await StockAsync(article, site));
        Assert.Equal(500m, (await vendeur.GetFromJsonAsync<JsonElement>(Ventes($"clients/{client}/provision"), Ct)).GetProperty("solde").GetDecimal());
        var credit = await vendeur.GetFromJsonAsync<JsonElement>(Ventes($"clients/{client}/controle-credit?montant=1"), Ct);
        Assert.Equal(1_000m, credit.GetProperty("encours").GetDecimal());

        var ticket = await vendeur.GetFromJsonAsync<JsonElement>(Ventes($"ventes/{id}/ticket"), Ct);
        Assert.Equal(numero, ticket.GetProperty("numero").GetString());
        Assert.Equal(4, ticket.GetProperty("reglements").GetArrayLength());

        // Un encaissement ne règle qu'une vente.
        var autre = await CreerVenteAsync(vendeur, article, site, 1m);
        Assert.Equal("RM-307", await RegleAsync(await FinaliserAsync(Caissier(), autre.GetProperty("id").GetGuid(), new { moyen = "Especes", montant = 450m, encaissementId = especes })));
    }

    [Fact]
    public async Task Remise_AuDelaDuPlafondVendeur_ValideeParUnAutre_PdgAuDelaDe10Pourcent_RM302()
    {
        var (article, site) = await ArticleEnStockAsync(20m);
        var vendeur = Vendeur();

        var v8 = await CreerVenteAsync(vendeur, article, site, 2m, remise: 8m);
        var id8 = v8.GetProperty("id").GetGuid();
        Assert.Equal("EnAttenteValidation", v8.GetProperty("statut").GetString());
        Assert.Equal(828m, v8.GetProperty("totalTTC").GetDecimal()); // 900 − 8 %
        var especes = await EspecesAsync(vendeur, 828m, v8.GetProperty("numero").GetString()!);
        Assert.Equal("RM-302", await RegleAsync(await FinaliserAsync(Caissier(), id8, new { moyen = "Especes", montant = 828m, encaissementId = especes })));
        Assert.Equal(20m, await StockAsync(article, site)); // rien n'est sorti

        var vendeurValideur = Personne(_vendeur, CodesPermission.RemisesValider);
        Assert.Equal("RM-007", await RegleAsync(await PosterAsync(vendeurValideur, Ventes($"ventes/{id8}/remise/validation"), new { })));
        await LireAsync(await PosterAsync(Directeur(), Ventes($"ventes/{id8}/remise/validation"), new { }, "Client fidèle"), HttpStatusCode.OK);
        await LireAsync(await FinaliserAsync(Caissier(), id8, new { moyen = "Especes", montant = 828m, encaissementId = especes }), HttpStatusCode.OK);

        var v12 = await CreerVenteAsync(vendeur, article, site, 1m, remise: 12m);
        var id12 = v12.GetProperty("id").GetGuid();
        Assert.True(v12.GetProperty("remiseExigePdg").GetBoolean());
        Assert.Equal("RM-302", await RegleAsync(await PosterAsync(Directeur(), Ventes($"ventes/{id12}/remise/validation"), new { })));
        await LireAsync(await PosterAsync(Pdg(), Ventes($"ventes/{id12}/remise/validation"), new { }, "Accord PDG"), HttpStatusCode.OK);
    }

    [Fact]
    public async Task Scenario_VenteSimultaneeDernierArticle_AuPos_UneSeuleFinalisee_RM106()
    {
        var (article, site) = await ArticleEnStockAsync(1m);
        var vendeur = Vendeur();
        var ventes = new List<(Guid Id, Guid Encaissement)>();
        for (var i = 0; i < 4; i++)
        {
            var v = await CreerVenteAsync(vendeur, article, site, 1m);
            ventes.Add((v.GetProperty("id").GetGuid(), await EspecesAsync(vendeur, 450m, v.GetProperty("numero").GetString()!)));
        }

        using var depart = new SemaphoreSlim(0);
        var finalisations = ventes.Select(async v =>
        {
            var caisse = Caissier();
            await depart.WaitAsync(Ct);
            return await FinaliserAsync(caisse, v.Id, new { moyen = "Especes", montant = 450m, encaissementId = v.Encaissement });
        }).ToList();
        depart.Release(finalisations.Count);
        var reponses = await Task.WhenAll(finalisations);

        Assert.Single(reponses, r => r.StatusCode == HttpStatusCode.OK);
        foreach (var refusee in reponses.Where(r => r.StatusCode != HttpStatusCode.OK))
        {
            Assert.Equal("RM-106", await RegleAsync(refusee));
        }

        Assert.Equal(0m, await StockAsync(article, site));
    }

    [Fact]
    public async Task Credit_HorsPlafond_RefuseAvantToutMouvement_RM501()
    {
        var (article, site) = await ArticleEnStockAsync(10m);
        var client = await ClientAvecProvisionEtCreditAsync(provision: 0m, plafond: 1_000m);
        var vente = await CreerVenteAsync(Vendeur(), article, site, 3m, clientId: client); // 1 350

        Assert.Equal("RM-501", await RegleAsync(await FinaliserAsync(Caissier(), vente.GetProperty("id").GetGuid(), new { moyen = "Credit", montant = 1_350m })));
        Assert.Equal(10m, await StockAsync(article, site));
        Assert.Equal("Brouillon", (await Vendeur().GetFromJsonAsync<JsonElement>(Ventes($"ventes/{vente.GetProperty("id").GetGuid()}"), Ct)).GetProperty("statut").GetString());
    }

    [Fact]
    public async Task Encaissement_NonConfirmeOuPourUnAutreDocument_Refuse_RM307()
    {
        var (article, site) = await ArticleEnStockAsync(10m);
        var vendeur = Vendeur();
        var vente = await CreerVenteAsync(vendeur, article, site, 1m);
        var id = vente.GetProperty("id").GetGuid();

        var enAttente = await LireAsync(await PosterAsync(vendeur, Paiements("encaissements"),
            new { moyen = "Masrvi", montant = 450m, documentType = "Vente", documentReference = vente.GetProperty("numero").GetString(), telephonePayeur = "+222 33 00 00 00" }), HttpStatusCode.Created);
        Assert.Equal("RM-307", await RegleAsync(await FinaliserAsync(Caissier(), id, new { moyen = "Masrvi", montant = 450m, encaissementId = enAttente.GetProperty("id").GetGuid() })));

        var ailleurs = await EspecesAsync(vendeur, 450m, "KDM-VTE-AUTRE");
        Assert.Equal("RM-307", await RegleAsync(await FinaliserAsync(Caissier(), id, new { moyen = "Especes", montant = 450m, encaissementId = ailleurs })));
        Assert.Equal(10m, await StockAsync(article, site));
    }

    [Fact]
    public async Task Scenario_DeuxVentesSurLaMemeProvision_JamaisNegative_EtStockCompense_RM503()
    {
        var (article, site) = await ArticleEnStockAsync(10m);
        var client = await ClientAvecProvisionEtCreditAsync(provision: 1_000m, plafond: 0m);
        var a = (await CreerVenteAsync(Vendeur(), article, site, 2m, clientId: client)).GetProperty("id").GetGuid(); // 900
        var b = (await CreerVenteAsync(Vendeur(), article, site, 2m, clientId: client)).GetProperty("id").GetGuid(); // 900

        using var depart = new SemaphoreSlim(0);
        var finalisations = new[] { a, b }.Select(async id =>
        {
            var caisse = Caissier();
            await depart.WaitAsync(Ct);
            return await FinaliserAsync(caisse, id, new { moyen = "Provision", montant = 900m });
        }).ToList();
        depart.Release(2);
        var reponses = await Task.WhenAll(finalisations);

        Assert.Single(reponses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Equal("RM-503", await RegleAsync(reponses.Single(r => r.StatusCode != HttpStatusCode.OK)));
        Assert.Equal(100m, (await Vendeur().GetFromJsonAsync<JsonElement>(Ventes($"clients/{client}/provision"), Ct)).GetProperty("solde").GetDecimal());

        // La perdante n'a pas emporté de marchandise : soit refusée avant la sortie, soit sortie puis contrepassée.
        Assert.Equal(8m, await StockAsync(article, site));
        var verification = await Vendeur().GetFromJsonAsync<JsonElement>($"/api/v1/stocks/societes/{Kdm}/verification", Ct);
        Assert.True(verification.GetProperty("coherent").GetBoolean(), verification.ToString());
    }

    [Fact]
    public async Task StockInsuffisant_RefuseDesLaCreation_AvantToutEncaissement_RM106()
    {
        var (article, site) = await ArticleEnStockAsync(2m);
        Assert.Equal("RM-106", await RegleAsync(await PosterAsync(Vendeur(), Ventes("ventes"),
            new { siteId = site, type = "Detail", remisePourcent = 0m, lignes = new[] { new { articleId = article, quantite = 3m } } })));
        await CreerVenteAsync(Vendeur(), article, site, 2m);
    }

    [Fact]
    public async Task FileDesRemisesEnAttente_SansLimiteDeDate_EtAnnulationDUnBrouillonMotivee()
    {
        var (article, site) = await ArticleEnStockAsync(10m);
        var enAttente = (await CreerVenteAsync(Vendeur(), article, site, 1m, remise: 7m)).GetProperty("id").GetGuid();
        var file = await Directeur().GetFromJsonAsync<JsonElement[]>(Ventes("ventes?statut=EnAttenteValidation"), Ct);
        Assert.Contains(file!, v => v.GetProperty("id").GetGuid() == enAttente);
        Assert.All(file!, v => Assert.Equal("EnAttenteValidation", v.GetProperty("statut").GetString()));

        Assert.Equal("RM-302", await RegleAsync(await PosterAsync(Vendeur(), Ventes($"ventes/{enAttente}/annulation"), new { }, " ")));
        var annulee = await LireAsync(await PosterAsync(Vendeur(), Ventes($"ventes/{enAttente}/annulation"), new { }, "Client parti"), HttpStatusCode.OK);
        Assert.Equal("Annulee", annulee.GetProperty("statut").GetString());
        Assert.Equal("Client parti", annulee.GetProperty("motifAnnulation").GetString());

        var validee = (await CreerVenteAsync(Vendeur(), article, site, 1m)).GetProperty("id").GetGuid();
        var especes = await EspecesAsync(Vendeur(), 450m, (await Vendeur().GetFromJsonAsync<JsonElement>(Ventes($"ventes/{validee}"), Ct)).GetProperty("numero").GetString()!);
        await LireAsync(await FinaliserAsync(Caissier(), validee, new { moyen = "Especes", montant = 450m, encaissementId = especes }), HttpStatusCode.OK);
        Assert.Equal("RM-302", await RegleAsync(await PosterAsync(Vendeur(), Ventes($"ventes/{validee}/annulation"), new { }, "Erreur")));

        // Une vente pour laquelle l'argent est déjà reçu ne s'annule pas : l'encaissement resterait orphelin.
        var payee = await CreerVenteAsync(Vendeur(), article, site, 1m);
        await EspecesAsync(Vendeur(), 450m, payee.GetProperty("numero").GetString()!);
        Assert.Equal("RM-307", await RegleAsync(await PosterAsync(Vendeur(), Ventes($"ventes/{payee.GetProperty("id").GetGuid()}/annulation"), new { }, "Client parti")));
    }

    [Fact]
    public async Task VenteEnGros_PrixGrosDuCatalogue()
    {
        var (article, site) = await ArticleEnStockAsync(100m);
        var vente = await CreerVenteAsync(Vendeur(), article, site, 50m, type: "Gros");

        Assert.Equal(21_500m, vente.GetProperty("totalTTC").GetDecimal()); // 50 × 430
    }
}
