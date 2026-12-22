namespace KdBusiness.Contracts.Configuration;

/// <summary>
/// Lecture des paramètres métier d'une société (valeur définie, sinon valeur proposée D1–D12). Permet à un module
/// de respecter un paramètre sans dépendre du module Configuration.
/// </summary>
public interface ILectureParametres
{
    Task<string> ValeurAsync(Guid societeId, string cle, CancellationToken ct);
}

/// <summary>Clés des paramètres publiées pour les autres modules.</summary>
public static class ClesParametres
{
    /// <summary>RM-106 : stock négatif interdit sauf paramétrage explicite par société (« true »).</summary>
    public const string StockNegatifAutorise = "stock.negatif.autorise";

    /// <summary>RM-202 : écart de prix toléré (en %) entre facture et bon de commande.</summary>
    public const string ToleranceRapprochementPrix = "achats.rapprochement.tolerance.prix";

    /// <summary>RM-504 : au-delà de ce montant, seul le PDG valide un remboursement de provision (matrice : 50 000).</summary>
    public const string SeuilPdgRemboursementProvision = "provisions.remboursement.seuil.pdg";

    /// <summary>RM-501 : durée de validité (heures) d'une dérogation de crédit accordée par le PDG.</summary>
    public const string ValiditeDerogationCreditHeures = "credit.derogation.validite.heures";
}
