namespace KdBusiness.Contracts.Configuration;

/// <summary>
/// Numérotation unique, continue, par société, type de document et exercice (RM-901, décision D8).
/// Exemple : KDM-FAC-2027-000123. Sûr sous concurrence.
/// </summary>
public interface INumeroteurDocuments
{
    Task<string> ProchainNumeroAsync(Guid societeId, string codeSociete, string typeDocument, int exercice, CancellationToken ct);
}
