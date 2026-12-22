using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KdBusiness.Api.Demo;
using KdBusiness.Infrastructure.Web;
using KdBusiness.Organization.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;

namespace Integration.Tests;

/// <summary>Mode démonstration local : verrouillé hors Development, et soumis aux mêmes règles que le reste de l'API.</summary>
[Collection(CollectionSqlServer.Nom)]
public class DemoTests(FixtureSqlServer fixture)
{
    private static readonly Guid Kdm = IdentifiantsReference.KdMarket;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class ApplicationDemo(string chaineConnexion, string environnement) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment(environnement);
            builder.UseSetting("ConnectionStrings:KdBusiness", chaineConnexion);
            builder.UseSetting("Base:MigrerAuDemarrage", "true");
            builder.UseSetting("Demo:Actif", "true");
        }

        public HttpClient ClientDemo(string profil)
        {
            var client = CreateClient();
            client.DefaultRequestHeaders.Add(ModeDemo.EnteteProfil, profil);
            return client;
        }
    }

    private string ChaineDemo => new SqlConnectionStringBuilder(fixture.Application.ChaineConnexion) { InitialCatalog = "KdBusiness_Demo" }.ConnectionString;

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public async Task ModeDemo_HorsDevelopment_LApiRefuseDeDemarrer(string environnement)
    {
        await using var app = new ApplicationDemo(ChaineDemo, environnement);
        var erreur = Assert.ThrowsAny<Exception>(() => app.CreateClient());
        Assert.Contains("Demo:Actif", erreur.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SansModeDemo_LEnteteDeProfilNeDonneAucunAcces()
    {
        using var client = fixture.Application.CreateClient();
        client.DefaultRequestHeaders.Add(ModeDemo.EnteteProfil, "PDG");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/organisation/societes", Ct)).StatusCode);
    }

    [Fact]
    public async Task ModeDemo_DonneesFictives_PermissionsEtSeparationDesTaches()
    {
        await using (var premier = new ApplicationDemo(ChaineDemo, "Development"))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await premier.CreateClient().GetAsync("/api/v1/organisation/societes", Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await premier.ClientDemo("INCONNU").GetAsync("/api/v1/organisation/societes", Ct)).StatusCode);
        }

        // Second démarrage sur la même base : les données ne sont pas créées deux fois.
        await using var app = new ApplicationDemo(ChaineDemo, "Development");
        var pdg = app.ClientDemo("PDG");
        Assert.Equal(8, (await pdg.GetFromJsonAsync<JsonElement[]>($"/api/v1/catalogue/societes/{Kdm}/articles", Ct))!.Length);
        Assert.True((await pdg.GetFromJsonAsync<JsonElement>($"/api/v1/stocks/societes/{Kdm}/verification", Ct)).GetProperty("coherent").GetBoolean());

        // Le profil n'a que les droits de son rôle, pour ses sociétés.
        Assert.Equal(HttpStatusCode.Forbidden, (await app.ClientDemo("CAIS").GetAsync($"/api/v1/achats/societes/{Kdm}/bons-commande", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await app.ClientDemo("CAIS").GetAsync($"/api/v1/catalogue/societes/{IdentifiantsReference.KdBriqueterie}/articles", Ct)).StatusCode);

        // La commande en attente créée par l'acheteur est validée par le PDG, pas par l'acheteur.
        var bons = await pdg.GetFromJsonAsync<JsonElement[]>($"/api/v1/achats/societes/{Kdm}/bons-commande", Ct);
        var attente = Assert.Single(bons!, b => b.GetProperty("statut").GetString() == "EnAttenteValidation").GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Forbidden, (await ValiderAsync(app.ClientDemo("ACH"), attente)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ValiderAsync(pdg, attente)).StatusCode);

        // Clients : la provision de l'exemple du cahier vaut 35 000, et le gros remboursement est réservé au PDG (RM-504).
        var clients = await pdg.GetFromJsonAsync<JsonElement[]>($"/api/v1/ventes/societes/{Kdm}/clients", Ct);
        Assert.Equal(4, clients!.Length);
        var btp = clients.Single(c => c.GetProperty("code").GetString() == "BTP-001").GetProperty("id").GetGuid();
        Assert.Equal(35_000m, (await pdg.GetFromJsonAsync<JsonElement>($"/api/v1/ventes/societes/{Kdm}/clients/{btp}/provision", Ct)).GetProperty("solde").GetDecimal());
        var demandes = await pdg.GetFromJsonAsync<JsonElement[]>($"/api/v1/ventes/societes/{Kdm}/remboursements-provision?statut=EnAttente", Ct);
        var majeure = Assert.Single(demandes!, d => d.GetProperty("exigePdg").GetBoolean()).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await RembourserAsync(app.ClientDemo("FIN"), majeure)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await RembourserAsync(pdg, majeure)).StatusCode);
    }

    private static async Task<HttpResponseMessage> ValiderAsync(HttpClient client, Guid bonCommande)
    {
        using var requete = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/achats/societes/{Kdm}/bons-commande/{bonCommande}/validation");
        requete.Headers.Add(EntetesKd.Idempotence, Guid.NewGuid().ToString());
        return await client.SendAsync(requete, Ct);
    }

    private static async Task<HttpResponseMessage> RembourserAsync(HttpClient client, Guid demande)
    {
        using var requete = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/ventes/societes/{Kdm}/remboursements-provision/{demande}/decision")
        {
            Content = JsonContent.Create(new { valider = true }),
        };
        requete.Headers.Add(EntetesKd.Idempotence, Guid.NewGuid().ToString());
        return await client.SendAsync(requete, Ct);
    }
}
