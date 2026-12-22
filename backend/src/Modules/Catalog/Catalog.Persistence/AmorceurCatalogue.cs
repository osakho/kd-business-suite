using KdBusiness.Catalog.Domain;
using KdBusiness.Infrastructure.Web;
using KdBusiness.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace KdBusiness.Catalog.Persistence;

/// <summary>
/// Amorce les unités de référence et les catégories proposées pour KD MARKET. Idempotent, et toujours par
/// SaveChanges (donc audité, RM-001) sous un contexte système explicite.
/// </summary>
public static class AmorceurCatalogue
{
    public static async Task AmorcerAsync(IServiceProvider services, Guid societeQuincaillerie, CancellationToken ct = default)
    {
        var contexte = new ContexteSysteme([societeQuincaillerie], "amorcage") { Motif = "Amorçage du catalogue (V-01)" };
        await using var scope = services.CreerPorteeAvecContexte(contexte);
        var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();

        var unitesExistantes = await db.Unites.Select(u => u.Code).ToListAsync(ct);
        db.Unites.AddRange(Unite.ParDefaut.Where(u => !unitesExistantes.Contains(u.Code)).Select(u => new Unite(u.Code, u.Libelle)));

        if (!await db.Categories.AnyAsync(c => c.SocieteId == societeQuincaillerie, ct))
        {
            db.Categories.AddRange(Categorie.LibellesParDefaut.Select(l => new Categorie(societeQuincaillerie, l)));
        }

        await db.SaveChangesAsync(ct);
    }
}
