using System.Security.Claims;
using System.Text.Encodings.Web;
using KdBusiness.Identity.Application;
using KdBusiness.Infrastructure.Web;
using KdBusiness.Organization.Domain;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace KdBusiness.Api.Demo;

/// <summary>Personne fictive : une identité par rôle, pour que la séparation des tâches (RM-007) s'exerce vraiment en démonstration.</summary>
public sealed record ProfilDemo(string Role, Guid UtilisateurId, IReadOnlyCollection<Guid> Societes)
{
    private static readonly Guid Kdm = IdentifiantsReference.KdMarket;
    private static readonly Guid Kdb = IdentifiantsReference.KdBriqueterie;

    public static IReadOnlyList<ProfilDemo> Tous { get; } =
    [
        new("PDG", new("00000000-0000-0000-0000-0000000000d1"), [Kdm, Kdb]),
        new("FIN", new("00000000-0000-0000-0000-0000000000f1"), [Kdm, Kdb]),
        new("VTE", new("00000000-0000-0000-0000-0000000000f2"), [Kdm]),
        new("ACH", new("00000000-0000-0000-0000-0000000000a1"), [Kdm]),
        new("MAG", new("00000000-0000-0000-0000-0000000000b1"), [Kdm, Kdb]),
        new("CAIS", new("00000000-0000-0000-0000-0000000000c1"), [Kdm]),
        new("ADM", new("00000000-0000-0000-0000-0000000000e1"), [Kdm, Kdb]),
    ];

    public static ProfilDemo Pour(string role) => Tous.Single(p => p.Role == role);

    /// <summary>Permissions du vrai catalogue de rôles : la démonstration n'accorde jamais plus que la matrice des rôles.</summary>
    public IReadOnlySet<string> Permissions { get; } =
        Catalogue.RolesParDefaut().Single(r => r.Code == Role).Permissions.Select(p => p.Code).ToHashSet(StringComparer.Ordinal);
}

/// <summary>
/// Mode démonstration LOCAL : on choisit un profil au lieu de se connecter, en attendant Keycloak (F-05, D10).
/// Double verrou : le réglage « Demo:Actif » ET l'environnement Development. Hors Development, l'API refuse de démarrer.
/// </summary>
public static class ModeDemo
{
    public const string Schema = "Demo";
    public const string EnteteProfil = "X-Demo-Profil";

    public static bool AjouterModeDemo(this WebApplicationBuilder builder)
    {
        if (!builder.Configuration.GetValue<bool>("Demo:Actif"))
        {
            return false;
        }

        if (!builder.Environment.IsDevelopment())
        {
            throw new InvalidOperationException("Demo:Actif supprime la connexion : interdit hors de l'environnement Development.");
        }

        builder.Services.AddAuthentication(o =>
        {
            o.DefaultScheme = Schema;
            o.DefaultAuthenticateScheme = Schema;
            o.DefaultChallengeScheme = Schema;
        }).AddScheme<AuthenticationSchemeOptions, AuthentificationDemo>(Schema, _ => { });
        return true;
    }
}

/// <summary>Traduit l'en-tête du profil choisi en claims identiques à ceux du futur jeton OIDC.</summary>
public sealed class AuthentificationDemo(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(ModeDemo.EnteteProfil, out var role))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var profil = ProfilDemo.Tous.SingleOrDefault(p => p.Role == role.ToString());
        if (profil is null)
        {
            return Task.FromResult(AuthenticateResult.Fail("Profil de démonstration inconnu."));
        }

        Claim[] claims =
        [
            new(ClaimsKd.Utilisateur, profil.UtilisateurId.ToString()),
            new(ClaimsKd.Session, $"demo-{profil.Role}"),
            .. profil.Societes.Select(s => new Claim(ClaimsKd.Societe, s.ToString())),
            .. profil.Permissions.Select(p => new Claim(ClaimsKd.Permission, p)),
        ];
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, ModeDemo.Schema));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, ModeDemo.Schema)));
    }
}
