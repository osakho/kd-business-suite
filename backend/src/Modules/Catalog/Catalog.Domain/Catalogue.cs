using KdBusiness.SharedKernel;

namespace KdBusiness.Catalog.Domain;

/// <summary>
/// Unité de mesure de référence (PCE, SAC, KG, T, M, M2, M3, L, CTN, PAL…). Donnée de référence commune au groupe :
/// pas de SocieteId, comme le groupe lui-même. Le code est la clé : il apparaît dans les saisies et les documents.
/// </summary>
public sealed class Unite
{
    private Unite() { Code = Libelle = string.Empty; }

    public Unite(string code, string libelle)
    {
        Code = Garde.NonVide(code, "Le code unité").ToUpperInvariant();
        Garde.Verifier(Code.Length <= 5, "RM-105", "Le code unité fait au plus 5 caractères.");
        Libelle = Garde.NonVide(libelle, "Le libellé de l'unité");
    }

    public string Code { get; private set; }
    public string Libelle { get; private set; }

    /// <summary>Unités proposées au démarrage (modèle de données §3).</summary>
    public static IReadOnlyList<Unite> ParDefaut { get; } =
    [
        new("PCE", "Pièce"), new("SAC", "Sac"), new("KG", "Kilogramme"), new("T", "Tonne"), new("M", "Mètre"),
        new("M2", "Mètre carré"), new("M3", "Mètre cube"), new("L", "Litre"), new("CTN", "Carton"), new("PAL", "Palette"),
        new("BAR", "Barre"),
    ];
}

/// <summary>Catégorie d'articles d'une société (quincaillerie, ciment, fers…), arborescente.</summary>
public sealed class Categorie : Entite, IEntiteSociete
{
    private Categorie() { Libelle = string.Empty; }

    public Categorie(Guid societeId, string libelle, Guid? parentId = null)
    {
        SocieteId = societeId;
        Libelle = Garde.NonVide(libelle, "Le libellé de la catégorie");
        ParentId = parentId;
    }

    public Guid SocieteId { get; private set; }
    public Guid? ParentId { get; private set; }
    public string Libelle { get; private set; }

    /// <summary>Catégories proposées pour KD MARKET (cahier §3).</summary>
    public static IReadOnlyList<string> LibellesParDefaut { get; } =
        ["Quincaillerie", "Ciment", "Fers", "Tôles", "Bois", "Peinture", "Plomberie", "Électricité", "Ameublement", "Outils"];
}

public enum StatutArticle { Actif, Suspendu, Archive }

/// <summary>Types de prix (modèle de données §3) : un prix courant par type, historisé.</summary>
public enum TypePrix { AchatReference, VenteDetail, VenteGros, VentePro }

/// <summary>
/// Article du catalogue. Racine d'agrégat : les conversions d'unités et l'historique des prix ne se modifient
/// qu'à travers lui, pour que les règles (RM-105, historisation) ne puissent pas être contournées.
/// La quantité en stock n'est PAS ici : elle est la somme des mouvements du module Stock (RM-101).
/// </summary>
public sealed class Article : RacineAgregat, IEntiteSociete
{
    private readonly List<ConversionUnite> _conversions = [];
    private readonly List<PrixArticle> _prix = [];

    private Article() { Sku = Designation = UniteBase = string.Empty; }

    private Article(Guid societeId, string sku, string designation, string uniteBase)
    {
        SocieteId = societeId;
        Sku = sku;
        Designation = designation;
        UniteBase = uniteBase;
        Statut = StatutArticle.Actif;
    }

    public Guid SocieteId { get; private set; }

    /// <summary>Référence interne, unique par société (ex. « FER-12 »).</summary>
    public string Sku { get; private set; }
    public string? CodeBarres { get; private set; }
    public string Designation { get; private set; }
    public Guid? CategorieId { get; private set; }

    /// <summary>Unité dans laquelle toutes les quantités de stock sont enregistrées (RM-105).</summary>
    public string UniteBase { get; private set; }

    /// <summary>Seuils d'alerte de stock en unité de base (RM-107, alertes livrées en V-05).</summary>
    public decimal? SeuilAlerte { get; private set; }
    public decimal? SeuilCritique { get; private set; }

    /// <summary>Taux de taxe en pourcentage (ex. 16 pour 16 %). Le régime fiscal reste à confirmer (D5).</summary>
    public decimal TauxTaxe { get; private set; }
    public StatutArticle Statut { get; private set; }

    public IReadOnlyCollection<ConversionUnite> Conversions => _conversions.AsReadOnly();
    public IReadOnlyCollection<PrixArticle> Prix => _prix.AsReadOnly();

    public static Article Creer(Guid societeId, string sku, string designation, string uniteBase, Guid? categorieId = null,
        string? codeBarres = null, decimal tauxTaxe = 0m)
    {
        var skuNormalise = Garde.NonVide(sku, "Le SKU").ToUpperInvariant();
        Garde.Verifier(skuNormalise.Length <= 40, "RM-000", "Le SKU fait au plus 40 caractères.");
        Garde.Verifier(tauxTaxe is >= 0m and <= 100m, "RM-005", "Le taux de taxe est un pourcentage entre 0 et 100.");
        var article = new Article(societeId, skuNormalise, Garde.NonVide(designation, "La désignation"), Garde.NonVide(uniteBase, "L'unité de base").ToUpperInvariant())
        {
            CategorieId = categorieId,
            CodeBarres = string.IsNullOrWhiteSpace(codeBarres) ? null : codeBarres.Trim(),
            TauxTaxe = tauxTaxe,
        };
        article.Lever(new ArticleCree(article.Id, societeId, article.Sku));
        return article;
    }

    public void DefinirSeuils(decimal? alerte, decimal? critique)
    {
        Garde.Verifier(alerte is null or >= 0m && critique is null or >= 0m, "RM-107", "Les seuils de stock ne peuvent pas être négatifs.");
        Garde.Verifier(alerte is null || critique is null || critique <= alerte, "RM-107", "Le seuil critique doit être inférieur ou égal au seuil d'alerte.");
        SeuilAlerte = alerte;
        SeuilCritique = critique;
    }

    /// <summary>
    /// RM-105 : « 1 tonne de fer Ø12 = N barres ». Le facteur convertit 1 unité saisie en unités de base.
    /// Changer un facteur n'altère pas l'historique : les mouvements passés sont déjà stockés en unité de base.
    /// </summary>
    public void DefinirConversion(string unite, decimal facteurVersBase)
    {
        var code = Garde.NonVide(unite, "L'unité").ToUpperInvariant();
        Garde.Verifier(code != UniteBase, "RM-105", "L'unité de base n'a pas de conversion (facteur 1 implicite).");
        Garde.Verifier(facteurVersBase > 0m, "RM-105", "Le facteur de conversion doit être strictement positif.");
        Garde.Verifier(decimal.Round(facteurVersBase, 6) == facteurVersBase, "RM-105", "Le facteur de conversion a au plus 6 décimales.");
        var existante = _conversions.FirstOrDefault(c => c.Unite == code);
        if (existante is null)
        {
            _conversions.Add(new ConversionUnite(SocieteId, Id, code, facteurVersBase));
        }
        else
        {
            existante.Modifier(facteurVersBase);
        }
    }

    /// <summary>Convertit une quantité saisie dans <paramref name="unite"/> vers l'unité de base (RM-105).</summary>
    public decimal VersUniteBase(decimal quantite, string? unite = null)
    {
        var code = string.IsNullOrWhiteSpace(unite) ? UniteBase : unite.Trim().ToUpperInvariant();
        if (code == UniteBase)
        {
            return quantite;
        }

        var conversion = _conversions.FirstOrDefault(c => c.Unite == code)
                         ?? throw new RegleMetierException("RM-105", $"L'unité « {code} » n'a pas de conversion définie pour l'article {Sku}.");
        return quantite * conversion.FacteurVersBase;
    }

    /// <summary>
    /// Nouveau prix à partir de <paramref name="debutUtc"/>. Le prix courant du même type est clôturé (FinUtc = début du
    /// nouveau) : rien n'est écrasé, on peut toujours retrouver le prix appliqué à une date donnée.
    /// </summary>
    public PrixArticle DefinirPrix(TypePrix type, Montant montant, DateTime debutUtc, Guid? definiParId, string? motif)
    {
        Garde.Verifier(Statut != StatutArticle.Archive, "RM-000", "Impossible de fixer le prix d'un article archivé.");
        Garde.Verifier(!string.IsNullOrWhiteSpace(motif), "RM-001", "Un motif est obligatoire pour fixer un prix.");
        Garde.Verifier(!montant.EstNegatif, "RM-005", "Un prix ne peut pas être négatif.");
        Garde.Verifier(decimal.Round(montant.Valeur, 4) == montant.Valeur, "RM-005", "Un prix a au plus 4 décimales.");
        var courant = _prix.SingleOrDefault(p => p.Type == type && p.FinUtc is null);
        if (courant is not null)
        {
            Garde.Verifier(courant.Montant.Devise == montant.Devise, "RM-005", "Changer la devise d'un prix passe par un taux daté : non pris en charge ici.");
            Garde.Verifier(debutUtc > courant.DebutUtc, "RM-001", "Un nouveau prix ne peut pas commencer avant le prix en vigueur (pas de réécriture de l'historique).");
            courant.Cloturer(debutUtc);
        }

        var prix = new PrixArticle(SocieteId, Id, type, montant, debutUtc, definiParId);
        _prix.Add(prix);
        Lever(new PrixArticleDefini(Id, SocieteId, type, montant.Valeur, montant.Devise.Code, debutUtc, courant?.Montant.Valeur));
        return prix;
    }

    /// <summary>Prix d'un type en vigueur à un instant donné (null si aucun).</summary>
    public PrixArticle? PrixA(TypePrix type, DateTime instantUtc)
        => _prix.Where(p => p.Type == type && p.DebutUtc <= instantUtc && (p.FinUtc is null || instantUtc < p.FinUtc)).MaxBy(p => p.DebutUtc);

    public void Suspendre() => ChangerStatut(StatutArticle.Suspendu);

    public void Reactiver() => ChangerStatut(StatutArticle.Actif);

    /// <summary>Un article n'est jamais supprimé (RM-002) : il est archivé, l'historique reste lisible.</summary>
    public void Archiver() => ChangerStatut(StatutArticle.Archive);

    private void ChangerStatut(StatutArticle statut)
    {
        Garde.Verifier(Statut != StatutArticle.Archive, "RM-002", "Un article archivé ne change plus de statut.");
        Statut = statut;
    }
}

/// <summary>Conversion d'une unité vers l'unité de base d'un article (RM-105).</summary>
public sealed class ConversionUnite : IEntiteSociete
{
    private ConversionUnite() { Unite = string.Empty; }

    internal ConversionUnite(Guid societeId, Guid articleId, string unite, decimal facteurVersBase)
    {
        SocieteId = societeId;
        ArticleId = articleId;
        Unite = unite;
        FacteurVersBase = facteurVersBase;
    }

    public Guid SocieteId { get; private set; }
    public Guid ArticleId { get; private set; }
    public string Unite { get; private set; }

    /// <summary>1 <see cref="Unite"/> = <see cref="FacteurVersBase"/> unités de base (ex. 1 T = 1000 KG).</summary>
    public decimal FacteurVersBase { get; private set; }

    internal void Modifier(decimal facteur) => FacteurVersBase = facteur;
}

/// <summary>Prix historisé : une ligne par période de validité, jamais écrasée.</summary>
public sealed class PrixArticle : Entite, IEntiteSociete
{
    private PrixArticle() { Devise = string.Empty; }

    internal PrixArticle(Guid societeId, Guid articleId, TypePrix type, Montant montant, DateTime debutUtc, Guid? definiParId)
    {
        SocieteId = societeId;
        ArticleId = articleId;
        Type = type;
        Valeur = montant.Valeur;
        Devise = montant.Devise.Code;
        DebutUtc = debutUtc;
        DefiniParId = definiParId;
    }

    public Guid SocieteId { get; private set; }
    public Guid ArticleId { get; private set; }
    public TypePrix Type { get; private set; }
    public decimal Valeur { get; private set; }
    public string Devise { get; private set; }
    public DateTime DebutUtc { get; private set; }

    /// <summary>Fin exclusive de validité ; null = prix en vigueur.</summary>
    public DateTime? FinUtc { get; private set; }
    public Guid? DefiniParId { get; private set; }

    public Montant Montant => new(Valeur, new Devise(Devise));

    internal void Cloturer(DateTime finUtc) => FinUtc = finUtc;
}

public sealed record ArticleCree(Guid ArticleId, Guid SocieteId, string Sku) : EvenementDomaine;

public sealed record PrixArticleDefini(Guid ArticleId, Guid SocieteId, TypePrix Type, decimal Valeur, string Devise, DateTime DebutUtc, decimal? AncienneValeur) : EvenementDomaine;
