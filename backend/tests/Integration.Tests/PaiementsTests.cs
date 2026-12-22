using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using KdBusiness.Contracts.Identity;
using KdBusiness.Infrastructure.Outbox;
using KdBusiness.Infrastructure.Web;
using KdBusiness.Organization.Domain;
using KdBusiness.Payments.Api;
using KdBusiness.Payments.Persistence;
using KdBusiness.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Integration.Tests;

/// <summary>Phase 3, lot 4 : encaissements, passerelles simulées et webhooks signés (V-11, RM-301, RM-307, RM-010).</summary>
[Collection(CollectionSqlServer.Nom)]
public class PaiementsTests(FixtureSqlServer fixture)
{
    private static readonly Guid Kdm = IdentifiantsReference.KdMarket;
    private static readonly Guid Kdb = IdentifiantsReference.KdBriqueterie;
    private ApplicationTest App => fixture.Application;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Caissier(Guid? societe = null) => App.ClientPour(Guid.NewGuid(), [societe ?? Kdm],
        CodesPermission.PaiementsLire, CodesPermission.PaiementsEncaisser, CodesPermission.PaiementsSimuler);

    private static string Url(string chemin, Guid? societe = null) => $"/api/v1/paiements/societes/{societe ?? Kdm}/{chemin}";

    private static async Task<HttpResponseMessage> PosterAsync(HttpClient client, string url, object corps, string? cle = null)
    {
        using var requete = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(corps) };
        requete.Headers.Add(EntetesKd.Idempotence, cle ?? Guid.NewGuid().ToString());
        requete.Headers.Add(EntetesKd.Motif, "Test");
        return await client.SendAsync(requete, Ct);
    }

    private static async Task<JsonElement> LireAsync(HttpResponseMessage reponse, HttpStatusCode attendu)
    {
        var corps = await reponse.Content.ReadAsStringAsync(Ct);
        Assert.True(reponse.StatusCode == attendu, $"Attendu {attendu}, reçu {reponse.StatusCode} : {corps}");
        return JsonDocument.Parse(corps).RootElement.Clone();
    }

    private async Task<JsonElement> EncaisserMobileAsync(HttpClient caissier, decimal montant = 12_500m, string moyen = "Bankily")
        => await LireAsync(await PosterAsync(caissier, Url("encaissements"),
            new { moyen, montant, documentType = "Vente", documentReference = $"KDM-VTE-{Guid.NewGuid():N}"[..24], telephonePayeur = "+222 44 00 00 00" }), HttpStatusCode.Created);

    private static async Task PayerSurLeTelephoneAsync(HttpClient caissier, Guid encaissement, decimal? montantPaye = null)
        => await LireAsync(await PosterAsync(caissier, Url($"simulateur/encaissements/{encaissement}/paiement"), new { montantPaye }), HttpStatusCode.OK);

    private Task<HttpResponseMessage> WebhookAsync(string reference, string idNotification, decimal montant, string? secret = ApplicationTest.SecretWebhookTest,
        string fournisseur = "bankily", Guid? societe = null)
    {
        var corps = JsonSerializer.Serialize(new { idNotification, referenceExterne = reference, statut = "PAYE", montant }, JsonSerializerOptions.Web);
        var requete = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/paiements/webhooks/{fournisseur}/{societe ?? Kdm}")
        {
            Content = new StringContent(corps, Encoding.UTF8, "application/json"),
        };
        if (secret is not null)
        {
            requete.Headers.Add(ModulePaiements.EnteteSignature, PasserelleSimulee.Signer(corps, secret));
        }

        // Le fournisseur n'a pas de jeton utilisateur : client anonyme.
        return App.CreateClient().SendAsync(requete, Ct);
    }

    private async Task<JsonElement> EncaissementAsync(Guid id) => (await Caissier().GetFromJsonAsync<JsonElement>(Url($"encaissements/{id}"), Ct));

    private async Task<int> EvenementsConfirmationAsync(Guid encaissement)
    {
        await using var scope = App.Services.CreerPorteeAvecContexte(new ContexteSysteme([Kdm], "test"));
        var db = scope.ServiceProvider.GetRequiredService<PaymentsDbContext>();
        var id = encaissement.ToString();
        return await db.Set<OutboxMessage>().CountAsync(m => m.Type.StartsWith("KdBusiness.Contracts.Payments.EncaissementConfirmeIntegration") && m.Contenu.Contains(id), Ct);
    }

    [Fact]
    public async Task Especes_ConfirmeesALaSaisie_EtEvenementPublieUneFois()
    {
        var e = await LireAsync(await PosterAsync(Caissier(), Url("encaissements"), new { moyen = "Especes", montant = 7_500m, documentType = "Vente", documentReference = "KDM-VTE-X" }), HttpStatusCode.Created);

        Assert.Equal("Confirme", e.GetProperty("statut").GetString());
        Assert.Equal("Comptant", e.GetProperty("source").GetString());
        Assert.StartsWith("KDM-ENC-", e.GetProperty("numero").GetString(), StringComparison.Ordinal);
        Assert.Equal(1, await EvenementsConfirmationAsync(e.GetProperty("id").GetGuid()));
    }

    [Fact]
    public async Task Scenario_DoubleConfirmationPaiement_UnSeulEncaissement_RM307()
    {
        var caissier = Caissier();
        var e = await EncaisserMobileAsync(caissier);
        var id = e.GetProperty("id").GetGuid();
        var reference = e.GetProperty("referenceExterne").GetString()!;
        Assert.Equal("EnAttente", e.GetProperty("statut").GetString());
        Assert.Contains("SIMULATION", e.GetProperty("instructions").GetString(), StringComparison.Ordinal);
        await PayerSurLeTelephoneAsync(caissier, id);

        // Le fournisseur renvoie la même notification 3 fois, en envoie une 2e, et le caissier interroge en même temps.
        using var depart = new SemaphoreSlim(0);
        var appels = new List<Task<HttpResponseMessage>>();
        foreach (var notification in new[] { "N-1", "N-1", "N-1", "N-2" })
        {
            appels.Add(Task.Run(async () => { await depart.WaitAsync(Ct); return await WebhookAsync(reference, notification, 12_500m); }, Ct));
        }

        appels.Add(Task.Run(async () => { await depart.WaitAsync(Ct); return await PosterAsync(caissier, Url($"encaissements/{id}/interrogation"), new { }); }, Ct));
        depart.Release(appels.Count);
        var reponses = await Task.WhenAll(appels);

        Assert.All(reponses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal("Confirme", (await EncaissementAsync(id)).GetProperty("statut").GetString());
        Assert.Equal(1, await EvenementsConfirmationAsync(id));

        // Rejeu tardif : accusé « Doublon », toujours un seul encaissement confirmé.
        var tardif = await LireAsync(await WebhookAsync(reference, "N-1", 12_500m), HttpStatusCode.OK);
        Assert.Equal("Doublon", tardif.GetProperty("resultat").GetString());
        Assert.Equal(1, await EvenementsConfirmationAsync(id));
    }

    [Fact]
    public async Task Webhook_SignatureInvalide_Rejete_PreuveConservee_EtSansEffet()
    {
        var caissier = Caissier();
        var e = await EncaisserMobileAsync(caissier);
        var id = e.GetProperty("id").GetGuid();
        var reference = e.GetProperty("referenceExterne").GetString()!;
        await PayerSurLeTelephoneAsync(caissier, id);

        var faux = await WebhookAsync(reference, "N-FORGE", 12_500m, secret: "pas-le-bon-secret");
        Assert.Equal("RM-307", (await LireAsync(faux, HttpStatusCode.UnprocessableEntity)).GetProperty("regle").GetString());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await WebhookAsync(reference, "N-SANS", 12_500m, secret: null)).StatusCode);
        Assert.Equal("EnAttente", (await EncaissementAsync(id)).GetProperty("statut").GetString());

        // Le faux portait l'identifiant « N-FORGE » : il ne bloque pas la vraie notification de même identifiant.
        await LireAsync(await WebhookAsync(reference, "N-FORGE", 12_500m), HttpStatusCode.OK);
        Assert.Equal("Confirme", (await EncaissementAsync(id)).GetProperty("statut").GetString());

        await using var scope = App.Services.CreerPorteeAvecContexte(new ContexteSysteme([Kdm], "test"));
        var db = scope.ServiceProvider.GetRequiredService<PaymentsDbContext>();
        var notifications = await db.Notifications.Where(n => n.ReferenceExterne == reference).ToListAsync(Ct);
        Assert.Equal(3, notifications.Count);
        Assert.Equal(2, notifications.Count(n => !n.SignatureValide && n.Resultat == "Rejetee"));
    }

    [Fact]
    public async Task Webhook_PayeMaisFournisseurDitEnAttente_PasDeConfirmation()
    {
        var e = await EncaisserMobileAsync(Caissier(), moyen: "Masrvi");
        var reference = e.GetProperty("referenceExterne").GetString()!;

        // Webhook correctement signé (secret volé ou rejeu) mais le client n'a pas payé : la re-vérification l'emporte.
        var accuse = await LireAsync(await WebhookAsync(reference, "N-1", 12_500m, fournisseur: "masrvi"), HttpStatusCode.OK);
        Assert.Equal("EnAttente", accuse.GetProperty("resultat").GetString());
        Assert.Equal("EnAttente", (await EncaissementAsync(e.GetProperty("id").GetGuid())).GetProperty("statut").GetString());
    }

    [Fact]
    public async Task Interrogation_MontantPayeDifferent_Refuse_EtPaiementRefuse_Echoue_RM307()
    {
        var caissier = Caissier();
        var partiel = await EncaisserMobileAsync(caissier);
        var idPartiel = partiel.GetProperty("id").GetGuid();
        await PayerSurLeTelephoneAsync(caissier, idPartiel, montantPaye: 10_000m);
        var refus = await LireAsync(await PosterAsync(caissier, Url($"encaissements/{idPartiel}/interrogation"), new { }), HttpStatusCode.UnprocessableEntity);
        Assert.Equal("RM-307", refus.GetProperty("regle").GetString());
        Assert.Equal("EnAttente", (await EncaissementAsync(idPartiel)).GetProperty("statut").GetString());

        var refuse = await EncaisserMobileAsync(caissier, moyen: "Seddad");
        var idRefuse = refuse.GetProperty("id").GetGuid();
        await LireAsync(await PosterAsync(caissier, Url($"simulateur/encaissements/{idRefuse}/paiement"), new { refuser = true }), HttpStatusCode.OK);
        var echoue = await LireAsync(await PosterAsync(caissier, Url($"encaissements/{idRefuse}/interrogation"), new { }), HttpStatusCode.OK);
        Assert.Equal("Echoue", echoue.GetProperty("statut").GetString());
    }

    [Fact]
    public async Task Encaissement_RejoueAvecLaMemeCle_UnSeul_RM307()
    {
        var caissier = Caissier();
        var cle = Guid.NewGuid().ToString();
        var corps = new { moyen = "Especes", montant = 3_000m, documentType = "Vente", documentReference = $"R-{cle}" };

        var premier = await LireAsync(await PosterAsync(caissier, Url("encaissements"), corps, cle), HttpStatusCode.Created);
        var rejoue = await LireAsync(await PosterAsync(caissier, Url("encaissements"), corps, cle), HttpStatusCode.Created);

        Assert.Equal(premier.GetProperty("id").GetGuid(), rejoue.GetProperty("id").GetGuid());
        var liste = await caissier.GetFromJsonAsync<JsonElement[]>(Url($"encaissements?document=R-{cle}"), Ct);
        Assert.Single(liste!);
    }

    [Fact]
    public async Task Webhook_SurLUrlDUneAutreSociete_NeTrouveRien_RM003()
    {
        var caissier = Caissier();
        var e = await EncaisserMobileAsync(caissier);
        var id = e.GetProperty("id").GetGuid();
        await PayerSurLeTelephoneAsync(caissier, id);

        var accuse = await LireAsync(await WebhookAsync(e.GetProperty("referenceExterne").GetString()!, "N-KDB", 12_500m, societe: Kdb), HttpStatusCode.OK);
        Assert.Equal("Inconnu", accuse.GetProperty("resultat").GetString());
        Assert.Equal("EnAttente", (await EncaissementAsync(id)).GetProperty("statut").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await Caissier(Kdb).GetAsync(new Uri(Url($"encaissements/{id}"), UriKind.Relative), Ct)).StatusCode);
    }

    [Fact]
    public async Task Virement_SaisiEnCaisse_Refuse_RM301()
        => Assert.Equal(HttpStatusCode.UnprocessableEntity, (await PosterAsync(Caissier(), Url("encaissements"), new { moyen = "Virement", montant = 1_000m })).StatusCode);
}
