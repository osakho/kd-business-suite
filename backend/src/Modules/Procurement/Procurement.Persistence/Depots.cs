using KdBusiness.Contracts.Procurement;
using KdBusiness.Procurement.Application;
using KdBusiness.Procurement.Domain;
using Microsoft.EntityFrameworkCore;

namespace KdBusiness.Procurement.Persistence;

internal sealed class DepotAchats(ProcurementDbContext db) : IDepotAchats
{
    public Task<bool> CodeFournisseurExisteAsync(Guid societeId, string code, CancellationToken ct) => db.Fournisseurs.AnyAsync(f => f.SocieteId == societeId && f.Code == code, ct);

    public Task<Fournisseur?> TrouverFournisseurAsync(Guid societeId, Guid id, CancellationToken ct) => db.Fournisseurs.FirstOrDefaultAsync(f => f.SocieteId == societeId && f.Id == id, ct);

    public async Task<IReadOnlyList<Fournisseur>> ListerFournisseursAsync(Guid societeId, CancellationToken ct)
        => await db.Fournisseurs.AsNoTracking().Where(f => f.SocieteId == societeId).OrderBy(f => f.Code).ToListAsync(ct);

    public Task<BonCommande?> TrouverBonCommandeAsync(Guid societeId, Guid id, CancellationToken ct)
        => db.BonsCommande.Include(b => b.Lignes).FirstOrDefaultAsync(b => b.SocieteId == societeId && b.Id == id, ct);

    public async Task<IReadOnlyList<BonCommande>> ListerBonsCommandeAsync(Guid societeId, CancellationToken ct)
        => await db.BonsCommande.AsNoTracking().Include(b => b.Lignes).Where(b => b.SocieteId == societeId).OrderByDescending(b => b.CreeLeUtc).Take(200).ToListAsync(ct);

    public async Task<IReadOnlyList<Guid>> ReceptionnairesAsync(Guid bonCommandeId, CancellationToken ct)
        => await db.Receptions.Where(r => r.BonCommandeId == bonCommandeId).Select(r => r.RecuParId).Distinct().ToListAsync(ct);

    public async Task<IReadOnlyDictionary<Guid, decimal>> QuantitesFactureesAsync(Guid bonCommandeId, CancellationToken ct)
        => await db.Factures.Where(f => f.BonCommandeId == bonCommandeId)
            .SelectMany(f => f.Lignes)
            .GroupBy(l => l.LigneBonCommandeId)
            .Select(g => new { g.Key, Quantite = g.Sum(l => l.Quantite) })
            .ToDictionaryAsync(x => x.Key, x => x.Quantite, ct);

    public Task<bool> FactureExisteAsync(Guid fournisseurId, string numeroFournisseur, CancellationToken ct)
        => db.Factures.AnyAsync(f => f.FournisseurId == fournisseurId && f.NumeroFournisseur == numeroFournisseur, ct);

    public Task<FactureFournisseur?> TrouverFactureAsync(Guid societeId, Guid id, CancellationToken ct)
        => db.Factures.Include(f => f.Lignes).FirstOrDefaultAsync(f => f.SocieteId == societeId && f.Id == id, ct);

    public void Ajouter(Fournisseur fournisseur) => db.Fournisseurs.Add(fournisseur);

    public void Ajouter(BonCommande bc) => db.BonsCommande.Add(bc);

    public void Ajouter(Reception reception) => db.Receptions.Add(reception);

    public void Ajouter(FactureFournisseur facture) => db.Factures.Add(facture);

    public void Publier(ReceptionEnregistreeIntegration evenement) => db.Publier(evenement);

    public Task EnregistrerAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
