namespace KdBusiness.Contracts.Inventory;

/// <summary>
/// Publié pour chaque mouvement de stock (outbox). Consommateurs prévus : comptabilité (phase 4), alertes de seuil (V-05),
/// tableau de bord. Quantité signée, en unité de base.
/// </summary>
public sealed record MouvementStockEnregistreIntegration(
    Guid MouvementId,
    Guid SocieteId,
    Guid ArticleId,
    Guid SiteId,
    string Type,
    decimal Quantite,
    decimal CoutUnitaire,
    decimal SoldeApres) : EvenementIntegration;

/// <summary>
/// Sortie de stock d'une vente, appelée par le module Ventes au moment de la finalisation (V-09). Synchrone, et non
/// par événement : la vente du dernier article doit être REFUSÉE si le stock manque (RM-106), pas découverte plus tard.
/// Idempotente par référence de vente : rappeler la sortie d'une vente déjà sortie renvoie les mêmes mouvements.
/// </summary>
public interface IStockVentes
{
    Task<IReadOnlyList<SortieVente>> SortirAsync(Guid societeId, Guid siteId, string referenceVente, IReadOnlyList<LigneSortieVente> lignes, Guid vendeurId,
        string motif, CancellationToken ct);

    /// <summary>Compensation si la vente n'a pas pu être enregistrée après la sortie : contrepassation tracée, idempotente.</summary>
    Task AnnulerSortieAsync(Guid societeId, string referenceVente, string motif, CancellationToken ct);

    /// <summary>
    /// Contrôle préalable à la création d'une vente : vrai si le site a assez de stock pour chaque ligne (ou si la société
    /// autorise le stock négatif). Indicatif : seule la sortie, à la finalisation, fait foi sous concurrence (RM-106).
    /// </summary>
    Task<IReadOnlyList<Guid>> ArticlesInsuffisantsAsync(Guid societeId, Guid siteId, IReadOnlyList<LigneSortieVente> lignes, CancellationToken ct);
}

/// <param name="QuantiteBase">En unité de base de l'article.</param>
public sealed record LigneSortieVente(Guid ArticleId, decimal QuantiteBase);

/// <param name="CoutUnitaire">Coût moyen pondéré au moment de la sortie : figé sur la ligne de vente pour la marge.</param>
public sealed record SortieVente(Guid ArticleId, Guid MouvementId, decimal QuantiteBase, decimal CoutUnitaire);
