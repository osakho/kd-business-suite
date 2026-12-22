using KdBusiness.Infrastructure.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Options;

namespace KdBusiness.Infrastructure.Web;

/// <summary>
/// Autorisation par permission « ressource.action » (ADR-0005), pas par rôle. Une policy « perm:ventes.annuler »
/// est fabriquée à la volée : pas besoin de déclarer 200 policies à la main.
/// </summary>
public sealed class FournisseurPoliciesPermission(IOptions<AuthorizationOptions> options) : DefaultAuthorizationPolicyProvider(options)
{
    public const string Prefixe = "perm:";

    public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (policyName.StartsWith(Prefixe, StringComparison.Ordinal))
        {
            return new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .RequireClaim(ClaimsKd.Permission, policyName[Prefixe.Length..])
                .Build();
        }

        return await base.GetPolicyAsync(policyName);
    }
}

public static class ExtensionsPermissions
{
    /// <summary>Exige une permission sur l'endpoint. Tout endpoint sans exigence fait échouer Architecture/Integration tests.</summary>
    public static TBuilder ExigerPermission<TBuilder>(this TBuilder builder, string permission) where TBuilder : IEndpointConventionBuilder
        => builder.RequireAuthorization(FournisseurPoliciesPermission.Prefixe + permission);
}

/// <summary>
/// Marque un endpoint appelé par une MACHINE externe (webhook d'un fournisseur de paiement) : pas de jeton
/// utilisateur, donc pas de permission, mais une signature vérifiée sur chaque requête. Seule exception admise par
/// le test « tout endpoint exige une permission », et elle se voit dans le code.
/// </summary>
public sealed class WebhookSigneMetadata;

public static class ExtensionsWebhook
{
    public static TBuilder AutoriserWebhookSigne<TBuilder>(this TBuilder builder) where TBuilder : IEndpointConventionBuilder
        => builder.AllowAnonymous().WithMetadata(new WebhookSigneMetadata());
}
