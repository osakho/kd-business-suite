using KdBusiness.Sales.Application;
using KdBusiness.Sales.Domain;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace KdBusiness.Sales.Persistence;

internal sealed class DepotVentes(SalesDbContext db) : IDepotVentes
{
    public Task<bool> CodeClientExisteAsync(Guid societeId, string code, CancellationToken ct) => db.Clients.AnyAsync(c => c.SocieteId == societeId && c.Code == code, ct);

    public Task<Client?> TrouverClientAsync(Guid societeId, Guid id, CancellationToken ct) => db.Clients.FirstOrDefaultAsync(c => c.SocieteId == societeId && c.Id == id, ct);

    public async Task<IReadOnlyList<Client>> ListerClientsAsync(Guid societeId, string? recherche, CancellationToken ct)
    {
        var requete = db.Clients.AsNoTracking().Where(c => c.SocieteId == societeId);
        if (!string.IsNullOrWhiteSpace(recherche))
        {
            var r = recherche.Trim();
            requete = requete.Where(c => c.Code.Contains(r) || c.Nom.Contains(r) || (c.Telephone != null && c.Telephone.Contains(r)));
        }

        return await requete.OrderBy(c => c.Nom).Take(200).ToListAsync(ct);
    }

    public Task<DerogationCredit?> TrouverDerogationAsync(Guid societeId, Guid id, CancellationToken ct)
        => db.Derogations.FirstOrDefaultAsync(d => d.SocieteId == societeId && d.Id == id, ct);

    public async Task<IReadOnlyList<DerogationCredit>> DerogationsActivesAsync(Guid societeId, Guid clientId, CancellationToken ct)
        => await db.Derogations.Where(d => d.SocieteId == societeId && d.ClientId == clientId && d.Statut == StatutDerogation.Accordee).ToListAsync(ct);

    public Task<decimal> EncoursCreditAsync(Guid societeId, Guid clientId, CancellationToken ct) => Task.FromResult(0m);

    public Task<SoldeProvision?> TrouverSoldeAsync(Guid societeId, Guid clientId, CancellationToken ct)
        => db.SoldesProvision.FirstOrDefaultAsync(s => s.SocieteId == societeId && s.ClientId == clientId, ct);

    public async Task<IReadOnlyList<MouvementProvision>> ListerMouvementsAsync(Guid societeId, Guid clientId, int max, CancellationToken ct)
        => await db.MouvementsProvision.AsNoTracking().Where(m => m.SocieteId == societeId && m.ClientId == clientId)
            .OrderByDescending(m => m.DateUtc).ThenByDescending(m => m.Id).Take(max).ToListAsync(ct);

    public Task<bool> DocumentDejaConsommeAsync(Guid societeId, string documentType, string documentReference, CancellationToken ct)
        => db.MouvementsProvision.AnyAsync(m => m.SocieteId == societeId && m.Type == TypeMouvementProvision.Consommation
            && m.DocumentType == documentType && m.DocumentReference == documentReference, ct);

    public async Task<IReadOnlyList<EcartProvision>> VerifierProjectionAsync(Guid societeId, CancellationToken ct)
    {
        var sommes = await db.MouvementsProvision.AsNoTracking().Where(m => m.SocieteId == societeId)
            .GroupBy(m => m.ClientId)
            .Select(g => new { ClientId = g.Key, Somme = g.Sum(m => m.Montant) })
            .ToDictionaryAsync(x => x.ClientId, x => x.Somme, ct);
        var soldes = await db.SoldesProvision.AsNoTracking().Where(s => s.SocieteId == societeId).ToDictionaryAsync(s => s.ClientId, s => s.Solde, ct);
        return sommes.Keys.Union(soldes.Keys)
            .Select(id => new EcartProvision(id, soldes.GetValueOrDefault(id), sommes.GetValueOrDefault(id)))
            .Where(e => e.Solde != e.SommeMouvements)
            .ToList();
    }

    public Task<DemandeRemboursementProvision?> TrouverDemandeAsync(Guid societeId, Guid id, CancellationToken ct)
        => db.DemandesRemboursement.FirstOrDefaultAsync(d => d.SocieteId == societeId && d.Id == id, ct);

    public async Task<IReadOnlyList<DemandeRemboursementProvision>> ListerDemandesAsync(Guid societeId, StatutRemboursement? statut, CancellationToken ct)
    {
        var requete = db.DemandesRemboursement.AsNoTracking().Where(d => d.SocieteId == societeId);
        if (statut is { } s)
        {
            requete = requete.Where(d => d.Statut == s);
        }

        return await requete.OrderByDescending(d => d.DemandeLeUtc).Take(200).ToListAsync(ct);
    }

    public void Ajouter(Client client) => db.Clients.Add(client);

    public void Ajouter(DerogationCredit derogation) => db.Derogations.Add(derogation);

    public void Ajouter(SoldeProvision solde) => db.SoldesProvision.Add(solde);

    public void Ajouter(MouvementProvision mouvement) => db.MouvementsProvision.Add(mouvement);

    public void Ajouter(DemandeRemboursementProvision demande) => db.DemandesRemboursement.Add(demande);

    public async Task EnregistrerAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            // Un autre a modifié le solde, la demande ou la dérogation entre notre lecture et notre écriture.
            throw new ConflitConcurrenceException("La ligne a été modifiée par une autre opération.", ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2627 or 2601 } sql
            && (sql.Message.Contains("SoldeProvision", StringComparison.Ordinal) || sql.Message.Contains("UX_MouvementProvision_Document", StringComparison.Ordinal)))
        {
            // Deux premiers dépôts simultanés créent le même solde, ou deux consommations de la même vente : on relit et on réessaie.
            throw new ConflitConcurrenceException("Une autre opération a écrit la même ligne.", ex);
        }
    }

    public void Reinitialiser() => db.ChangeTracker.Clear();
}
