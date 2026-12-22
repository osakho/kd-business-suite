namespace KdBusiness.Contracts.Catalog;

/// <summary>
/// Lecture publiée par le module Catalogue pour les autres modules (Stock, Ventes, Achats). Les autres modules ne
/// voient jamais les entités du catalogue : seulement ce résumé, figé au moment de la lecture.
/// </summary>
public interface ILectureArticles
{
    /// <summary>Article de la société, ou null s'il n'existe pas ou n'est pas visible (filtre société, RM-003).</summary>
    Task<ArticleResume?> TrouverAsync(Guid societeId, Guid articleId, CancellationToken ct);

    /// <summary>Prix de vente en vigueur à <paramref name="instantUtc"/> (« VenteDetail », « VenteGros »…), par unité de base ; null si aucun.</summary>
    Task<PrixVente?> PrixAsync(Guid societeId, Guid articleId, string typePrix, DateTime instantUtc, CancellationToken ct);
}

/// <param name="TauxTaxe">Taux de taxe de l'article en % (0 tant que D5, fiscalité, n'est pas tranchée).</param>
public sealed record PrixVente(decimal Valeur, string Devise, decimal TauxTaxe);

/// <param name="Conversions">Facteur vers l'unité de base, par code d'unité (RM-105). L'unité de base y figure avec 1.</param>
public sealed record ArticleResume(
    Guid Id,
    Guid SocieteId,
    string Sku,
    string Designation,
    string UniteBase,
    bool Actif,
    decimal? SeuilAlerte,
    decimal? SeuilCritique,
    IReadOnlyDictionary<string, decimal> Conversions)
{
    /// <summary>Convertit une quantité saisie dans une unité vers l'unité de base de l'article (RM-105).</summary>
    public decimal VersUniteBase(decimal quantite, string? unite)
    {
        var code = string.IsNullOrWhiteSpace(unite) ? UniteBase : unite.Trim().ToUpperInvariant();
        return Conversions.TryGetValue(code, out var facteur)
            ? quantite * facteur
            : throw new SharedKernel.RegleMetierException("RM-105", $"L'unité « {code} » n'a pas de conversion définie pour l'article {Sku}.");
    }
}
