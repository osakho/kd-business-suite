namespace KdBusiness.Contracts.Payments;

/// <summary>
/// Publié (outbox) une seule fois par encaissement, au moment où l'argent est établi comme reçu (RM-307). Les ventes
/// (POS, V-09) et la trésorerie (phase 4) s'y abonneront ; aucune ne lit les tables du schéma payments.
/// </summary>
public sealed record EncaissementConfirmeIntegration(
    Guid EncaissementId,
    Guid SocieteId,
    string Numero,
    string Moyen,
    decimal Montant,
    string Devise,
    string? DocumentType,
    string? DocumentReference,
    string? ReferenceExterne,
    string Source) : EvenementIntegration;

/// <summary>Lecture d'un encaissement par un autre module (ex. le POS vérifie qu'un paiement mobile est confirmé avant de valider la vente).</summary>
public interface ILectureEncaissements
{
    Task<EncaissementResume?> TrouverAsync(Guid societeId, Guid encaissementId, CancellationToken ct);

    /// <summary>Encaissements rattachés à un document (ex. le numéro d'une vente), quel que soit leur statut.</summary>
    Task<IReadOnlyList<EncaissementResume>> DuDocumentAsync(Guid societeId, string documentType, string documentReference, CancellationToken ct);
}

public sealed record EncaissementResume(Guid Id, string Numero, string Moyen, decimal Montant, string Devise, string Statut, string? DocumentType, string? DocumentReference);
