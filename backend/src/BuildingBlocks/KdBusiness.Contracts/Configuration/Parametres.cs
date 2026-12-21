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
}
