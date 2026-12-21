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
