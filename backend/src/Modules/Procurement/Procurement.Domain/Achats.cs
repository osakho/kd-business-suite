using KdBusiness.SharedKernel;

namespace KdBusiness.Procurement.Domain;

public enum StatutFournisseur { EnAttenteValidation, Actif, Suspendu }

/// <summary>
/// Fournisseur d'une société. RM-204 : sa création et toute modification de ses coordonnées bancaires sont des
/// opérations sensibles validées par une AUTRE personne ; tant qu'il n'est pas validé, on ne lui commande rien
/// et on ne le paie pas (menace F4 : fournisseur fictif ou RIB modifié).
/// </summary>
public sealed class Fournisseur : RacineAgregat, IEntiteSociete
{
    private Fournisseur() { Code = RaisonSociale = string.Empty; }

    private Fournisseur(Guid societeId, string code, string raisonSociale, Guid creeParId)
    {
        SocieteId = societeId;
        Code = code;
        RaisonSociale = raisonSociale;
        CreeParId = creeParId;
        SoumisParId = creeParId;
        Statut = StatutFournisseur.EnAttenteValidation;
    }

    public Guid SocieteId { get; private set; }
    public string Code { get; private set; }
    public string RaisonSociale { get; private set; }
    public string? Nif { get; private set; }
    public string? Telephone { get; private set; }

    /// <summary>RIB ou compte mobile (donnée sensible : jamais renvoyée en clair par l'API, cf. menaces F4).</summary>
    public string? CoordonneesBancaires { get; private set; }
    public StatutFournisseur Statut { get; private set; }
    public Guid CreeParId { get; private set; }

    /// <summary>Auteur de la dernière opération qui a mis le fournisseur en attente de validation.</summary>
    public Guid SoumisParId { get; private set; }
    public Guid? ValideParId { get; private set; }
    public DateTime? ValideLeUtc { get; private set; }

    public bool EstActif => Statut == StatutFournisseur.Actif;

    public static Fournisseur Creer(Guid societeId, string code, string raisonSociale, Guid creeParId, string? nif = null, string? telephone = null, string? coordonneesBancaires = null)
    {
        var codeNormalise = Garde.NonVide(code, "Le code fournisseur").ToUpperInvariant();
        Garde.Verifier(codeNormalise.Length <= 20, "RM-000", "Le code fournisseur fait au plus 20 caractères.");
        var fournisseur = new Fournisseur(societeId, codeNormalise, Garde.NonVide(raisonSociale, "La raison sociale"), creeParId)
        {
            Nif = Nettoyer(nif),
            Telephone = Nettoyer(telephone),
            CoordonneesBancaires = Nettoyer(coordonneesBancaires),
        };
        fournisseur.Lever(new FournisseurSoumisAValidation(fournisseur.Id, societeId, "Creation"));
        return fournisseur;
    }

    /// <summary>RM-204 : nouveau RIB → le fournisseur repasse en attente de validation (plus de commande ni de paiement).</summary>
    public void ModifierCoordonneesBancaires(string? coordonnees, Guid auteurId)
    {
        var nouvelles = Nettoyer(coordonnees);
        if (nouvelles == CoordonneesBancaires)
        {
            return;
        }

        CoordonneesBancaires = nouvelles;
        Statut = StatutFournisseur.EnAttenteValidation;
        SoumisParId = auteurId;
        ValideParId = null;
        ValideLeUtc = null;
        Lever(new FournisseurSoumisAValidation(Id, SocieteId, "ChangementCoordonneesBancaires"));
    }

    public void Valider(Guid validateurId, DateTime maintenantUtc)
    {
        Garde.Verifier(Statut == StatutFournisseur.EnAttenteValidation, "RM-204", "Ce fournisseur n'est pas en attente de validation.");
        Garde.Verifier(validateurId != SoumisParId && validateurId != CreeParId, "RM-007",
            "Celui qui crée un fournisseur ou change ses coordonnées bancaires ne peut pas le valider.");
        Statut = StatutFournisseur.Actif;
        ValideParId = validateurId;
        ValideLeUtc = maintenantUtc;
    }

    public void Suspendre() => Statut = StatutFournisseur.Suspendu;

    /// <summary>Coordonnées masquées pour l'affichage : seuls les 4 derniers caractères.</summary>
    public string? CoordonneesMasquees => CoordonneesBancaires is { Length: > 4 } c ? new string('•', c.Length - 4) + c[^4..] : CoordonneesBancaires is null ? null : "••••";

    private static string? Nettoyer(string? valeur) => string.IsNullOrWhiteSpace(valeur) ? null : valeur.Trim();
}

public enum StatutBonCommande { EnAttenteValidation, Valide, PartiellementRecu, Recu, Annule }

/// <summary>Ligne demandée à la création d'un bon de commande. Quantité en unité de base de l'article, prix unitaire HT par unité de base.</summary>
public sealed record LigneDemandee(Guid ArticleId, string Designation, decimal Quantite, decimal PrixUnitaire);

/// <summary>Quantité reçue (ou facturée) pour une ligne de bon de commande.</summary>
public sealed record QuantiteLigne(Guid LigneId, decimal Quantite);

/// <summary>
/// Bon de commande fournisseur (RM-201). Validé par une autre personne que son créateur (RM-007), reçu par une
/// troisième (RM-203). Les quantités reçues ne dépassent jamais les quantités commandées.
/// </summary>
public sealed class BonCommande : RacineAgregat, IEntiteSociete
{
    private readonly List<LigneBonCommande> _lignes = [];

    private BonCommande() { Numero = Devise = string.Empty; }

    private BonCommande(Guid societeId, string numero, Guid fournisseurId, Guid siteLivraisonId, string devise, Guid creeParId, DateTime creeLeUtc)
    {
        SocieteId = societeId;
        Numero = numero;
        FournisseurId = fournisseurId;
        SiteLivraisonId = siteLivraisonId;
        Devise = devise;
        CreeParId = creeParId;
        CreeLeUtc = creeLeUtc;
        Statut = StatutBonCommande.EnAttenteValidation;
    }

    public Guid SocieteId { get; private set; }
    public string Numero { get; private set; }
    public Guid FournisseurId { get; private set; }
    public Guid SiteLivraisonId { get; private set; }
    public string Devise { get; private set; }
    public StatutBonCommande Statut { get; private set; }
    public Guid CreeParId { get; private set; }
    public DateTime CreeLeUtc { get; private set; }
    public Guid? ValideParId { get; private set; }
    public DateTime? ValideLeUtc { get; private set; }
    public string? MotifAnnulation { get; private set; }

    /// <summary>
    /// Nombre de factures rattachées. L'incrémenter modifie la version du bon de commande : deux factures saisies en
    /// même temps sur la même commande ne peuvent pas toutes deux passer le rapprochement (concurrence optimiste).
    /// </summary>
    public int NombreFactures { get; private set; }

    internal void NoterFacture() => NombreFactures++;

    public IReadOnlyCollection<LigneBonCommande> Lignes => _lignes.AsReadOnly();

    public Montant Total => new(_lignes.Sum(l => l.Quantite * l.PrixUnitaire), new Devise(Devise));

    public static BonCommande Creer(Fournisseur fournisseur, string numero, Guid siteLivraisonId, IReadOnlyList<LigneDemandee> lignes, Guid creeParId, DateTime maintenantUtc, Devise? devise = null)
    {
        Garde.Verifier(fournisseur.EstActif, "RM-204", $"Le fournisseur {fournisseur.Code} n'est pas validé : aucune commande possible.");
        Garde.Verifier(lignes.Count > 0, "RM-201", "Un bon de commande contient au moins une ligne.");
        Garde.Verifier(lignes.Select(l => l.ArticleId).Distinct().Count() == lignes.Count, "RM-201", "Un article apparaît une seule fois par bon de commande.");
        var bc = new BonCommande(fournisseur.SocieteId, Garde.NonVide(numero, "Le numéro"), fournisseur.Id, siteLivraisonId, (devise ?? SharedKernel.Devise.MRU).Code, creeParId, maintenantUtc);
        foreach (var l in lignes)
        {
            Garde.Verifier(l.Quantite > 0m && decimal.Round(l.Quantite, 4) == l.Quantite, "RM-201", "Quantité commandée strictement positive, 4 décimales au plus.");
            Garde.Verifier(l.PrixUnitaire >= 0m && decimal.Round(l.PrixUnitaire, 4) == l.PrixUnitaire, "RM-005", "Prix unitaire positif, 4 décimales au plus.");
            bc._lignes.Add(new LigneBonCommande(bc, l));
        }

        bc.Lever(new BonCommandeCree(bc.Id, bc.SocieteId, bc.Numero, bc.Total.Valeur, bc.Devise));
        return bc;
    }

    public void Valider(Guid validateurId, DateTime maintenantUtc)
    {
        Garde.Verifier(Statut == StatutBonCommande.EnAttenteValidation, "RM-201", "Ce bon de commande n'est pas en attente de validation.");
        Garde.Verifier(validateurId != CreeParId, "RM-007", "Le créateur d'un bon de commande ne peut pas le valider.");
        Statut = StatutBonCommande.Valide;
        ValideParId = validateurId;
        ValideLeUtc = maintenantUtc;
    }

    public void Annuler(string? motif)
    {
        Garde.Verifier(Statut is StatutBonCommande.EnAttenteValidation or StatutBonCommande.Valide, "RM-002",
            "Un bon de commande déjà (partiellement) reçu ou annulé ne s'annule pas : traiter par retour fournisseur.");
        MotifAnnulation = Garde.NonVide(motif, "Le motif d'annulation");
        Statut = StatutBonCommande.Annule;
    }

    /// <summary>
    /// Réception (RM-201, RM-203) : par une personne qui n'a ni créé ni validé la commande ; quantités cumulées
    /// plafonnées aux quantités commandées. Produit la réception, qui donnera les entrées de stock.
    /// </summary>
    public Reception Recevoir(string numero, IReadOnlyList<QuantiteLigne> quantites, Guid recuParId, DateTime maintenantUtc)
    {
        Garde.Verifier(Statut is StatutBonCommande.Valide or StatutBonCommande.PartiellementRecu, "RM-201", "Seul un bon de commande validé peut être réceptionné.");
        Garde.Verifier(recuParId != CreeParId && recuParId != ValideParId, "RM-203",
            "La réception doit être faite par une autre personne que celle qui a commandé ou validé la commande.");
        Garde.Verifier(quantites.Count > 0, "RM-201", "Une réception contient au moins une ligne.");
        Garde.Verifier(quantites.Select(q => q.LigneId).Distinct().Count() == quantites.Count, "RM-201", "Une ligne de commande apparaît une seule fois par réception.");

        var reception = new Reception(this, Garde.NonVide(numero, "Le numéro"), recuParId, maintenantUtc);
        foreach (var q in quantites)
        {
            var ligne = _lignes.SingleOrDefault(l => l.Id == q.LigneId)
                        ?? throw new RegleMetierException("RM-202", "Ligne de réception sans ligne de commande correspondante.");
            Garde.Verifier(q.Quantite > 0m && decimal.Round(q.Quantite, 4) == q.Quantite, "RM-201", "Quantité reçue strictement positive, 4 décimales au plus.");
            Garde.Verifier(ligne.QuantiteRecue + q.Quantite <= ligne.Quantite, "RM-202",
                $"Réception supérieure à la commande pour {ligne.Designation} : commandé {ligne.Quantite:0.####}, déjà reçu {ligne.QuantiteRecue:0.####}, reçu {q.Quantite:0.####}.");
            ligne.Recevoir(q.Quantite);
            reception.AjouterLigne(ligne, q.Quantite);
        }

        Statut = _lignes.All(l => l.QuantiteRecue == l.Quantite) ? StatutBonCommande.Recu : StatutBonCommande.PartiellementRecu;
        return reception;
    }
}

public sealed class LigneBonCommande : Entite, IEntiteSociete
{
    private LigneBonCommande() { Designation = string.Empty; }

    internal LigneBonCommande(BonCommande bc, LigneDemandee l)
    {
        SocieteId = bc.SocieteId;
        BonCommandeId = bc.Id;
        ArticleId = l.ArticleId;
        Designation = Garde.NonVide(l.Designation, "La désignation");
        Quantite = l.Quantite;
        PrixUnitaire = l.PrixUnitaire;
    }

    public Guid SocieteId { get; private set; }
    public Guid BonCommandeId { get; private set; }
    public Guid ArticleId { get; private set; }
    public string Designation { get; private set; }
    public decimal Quantite { get; private set; }
    public decimal PrixUnitaire { get; private set; }
    public decimal QuantiteRecue { get; private set; }

    internal void Recevoir(decimal quantite) => QuantiteRecue += quantite;
}

/// <summary>Réception de marchandises sur le site de livraison du bon de commande. Document définitif (jamais modifié).</summary>
public sealed class Reception : RacineAgregat, IEntiteSociete
{
    private readonly List<LigneReception> _lignes = [];

    private Reception() { Numero = string.Empty; }

    internal Reception(BonCommande bc, string numero, Guid recuParId, DateTime dateUtc)
    {
        SocieteId = bc.SocieteId;
        BonCommandeId = bc.Id;
        SiteId = bc.SiteLivraisonId;
        Numero = numero;
        RecuParId = recuParId;
        DateUtc = dateUtc;
    }

    public Guid SocieteId { get; private set; }
    public Guid BonCommandeId { get; private set; }
    public Guid SiteId { get; private set; }
    public string Numero { get; private set; }
    public Guid RecuParId { get; private set; }
    public DateTime DateUtc { get; private set; }
    public IReadOnlyCollection<LigneReception> Lignes => _lignes.AsReadOnly();

    internal void AjouterLigne(LigneBonCommande ligne, decimal quantite) => _lignes.Add(new LigneReception(this, ligne, quantite));
}

public sealed class LigneReception : Entite, IEntiteSociete
{
    private LigneReception() { }

    internal LigneReception(Reception reception, LigneBonCommande ligne, decimal quantite)
    {
        SocieteId = reception.SocieteId;
        ReceptionId = reception.Id;
        LigneBonCommandeId = ligne.Id;
        ArticleId = ligne.ArticleId;
        Quantite = quantite;
        CoutUnitaire = ligne.PrixUnitaire;
    }

    public Guid SocieteId { get; private set; }
    public Guid ReceptionId { get; private set; }
    public Guid LigneBonCommandeId { get; private set; }
    public Guid ArticleId { get; private set; }
    public decimal Quantite { get; private set; }

    /// <summary>Prix de la commande : coût d'entrée en stock (CMP, D7).</summary>
    public decimal CoutUnitaire { get; private set; }
}

public enum StatutFacture { Rapprochee, EnEcart, PaiementAutorise }

/// <summary>Ligne de facture saisie : quantité et prix unitaire facturés pour une ligne du bon de commande.</summary>
public sealed record LigneFactureSaisie(Guid LigneBonCommandeId, decimal Quantite, decimal PrixUnitaire);

/// <summary>Écart du rapprochement à trois voies (RM-202) : la facture ne peut pas être autorisée au paiement.</summary>
public sealed record EcartRapprochement(Guid LigneBonCommandeId, string Nature, string Detail);

/// <summary>
/// RM-202 : rapprochement commande – réception – facture. Pour chaque ligne facturée : la quantité facturée cumulée
/// ne dépasse pas la quantité reçue, et le prix facturé ne dépasse pas le prix commandé au-delà de la tolérance.
/// </summary>
public static class Rapprochement3Voies
{
    public static IReadOnlyList<EcartRapprochement> Evaluer(BonCommande bc, IReadOnlyList<LigneFactureSaisie> facture,
        IReadOnlyDictionary<Guid, decimal> dejaFacture, decimal tolerancePrixPourcent)
    {
        var ecarts = new List<EcartRapprochement>();
        foreach (var l in facture)
        {
            var ligne = bc.Lignes.SingleOrDefault(x => x.Id == l.LigneBonCommandeId);
            if (ligne is null)
            {
                ecarts.Add(new(l.LigneBonCommandeId, "LigneInconnue", "Ligne facturée absente du bon de commande."));
                continue;
            }

            var cumul = dejaFacture.GetValueOrDefault(ligne.Id) + l.Quantite;
            if (cumul > ligne.QuantiteRecue)
            {
                ecarts.Add(new(ligne.Id, "Quantite", $"{ligne.Designation} : facturé {cumul:0.####} (cumul), reçu {ligne.QuantiteRecue:0.####}."));
            }

            var plafond = ligne.PrixUnitaire * (1m + (tolerancePrixPourcent / 100m));
            if (l.PrixUnitaire > plafond)
            {
                ecarts.Add(new(ligne.Id, "Prix", $"{ligne.Designation} : prix facturé {l.PrixUnitaire:0.####}, commandé {ligne.PrixUnitaire:0.####} (tolérance {tolerancePrixPourcent:0.##} %)."));
            }
        }

        return ecarts;
    }
}

/// <summary>
/// Facture fournisseur rattachée à un bon de commande. Rapprochée dès la saisie (RM-202) ; autorisée au paiement
/// uniquement si rapprochée, et par une personne qui n'a ni commandé, ni réceptionné, ni saisi la facture, ni créé
/// le fournisseur (RM-203, matrice §4). Le paiement lui-même relève de la trésorerie (phase 4).
/// </summary>
public sealed class FactureFournisseur : RacineAgregat, IEntiteSociete
{
    private readonly List<LigneFacture> _lignes = [];

    private FactureFournisseur() { NumeroFournisseur = Devise = string.Empty; }

    private FactureFournisseur(BonCommande bc, string numeroFournisseur, DateOnly dateFacture, Guid saisieParId, DateTime saisieLeUtc)
    {
        SocieteId = bc.SocieteId;
        FournisseurId = bc.FournisseurId;
        BonCommandeId = bc.Id;
        NumeroFournisseur = numeroFournisseur;
        DateFacture = dateFacture;
        Devise = bc.Devise;
        SaisieParId = saisieParId;
        SaisieLeUtc = saisieLeUtc;
    }

    public Guid SocieteId { get; private set; }
    public Guid FournisseurId { get; private set; }
    public Guid BonCommandeId { get; private set; }

    /// <summary>Numéro porté par la facture du fournisseur : unique par fournisseur (pas de double saisie).</summary>
    public string NumeroFournisseur { get; private set; }
    public DateOnly DateFacture { get; private set; }
    public string Devise { get; private set; }
    public StatutFacture Statut { get; private set; }

    /// <summary>Écarts du rapprochement, un par ligne de texte (vide si rapprochée).</summary>
    public string? Ecarts { get; private set; }
    public Guid SaisieParId { get; private set; }
    public DateTime SaisieLeUtc { get; private set; }
    public Guid? AutoriseParId { get; private set; }
    public DateTime? AutoriseLeUtc { get; private set; }

    public IReadOnlyCollection<LigneFacture> Lignes => _lignes.AsReadOnly();

    public Montant Total => new(_lignes.Sum(l => l.Quantite * l.PrixUnitaire), new Devise(Devise));

    public static FactureFournisseur Saisir(BonCommande bc, string numeroFournisseur, DateOnly dateFacture, IReadOnlyList<LigneFactureSaisie> lignes,
        IReadOnlyDictionary<Guid, decimal> dejaFacture, decimal tolerancePrixPourcent, Guid saisieParId, DateTime maintenantUtc)
    {
        Garde.Verifier(bc.Statut is StatutBonCommande.PartiellementRecu or StatutBonCommande.Recu, "RM-202", "On ne facture que ce qui a été reçu : aucune réception sur ce bon de commande.");
        Garde.Verifier(lignes.Count > 0, "RM-202", "Une facture contient au moins une ligne.");
        Garde.Verifier(lignes.Select(l => l.LigneBonCommandeId).Distinct().Count() == lignes.Count, "RM-202", "Une ligne de commande apparaît une seule fois par facture.");
        Garde.Verifier(lignes.All(l => l.Quantite > 0m && l.PrixUnitaire >= 0m), "RM-005", "Quantités strictement positives et prix positifs.");
        Garde.Verifier(lignes.All(l => decimal.Round(l.Quantite, 4) == l.Quantite && decimal.Round(l.PrixUnitaire, 4) == l.PrixUnitaire), "RM-005", "4 décimales au plus.");

        var facture = new FactureFournisseur(bc, Garde.NonVide(numeroFournisseur, "Le numéro de facture").ToUpperInvariant(), dateFacture, saisieParId, maintenantUtc);
        foreach (var l in lignes)
        {
            facture._lignes.Add(new LigneFacture(facture, l));
        }

        bc.NoterFacture();
        var ecarts = Rapprochement3Voies.Evaluer(bc, lignes, dejaFacture, tolerancePrixPourcent);
        facture.Statut = ecarts.Count == 0 ? StatutFacture.Rapprochee : StatutFacture.EnEcart;
        facture.Ecarts = ecarts.Count == 0 ? null : string.Join('\n', ecarts.Select(e => $"{e.Nature} : {e.Detail}"));
        facture.Lever(new FactureFournisseurSaisie(facture.Id, facture.SocieteId, facture.Statut.ToString(), facture.Total.Valeur, facture.Devise));
        return facture;
    }

    public void AutoriserPaiement(Guid autoriseParId, BonCommande bc, IReadOnlyCollection<Guid> receptionnaires, Fournisseur fournisseur, DateTime maintenantUtc)
    {
        Garde.Verifier(bc.Id == BonCommandeId && fournisseur.Id == FournisseurId, "RM-202", "Bon de commande ou fournisseur incohérent avec la facture.");
        Garde.Verifier(Statut == StatutFacture.Rapprochee, "RM-202",
            Statut == StatutFacture.EnEcart ? "Facture en écart de rapprochement : paiement interdit tant que l'écart n'est pas résolu." : "Paiement déjà autorisé.");
        Garde.Verifier(fournisseur.EstActif, "RM-204", "Fournisseur non validé (création ou RIB en attente) : paiement interdit.");
        Garde.Verifier(autoriseParId != bc.CreeParId && !receptionnaires.Contains(autoriseParId), "RM-203",
            "Commande, réception et autorisation de paiement doivent être faites par trois personnes différentes.");
        Garde.Verifier(autoriseParId != SaisieParId, "RM-007", "Celui qui saisit une facture ne peut pas en autoriser le paiement.");
        Garde.Verifier(autoriseParId != fournisseur.CreeParId, "RM-007", "Celui qui a créé le fournisseur ne peut pas autoriser son paiement.");
        Statut = StatutFacture.PaiementAutorise;
        AutoriseParId = autoriseParId;
        AutoriseLeUtc = maintenantUtc;
        Lever(new PaiementFournisseurAutorise(Id, SocieteId, FournisseurId, Total.Valeur, Devise));
    }
}

public sealed class LigneFacture : Entite, IEntiteSociete
{
    private LigneFacture() { }

    internal LigneFacture(FactureFournisseur facture, LigneFactureSaisie l)
    {
        SocieteId = facture.SocieteId;
        FactureId = facture.Id;
        LigneBonCommandeId = l.LigneBonCommandeId;
        Quantite = l.Quantite;
        PrixUnitaire = l.PrixUnitaire;
    }

    public Guid SocieteId { get; private set; }
    public Guid FactureId { get; private set; }
    public Guid LigneBonCommandeId { get; private set; }
    public decimal Quantite { get; private set; }
    public decimal PrixUnitaire { get; private set; }
}

public sealed record FournisseurSoumisAValidation(Guid FournisseurId, Guid SocieteId, string Raison) : EvenementDomaine;

public sealed record BonCommandeCree(Guid BonCommandeId, Guid SocieteId, string Numero, decimal Total, string Devise) : EvenementDomaine;

public sealed record FactureFournisseurSaisie(Guid FactureId, Guid SocieteId, string Statut, decimal Total, string Devise) : EvenementDomaine;

public sealed record PaiementFournisseurAutorise(Guid FactureId, Guid SocieteId, Guid FournisseurId, decimal Total, string Devise) : EvenementDomaine;
