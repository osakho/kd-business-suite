using KdBusiness.Contracts.Payments;
using KdBusiness.Payments.Application;
using KdBusiness.Payments.Domain;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace KdBusiness.Payments.Persistence;

internal sealed class DepotPaiements(PaymentsDbContext db) : IDepotPaiements
{
    public Task<Encaissement?> TrouverAsync(Guid societeId, Guid id, CancellationToken ct) => db.Encaissements.FirstOrDefaultAsync(e => e.SocieteId == societeId && e.Id == id, ct);

    public Task<Encaissement?> TrouverParReferenceAsync(Guid societeId, MoyenPaiement fournisseur, string referenceExterne, CancellationToken ct)
        => db.Encaissements.FirstOrDefaultAsync(e => e.SocieteId == societeId && e.Moyen == fournisseur && e.ReferenceExterne == referenceExterne, ct);

    public async Task<IReadOnlyList<Encaissement>> ListerAsync(Guid societeId, string? documentReference, CancellationToken ct)
    {
        var requete = db.Encaissements.AsNoTracking().Where(e => e.SocieteId == societeId);
        if (!string.IsNullOrWhiteSpace(documentReference))
        {
            requete = requete.Where(e => e.DocumentReference == documentReference);
        }

        return await requete.OrderByDescending(e => e.CreeLeUtc).Take(200).ToListAsync(ct);
    }

    public Task<bool> NotificationDejaRecueAsync(MoyenPaiement fournisseur, string idNotification, CancellationToken ct)
    {
        var nom = fournisseur.ToString();
        return db.Notifications.AnyAsync(n => n.Fournisseur == nom && n.IdNotification == idNotification && n.SignatureValide, ct);
    }

    public void Ajouter(Encaissement encaissement) => db.Encaissements.Add(encaissement);

    public void Ajouter(NotificationPasserelle notification) => db.Notifications.Add(notification);

    public void Publier(EncaissementConfirmeIntegration evenement) => db.Publier(evenement);

    public async Task EnregistrerAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConflitConcurrenceException("L'encaissement a été modifié par une autre opération.", ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2627 or 2601 } sql && sql.Message.Contains("UX_NotificationPasserelle_Id", StringComparison.Ordinal))
        {
            throw new NotificationDejaRecueException("Notification déjà reçue.", ex);
        }
    }

    public void Reinitialiser() => db.ChangeTracker.Clear();
}

internal sealed class LectureEncaissements(PaymentsDbContext db) : ILectureEncaissements
{
    public Task<EncaissementResume?> TrouverAsync(Guid societeId, Guid encaissementId, CancellationToken ct)
        => db.Encaissements.AsNoTracking().Where(e => e.SocieteId == societeId && e.Id == encaissementId)
            .Select(e => new EncaissementResume(e.Id, e.Numero, e.Moyen.ToString(), e.Montant, e.Devise, e.Statut.ToString(), e.DocumentType, e.DocumentReference))
            .FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<EncaissementResume>> DuDocumentAsync(Guid societeId, string documentType, string documentReference, CancellationToken ct)
        => await db.Encaissements.AsNoTracking().Where(e => e.SocieteId == societeId && e.DocumentType == documentType && e.DocumentReference == documentReference)
            .Select(e => new EncaissementResume(e.Id, e.Numero, e.Moyen.ToString(), e.Montant, e.Devise, e.Statut.ToString(), e.DocumentType, e.DocumentReference))
            .ToListAsync(ct);
}
