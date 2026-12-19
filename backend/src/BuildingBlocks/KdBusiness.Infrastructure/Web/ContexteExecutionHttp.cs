using System.Diagnostics;
using System.Security.Claims;
using KdBusiness.SharedKernel;
using Microsoft.AspNetCore.Http;

namespace KdBusiness.Infrastructure.Web;

/// <summary>Noms des claims attendus dans le jeton OIDC (mappers à configurer côté fournisseur d'identité, cf. D10).</summary>
public static class ClaimsKd
{
    public const string Utilisateur = "sub";
    public const string Session = "sid";
    public const string Societe = "societe";
    public const string Permission = "permission";
}

public static class EntetesKd
{
    public const string Correlation = "X-Correlation-Id";
    public const string Motif = "X-Motif";
    public const string Idempotence = "Idempotency-Key";
    public const string Rejoue = "Idempotency-Replayed";
}

/// <summary>Contexte construit à partir de la requête HTTP authentifiée. Aucune information n'est prise du corps de la requête.</summary>
public sealed class ContexteExecutionHttp : IContexteExecution
{
    public ContexteExecutionHttp(IHttpContextAccessor accesseur)
    {
        var http = accesseur.HttpContext;
        var user = http?.User ?? new ClaimsPrincipal();
        UtilisateurId = Guid.TryParse(user.FindFirstValue(ClaimsKd.Utilisateur) ?? user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
        SessionId = user.FindFirstValue(ClaimsKd.Session);
        SocietesAutorisees = user.FindAll(ClaimsKd.Societe).Select(c => Guid.TryParse(c.Value, out var g) ? g : Guid.Empty).Where(g => g != Guid.Empty).Distinct().ToArray();
        Permissions = user.FindAll(ClaimsKd.Permission).Select(c => c.Value).ToHashSet(StringComparer.Ordinal);
        CorrelationId = Activity.Current?.TraceId.ToString() ?? http?.TraceIdentifier ?? Guid.NewGuid().ToString("N");
        AdresseIp = http?.Connection.RemoteIpAddress?.ToString();
        var motif = http?.Request.Headers[EntetesKd.Motif].ToString();
        Motif = string.IsNullOrWhiteSpace(motif) ? null : Uri.UnescapeDataString(motif);
    }

    public Guid? UtilisateurId { get; }
    public string? SessionId { get; }
    public string CorrelationId { get; }
    public string? AdresseIp { get; }
    public string? Motif { get; }
    public IReadOnlyCollection<Guid> SocietesAutorisees { get; }
    public IReadOnlySet<string> Permissions { get; }
}

/// <summary>Renvoie l'identifiant de corrélation (trace OpenTelemetry) au client pour qu'il puisse le citer au support.</summary>
public sealed class MiddlewareCorrelation(RequestDelegate suivant)
{
    public Task InvokeAsync(HttpContext http)
    {
        var id = Activity.Current?.TraceId.ToString() ?? http.TraceIdentifier;
        http.Response.Headers[EntetesKd.Correlation] = id;
        if (HttpMethods.IsPost(http.Request.Method) || HttpMethods.IsPut(http.Request.Method) || HttpMethods.IsPatch(http.Request.Method))
        {
            http.Request.EnableBuffering();
        }

        return suivant(http);
    }
}
