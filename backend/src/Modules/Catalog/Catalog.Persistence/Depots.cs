using KdBusiness.Catalog.Application;
using KdBusiness.Catalog.Domain;
using KdBusiness.Contracts.Catalog;
using KdBusiness.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace KdBusiness.Catalog.Persistence;

internal sealed class DepotCatalogue(CatalogDbContext db, IHorloge horloge) : IDepotCatalogue
{
    public Task<bool> UniteExisteAsync(string code, CancellationToken ct) => db.Unites.AnyAsync(u => u.Code == code, ct);

    public async Task<IReadOnlyList<UniteDto>> ListerUnitesAsync(CancellationToken ct)
        => await db.Unites.AsNoTracking().OrderBy(u => u.Code).Select(u => new UniteDto(u.Code, u.Libelle)).ToListAsync(ct);

    public Task<bool> CategorieExisteAsync(Guid societeId, Guid categorieId, CancellationToken ct)
        => db.Categories.AnyAsync(c => c.SocieteId == societeId && c.Id == categorieId, ct);

    public async Task<IReadOnlyList<CategorieDto>> ListerCategoriesAsync(Guid societeId, CancellationToken ct) => await db.Categories.AsNoTracking()
        .Where(c => c.SocieteId == societeId)
        .OrderBy(c => c.Libelle)
        .Select(c => new CategorieDto(c.Id, c.SocieteId, c.ParentId, c.Libelle))
        .ToListAsync(ct);

    public Task<bool> SkuExisteAsync(Guid societeId, string sku, CancellationToken ct) => db.Articles.AnyAsync(a => a.SocieteId == societeId && a.Sku == sku, ct);

    public Task<Article?> TrouverArticleAsync(Guid societeId, Guid articleId, CancellationToken ct) => db.Articles
        .Include(a => a.Conversions)
        .Include(a => a.Prix)
        .AsSplitQuery()
        .FirstOrDefaultAsync(a => a.SocieteId == societeId && a.Id == articleId, ct);

    public async Task<IReadOnlyList<ArticleDto>> ListerArticlesAsync(Guid societeId, string? recherche, CancellationToken ct)
    {
        var maintenant = horloge.MaintenantUtc.UtcDateTime;
        var requete = db.Articles.AsNoTracking().Include(a => a.Conversions).Include(a => a.Prix.Where(p => p.FinUtc == null || p.FinUtc > maintenant)).AsSplitQuery()
            .Where(a => a.SocieteId == societeId);
        if (!string.IsNullOrWhiteSpace(recherche))
        {
            var terme = recherche.Trim();
            requete = requete.Where(a => a.Sku.Contains(terme) || a.Designation.Contains(terme) || a.CodeBarres == terme);
        }

        var articles = await requete.OrderBy(a => a.Sku).Take(200).ToListAsync(ct);
        return articles.Select(a => ServiceCatalogue.VersDto(a, maintenant)).ToList();
    }

    public void Ajouter(Categorie categorie) => db.Categories.Add(categorie);

    public void Ajouter(Article article) => db.Articles.Add(article);

    public Task EnregistrerAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

/// <summary>Lecture publiée aux autres modules (contrat <see cref="ILectureArticles"/>).</summary>
internal sealed class LectureArticles(CatalogDbContext db) : ILectureArticles
{
    public async Task<ArticleResume?> TrouverAsync(Guid societeId, Guid articleId, CancellationToken ct)
    {
        var a = await db.Articles.AsNoTracking().Include(x => x.Conversions)
            .FirstOrDefaultAsync(x => x.SocieteId == societeId && x.Id == articleId, ct);
        if (a is null)
        {
            return null;
        }

        var conversions = a.Conversions.ToDictionary(c => c.Unite, c => c.FacteurVersBase, StringComparer.Ordinal);
        conversions[a.UniteBase] = 1m;
        return new ArticleResume(a.Id, a.SocieteId, a.Sku, a.Designation, a.UniteBase, a.Statut == StatutArticle.Actif, a.SeuilAlerte, a.SeuilCritique, conversions);
    }

    public async Task<PrixVente?> PrixAsync(Guid societeId, Guid articleId, string typePrix, DateTime instantUtc, CancellationToken ct)
    {
        if (!Enum.TryParse<TypePrix>(typePrix, out var type))
        {
            return null;
        }

        var a = await db.Articles.AsNoTracking().Include(x => x.Prix).FirstOrDefaultAsync(x => x.SocieteId == societeId && x.Id == articleId, ct);
        return a?.PrixA(type, instantUtc) is { } p ? new PrixVente(p.Valeur, p.Devise, a.TauxTaxe) : null;
    }
}
