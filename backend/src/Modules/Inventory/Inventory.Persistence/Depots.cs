using KdBusiness.Contracts;
using KdBusiness.Contracts.Inventory;
using KdBusiness.Contracts.Procurement;
using KdBusiness.Infrastructure.Web;
using KdBusiness.SharedKernel;
using KdBusiness.Inventory.Application;
using KdBusiness.Inventory.Domain;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace KdBusiness.Inventory.Persistence;

internal sealed class DepotStock(InventoryDbContext db) : IDepotStock
{
    public Task<SoldeStock?> TrouverSoldeAsync(Guid societeId, Guid articleId, Guid siteId, CancellationToken ct)
        => db.Soldes.FirstOrDefaultAsync(s => s.SocieteId == societeId && s.ArticleId == articleId && s.SiteId == siteId, ct);

    public Task<MouvementStock?> TrouverMouvementAsync(Guid societeId, Guid mouvementId, CancellationToken ct)
        => db.Mouvements.AsNoTracking().FirstOrDefaultAsync(m => m.SocieteId == societeId && m.Id == mouvementId, ct);

    public Task<bool> EstContrepasseAsync(Guid mouvementId, CancellationToken ct)
        => db.Mouvements.AnyAsync(m => m.Type == TypeMouvement.Contrepassation && m.MouvementLieId == mouvementId, ct);

    public async Task<IReadOnlyList<MouvementStock>> MouvementsDuDocumentAsync(Guid societeId, string documentType, string documentReference, CancellationToken ct)
        => await db.Mouvements.AsNoTracking().Where(m => m.SocieteId == societeId && m.DocumentType == documentType && m.DocumentReference == documentReference).ToListAsync(ct);

    public Task<bool> DocumentDejaMouvementeAsync(Guid societeId, string documentType, string documentReference, CancellationToken ct)
        => db.Mouvements.AnyAsync(m => m.SocieteId == societeId && m.DocumentType == documentType && m.DocumentReference == documentReference, ct);

    public async Task<IReadOnlyList<SoldeDto>> ListerSoldesAsync(Guid societeId, Guid? siteId, Guid? articleId, CancellationToken ct)
    {
        var requete = db.Soldes.AsNoTracking().Where(s => s.SocieteId == societeId);
        if (siteId is { } site)
        {
            requete = requete.Where(s => s.SiteId == site);
        }

        if (articleId is { } article)
        {
            requete = requete.Where(s => s.ArticleId == article);
        }

        return await requete.OrderBy(s => s.ArticleId).ThenBy(s => s.SiteId)
            .Select(s => new SoldeDto(s.ArticleId, s.SiteId, s.Quantite, s.CoutMoyenPondere, s.DernierMouvementUtc))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<MouvementDto>> ListerMouvementsAsync(Guid societeId, Guid articleId, Guid? siteId, int max, CancellationToken ct)
    {
        var requete = db.Mouvements.AsNoTracking().Where(m => m.SocieteId == societeId && m.ArticleId == articleId);
        if (siteId is { } site)
        {
            requete = requete.Where(m => m.SiteId == site);
        }

        var mouvements = await requete.OrderByDescending(m => m.DateUtc).ThenByDescending(m => m.Id).Take(max).ToListAsync(ct);
        return mouvements.Select(MouvementDto.De).ToList();
    }

    public async Task<IReadOnlyList<EcartProjection>> VerifierProjectionAsync(Guid societeId, CancellationToken ct)
    {
        var sommes = await db.Mouvements.AsNoTracking().Where(m => m.SocieteId == societeId)
            .GroupBy(m => new { m.ArticleId, m.SiteId })
            .Select(g => new { g.Key.ArticleId, g.Key.SiteId, Somme = g.Sum(m => m.Quantite) })
            .ToListAsync(ct);
        var soldes = await db.Soldes.AsNoTracking().Where(s => s.SocieteId == societeId)
            .ToDictionaryAsync(s => (s.ArticleId, s.SiteId), s => s.Quantite, ct);

        var ecarts = sommes
            .Select(s => new EcartProjection(s.ArticleId, s.SiteId, soldes.GetValueOrDefault((s.ArticleId, s.SiteId)), s.Somme))
            .Where(e => e.QuantiteSolde != e.SommeMouvements)
            .ToList();
        var sansMouvement = soldes.Where(kv => kv.Value != 0m && !sommes.Any(s => s.ArticleId == kv.Key.ArticleId && s.SiteId == kv.Key.SiteId))
            .Select(kv => new EcartProjection(kv.Key.ArticleId, kv.Key.SiteId, kv.Value, 0m));
        return [.. ecarts, .. sansMouvement];
    }

    public void Ajouter(SoldeStock solde) => db.Soldes.Add(solde);

    public void Ajouter(MouvementStock mouvement) => db.Mouvements.Add(mouvement);

    public void Publier(MouvementStockEnregistreIntegration evenement) => db.Publier(evenement);

    public async Task EnregistrerAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            // Un autre a modifié le solde entre notre lecture et notre écriture (version de ligne différente).
            throw new ConflitConcurrenceException("Le solde a été modifié par une autre opération.", ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2627 or 2601 } sql
            && (sql.Message.Contains("SoldeStock", StringComparison.Ordinal) || sql.Message.Contains("UX_MouvementStock_Source", StringComparison.Ordinal)))
        {
            // Deux premières entrées simultanées ont voulu créer le même solde : la seconde réessaie en le relisant.
            throw new ConflitConcurrenceException("Le solde a été créé par une autre opération.", ex);
        }
    }

    public void Reinitialiser() => db.ChangeTracker.Clear();
}

/// <summary>
/// Réception (module Achats) → entrées de stock. Exécuté par l'outbox sous un contexte système limité à la société
/// de la réception : jamais de contournement du filtre société ni de la RLS.
/// </summary>
internal sealed class GestionnaireReceptionEnregistree(IServiceProvider services) : IGestionnaireEvenement<ReceptionEnregistreeIntegration>
{
    public async Task TraiterAsync(ReceptionEnregistreeIntegration evenement, CancellationToken ct)
    {
        var contexte = new ContexteSysteme([evenement.SocieteId], "reception") { Motif = $"Réception {evenement.Numero}", CorrelationId = evenement.CorrelationId };
        await using var scope = services.CreerPorteeAvecContexte(contexte);
        await scope.ServiceProvider.GetRequiredService<ServiceStock>().EntrerReceptionAsync(evenement, ct);
    }
}

/// <summary>Implémentation du contrat publié <see cref="IStockVentes"/> : délègue au cas d'utilisation du stock.</summary>
internal sealed class StockVentes(ServiceStock stock) : IStockVentes
{
    public Task<IReadOnlyList<SortieVente>> SortirAsync(Guid societeId, Guid siteId, string referenceVente, IReadOnlyList<LigneSortieVente> lignes, Guid vendeurId,
        string motif, CancellationToken ct)
        => stock.SortirVenteAsync(societeId, siteId, referenceVente, lignes, vendeurId, motif, ct);

    public Task AnnulerSortieAsync(Guid societeId, string referenceVente, string motif, CancellationToken ct)
        => stock.AnnulerSortieVenteAsync(societeId, referenceVente, motif, ct);

    public Task<IReadOnlyList<Guid>> ArticlesInsuffisantsAsync(Guid societeId, Guid siteId, IReadOnlyList<LigneSortieVente> lignes, CancellationToken ct)
        => stock.ArticlesInsuffisantsAsync(societeId, siteId, lignes, ct);
}
