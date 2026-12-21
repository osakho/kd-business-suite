using KdBusiness.SharedKernel;

namespace KdBusiness.Inventory.Domain;

/// <summary>Types de mouvement (RM-102). Le sens (entrée/sortie) est déduit du type, jamais laissé au choix de l'appelant.</summary>
public enum TypeMouvement
{
    EntreeAchat,
    SortieVente,
    RetourClient,
    RetourFournisseur,
    TransfertSortie,
    TransfertEntree,
    Casse,
    LocationSortie,
    LocationRetour,
    AjustementInventaire,
    ConsommationInterne,
    ProductionEntree,
    ProductionSortie,

    /// <summary>Mouvement inverse d'un mouvement erroné (RM-002) : seule façon de « corriger » le registre.</summary>
    Contrepassation,
}

public enum SensMouvement { Entree, Sortie, Signe }

public static class TypesMouvement
{
    public static SensMouvement Sens(TypeMouvement type) => type switch
    {
        TypeMouvement.EntreeAchat or TypeMouvement.RetourClient or TypeMouvement.TransfertEntree or TypeMouvement.LocationRetour
            or TypeMouvement.ProductionEntree => SensMouvement.Entree,
        TypeMouvement.SortieVente or TypeMouvement.RetourFournisseur or TypeMouvement.TransfertSortie or TypeMouvement.Casse
            or TypeMouvement.LocationSortie or TypeMouvement.ConsommationInterne or TypeMouvement.ProductionSortie => SensMouvement.Sortie,
        _ => SensMouvement.Signe,
    };

    /// <summary>Types qu'un utilisateur peut saisir directement. Transferts et contrepassations ont leur propre cas d'utilisation.</summary>
    public static bool SaisissableDirectement(TypeMouvement type) => type is not (TypeMouvement.TransfertSortie or TypeMouvement.TransfertEntree or TypeMouvement.Contrepassation);
}

/// <summary>Ce que l'appelant demande ; le solde décide s'il l'accepte et fabrique le mouvement.</summary>
/// <param name="Quantite">En unité de base. Positive pour les types à sens fixe ; signée pour un ajustement ou une contrepassation.</param>
/// <param name="CoutUnitaire">Obligatoire pour une entrée d'achat ; sinon le coût moyen pondéré courant est utilisé.</param>
public sealed record DemandeMouvement(
    TypeMouvement Type,
    decimal Quantite,
    string Motif,
    decimal? CoutUnitaire = null,
    string? DocumentType = null,
    string? DocumentReference = null,
    Guid? MouvementLieId = null);

/// <summary>
/// Ligne du registre de stock (ADR-0003). Ajout seul : l'infrastructure refuse toute modification ou suppression
/// (RM-002) et aucune propriété n'a de setter public. Porte tout ce qu'exige RM-103 : horodatage serveur, acteur,
/// motif, justificatif, lieu.
/// </summary>
public sealed class MouvementStock : Entite, IEntiteSociete, IRegistreImmuable
{
    private MouvementStock() { Motif = CorrelationId = string.Empty; }

    internal MouvementStock(SoldeStock solde, DemandeMouvement d, decimal quantiteSignee, decimal coutUnitaire, decimal soldeApres,
        Guid acteurId, DateTime dateUtc, string correlationId)
    {
        SocieteId = solde.SocieteId;
        ArticleId = solde.ArticleId;
        SiteId = solde.SiteId;
        Type = d.Type;
        Quantite = quantiteSignee;
        CoutUnitaire = coutUnitaire;
        SoldeApres = soldeApres;
        DocumentType = d.DocumentType;
        DocumentReference = d.DocumentReference;
        Motif = d.Motif;
        ActeurId = acteurId;
        DateUtc = dateUtc;
        MouvementLieId = d.MouvementLieId;
        CorrelationId = correlationId;
    }

    public Guid SocieteId { get; private set; }
    public Guid ArticleId { get; private set; }

    /// <summary>Lieu de stockage (magasin, dépôt, usine). Les emplacements fins (allée/rayon) viendront avec les inventaires (V-04).</summary>
    public Guid SiteId { get; private set; }
    public TypeMouvement Type { get; private set; }

    /// <summary>Quantité signée en unité de base : positive = entrée, négative = sortie (RM-101, RM-105).</summary>
    public decimal Quantite { get; private set; }
    public decimal CoutUnitaire { get; private set; }

    /// <summary>Solde de l'article sur le site juste après ce mouvement : permet de rejouer et d'expliquer l'historique.</summary>
    public decimal SoldeApres { get; private set; }
    public string? DocumentType { get; private set; }
    public string? DocumentReference { get; private set; }
    public string Motif { get; private set; }
    public Guid ActeurId { get; private set; }
    public DateTime DateUtc { get; private set; }

    /// <summary>Transfert : la sortie liée. Contrepassation : le mouvement annulé.</summary>
    public Guid? MouvementLieId { get; private set; }
    public string CorrelationId { get; private set; }
}

/// <summary>
/// Solde d'un article sur un site : PROJECTION du registre (ADR-0003), recalculable à tout moment depuis les mouvements.
/// Aucun setter public de quantité (RM-101) : la seule façon de le faire varier est <see cref="Mouvementer"/>, qui
/// produit le mouvement correspondant. La concurrence (dernier article, RM-106) est arbitrée par une version de ligne.
/// </summary>
public sealed class SoldeStock : IEntiteSociete
{
    private SoldeStock() { }

    private SoldeStock(Guid societeId, Guid articleId, Guid siteId)
    {
        SocieteId = societeId;
        ArticleId = articleId;
        SiteId = siteId;
    }

    public Guid SocieteId { get; private set; }
    public Guid ArticleId { get; private set; }
    public Guid SiteId { get; private set; }
    public decimal Quantite { get; private set; }

    /// <summary>Coût moyen pondéré (D7), arrondi explicitement à 4 décimales (RM-005).</summary>
    public decimal CoutMoyenPondere { get; private set; }
    public DateTime? DernierMouvementUtc { get; private set; }

    public static SoldeStock Ouvrir(Guid societeId, Guid articleId, Guid siteId) => new(societeId, articleId, siteId);

    /// <summary>
    /// Applique une demande et renvoie le mouvement à enregistrer dans la même transaction.
    /// RM-106 : refuse un solde négatif sauf si la société l'autorise explicitement.
    /// </summary>
    public MouvementStock Mouvementer(DemandeMouvement d, Guid acteurId, DateTime dateUtc, string correlationId, bool negatifAutorise)
    {
        Garde.Verifier(!string.IsNullOrWhiteSpace(d.Motif), "RM-103", "Un motif est obligatoire pour tout mouvement de stock.");
        Garde.Verifier(acteurId != Guid.Empty, "RM-103", "Un mouvement de stock exige un acteur identifié.");
        Garde.Verifier(d.Quantite != 0m, "RM-101", "Un mouvement de quantité nulle n'a pas de sens.");
        Garde.Verifier(decimal.Round(d.Quantite, 4) == d.Quantite, "RM-105", "La quantité en unité de base a au plus 4 décimales : vérifier l'unité ou la conversion.");
        Garde.Verifier(d.CoutUnitaire is null or >= 0m, "RM-005", "Le coût unitaire ne peut pas être négatif.");

        var sens = TypesMouvement.Sens(d.Type);
        Garde.Verifier(sens == SensMouvement.Signe || d.Quantite > 0m, "RM-102", $"Pour un mouvement « {d.Type} », la quantité est positive : le sens est déduit du type.");
        Garde.Verifier(d.Type != TypeMouvement.EntreeAchat || d.CoutUnitaire is not null, "RM-102", "Une entrée d'achat exige un coût unitaire (valorisation au CMP, D7).");
        Garde.Verifier(d.Type != TypeMouvement.Contrepassation || d.MouvementLieId is not null, "RM-002", "Une contrepassation référence le mouvement qu'elle annule.");

        var quantiteSignee = sens == SensMouvement.Sortie ? -d.Quantite : d.Quantite;
        var nouvelleQuantite = Quantite + quantiteSignee;
        Garde.Verifier(nouvelleQuantite >= 0m || negatifAutorise || quantiteSignee > 0m, "RM-106",
            $"Stock insuffisant : {Quantite:0.####} disponible(s), {-quantiteSignee:0.####} demandé(s).");

        var cout = d.CoutUnitaire ?? CoutMoyenPondere;
        if (quantiteSignee > 0m || d.Type == TypeMouvement.Contrepassation)
        {
            CoutMoyenPondere = NouveauCmp(quantiteSignee, cout, nouvelleQuantite);
        }

        Quantite = nouvelleQuantite;
        DernierMouvementUtc = dateUtc;
        return new MouvementStock(this, d, quantiteSignee, cout, nouvelleQuantite, acteurId, dateUtc, correlationId);
    }

    /// <summary>CMP = (stock × CMP + quantité × coût) / nouveau stock. Une sortie ne change pas le CMP.</summary>
    private decimal NouveauCmp(decimal quantiteSignee, decimal cout, decimal nouvelleQuantite)
    {
        if (nouvelleQuantite <= 0m)
        {
            return quantiteSignee > 0m ? decimal.Round(cout, 4, MidpointRounding.AwayFromZero) : CoutMoyenPondere;
        }

        if (Quantite <= 0m)
        {
            return decimal.Round(cout, 4, MidpointRounding.AwayFromZero);
        }

        var cmp = ((Quantite * CoutMoyenPondere) + (quantiteSignee * cout)) / nouvelleQuantite;
        return decimal.Round(Math.Max(cmp, 0m), 4, MidpointRounding.AwayFromZero);
    }
}

/// <summary>Écart entre la projection et la somme des mouvements : doit toujours être vide (RM-101).</summary>
public sealed record EcartProjection(Guid ArticleId, Guid SiteId, decimal QuantiteSolde, decimal SommeMouvements);
