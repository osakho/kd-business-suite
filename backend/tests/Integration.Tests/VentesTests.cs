using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KdBusiness.Contracts.Identity;
using KdBusiness.Infrastructure.Web;
using KdBusiness.Organization.Domain;
using KdBusiness.Sales.Persistence;
using KdBusiness.SharedKernel;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Integration.Tests;

/// <summary>Phase 3, lot 3 : clients, crédit (V-07, RM-501) et provisions (V-08, RM-502..504) sur un vrai SQL Server.</summary>
[Collection(CollectionSqlServer.Nom)]
public class VentesTests(FixtureSqlServer fixture)
{
    private static readonly Guid Kdm = IdentifiantsReference.KdMarket;
    private static readonly Guid Kdb = IdentifiantsReference.KdBriqueterie;
    private ApplicationTest App => fixture.Application;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // Les rôles de la matrice : chacun n'a que ses permissions, et ce sont des personnes distinctes.
    private readonly Guid _vendeur = Guid.NewGuid();
    private readonly Guid _financier = Guid.NewGuid();
    private readonly Guid _pdg = Guid.NewGuid();

    private HttpClient Vendeur(Guid? societe = null) => App.ClientPour(_vendeur, [societe ?? Kdm], CodesPermission.ClientsLire, CodesPermission.ClientsGerer,
        CodesPermission.ProvisionsLire, CodesPermission.ProvisionsDeposer, CodesPermission.ProvisionsConsommer, CodesPermission.ProvisionsDemanderRemboursement);

    private HttpClient Caissier(Guid? utilisateur = null) => App.ClientPour(utilisateur ?? Guid.NewGuid(), [Kdm], CodesPermission.ClientsLire,
        CodesPermission.ProvisionsLire, CodesPermission.ProvisionsDeposer, CodesPermission.ProvisionsConsommer);

    private HttpClient Financier() => App.ClientPour(_financier, [Kdm], CodesPermission.ClientsLire, CodesPermission.ClientsGerer, CodesPermission.ClientsValiderPlafond,
        CodesPermission.ProvisionsLire, CodesPermission.ProvisionsValiderRemboursement);

    private HttpClient Pdg() => App.ClientPour(_pdg, [Kdm], CodesPermission.ClientsLire, CodesPermission.ClientsValiderPlafond, CodesPermission.CreditDebloquer,
        CodesPermission.ProvisionsLire, CodesPermission.ProvisionsValiderRemboursement, CodesPermission.ProvisionsValiderRemboursementMajeur);

    private static string Url(string chemin, Guid? societe = null) => $"/api/v1/ventes/societes/{societe ?? Kdm}/{chemin}";

    private static async Task<HttpResponseMessage> EnvoyerAsync(HttpClient client, HttpMethod methode, string url, object corps, string motif = "Test", string? cle = null)
    {
        using var requete = new HttpRequestMessage(methode, url) { Content = JsonContent.Create(corps) };
        requete.Headers.Add(EntetesKd.Idempotence, cle ?? Guid.NewGuid().ToString());
        requete.Headers.Add(EntetesKd.Motif, Uri.EscapeDataString(motif));
        return await client.SendAsync(requete, Ct);
    }

    private static Task<HttpResponseMessage> PosterAsync(HttpClient client, string url, object corps, string motif = "Test", string? cle = null)
        => EnvoyerAsync(client, HttpMethod.Post, url, corps, motif, cle);

    private static async Task<JsonElement> LireAsync(HttpResponseMessage reponse, HttpStatusCode attendu)
    {
        var corps = await reponse.Content.ReadAsStringAsync(Ct);
        Assert.True(reponse.StatusCode == attendu, $"Attendu {attendu}, reçu {reponse.StatusCode} : {corps}");
        return JsonDocument.Parse(corps).RootElement.Clone();
    }

    private static async Task<string> RegleAsync(HttpResponseMessage reponse)
        => (await LireAsync(reponse, HttpStatusCode.UnprocessableEntity)).GetProperty("regle").GetString()!;

    private async Task<Guid> ClientAsync(decimal plafond = 0m, Guid? societe = null)
    {
        var c = await LireAsync(await PosterAsync(Vendeur(societe), Url("clients", societe),
            new { code = $"C-{Guid.NewGuid():N}"[..12], nom = "Quincaillerie du Ksar", type = "Revendeur", telephone = "+222 22 00 00 00", plafondCredit = plafond }), HttpStatusCode.Created);
        return c.GetProperty("id").GetGuid();
    }

    private static Task<HttpResponseMessage> DeposerAsync(HttpClient client, Guid clientId, decimal montant, string? cle = null)
        => PosterAsync(client, Url($"clients/{clientId}/provision/depots"), new { montant, reference = "Reçu caisse" }, "Versement d'avance", cle);

    private static Task<HttpResponseMessage> ConsommerAsync(HttpClient client, Guid clientId, decimal montant, string vente)
        => PosterAsync(client, Url($"clients/{clientId}/provision/consommations"), new { montant, referenceVente = vente }, $"Règlement vente {vente}");

    private async Task<JsonElement> ProvisionAsync(Guid clientId)
        => (await Vendeur().GetFromJsonAsync<JsonElement>(Url($"clients/{clientId}/provision"), Ct));

    private async Task VerifierProjectionCoherenteAsync()
        => Assert.Empty((await Vendeur().GetFromJsonAsync<JsonElement[]>(Url("provisions/verification"), Ct))!);

    private async Task<JsonElement> ControleCreditAsync(Guid clientId, decimal montant)
        => (await Vendeur().GetFromJsonAsync<JsonElement>(Url($"clients/{clientId}/controle-credit?montant={montant}"), Ct));

    [Fact]
    public async Task Scenario_ExempleDeReference_20000_30000_50000_Moins65000_Donne35000_RM502()
    {
        var client = await ClientAsync();
        var caissier = Caissier();
        foreach (var montant in new[] { 20_000m, 30_000m, 50_000m })
        {
            await LireAsync(await DeposerAsync(caissier, client, montant), HttpStatusCode.Created);
        }

        var vente = $"KDM-VTE-{client:N}";
        var conso = await LireAsync(await ConsommerAsync(caissier, client, 65_000m, vente), HttpStatusCode.Created);
        Assert.Equal(-65_000m, conso.GetProperty("montant").GetDecimal());
        Assert.Equal(35_000m, conso.GetProperty("soldeApres").GetDecimal());

        var provision = await ProvisionAsync(client);
        Assert.Equal(35_000m, provision.GetProperty("solde").GetDecimal());
        Assert.Equal("MRU", provision.GetProperty("devise").GetString());
        Assert.Equal(4, provision.GetProperty("mouvements").GetArrayLength());
        await VerifierProjectionCoherenteAsync();

        // La même vente ne consomme pas deux fois.
        Assert.Equal("RM-502", await RegleAsync(await ConsommerAsync(caissier, client, 1_000m, vente)));
    }

    [Fact]
    public async Task Scenario_ConsommationsConcurrentes_SoldeJamaisNegatif_RM503()
    {
        var client = await ClientAsync();
        await LireAsync(await DeposerAsync(Caissier(), client, 100_000m), HttpStatusCode.Created);

        // 6 caisses règlent chacune 30 000 MRU avec la même provision de 100 000, au même instant : 3 seulement peuvent passer.
        using var depart = new SemaphoreSlim(0);
        var reglements = Enumerable.Range(0, 6).Select(async i =>
        {
            var caisse = Caissier();
            await depart.WaitAsync(Ct);
            return await ConsommerAsync(caisse, client, 30_000m, $"V-{i}-{client:N}");
        }).ToList();
        depart.Release(reglements.Count);
        var reponses = await Task.WhenAll(reglements);

        Assert.Equal(3, reponses.Count(r => r.StatusCode == HttpStatusCode.Created));
        foreach (var refuse in reponses.Where(r => r.StatusCode != HttpStatusCode.Created))
        {
            Assert.Equal("RM-503", await RegleAsync(refuse));
        }

        Assert.Equal(10_000m, (await ProvisionAsync(client)).GetProperty("solde").GetDecimal());
        await VerifierProjectionCoherenteAsync();
    }

    [Fact]
    public async Task Depot_RejoueAvecLaMemeCle_UnSeulMouvement_RM307()
    {
        var client = await ClientAsync();
        var caissier = Caissier();
        var cle = Guid.NewGuid().ToString();

        var premier = await LireAsync(await DeposerAsync(caissier, client, 5_000m, cle), HttpStatusCode.Created);
        var rejoue = await LireAsync(await DeposerAsync(caissier, client, 5_000m, cle), HttpStatusCode.Created);

        Assert.Equal(premier.GetProperty("id").GetGuid(), rejoue.GetProperty("id").GetGuid());
        Assert.Equal(5_000m, (await ProvisionAsync(client)).GetProperty("solde").GetDecimal());
    }

    [Fact]
    public async Task Remboursement_DemandeParLeVendeur_ValideParUnAutre_PdgAuDelaDuSeuil_RM504()
    {
        var client = await ClientAsync();
        await LireAsync(await DeposerAsync(Caissier(), client, 80_000m), HttpStatusCode.Created);

        // Le vendeur ne peut pas valider : il n'a pas la permission (403) — et même avec, il serait l'auteur (RM-007).
        var petite = await LireAsync(await PosterAsync(Vendeur(), Url($"clients/{client}/provision/remboursements"), new { montant = 10_000m }, "Client déménage"), HttpStatusCode.Created);
        var petiteId = petite.GetProperty("id").GetGuid();
        Assert.False(petite.GetProperty("exigePdg").GetBoolean());
        Assert.Equal(HttpStatusCode.Forbidden, (await PosterAsync(Vendeur(), Url($"remboursements-provision/{petiteId}/decision"), new { valider = true })).StatusCode);
        var vendeurValidateur = App.ClientPour(_vendeur, [Kdm], CodesPermission.ProvisionsValiderRemboursement);
        Assert.Equal("RM-007", await RegleAsync(await PosterAsync(vendeurValidateur, Url($"remboursements-provision/{petiteId}/decision"), new { valider = true })));

        var validee = await LireAsync(await PosterAsync(Financier(), Url($"remboursements-provision/{petiteId}/decision"), new { valider = true }, "Justificatif vu"), HttpStatusCode.OK);
        Assert.Equal("Validee", validee.GetProperty("statut").GetString());
        Assert.Equal(70_000m, (await ProvisionAsync(client)).GetProperty("solde").GetDecimal());
        Assert.Equal("RM-504", await RegleAsync(await PosterAsync(Pdg(), Url($"remboursements-provision/{petiteId}/decision"), new { valider = true })));

        // Au-delà de 50 000 MRU : le chef financier ne suffit pas, le PDG valide.
        var grande = await LireAsync(await PosterAsync(Vendeur(), Url($"clients/{client}/provision/remboursements"), new { montant = 60_000m }, "Annulation du chantier"), HttpStatusCode.Created);
        var grandeId = grande.GetProperty("id").GetGuid();
        Assert.True(grande.GetProperty("exigePdg").GetBoolean());
        Assert.Equal("RM-504", await RegleAsync(await PosterAsync(Financier(), Url($"remboursements-provision/{grandeId}/decision"), new { valider = true })));
        await LireAsync(await PosterAsync(Pdg(), Url($"remboursements-provision/{grandeId}/decision"), new { valider = true }, "Accord PDG"), HttpStatusCode.OK);

        var provision = await ProvisionAsync(client);
        Assert.Equal(10_000m, provision.GetProperty("solde").GetDecimal());
        Assert.Equal(2, provision.GetProperty("mouvements").EnumerateArray().Count(m => m.GetProperty("type").GetString() == "Remboursement"));
        await VerifierProjectionCoherenteAsync();
    }

    [Fact]
    public async Task Remboursement_SuperieurAuSoldeAuMomentDeLaValidation_Refuse_RM503()
    {
        var client = await ClientAsync();
        await LireAsync(await DeposerAsync(Caissier(), client, 20_000m), HttpStatusCode.Created);
        var demande = await LireAsync(await PosterAsync(Vendeur(), Url($"clients/{client}/provision/remboursements"), new { montant = 15_000m }, "Départ"), HttpStatusCode.Created);
        await LireAsync(await ConsommerAsync(Caissier(), client, 10_000m, $"V-{Guid.NewGuid():N}"[..20]), HttpStatusCode.Created);

        Assert.Equal("RM-503", await RegleAsync(await PosterAsync(Financier(), Url($"remboursements-provision/{demande.GetProperty("id").GetGuid()}/decision"), new { valider = true })));
        Assert.Equal(10_000m, (await ProvisionAsync(client)).GetProperty("solde").GetDecimal());
    }

    [Fact]
    public async Task Registre_AjoutSeul_EtSoldeNegatifRefuseParLaBase_RM002_RM503()
    {
        var client = await ClientAsync();
        await LireAsync(await DeposerAsync(Caissier(), client, 1_000m), HttpStatusCode.Created);

        await using var scope = App.Services.CreerPorteeAvecContexte(new ContexteSysteme([Kdm], "test"));
        var db = scope.ServiceProvider.GetRequiredService<SalesDbContext>();
        await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync($"UPDATE sales.MouvementProvision SET Montant = 999999 WHERE ClientId = {client}", Ct));
        await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM sales.MouvementProvision WHERE ClientId = {client}", Ct));
        await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync($"UPDATE sales.SoldeProvision SET Solde = -1 WHERE ClientId = {client}", Ct));
    }

    [Fact]
    public async Task Credit_PlafondValideParUnAutre_Blocage_DeblocagePdg_RM501_RM007()
    {
        // Le plafond demandé à la création n'est pas en vigueur tant qu'un autre ne l'a pas validé.
        var client = await ClientAsync(plafond: 100_000m);
        Assert.Equal("RefusePlafondDepasse", (await ControleCreditAsync(client, 10_000m)).GetProperty("decision").GetString());
        var vendeurValidateur = App.ClientPour(_vendeur, [Kdm], CodesPermission.ClientsValiderPlafond);
        Assert.Equal("RM-007", await RegleAsync(await PosterAsync(vendeurValidateur, Url($"clients/{client}/plafond/validation"), new { })));
        await LireAsync(await PosterAsync(Financier(), Url($"clients/{client}/plafond/validation"), new { }, "Bilan du client vu"), HttpStatusCode.OK);

        var accorde = await ControleCreditAsync(client, 100_000m);
        Assert.Equal("Accorde", accorde.GetProperty("decision").GetString());
        Assert.Equal("RefusePlafondDepasse", (await ControleCreditAsync(client, 100_000.01m)).GetProperty("decision").GetString());

        // Baisse : immédiate, sans validation.
        await LireAsync(await EnvoyerAsync(Vendeur(), HttpMethod.Put, Url($"clients/{client}/plafond"), new { plafondCredit = 50_000m }, "Retards répétés"), HttpStatusCode.OK);
        Assert.Equal("RefusePlafondDepasse", (await ControleCreditAsync(client, 60_000m)).GetProperty("decision").GetString());

        // Blocage par le chef financier ; seul le PDG débloque.
        await LireAsync(await PosterAsync(Financier(), Url($"clients/{client}/blocage"), new { }, "Chèque impayé"), HttpStatusCode.OK);
        Assert.Equal("RefuseClientBloque", (await ControleCreditAsync(client, 1_000m)).GetProperty("decision").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await PosterAsync(Financier(), Url($"clients/{client}/deblocage"), new { })).StatusCode);
        var debloque = await LireAsync(await PosterAsync(Pdg(), Url($"clients/{client}/deblocage"), new { }, "Chèque régularisé"), HttpStatusCode.OK);
        Assert.False(debloque.GetProperty("bloque").GetBoolean());
        Assert.Equal("Accorde", (await ControleCreditAsync(client, 1_000m)).GetProperty("decision").GetString());
    }

    [Fact]
    public async Task Credit_DerogationPdg_PermetUneVenteHorsPlafond_RM501()
    {
        var client = await ClientAsync();
        var demande = await LireAsync(await PosterAsync(Vendeur(), Url($"clients/{client}/derogations"), new { montant = 150_000m }, "Chantier mosquée, règlement à 15 jours"), HttpStatusCode.Created);
        var id = demande.GetProperty("id").GetGuid();
        Assert.Equal("RefusePlafondDepasse", (await ControleCreditAsync(client, 150_000m)).GetProperty("decision").GetString());

        // Le vendeur ne décide pas ; le chef financier non plus (pas la permission) ; le PDG oui.
        Assert.Equal(HttpStatusCode.Forbidden, (await PosterAsync(Financier(), Url($"derogations/{id}/decision"), new { accorder = true })).StatusCode);
        var accordee = await LireAsync(await PosterAsync(Pdg(), Url($"derogations/{id}/decision"), new { accorder = true }, "Client historique"), HttpStatusCode.OK);
        Assert.Equal("Accordee", accordee.GetProperty("statut").GetString());

        var controle = await ControleCreditAsync(client, 150_000m);
        Assert.Equal("AccordeParDerogation", controle.GetProperty("decision").GetString());
        Assert.Equal(id, controle.GetProperty("derogationId").GetGuid());
        Assert.Equal("RefusePlafondDepasse", (await ControleCreditAsync(client, 150_000.01m)).GetProperty("decision").GetString());

        // Liste pour l'écran du PDG, filtrable par statut et par client.
        var liste = await Pdg().GetFromJsonAsync<JsonElement[]>(Url($"derogations?statut=Accordee&clientId={client}"), Ct);
        Assert.Equal(id, Assert.Single(liste!).GetProperty("id").GetGuid());
        Assert.Empty((await Pdg().GetFromJsonAsync<JsonElement[]>(Url($"derogations?statut=EnAttente&clientId={client}"), Ct))!);
    }

    [Fact]
    public async Task Scenario_AccesInterSocietes_ClientsEtProvisionsKdmInvisiblesPourKdb_RM003()
    {
        var client = await ClientAsync();
        await LireAsync(await DeposerAsync(Caissier(), client, 2_000m), HttpStatusCode.Created);

        var kdb = Vendeur(Kdb);
        Assert.Equal(HttpStatusCode.NotFound, (await kdb.GetAsync(new Uri(Url($"clients/{client}"), UriKind.Relative), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await kdb.GetAsync(new Uri(Url($"clients/{client}", Kdb), UriKind.Relative), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await DeposerAsync(kdb, client, 1m)).StatusCode);

        // Même en désactivant le filtre EF, la Row-Level Security ne renvoie rien de KDM à un contexte KDB.
        await using var scope = App.Services.CreerPorteeAvecContexte(new ContexteSysteme([Kdb], "test"));
        var db = scope.ServiceProvider.GetRequiredService<SalesDbContext>();
        Assert.Empty(await db.Clients.IgnoreQueryFilters().Where(c => c.SocieteId == Kdm).ToListAsync(Ct));
        Assert.Empty(await db.MouvementsProvision.IgnoreQueryFilters().Where(m => m.SocieteId == Kdm).ToListAsync(Ct));
        Assert.Empty(await db.SoldesProvision.IgnoreQueryFilters().Where(s => s.SocieteId == Kdm).ToListAsync(Ct));
    }
}
