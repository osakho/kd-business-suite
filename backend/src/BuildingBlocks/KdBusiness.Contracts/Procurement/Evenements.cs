namespace KdBusiness.Contracts.Procurement;

/// <summary>
/// Publié (outbox) quand des marchandises sont réceptionnées. Le module Stock en fait des entrées d'achat :
/// l'achat n'écrit jamais lui-même dans le schéma du stock (un module n'écrit que dans son schéma).
/// </summary>
public sealed record ReceptionEnregistreeIntegration(
    Guid ReceptionId,
    Guid SocieteId,
    Guid SiteId,
    string Numero,
    Guid RecuParId,
    string CorrelationId,
    IReadOnlyList<LigneReceptionIntegration> Lignes) : EvenementIntegration;

/// <param name="Quantite">En unité de base de l'article.</param>
/// <param name="CoutUnitaire">Prix d'achat unitaire de la commande, en devise de la société.</param>
public sealed record LigneReceptionIntegration(Guid ArticleId, decimal Quantite, decimal CoutUnitaire);
