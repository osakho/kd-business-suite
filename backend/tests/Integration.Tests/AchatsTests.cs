using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KdBusiness.Contracts;
using KdBusiness.Contracts.Identity;
using KdBusiness.Contracts.Procurement;
using KdBusiness.Infrastructure.Outbox;
using KdBusiness.Infrastructure.Web;
using KdBusiness.Organization.Domain;
using KdBusiness.Procurement.Persistence;
using KdBusiness.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Integration.Tests;

/// <summary>Phase 3, lot 2 : achats (V-06, RM-201..204) de bout en bout, jusqu'à l'entrée en stock, sur un vrai SQL Server.</summary>
[Collection(CollectionSqlServer.Nom)]
public class AchatsTests(FixtureSqlServer fixture)
{
    private static readonly Guid Kdm = IdentifiantsReference.KdMarket;
    private static readonly Guid Kdb = IdentifiantsReference.KdBriqueterie;
    private ApplicationTest App => fixture.Application;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // Cinq personnes, comme dans un vrai magasin : la séparation des tâches se teste avec des identités distinctes.
    private readonly Guid _acheteur = Guid.NewGuid();
    private readonly Guid _directeur = Guid.NewGuid();
    private readonly Guid _magasinier = Guid.NewGuid();
    private readonly Guid _comptable = Guid.NewGuid();
    private readonly Guid _financier = Guid.NewGuid();

    private HttpClient Client(Guid utilisateur, Guid? societe = null) => App.ClientPour(utilisateur, [societe ?? Kdm],
        CodesPermission.AchatsLire, CodesPermission.FournisseursGerer, CodesPermission.FournisseursValider, CodesPermission.CommandesCreer,
        CodesPermission.CommandesValider, CodesPermission.ReceptionsEnregistrer, CodesPermission.FacturesFournisseursSaisir,
        CodesPermission.PaiementsFournisseursValider, CodesPermission.CatalogueLire, CodesPermission.CatalogueModifier, CodesPermission.StocksLire,
        CodesPermission.OrganisationLire);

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

    private string Url(string chemin, Guid? societe = null) => $"/api/v1/achats/societes/{societe ?? Kdm}/{chemin}";

    private async Task<Guid> SiteAsync(Guid societe)
    {
        var sites = await Client(_acheteur, societe).GetFromJsonAsync<JsonElement[]>($"/api/v1/organisation/societes/{societe}/sites", Ct);
        return sites![0].GetProperty("id").GetGuid();
    }

    private async Task<Guid> ArticleAsync()
    {
        var reponse = await PosterAsync(Client(_magasinier), $"/api/v1/catalogue/societes/{Kdm}/articles",
            new { sku = $"CIM-{Guid.NewGuid():N}"[..16], designation = "Ciment CPJ 45", uniteBase = "SAC" });
        return (await LireAsync(reponse, HttpStatusCode.Created)).GetProperty("id").GetGuid();
    }

    private async Task<Guid> FournisseurValideAsync(Guid? societe = null)
    {
        var f = await LireAsync(await PosterAsync(Client(_acheteur, societe), Url("fournisseurs", societe),
            new { code = $"F-{Guid.NewGuid():N}"[..12], raisonSociale = "SOCOCIM", coordonneesBancaires = "MR13 0001 0002 0003 4567" }), HttpStatusCode.Created);
        var id = f.GetProperty("id").GetGuid();
        await LireAsync(await PosterAsync(Client(_financier, societe), Url($"fournisseurs/{id}/validation", societe), new { }), HttpStatusCode.OK);
        return id;
    }

    /// <summary>Bon de commande validé de 100 sacs à 450 MRU.</summary>
    private async Task<(Guid Bc, Guid Ligne, Guid Article, Guid Site)> BonCommandeValideAsync(decimal quantite = 100m)
    {
        var fournisseur = await FournisseurValideAsync();
        var article = await ArticleAsync();
        var site = await SiteAsync(Kdm);
        var bc = await LireAsync(await PosterAsync(Client(_acheteur), Url("bons-commande"),
            new { fournisseurId = fournisseur, siteLivraisonId = site, lignes = new[] { new { articleId = article, quantite, prixUnitaire = 450m } } }), HttpStatusCode.Created);
        var id = bc.GetProperty("id").GetGuid();
        await LireAsync(await PosterAsync(Client(_directeur), Url($"bons-commande/{id}/validation"), new { }), HttpStatusCode.OK);
        return (id, bc.GetProperty("lignes")[0].GetProperty("id").GetGuid(), article, site);
    }

    private async Task TraiterOutboxAchatsAsync()
    {
        await using var scope = App.Services.CreerPorteeAvecContexte(new ContexteSysteme([], "outbox"));
        await scope.ServiceProvider.GetRequiredService<ProcesseurOutbox<ProcurementDbContext>>().TraiterLotAsync(100, Ct);
    }

    private async Task<JsonElement?> SoldeAsync(Guid article, Guid site)
    {
        var soldes = await Client(_magasinier).GetFromJsonAsync<JsonElement[]>($"/api/v1/stocks/societes/{Kdm}/soldes?articleId={article}&siteId={site}", Ct);
        return soldes!.Length == 0 ? null : soldes[0];
    }

    [Fact]
    public async Task Fournisseur_ValideParUnAutre_RibMasque_EtPasDeCommandeAvant_RM204()
    {
        var f = await LireAsync(await PosterAsync(Client(_acheteur), Url("fournisseurs"),
            new { code = $"F-{Guid.NewGuid():N}"[..12], raisonSociale = "Quincaillerie du Port", coordonneesBancaires = "MR13 0001 0002 0003 9876" }), HttpStatusCode.Created);
        var id = f.GetProperty("id").GetGuid();
        Assert.Equal("EnAttenteValidation", f.GetProperty("statut").GetString());
        Assert.EndsWith("9876", f.GetProperty("coordonneesBancaires").GetString(), StringComparison.Ordinal);
        Assert.DoesNotContain("0001", f.GetProperty("coordonneesBancaires").GetString(), StringComparison.Ordinal);

        var commande = new { fournisseurId = id, siteLivraisonId = await SiteAsync(Kdm), lignes = new[] { new { articleId = await ArticleAsync(), quantite = 1m, prixUnitaire = 1m } } };
        Assert.Equal("RM-204", await RegleAsync(await PosterAsync(Client(_acheteur), Url("bons-commande"), commande)));
        Assert.Equal("RM-007", await RegleAsync(await PosterAsync(Client(_acheteur), Url($"fournisseurs/{id}/validation"), new { })));
        await LireAsync(await PosterAsync(Client(_financier), Url($"fournisseurs/{id}/validation"), new { }), HttpStatusCode.OK);
        await LireAsync(await PosterAsync(Client(_acheteur), Url("bons-commande"), commande), HttpStatusCode.Created);
    }

    [Fact]
    public async Task Scenario_AchatComplet_CommandeReceptionFactureEtStock_RM201_RM202_RM203()
    {
        var (bc, ligne, article, site) = await BonCommandeValideAsync();
        var detail = await Client(_acheteur).GetFromJsonAsync<JsonElement>(Url($"bons-commande/{bc}"), Ct);
        Assert.Matches(@"^KDM-BC-\d{4}-\d{6}$", detail.GetProperty("numero").GetString()!);
        Assert.Equal(45_000m, detail.GetProperty("total").GetDecimal());

        // Réception : jamais par l'acheteur (RM-203) ; partielle par le magasinier.
        Assert.Equal("RM-203", await RegleAsync(await PosterAsync(Client(_acheteur), Url($"bons-commande/{bc}/receptions"), new { lignes = new[] { new { ligneId = ligne, quantite = 60m } } })));
        var reception = await LireAsync(await PosterAsync(Client(_magasinier), Url($"bons-commande/{bc}/receptions"),
            new { lignes = new[] { new { ligneId = ligne, quantite = 60m } } }, "Camion du 12/01"), HttpStatusCode.Created);
        Assert.Matches(@"^KDM-REC-\d{4}-\d{6}$", reception.GetProperty("numero").GetString()!);

        // Le stock bouge via l'outbox (même transaction que la réception), avec le magasinier comme acteur.
        await TraiterOutboxAchatsAsync();
        var solde = await SoldeAsync(article, site);
        Assert.Equal(60m, solde!.Value.GetProperty("quantite").GetDecimal());
        Assert.Equal(450m, solde.Value.GetProperty("coutMoyenPondere").GetDecimal());
        var mouvement = Assert.Single(await Client(_magasinier).GetFromJsonAsync<JsonElement[]>($"/api/v1/stocks/societes/{Kdm}/articles/{article}/mouvements", Ct) ?? []);
        Assert.Equal(_magasinier, mouvement.GetProperty("acteurId").GetGuid());
        Assert.Equal("Reception", mouvement.GetProperty("documentType").GetString());

        // Facture conforme (60 reçus, 60 facturés) puis facture en écart (on facture ce qui n'est pas reçu).
        var conforme = await LireAsync(await PosterAsync(Client(_comptable), Url("factures"),
            new { bonCommandeId = bc, numeroFournisseur = $"FA-{Guid.NewGuid():N}"[..10], dateFacture = "2027-01-12", lignes = new[] { new { ligneBonCommandeId = ligne, quantite = 60m, prixUnitaire = 450m } } }), HttpStatusCode.Created);
        Assert.Equal("Rapprochee", conforme.GetProperty("statut").GetString());
        var numeroDouble = new { bonCommandeId = bc, numeroFournisseur = conforme.GetProperty("numeroFournisseur").GetString(), dateFacture = "2027-01-12", lignes = new[] { new { ligneBonCommandeId = ligne, quantite = 1m, prixUnitaire = 450m } } };
        Assert.Equal(HttpStatusCode.Conflict, (await PosterAsync(Client(_comptable), Url("factures"), numeroDouble)).StatusCode);
        var enEcart = await LireAsync(await PosterAsync(Client(_comptable), Url("factures"),
            new { bonCommandeId = bc, numeroFournisseur = $"FB-{Guid.NewGuid():N}"[..10], dateFacture = "2027-01-13", lignes = new[] { new { ligneBonCommandeId = ligne, quantite = 40m, prixUnitaire = 450m } } }), HttpStatusCode.Created);
        Assert.Equal("EnEcart", enEcart.GetProperty("statut").GetString());

        // Autorisation de paiement : facture en écart refusée, réceptionnaire refusé, saisisseur refusé, financier accepté.
        Assert.Equal("RM-202", await RegleAsync(await PosterAsync(Client(_financier), Url($"factures/{enEcart.GetProperty("id").GetGuid()}/autorisation-paiement"), new { })));
        var urlConforme = Url($"factures/{conforme.GetProperty("id").GetGuid()}/autorisation-paiement");
        Assert.Equal("RM-203", await RegleAsync(await PosterAsync(Client(_magasinier), urlConforme, new { })));
        Assert.Equal("RM-203", await RegleAsync(await PosterAsync(Client(_acheteur), urlConforme, new { })));
        Assert.Equal("RM-007", await RegleAsync(await PosterAsync(Client(_comptable), urlConforme, new { })));
        var autorisee = await LireAsync(await PosterAsync(Client(_financier), urlConforme, new { }), HttpStatusCode.OK);
        Assert.Equal("PaiementAutorise", autorisee.GetProperty("statut").GetString());
        Assert.Equal(_financier, autorisee.GetProperty("autoriseParId").GetGuid());
    }

    [Fact]
    public async Task Reception_EvenementRejoue_UneSeuleEntreeEnStock()
    {
        var (bc, ligne, article, site) = await BonCommandeValideAsync();
        var reception = await LireAsync(await PosterAsync(Client(_magasinier), Url($"bons-commande/{bc}/receptions"),
            new { lignes = new[] { new { ligneId = ligne, quantite = 100m } } }), HttpStatusCode.Created);

        // L'outbox garantit « au moins une fois » : le gestionnaire doit supporter le même événement deux fois.
        var evenement = new ReceptionEnregistreeIntegration(reception.GetProperty("id").GetGuid(), Kdm, site, reception.GetProperty("numero").GetString()!, _magasinier, "test",
            [new LigneReceptionIntegration(article, 100m, 450m)]);
        for (var i = 0; i < 2; i++)
        {
            await using var scope = App.Services.CreateAsyncScope();
            foreach (var g in scope.ServiceProvider.GetServices<IGestionnaireEvenement<ReceptionEnregistreeIntegration>>())
            {
                await g.TraiterAsync(evenement, Ct);
            }
        }

        await TraiterOutboxAchatsAsync();
        Assert.Equal(100m, (await SoldeAsync(article, site))!.Value.GetProperty("quantite").GetDecimal());
        var bonCommande = await Client(_acheteur).GetFromJsonAsync<JsonElement>(Url($"bons-commande/{bc}"), Ct);
        Assert.Equal("Recu", bonCommande.GetProperty("statut").GetString());
    }

    [Fact]
    public async Task Scenario_ReceptionsSimultanees_JamaisPlusQueCommande_RM202()
    {
        var (bc, ligne, _, _) = await BonCommandeValideAsync(quantite: 10m);
        using var depart = new SemaphoreSlim(0);
        var receptions = Enumerable.Range(0, 4).Select(async _ =>
        {
            var client = Client(Guid.NewGuid());
            await depart.WaitAsync(Ct);
            return await PosterAsync(client, Url($"bons-commande/{bc}/receptions"), new { lignes = new[] { new { ligneId = ligne, quantite = 10m } } });
        }).ToList();
        depart.Release(receptions.Count);
        var reponses = await Task.WhenAll(receptions);

        Assert.Single(reponses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.All(reponses.Where(r => r.StatusCode != HttpStatusCode.Created), r => Assert.Contains(r.StatusCode, new[] { HttpStatusCode.Conflict, HttpStatusCode.UnprocessableEntity }));
        var detail = await Client(_acheteur).GetFromJsonAsync<JsonElement>(Url($"bons-commande/{bc}"), Ct);
        Assert.Equal(10m, detail.GetProperty("lignes")[0].GetProperty("quantiteRecue").GetDecimal());
    }

    [Fact]
    public async Task Scenario_AccesInterSocietes_AchatsKdmInvisiblesPourKdb_RM003()
    {
        var fournisseur = await FournisseurValideAsync();
        var kdb = Client(_acheteur, Kdb);
        Assert.Equal(HttpStatusCode.NotFound, (await kdb.GetAsync(new Uri(Url("fournisseurs"), UriKind.Relative), Ct)).StatusCode);
        Assert.DoesNotContain((await kdb.GetFromJsonAsync<JsonElement[]>(Url("fournisseurs", Kdb), Ct))!, f => f.GetProperty("id").GetGuid() == fournisseur);

        await using var scope = App.Services.CreerPorteeAvecContexte(new ContexteSysteme([Kdb], "test"));
        var db = scope.ServiceProvider.GetRequiredService<ProcurementDbContext>();
        Assert.Empty(await db.Fournisseurs.IgnoreQueryFilters().Where(f => f.SocieteId == Kdm).ToListAsync(Ct));
    }

    [Fact]
    public async Task ChangementDeRib_BloqueLePaiementJusquaNouvelleValidation_RM204()
    {
        var (bc, ligne, _, _) = await BonCommandeValideAsync();
        await LireAsync(await PosterAsync(Client(_magasinier), Url($"bons-commande/{bc}/receptions"), new { lignes = new[] { new { ligneId = ligne, quantite = 10m } } }), HttpStatusCode.Created);
        var facture = await LireAsync(await PosterAsync(Client(_comptable), Url("factures"),
            new { bonCommandeId = bc, numeroFournisseur = $"FR-{Guid.NewGuid():N}"[..10], dateFacture = "2027-01-12", lignes = new[] { new { ligneBonCommandeId = ligne, quantite = 10m, prixUnitaire = 450m } } }), HttpStatusCode.Created);
        var fournisseur = facture.GetProperty("fournisseurId").GetGuid();

        using var maj = new HttpRequestMessage(HttpMethod.Put, Url($"fournisseurs/{fournisseur}/coordonnees-bancaires"))
        {
            Content = JsonContent.Create(new { coordonneesBancaires = "MR13 6666 6666 6666 6666" }),
        };
        maj.Headers.Add(EntetesKd.Idempotence, Guid.NewGuid().ToString());
        maj.Headers.Add(EntetesKd.Motif, "Nouveau compte");
        Assert.Equal("EnAttenteValidation", (await LireAsync(await Client(_comptable).SendAsync(maj, Ct), HttpStatusCode.OK)).GetProperty("statut").GetString());

        var url = Url($"factures/{facture.GetProperty("id").GetGuid()}/autorisation-paiement");
        Assert.Equal("RM-204", await RegleAsync(await PosterAsync(Client(_financier), url, new { })));
        await LireAsync(await PosterAsync(Client(_directeur), Url($"fournisseurs/{fournisseur}/validation"), new { }), HttpStatusCode.OK);
        await LireAsync(await PosterAsync(Client(_financier), url, new { }), HttpStatusCode.OK);
    }
}
