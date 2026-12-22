using KdBusiness.SharedKernel;

namespace KdBusiness.Sales.Domain;

/// <summary>Détail = prix « VenteDetail » du catalogue ; gros = prix « VenteGros ».</summary>
public enum TypeVente { Detail, Gros }

public enum StatutVente { Brouillon, EnAttenteValidation, Validee, Annulee }

/// <summary>
/// Moyens de règlement d'une vente (RM-301). Espèces et mobile sont de l'argent reçu (encaissement du module
/// Paiements) ; provision et crédit sont des écritures du module Ventes.
/// </summary>
public enum MoyenReglement { Especes, Bankily, Masrvi, Seddad, BIMBANK, Provision, Credit }

/// <summary>Ligne demandée : quantité dans l'unité choisie, prix lu dans le catalogue par la caisse (jamais saisi).</summary>
/// <param name="PrixUnitaireBase">Prix par unité de base, lu au catalogue.</param>
public sealed record LigneDemandeeVente(Guid ArticleId, string Designation, decimal Quantite, string Unite, decimal QuantiteBase, decimal PrixUnitaireBase, decimal TauxTaxe);

/// <param name="EncaissementId">Obligatoire pour espèces et mobile : l'encaissement confirmé qui prouve l'argent reçu.</param>
public sealed record ReglementDemande(MoyenReglement Moyen, decimal Montant, Guid? EncaissementId = null);

/// <summary>Seuils de remise (RM-302, matrice §3), lus dans les paramètres de la société.</summary>
/// <param name="PlafondVendeurPourcent">Remise que le vendeur accorde seul (5 %).</param>
/// <param name="SeuilPdgPourcent">Au-delà, seul le PDG valide (10 %).</param>
/// <param name="SeuilPdgMontant">Remise en montant au-delà de laquelle seul le PDG valide (50 000).</param>
public sealed record SeuilsRemise(decimal PlafondVendeurPourcent, decimal SeuilPdgPourcent, decimal SeuilPdgMontant);

/// <summary>
/// Vente au comptoir (V-09). Trois temps : brouillon (prix du catalogue, remise), validation de la remise si elle
/// dépasse le plafond du vendeur (RM-302, par une autre personne), finalisation (règlements = total, sortie de stock).
/// Une vente validée ne se modifie plus : une erreur se corrige par un retour ou un avoir (V-10).
/// </summary>
public sealed class Vente : RacineAgregat, IEntiteSociete
{
    private readonly List<LigneVente> _lignes = [];
    private readonly List<ReglementVente> _reglements = [];

    private Vente() { Numero = Devise = string.Empty; }

    private Vente(Guid societeId, string numero, Guid siteId, Guid? clientId, TypeVente type, string devise, Guid vendeurId, DateTime maintenantUtc)
    {
        SocieteId = societeId;
        Numero = numero;
        SiteId = siteId;
        ClientId = clientId;
        Type = type;
        Devise = devise;
        VendeurId = vendeurId;
        CreeLeUtc = maintenantUtc;
    }

    public Guid SocieteId { get; private set; }
    public string Numero { get; private set; }
    public Guid SiteId { get; private set; }
    public Guid? ClientId { get; private set; }
    public TypeVente Type { get; private set; }
    public string Devise { get; private set; }
    public Guid VendeurId { get; private set; }
    public DateTime CreeLeUtc { get; private set; }
    public StatutVente Statut { get; private set; }

    /// <summary>Remise globale en % du montant brut HT, 2 décimales au plus.</summary>
    public decimal RemisePourcent { get; private set; }
    public decimal MontantBrutHT { get; private set; }
    public decimal RemiseTotale { get; private set; }
    public decimal TotalHT { get; private set; }
    public decimal TotalTaxe { get; private set; }
    public decimal TotalTTC { get; private set; }

    /// <summary>Remise au-delà du seuil PDG : la validation exige la permission du PDG, figée à la création.</summary>
    public bool RemiseExigePdg { get; private set; }
    public Guid? RemiseValideeParId { get; private set; }
    public Guid? FinaliseeParId { get; private set; }
    public DateTime? ValideeLeUtc { get; private set; }

    public IReadOnlyCollection<LigneVente> Lignes => _lignes.AsReadOnly();
    public IReadOnlyCollection<ReglementVente> Reglements => _reglements.AsReadOnly();

    public decimal MontantCredit => _reglements.Where(r => r.Moyen == MoyenReglement.Credit).Sum(r => r.Montant);
    public decimal MontantProvision => _reglements.Where(r => r.Moyen == MoyenReglement.Provision).Sum(r => r.Montant);

    public static Vente Creer(Guid societeId, string numero, Guid siteId, Guid? clientId, TypeVente type, Devise devise, IReadOnlyList<LigneDemandeeVente> lignes,
        decimal remisePourcent, SeuilsRemise seuils, Guid vendeurId, DateTime maintenantUtc)
    {
        Garde.Verifier(lignes.Count > 0, "RM-301", "Une vente comporte au moins une ligne.");
        Garde.Verifier(remisePourcent is >= 0m and <= 100m && decimal.Round(remisePourcent, 2) == remisePourcent, "RM-302",
            "La remise est un pourcentage entre 0 et 100, avec 2 décimales au plus.");
        var vente = new Vente(societeId, Garde.NonVide(numero, "Le numéro"), siteId, clientId, type, devise.Code, vendeurId, maintenantUtc) { RemisePourcent = remisePourcent };
        foreach (var l in lignes)
        {
            Garde.Verifier(l.Quantite > 0m && l.QuantiteBase > 0m, "RM-105", $"Quantité invalide pour {l.Designation}.");
            Garde.Verifier(l.PrixUnitaireBase >= 0m && l.TauxTaxe >= 0m, "RM-005", $"Prix ou taxe invalide pour {l.Designation}.");
            vente._lignes.Add(new LigneVente(vente.Id, l));
        }

        vente.Calculer();
        var exigeValidation = remisePourcent > seuils.PlafondVendeurPourcent;
        vente.RemiseExigePdg = remisePourcent > seuils.SeuilPdgPourcent || vente.RemiseTotale > seuils.SeuilPdgMontant;
        vente.Statut = exigeValidation ? StatutVente.EnAttenteValidation : StatutVente.Brouillon;
        if (exigeValidation)
        {
            vente.Lever(new RemiseSoumiseAValidation(vente.Id, societeId, vente.Numero, remisePourcent, vente.RemiseTotale, vente.RemiseExigePdg, vendeurId));
        }

        return vente;
    }

    /// <summary>RM-302 / RM-007 : le vendeur ne valide pas sa propre remise ; au-delà du seuil, seul le PDG.</summary>
    public void ValiderRemise(Guid validateurId, bool validateurEstPdg)
    {
        Garde.Verifier(Statut == StatutVente.EnAttenteValidation, "RM-302", "Aucune remise n'est en attente de validation sur cette vente.");
        Garde.Verifier(validateurId != VendeurId, "RM-007", "Le vendeur ne peut pas valider sa propre remise.");
        Garde.Verifier(!RemiseExigePdg || validateurEstPdg, "RM-302", "Cette remise dépasse le seuil : seul le PDG peut la valider.");
        RemiseValideeParId = validateurId;
        Statut = StatutVente.Brouillon;
    }

    /// <summary>
    /// Finalisation : la somme des règlements égale exactement le total (paiement mixte possible), provision et crédit
    /// exigent un client. Les contrôles qui touchent d'autres données (encaissement confirmé, solde de provision,
    /// plafond de crédit, stock) sont faits par le cas d'utilisation, dans la même transaction ou avant.
    /// </summary>
    public void Finaliser(IReadOnlyList<ReglementDemande> reglements, IReadOnlyDictionary<Guid, decimal> coutsParArticle, Guid caissierId, DateTime maintenantUtc)
    {
        Garde.Verifier(Statut != StatutVente.EnAttenteValidation, "RM-302", "La remise de cette vente attend une validation.");
        Garde.Verifier(Statut == StatutVente.Brouillon, "RM-301", "Cette vente est déjà finalisée ou annulée.");
        Garde.Verifier(reglements.Count > 0, "RM-301", "Une vente se règle par au moins un moyen de paiement.");
        foreach (var r in reglements)
        {
            Garde.Verifier(r.Montant > 0m && decimal.Round(r.Montant, 2) == r.Montant, "RM-005", "Chaque règlement est un montant positif à 2 décimales au plus.");
            var argentRecu = r.Moyen is not (MoyenReglement.Provision or MoyenReglement.Credit);
            Garde.Verifier(argentRecu == (r.EncaissementId is not null), "RM-301",
                argentRecu ? $"Un règlement {r.Moyen} exige l'encaissement confirmé correspondant." : $"Un règlement {r.Moyen} ne porte pas d'encaissement.");
            Garde.Verifier(argentRecu || ClientId is not null, "RM-501", $"Un règlement par {r.Moyen} exige un client identifié.");
        }

        Garde.Verifier(reglements.Where(r => r.EncaissementId is not null).GroupBy(r => r.EncaissementId).All(g => g.Count() == 1), "RM-307",
            "Un même encaissement ne peut régler la vente qu'une fois.");
        Garde.Verifier(reglements.Sum(r => r.Montant) == TotalTTC, "RM-301",
            $"Les règlements ({reglements.Sum(r => r.Montant):0.##}) doivent égaler le total de la vente ({TotalTTC:0.##} {Devise}).");

        foreach (var l in _lignes)
        {
            l.FigerCout(coutsParArticle.TryGetValue(l.ArticleId, out var cout) ? cout : 0m);
        }

        foreach (var r in reglements)
        {
            _reglements.Add(new ReglementVente(Id, r));
        }

        Statut = StatutVente.Validee;
        FinaliseeParId = caissierId;
        ValideeLeUtc = maintenantUtc;
        Lever(new VenteValidee(Id, SocieteId, Numero, SiteId, ClientId, TotalTTC, Devise, VendeurId, caissierId));
    }

    public string? MotifAnnulation { get; private set; }

    /// <summary>
    /// La finalisation a échoué APRÈS la sortie de stock (course perdue sur la provision ou le crédit) : la sortie a été
    /// contrepassée et la vente est abandonnée, tracée avec son motif. Le client recommence une nouvelle vente.
    /// </summary>
    public void AbandonnerFinalisation(string motif)
    {
        Garde.Verifier(Statut is StatutVente.Brouillon or StatutVente.EnAttenteValidation, "RM-302", "Seule une vente non finalisée peut être abandonnée.");
        MotifAnnulation = Garde.NonVide(motif, "Le motif");
        Statut = StatutVente.Annulee;
    }

    /// <summary>
    /// Annulation d'une vente non finalisée (client parti, erreur de saisie) : rien n'est sorti ni encaissé au titre de
    /// cette vente, la ligne reste pour l'historique avec son motif. Une vente validée, elle, passe par un retour (V-10).
    /// </summary>
    public void AnnulerBrouillon(string motif)
    {
        Garde.Verifier(Statut is StatutVente.Brouillon or StatutVente.EnAttenteValidation, "RM-302", "Une vente finalisée ne s'annule pas ici : passer par un retour ou un avoir.");
        Garde.Verifier(!string.IsNullOrWhiteSpace(motif), "RM-302", "L'annulation d'une vente est motivée.");
        MotifAnnulation = motif;
        Statut = StatutVente.Annulee;
    }

    /// <summary>Montants arrondis explicitement à 2 décimales, ligne par ligne (RM-005) : le ticket se recalcule à la main.</summary>
    private void Calculer()
    {
        decimal Arrondir(decimal v) => decimal.Round(v, 2, MidpointRounding.AwayFromZero);
        foreach (var l in _lignes)
        {
            l.Calculer(RemisePourcent, Arrondir);
        }

        MontantBrutHT = _lignes.Sum(l => l.MontantBrutHT);
        RemiseTotale = _lignes.Sum(l => l.Remise);
        TotalHT = _lignes.Sum(l => l.MontantHT);
        TotalTaxe = _lignes.Sum(l => l.Taxe);
        TotalTTC = TotalHT + TotalTaxe;
    }
}

public sealed class LigneVente : Entite
{
    private LigneVente() { Designation = Unite = string.Empty; }

    internal LigneVente(Guid venteId, LigneDemandeeVente l)
    {
        VenteId = venteId;
        ArticleId = l.ArticleId;
        Designation = l.Designation;
        Quantite = l.Quantite;
        Unite = l.Unite;
        QuantiteBase = l.QuantiteBase;
        PrixUnitaire = l.PrixUnitaireBase;
        TauxTaxe = l.TauxTaxe;
    }

    public Guid VenteId { get; private set; }
    public Guid ArticleId { get; private set; }
    public string Designation { get; private set; }
    public decimal Quantite { get; private set; }
    public string Unite { get; private set; }
    public decimal QuantiteBase { get; private set; }

    /// <summary>Prix par unité de base, lu au catalogue au moment de la vente.</summary>
    public decimal PrixUnitaire { get; private set; }
    public decimal TauxTaxe { get; private set; }
    public decimal MontantBrutHT { get; private set; }
    public decimal Remise { get; private set; }
    public decimal MontantHT { get; private set; }
    public decimal Taxe { get; private set; }

    /// <summary>Coût moyen pondéré figé à la sortie de stock : la marge de la vente ne change plus ensuite.</summary>
    public decimal CoutUnitaire { get; private set; }

    internal void Calculer(decimal remisePourcent, Func<decimal, decimal> arrondir)
    {
        MontantBrutHT = arrondir(QuantiteBase * PrixUnitaire);
        Remise = arrondir(MontantBrutHT * remisePourcent / 100m);
        MontantHT = MontantBrutHT - Remise;
        Taxe = arrondir(MontantHT * TauxTaxe / 100m);
    }

    internal void FigerCout(decimal cout) => CoutUnitaire = cout;
}

public sealed class ReglementVente : Entite
{
    private ReglementVente() { }

    internal ReglementVente(Guid venteId, ReglementDemande r)
    {
        VenteId = venteId;
        Moyen = r.Moyen;
        Montant = r.Montant;
        EncaissementId = r.EncaissementId;
    }

    public Guid VenteId { get; private set; }
    public MoyenReglement Moyen { get; private set; }
    public decimal Montant { get; private set; }

    /// <summary>Encaissement confirmé (module Paiements) ; unique : un encaissement ne règle qu'une vente (menace F6).</summary>
    public Guid? EncaissementId { get; private set; }
}

public enum StatutEcheance { Ouverte, Reglee }

/// <summary>Créance née d'une vente à crédit (D2 : échéance par défaut à 30 jours). L'encours d'un client = somme des restes dus.</summary>
public sealed class EcheanceCredit : Entite, IEntiteSociete
{
    private EcheanceCredit() { }

    public EcheanceCredit(Vente vente, decimal montant, DateOnly echeance)
    {
        Garde.Verifier(vente.ClientId is not null, "RM-501", "Une échéance de crédit concerne un client.");
        Garde.Verifier(montant > 0m, "RM-501", "Le montant d'une échéance est positif.");
        SocieteId = vente.SocieteId;
        ClientId = vente.ClientId!.Value;
        VenteId = vente.Id;
        Montant = montant;
        Echeance = echeance;
        Statut = StatutEcheance.Ouverte;
    }

    public Guid SocieteId { get; private set; }
    public Guid ClientId { get; private set; }
    public Guid VenteId { get; private set; }
    public decimal Montant { get; private set; }
    public DateOnly Echeance { get; private set; }
    public decimal MontantRegle { get; private set; }
    public StatutEcheance Statut { get; private set; }
}

public sealed record RemiseSoumiseAValidation(Guid VenteId, Guid SocieteId, string Numero, decimal RemisePourcent, decimal RemiseTotale, bool ExigePdg, Guid VendeurId) : EvenementDomaine;

public sealed record VenteValidee(Guid VenteId, Guid SocieteId, string Numero, Guid SiteId, Guid? ClientId, decimal TotalTTC, string Devise, Guid VendeurId, Guid CaissierId) : EvenementDomaine;
