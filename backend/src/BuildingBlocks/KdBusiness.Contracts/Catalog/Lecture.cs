namespace KdBusiness.Contracts.Catalog;

/// <summary>
/// Lecture publiée par le module Catalogue pour les autres modules (Stock, Ventes, Achats). Les autres modules ne
/// voient jamais les entités du catalogue : seulement ce résumé, figé au moment de la lecture.
/// </summary>
public interface ILectureArticles
{
    /// <summary>Article de la société, ou null s'il n'existe pas ou n'est pas visible (filtre société, RM-003).</summary>
    Task<ArticleResume?> TrouverAsync(Guid societeId, Guid articleId, CancellationToken ct);
}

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
