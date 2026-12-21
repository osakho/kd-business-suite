using KdBusiness.Catalog.Domain;
using KdBusiness.SharedKernel;

namespace KdBusiness.Catalog.Application;

/// <summary>Port de persistance du module Catalogue (implémenté dans Catalog.Persistence).</summary>
public interface IDepotCatalogue
{
    Task<bool> UniteExisteAsync(string code, CancellationToken ct);
    Task<IReadOnlyList<UniteDto>> ListerUnitesAsync(CancellationToken ct);
    Task<bool> CategorieExisteAsync(Guid societeId, Guid categorieId, CancellationToken ct);
    Task<IReadOnlyList<CategorieDto>> ListerCategoriesAsync(Guid societeId, CancellationToken ct);
    Task<bool> SkuExisteAsync(Guid societeId, string sku, CancellationToken ct);

    /// <summary>Article avec ses conversions et son historique de prix (agrégat complet).</summary>
    Task<Article?> TrouverArticleAsync(Guid societeId, Guid articleId, CancellationToken ct);
    Task<IReadOnlyList<ArticleDto>> ListerArticlesAsync(Guid societeId, string? recherche, CancellationToken ct);
    void Ajouter(Categorie categorie);
    void Ajouter(Article article);
    Task EnregistrerAsync(CancellationToken ct);
}

public sealed record UniteDto(string Code, string Libelle);

public sealed record CategorieDto(Guid Id, Guid SocieteId, Guid? ParentId, string Libelle);

public sealed record ConversionDto(string Unite, decimal FacteurVersBase);

public sealed record PrixDto(Guid Id, string Type, decimal Valeur, string Devise, DateTime DebutUtc, DateTime? FinUtc, Guid? DefiniParId);

public sealed record ArticleDto(
    Guid Id,
    Guid SocieteId,
    string Sku,
    string? CodeBarres,
    string Designation,
    Guid? CategorieId,
    string UniteBase,
    decimal? SeuilAlerte,
    decimal? SeuilCritique,
    decimal TauxTaxe,
    string Statut,
    IReadOnlyList<ConversionDto> Conversions,
    IReadOnlyList<PrixDto> PrixEnVigueur);

public sealed record CreerCategorieCommande(Guid SocieteId, string Libelle, Guid? ParentId);

public sealed record CreerArticleCommande(
    Guid SocieteId,
    string Sku,
    string Designation,
    string UniteBase,
    Guid? CategorieId,
    string? CodeBarres,
    decimal TauxTaxe,
    decimal? SeuilAlerte,
    decimal? SeuilCritique,
    IReadOnlyList<ConversionDto>? Conversions);

public sealed record DefinirPrixCommande(Guid SocieteId, Guid ArticleId, TypePrix Type, decimal Valeur, string? Devise, DateTime? DebutUtc);

/// <summary>Cas d'utilisation du catalogue (V-01). Pas de MediatR : de simples méthodes, lisibles et testables.</summary>
public sealed class ServiceCatalogue(IDepotCatalogue depot, IContexteExecution contexte, IHorloge horloge)
{
    public Task<IReadOnlyList<UniteDto>> ListerUnitesAsync(CancellationToken ct) => depot.ListerUnitesAsync(ct);

    public async Task<Resultat<IReadOnlyList<CategorieDto>>> ListerCategoriesAsync(Guid societeId, CancellationToken ct)
        => SocieteVisible(societeId) ? Resultat<IReadOnlyList<CategorieDto>>.Succes(await depot.ListerCategoriesAsync(societeId, ct)) : Erreur.Introuvable("Société");

    public async Task<Resultat<CategorieDto>> CreerCategorieAsync(CreerCategorieCommande commande, CancellationToken ct)
    {
        if (!SocieteVisible(commande.SocieteId))
        {
            return Erreur.Introuvable("Société");
        }

        if (commande.ParentId is { } parent && !await depot.CategorieExisteAsync(commande.SocieteId, parent, ct))
        {
            return Erreur.Validation("Catégorie parente introuvable.");
        }

        var categorie = new Categorie(commande.SocieteId, commande.Libelle, commande.ParentId);
        depot.Ajouter(categorie);
        await depot.EnregistrerAsync(ct);
        return new CategorieDto(categorie.Id, categorie.SocieteId, categorie.ParentId, categorie.Libelle);
    }

    public async Task<Resultat<IReadOnlyList<ArticleDto>>> ListerArticlesAsync(Guid societeId, string? recherche, CancellationToken ct)
        => SocieteVisible(societeId) ? Resultat<IReadOnlyList<ArticleDto>>.Succes(await depot.ListerArticlesAsync(societeId, recherche, ct)) : Erreur.Introuvable("Société");

    public async Task<Resultat<ArticleDto>> TrouverArticleAsync(Guid societeId, Guid articleId, CancellationToken ct)
        => await depot.TrouverArticleAsync(societeId, articleId, ct) is { } article ? VersDto(article, horloge.MaintenantUtc.UtcDateTime) : Erreur.Introuvable("Article");

    public async Task<Resultat<ArticleDto>> CreerArticleAsync(CreerArticleCommande c, CancellationToken ct)
    {
        if (!SocieteVisible(c.SocieteId))
        {
            return Erreur.Introuvable("Société");
        }

        if (!await depot.UniteExisteAsync(c.UniteBase.Trim().ToUpperInvariant(), ct))
        {
            return Erreur.Validation($"Unité de base inconnue : « {c.UniteBase} ».");
        }

        if (c.CategorieId is { } categorie && !await depot.CategorieExisteAsync(c.SocieteId, categorie, ct))
        {
            return Erreur.Validation("Catégorie introuvable.");
        }

        if (await depot.SkuExisteAsync(c.SocieteId, c.Sku.Trim().ToUpperInvariant(), ct))
        {
            return Erreur.Conflit($"Le SKU « {c.Sku} » existe déjà dans cette société.");
        }

        var article = Article.Creer(c.SocieteId, c.Sku, c.Designation, c.UniteBase, c.CategorieId, c.CodeBarres, c.TauxTaxe);
        article.DefinirSeuils(c.SeuilAlerte, c.SeuilCritique);
        foreach (var conversion in c.Conversions ?? [])
        {
            if (!await depot.UniteExisteAsync(conversion.Unite.Trim().ToUpperInvariant(), ct))
            {
                return Erreur.Validation($"Unité inconnue : « {conversion.Unite} ».");
            }

            article.DefinirConversion(conversion.Unite, conversion.FacteurVersBase);
        }

        depot.Ajouter(article);
        await depot.EnregistrerAsync(ct);
        return VersDto(article, horloge.MaintenantUtc.UtcDateTime);
    }

    public async Task<Resultat<ArticleDto>> DefinirConversionAsync(Guid societeId, Guid articleId, ConversionDto conversion, CancellationToken ct)
    {
        var article = await depot.TrouverArticleAsync(societeId, articleId, ct);
        if (article is null)
        {
            return Erreur.Introuvable("Article");
        }

        if (!await depot.UniteExisteAsync(conversion.Unite.Trim().ToUpperInvariant(), ct))
        {
            return Erreur.Validation($"Unité inconnue : « {conversion.Unite} ».");
        }

        article.DefinirConversion(conversion.Unite, conversion.FacteurVersBase);
        await depot.EnregistrerAsync(ct);
        return VersDto(article, horloge.MaintenantUtc.UtcDateTime);
    }

    /// <summary>
    /// Fixe un nouveau prix (historisé). Le motif vient de l'en-tête X-Motif (RM-001). La validation d'une baisse de prix
    /// de vente &gt; 15 % par la direction (matrice des validations) sera branchée sur le moteur de validation (F-11).
    /// </summary>
    public async Task<Resultat<ArticleDto>> DefinirPrixAsync(DefinirPrixCommande c, CancellationToken ct)
    {
        var article = await depot.TrouverArticleAsync(c.SocieteId, c.ArticleId, ct);
        if (article is null)
        {
            return Erreur.Introuvable("Article");
        }

        var maintenant = horloge.MaintenantUtc.UtcDateTime;
        var debut = c.DebutUtc?.ToUniversalTime() ?? maintenant;
        if (debut < maintenant.AddMinutes(-1))
        {
            return Erreur.Validation("Un prix ne peut pas être fixé dans le passé : l'historique ne se réécrit pas.");
        }

        article.DefinirPrix(c.Type, new Montant(c.Valeur, new Devise(c.Devise ?? Devise.MRU.Code)), TronquerMs(debut), contexte.UtilisateurId, contexte.Motif);
        await depot.EnregistrerAsync(ct);
        return VersDto(article, maintenant);
    }

    public async Task<Resultat<IReadOnlyList<PrixDto>>> HistoriquePrixAsync(Guid societeId, Guid articleId, CancellationToken ct)
        => await depot.TrouverArticleAsync(societeId, articleId, ct) is { } article
            ? Resultat<IReadOnlyList<PrixDto>>.Succes(article.Prix.OrderBy(p => p.Type).ThenByDescending(p => p.DebutUtc).Select(VersDto).ToList())
            : Erreur.Introuvable("Article");

    private bool SocieteVisible(Guid societeId) => contexte.SocietesAutorisees.Contains(societeId);

    private static DateTime TronquerMs(DateTime d) => new(d.Ticks - (d.Ticks % TimeSpan.TicksPerMillisecond), DateTimeKind.Utc);

    public static ArticleDto VersDto(Article a, DateTime instantUtc) => new(
        a.Id, a.SocieteId, a.Sku, a.CodeBarres, a.Designation, a.CategorieId, a.UniteBase, a.SeuilAlerte, a.SeuilCritique, a.TauxTaxe, a.Statut.ToString(),
        a.Conversions.OrderBy(c => c.Unite).Select(c => new ConversionDto(c.Unite, c.FacteurVersBase)).ToList(),
        Enum.GetValues<TypePrix>().Select(t => a.PrixA(t, instantUtc)).OfType<PrixArticle>().Select(VersDto).ToList());

    private static PrixDto VersDto(PrixArticle p) => new(p.Id, p.Type.ToString(), p.Valeur, p.Devise, p.DebutUtc, p.FinUtc, p.DefiniParId);
}
