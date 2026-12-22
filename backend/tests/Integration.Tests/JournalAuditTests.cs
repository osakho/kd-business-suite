using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KdBusiness.Contracts.Identity;
using KdBusiness.Infrastructure.Web;
using KdBusiness.Organization.Domain;

namespace Integration.Tests;

/// <summary>Lecture du journal d'audit : cloisonnée par société, sans montants pour l'administrateur technique, coordonnées bancaires masquées.</summary>
[Collection(CollectionSqlServer.Nom)]
public class JournalAuditTests(FixtureSqlServer fixture)
{
    private const string Rib = "MR13 0001 0002 0003 7788";
    private static readonly Guid Kdm = IdentifiantsReference.KdMarket;
    private static readonly Guid Kdb = IdentifiantsReference.KdBriqueterie;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Url(Guid societe, string filtre = "") => $"/api/v1/audit/societes/{societe}/journal{filtre}";

    private HttpClient Lecteur(params string[] permissions) => fixture.Application.ClientPour(Guid.NewGuid(), [Kdm], permissions);

    private async Task CreerFournisseurAsync(Guid auteur)
    {
        using var requete = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/achats/societes/{Kdm}/fournisseurs")
        {
            Content = JsonContent.Create(new { code = $"J-{Guid.NewGuid():N}"[..12], raisonSociale = "Fournisseur audité", coordonneesBancaires = Rib }),
        };
        requete.Headers.Add(EntetesKd.Idempotence, Guid.NewGuid().ToString());
        requete.Headers.Add(EntetesKd.Motif, Uri.EscapeDataString("Nouveau fournisseur à 5 000 MRU"));
        var reponse = await fixture.Application.ClientPour(auteur, [Kdm], CodesPermission.FournisseursGerer).SendAsync(requete, Ct);
        Assert.Equal(HttpStatusCode.Created, reponse.StatusCode);
    }

    [Fact]
    public async Task Journal_FiltresEtValeurs_CoordonneesBancairesMasquees_RM001()
    {
        var auteur = Guid.NewGuid();
        await CreerFournisseurAsync(auteur);
        var client = Lecteur(CodesPermission.AuditLire, CodesPermission.AuditLireValeurs);

        var brut = await client.GetStringAsync(Url(Kdm, $"?utilisateurId={auteur}&domaine=procurement&action=Creation"), Ct);
        Assert.DoesNotContain("0001 0002", brut, StringComparison.Ordinal);
        var page = JsonSerializer.Deserialize<JsonElement>(brut);
        var ligne = Assert.Single(page.GetProperty("lignes").EnumerateArray());
        Assert.Equal("procurement.Fournisseur", ligne.GetProperty("entite").GetString());
        Assert.Equal("Nouveau fournisseur à 5 000 MRU", ligne.GetProperty("motif").GetString());
        Assert.Equal("Fournisseur audité", ligne.GetProperty("nouvellesValeurs").GetProperty("RaisonSociale").GetString());
        Assert.Equal("EnAttenteValidation", ligne.GetProperty("nouvellesValeurs").GetProperty("Statut").GetString());
        Assert.EndsWith("7788", ligne.GetProperty("nouvellesValeurs").GetProperty("CoordonneesBancaires").GetString(), StringComparison.Ordinal);

        var ailleurs = await client.GetFromJsonAsync<JsonElement>(Url(Kdm, $"?utilisateurId={auteur}&domaine=sales"), Ct);
        Assert.Empty(ailleurs.GetProperty("lignes").EnumerateArray());
    }

    [Fact]
    public async Task Journal_AdministrateurTechnique_NiMotifNiValeurs_RM008()
    {
        var auteur = Guid.NewGuid();
        await CreerFournisseurAsync(auteur);
        var page = await Lecteur(CodesPermission.AuditLire).GetFromJsonAsync<JsonElement>(Url(Kdm, $"?utilisateurId={auteur}"), Ct);
        Assert.False(page.GetProperty("valeursVisibles").GetBoolean());
        var ligne = Assert.Single(page.GetProperty("lignes").EnumerateArray());
        foreach (var champ in new[] { "motif", "anciennesValeurs", "nouvellesValeurs" })
        {
            Assert.Equal(JsonValueKind.Null, ligne.GetProperty(champ).ValueKind);
        }
    }

    [Fact]
    public async Task Journal_SansPermissionOuAutreSociete_Refuse_RM003()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await Lecteur(CodesPermission.AuditVerifier).GetAsync(Url(Kdm), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Lecteur(CodesPermission.AuditLire).GetAsync(Url(Kdb), Ct)).StatusCode);
    }

    [Fact]
    public async Task Journal_Pagine_SansTrouNiDoublon()
    {
        var auteur = Guid.NewGuid();
        for (var i = 0; i < 51; i++)
        {
            await CreerFournisseurAsync(auteur);
        }

        var client = Lecteur(CodesPermission.AuditLire);
        var premiere = await client.GetFromJsonAsync<JsonElement>(Url(Kdm, $"?utilisateurId={auteur}"), Ct);
        var suivant = premiere.GetProperty("suivant").GetInt64();
        var seconde = await client.GetFromJsonAsync<JsonElement>(Url(Kdm, $"?utilisateurId={auteur}&avant={suivant}"), Ct);
        Assert.Equal(JsonValueKind.Null, seconde.GetProperty("suivant").ValueKind);
        var numeros = premiere.GetProperty("lignes").EnumerateArray().Concat(seconde.GetProperty("lignes").EnumerateArray()).Select(l => l.GetProperty("numero").GetInt64()).ToList();
        Assert.Equal(51, numeros.Count);
        Assert.Equal(numeros.Distinct().OrderDescending(), numeros);
    }
}
