using KdBusiness.SharedKernel;

namespace KdBusiness.Sales.Domain;

/// <summary>Types de mouvement de provision. Le signe est déduit du type, jamais laissé à l'appelant.</summary>
public enum TypeMouvementProvision
{
    /// <summary>Argent versé d'avance par le client : la dette de la société envers lui augmente (RM-502).</summary>
    Depot,

    /// <summary>Achat réglé avec la provision : la dette diminue.</summary>
    Consommation,

    /// <summary>Restitution validée de tout ou partie de la provision (RM-504).</summary>
    Remboursement,
}

/// <summary>
/// Ligne du registre des provisions (ADR-0003, même principe que le stock). Ajout seul (RM-002) : la base refuse
/// toute modification ou suppression. Le solde d'un client est la SOMME de ses mouvements.
/// </summary>
public sealed class MouvementProvision : Entite, IEntiteSociete, IRegistreImmuable
{
    private MouvementProvision() { Devise = Motif = CorrelationId = string.Empty; }

    internal MouvementProvision(SoldeProvision solde, TypeMouvementProvision type, decimal montantSigne, string? documentType, string? documentReference,
        string motif, Guid acteurId, DateTime dateUtc, string correlationId)
    {
        SocieteId = solde.SocieteId;
        ClientId = solde.ClientId;
        Type = type;
        Montant = montantSigne;
        Devise = solde.Devise;
        SoldeApres = solde.Solde;
        DocumentType = documentType;
        DocumentReference = documentReference;
        Motif = motif;
        ActeurId = acteurId;
        DateUtc = dateUtc;
        CorrelationId = correlationId;
    }

    public Guid SocieteId { get; private set; }
    public Guid ClientId { get; private set; }
    public TypeMouvementProvision Type { get; private set; }

    /// <summary>Montant signé : positif = dépôt, négatif = consommation ou remboursement.</summary>
    public decimal Montant { get; private set; }
    public string Devise { get; private set; }

    /// <summary>Solde du client juste après ce mouvement : l'historique s'explique ligne par ligne.</summary>
    public decimal SoldeApres { get; private set; }

    /// <summary>Pièce à l'origine du mouvement : reçu de dépôt, vente, demande de remboursement.</summary>
    public string? DocumentType { get; private set; }
    public string? DocumentReference { get; private set; }
    public string Motif { get; private set; }
    public Guid ActeurId { get; private set; }
    public DateTime DateUtc { get; private set; }
    public string CorrelationId { get; private set; }
}

/// <summary>
/// Provision disponible d'un client = dette de la société envers lui (RM-502). PROJECTION du registre : aucun setter
/// public, la seule façon de la faire varier fabrique le mouvement correspondant. Deux consommations simultanées
/// sont arbitrées par la version de ligne ; la perdante relit le solde et peut être refusée (RM-503).
/// </summary>
public sealed class SoldeProvision : IEntiteSociete
{
    private SoldeProvision() { Devise = string.Empty; }

    private SoldeProvision(Guid societeId, Guid clientId, string devise)
    {
        SocieteId = societeId;
        ClientId = clientId;
        Devise = devise;
    }

    public Guid SocieteId { get; private set; }
    public Guid ClientId { get; private set; }
    public string Devise { get; private set; }
    public decimal Solde { get; private set; }
    public DateTime? DernierMouvementUtc { get; private set; }

    public Montant Disponible => new(Solde, new Devise(Devise));

    public static SoldeProvision Ouvrir(Client client) => new(client.SocieteId, client.Id, client.Devise);

    public MouvementProvision Deposer(decimal montant, string? reference, string motif, Guid acteurId, DateTime dateUtc, string correlationId)
        => Mouvementer(TypeMouvementProvision.Depot, montant, "Depot", reference, motif, acteurId, dateUtc, correlationId);

    /// <param name="documentType">Pièce qui consomme la provision, en pratique une vente (« Vente »).</param>
    public MouvementProvision Consommer(decimal montant, string documentType, string documentReference, string motif, Guid acteurId, DateTime dateUtc, string correlationId)
        => Mouvementer(TypeMouvementProvision.Consommation, montant, Garde.NonVide(documentType, "Le type de document"),
            Garde.NonVide(documentReference, "La référence du document qui consomme la provision"), motif, acteurId, dateUtc, correlationId);

    /// <summary>Appelé uniquement par la validation d'une <see cref="DemandeRemboursementProvision"/> (RM-504).</summary>
    public MouvementProvision Rembourser(DemandeRemboursementProvision demande, Guid acteurId, DateTime dateUtc, string correlationId)
    {
        Garde.Verifier(demande.ClientId == ClientId && demande.SocieteId == SocieteId, "RM-504", "La demande de remboursement ne concerne pas ce client.");
        Garde.Verifier(demande.Statut == StatutRemboursement.Validee, "RM-504", "Un remboursement de provision exige une demande validée.");
        return Mouvementer(TypeMouvementProvision.Remboursement, demande.Montant, "DemandeRemboursement", demande.Id.ToString(), demande.Motif, acteurId, dateUtc, correlationId);
    }

    private MouvementProvision Mouvementer(TypeMouvementProvision type, decimal montant, string? documentType, string? documentReference, string motif,
        Guid acteurId, DateTime dateUtc, string correlationId)
    {
        Garde.Verifier(!string.IsNullOrWhiteSpace(motif), "RM-001", "Un motif est obligatoire pour tout mouvement de provision.");
        Garde.Verifier(acteurId != Guid.Empty, "RM-001", "Un mouvement de provision exige un acteur identifié.");
        Garde.Verifier(montant > 0m, "RM-502", "Le montant d'un mouvement de provision est strictement positif : le sens est déduit du type.");
        Client.VerifierMontant(montant, "Le montant");

        var signe = type == TypeMouvementProvision.Depot ? montant : -montant;
        var nouveauSolde = Solde + signe;
        Garde.Verifier(nouveauSolde >= 0m, "RM-503",
            $"Provision insuffisante : {Solde:0.##} {Devise} disponible(s), {montant:0.##} demandé(s).");

        Solde = nouveauSolde;
        DernierMouvementUtc = dateUtc;
        return new MouvementProvision(this, type, signe, documentType, documentReference, motif.Trim(), acteurId, dateUtc, correlationId);
    }
}

public enum StatutRemboursement { EnAttente, Validee, Refusee }

/// <summary>
/// RM-504 : rendre de l'argent à un client est une opération autorisée ET validée. Le vendeur demande, une autre
/// personne (chef financier, directeur, PDG) décide ; au-delà du seuil paramétré (D-matrice : 50 000 MRU), seul le
/// PDG peut valider. Le solde est vérifié au moment de la validation, pas de la demande : entre-temps le client a pu
/// consommer sa provision.
/// </summary>
public sealed class DemandeRemboursementProvision : RacineAgregat, IEntiteSociete
{
    private DemandeRemboursementProvision() { Devise = Motif = string.Empty; }

    private DemandeRemboursementProvision(Client client, decimal montant, string motif, bool exigePdg, Guid demandeParId, DateTime maintenantUtc)
    {
        SocieteId = client.SocieteId;
        ClientId = client.Id;
        Montant = montant;
        Devise = client.Devise;
        Motif = motif;
        ExigePdg = exigePdg;
        DemandeParId = demandeParId;
        DemandeLeUtc = maintenantUtc;
        Statut = StatutRemboursement.EnAttente;
    }

    public Guid SocieteId { get; private set; }
    public Guid ClientId { get; private set; }
    public decimal Montant { get; private set; }
    public string Devise { get; private set; }
    public string Motif { get; private set; }

    /// <summary>Figé à la demande : changer le seuil après coup ne change pas le niveau de validation exigé.</summary>
    public bool ExigePdg { get; private set; }
    public StatutRemboursement Statut { get; private set; }
    public Guid DemandeParId { get; private set; }
    public DateTime DemandeLeUtc { get; private set; }
    public Guid? DecideParId { get; private set; }
    public DateTime? DecideLeUtc { get; private set; }
    public string? MotifRefus { get; private set; }
    public Guid? MouvementId { get; private set; }

    /// <param name="seuilPdg">Montant au-delà duquel seul le PDG peut valider (paramètre de la société).</param>
    public static DemandeRemboursementProvision Demander(Client client, decimal montant, string? motif, decimal seuilPdg, Guid demandeParId, DateTime maintenantUtc)
    {
        Client.VerifierMontant(montant, "Le montant à rembourser");
        Garde.Verifier(montant > 0m, "RM-504", "Le montant à rembourser est strictement positif.");
        var demande = new DemandeRemboursementProvision(client, montant, Garde.NonVide(motif, "Le motif du remboursement"), montant > seuilPdg, demandeParId, maintenantUtc);
        demande.Lever(new RemboursementProvisionDemande(demande.Id, client.SocieteId, client.Id, montant, client.Devise, demande.ExigePdg, demandeParId));
        return demande;
    }

    /// <param name="validateurEstPdg">Vrai si le validateur détient la permission de validation au-delà du seuil.</param>
    public void Valider(Guid validateurId, bool validateurEstPdg, DateTime maintenantUtc)
    {
        Decider(validateurId, maintenantUtc);
        Garde.Verifier(!ExigePdg || validateurEstPdg, "RM-504", "Ce remboursement dépasse le seuil : seul le PDG peut le valider.");
        Statut = StatutRemboursement.Validee;
    }

    /// <summary>Rattache le mouvement de registre produit par la validation (traçabilité demande → mouvement).</summary>
    public void Rattacher(MouvementProvision mouvement)
    {
        Garde.Verifier(Statut == StatutRemboursement.Validee && MouvementId is null, "RM-504", "Mouvement déjà rattaché ou demande non validée.");
        MouvementId = mouvement.Id;
        Lever(new RemboursementProvisionValide(Id, SocieteId, ClientId, Montant, Devise, mouvement.Id, DecideParId!.Value));
    }

    public void Refuser(Guid validateurId, string? motif, DateTime maintenantUtc)
    {
        Decider(validateurId, maintenantUtc);
        MotifRefus = Garde.NonVide(motif, "Le motif du refus");
        Statut = StatutRemboursement.Refusee;
    }

    private void Decider(Guid validateurId, DateTime maintenantUtc)
    {
        Garde.Verifier(Statut == StatutRemboursement.EnAttente, "RM-504", "Cette demande de remboursement a déjà été décidée.");
        Garde.Verifier(validateurId != DemandeParId, "RM-007", "Celui qui demande un remboursement ne peut pas le valider.");
        DecideParId = validateurId;
        DecideLeUtc = maintenantUtc;
    }
}

public sealed record RemboursementProvisionDemande(Guid DemandeId, Guid SocieteId, Guid ClientId, decimal Montant, string Devise, bool ExigePdg, Guid DemandeParId) : EvenementDomaine;

/// <summary>Le versement effectif au client (caisse, virement) sera tracé par la Trésorerie (lot POS / caisse).</summary>
public sealed record RemboursementProvisionValide(Guid DemandeId, Guid SocieteId, Guid ClientId, decimal Montant, string Devise, Guid MouvementId, Guid ValideParId) : EvenementDomaine;
