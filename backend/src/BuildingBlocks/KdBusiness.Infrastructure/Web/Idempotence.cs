using System.Security.Cryptography;
using System.Text.Json;
using KdBusiness.SharedKernel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace KdBusiness.Infrastructure.Web;

public enum IssueReservation { Nouvelle, Rejouer, EnCours, EmpreinteDifferente }

public sealed record ReservationIdempotence(IssueReservation Issue, int? Statut = null, string? Corps = null);

/// <summary>Stockage des clés d'idempotence (implémenté par le module Configuration : config.RequeteIdempotente).</summary>
public interface IMagasinIdempotence
{
    Task<ReservationIdempotence> ReserverAsync(string cle, Guid utilisateurId, string empreinte, CancellationToken ct);
    Task EnregistrerReponseAsync(string cle, Guid utilisateurId, int statut, string? corps, CancellationToken ct);
    Task LibererAsync(string cle, Guid utilisateurId, CancellationToken ct);
}

/// <summary>
/// F-08 / RM-307 / RM-803 : même Idempotency-Key → même réponse, une seule écriture.
/// Clé + empreinte (méthode, chemin, corps) : réutiliser une clé pour une autre requête est refusé (422).
/// Deux requêtes simultanées avec la même clé : la seconde reçoit 409 et pourra réessayer.
/// </summary>
public sealed class FiltreIdempotence : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var cle = http.Request.Headers[EntetesKd.Idempotence].ToString();
        if (string.IsNullOrWhiteSpace(cle) || cle.Length > 100)
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "En-tête Idempotency-Key obligatoire (100 caractères max).");
        }

        var contexte = http.RequestServices.GetRequiredService<IContexteExecution>();
        if (contexte.UtilisateurId is not { } utilisateur)
        {
            return Results.Unauthorized();
        }

        var magasin = http.RequestServices.GetRequiredService<IMagasinIdempotence>();
        var empreinte = await CalculerEmpreinteAsync(http.Request);
        var reservation = await magasin.ReserverAsync(cle, utilisateur, empreinte, http.RequestAborted);
        switch (reservation.Issue)
        {
            case IssueReservation.Rejouer:
                http.Response.Headers[EntetesKd.Rejoue] = "true";
                return Results.Content(reservation.Corps ?? string.Empty, "application/json", statusCode: reservation.Statut);
            case IssueReservation.EnCours:
                return Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "Une requête avec cette clé est déjà en cours de traitement.");
            case IssueReservation.EmpreinteDifferente:
                return Results.Problem(statusCode: StatusCodes.Status422UnprocessableEntity, title: "Cette clé d'idempotence a déjà servi pour une requête différente.");
        }

        object? resultat;
        try
        {
            resultat = await next(context);
        }
        catch
        {
            await magasin.LibererAsync(cle, utilisateur, CancellationToken.None);
            throw;
        }

        var statut = (resultat as IStatusCodeHttpResult)?.StatusCode ?? StatusCodes.Status200OK;
        if (statut >= 500)
        {
            await magasin.LibererAsync(cle, utilisateur, CancellationToken.None);
            return resultat;
        }

        var valeur = (resultat as IValueHttpResult)?.Value;
        var corps = valeur is null ? null : JsonSerializer.Serialize(valeur, JsonSerializerOptions.Web);
        await magasin.EnregistrerReponseAsync(cle, utilisateur, statut, corps, CancellationToken.None);
        return corps is null ? Results.StatusCode(statut) : Results.Content(corps, "application/json", statusCode: statut);
    }

    private static async Task<string> CalculerEmpreinteAsync(HttpRequest requete)
    {
        using var flux = new MemoryStream();
        if (requete.Body.CanSeek)
        {
            requete.Body.Position = 0;
            await requete.Body.CopyToAsync(flux);
            requete.Body.Position = 0;
        }

        var entete = System.Text.Encoding.UTF8.GetBytes($"{requete.Method} {requete.Path}{requete.QueryString}\n");
        return Convert.ToHexString(SHA256.HashData([.. entete, .. flux.ToArray()]));
    }
}

public static class ExtensionsIdempotence
{
    public static TBuilder ExigerIdempotence<TBuilder>(this TBuilder builder) where TBuilder : IEndpointConventionBuilder
        => builder.AddEndpointFilter<TBuilder, FiltreIdempotence>();
}
