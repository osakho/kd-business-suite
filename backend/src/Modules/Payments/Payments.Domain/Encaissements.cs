using KdBusiness.SharedKernel;

namespace KdBusiness.Payments.Domain;

/// <summary>Moyens de paiement (RM-301). Provision et crédit ne sont pas de l'argent reçu : ils restent dans le module Ventes.</summary>
public enum MoyenPaiement { Especes, Bankily, Masrvi, Seddad, BIMBANK, Virement }

public static class MoyensPaiement
{
    /// <summary>Paiement mobile : confirmé par le fournisseur (webhook ou interrogation), jamais par la parole du caissier.</summary>
    public static bool EstMobile(MoyenPaiement moyen) => moyen is MoyenPaiement.Bankily or MoyenPaiement.Masrvi or MoyenPaiement.Seddad or MoyenPaiement.BIMBANK;
}

public enum StatutEncaissement { EnAttente, Confirme, Echoue }

/// <summary>Qui a établi que l'argent est arrivé : la main du caissier (espèces) ou le fournisseur (webhook, interrogation).</summary>
public enum SourceConfirmation { Comptant, Webhook, Interrogation }

/// <summary>Issue d'une confirmation : la seconde confirmation d'un même paiement ne fait rien (RM-307).</summary>
public enum IssueConfirmation { Confirme, DejaConfirme }

/// <summary>
/// Encaissement (V-11) : de l'argent reçu pour un document (une vente, un dépôt de provision). RM-307 : il ne peut
/// être confirmé qu'une fois, quel que soit le nombre de webhooks, d'interrogations ou de clics reçus. Un paiement
/// mobile n'est JAMAIS confirmé sur la seule déclaration d'un utilisateur (menace F6) : seul le fournisseur fait foi.
/// </summary>
public sealed class Encaissement : RacineAgregat, IEntiteSociete
{
    private Encaissement() { Numero = Devise = string.Empty; }

    private Encaissement(Guid societeId, string numero, MoyenPaiement moyen, decimal montant, string devise, string? documentType, string? documentReference,
        string? telephonePayeur, Guid creeParId, DateTime maintenantUtc)
    {
        SocieteId = societeId;
        Numero = numero;
        Moyen = moyen;
        Montant = montant;
        Devise = devise;
        DocumentType = documentType;
        DocumentReference = documentReference;
        TelephonePayeur = telephonePayeur;
        CreeParId = creeParId;
        CreeLeUtc = maintenantUtc;
        Statut = StatutEncaissement.EnAttente;
    }

    public Guid SocieteId { get; private set; }
    public string Numero { get; private set; }
    public MoyenPaiement Moyen { get; private set; }
    public decimal Montant { get; private set; }
    public string Devise { get; private set; }

    /// <summary>Pièce réglée par cet encaissement (ex. « Vente » + numéro).</summary>
    public string? DocumentType { get; private set; }
    public string? DocumentReference { get; private set; }
    public string? TelephonePayeur { get; private set; }

    /// <summary>Référence de la transaction chez le fournisseur : unique par fournisseur (un paiement = un encaissement).</summary>
    public string? ReferenceExterne { get; private set; }
    public StatutEncaissement Statut { get; private set; }
    public SourceConfirmation? Source { get; private set; }
    public string? MotifEchec { get; private set; }
    public Guid CreeParId { get; private set; }
    public DateTime CreeLeUtc { get; private set; }
    public DateTime? ConfirmeLeUtc { get; private set; }

    public Montant Valeur => new(Montant, new Devise(Devise));

    public static Encaissement Creer(Guid societeId, string numero, MoyenPaiement moyen, decimal montant, Devise devise, string? documentType, string? documentReference,
        string? telephonePayeur, Guid creeParId, DateTime maintenantUtc)
    {
        Garde.Verifier(montant > 0m, "RM-005", "Le montant d'un encaissement est strictement positif.");
        Garde.Verifier(decimal.Round(montant, 2) == montant, "RM-005", "Le montant d'un encaissement a au plus 2 décimales.");
        Garde.Verifier(!MoyensPaiement.EstMobile(moyen) || !string.IsNullOrWhiteSpace(telephonePayeur), "RM-301",
            "Un paiement mobile exige le numéro de téléphone du payeur.");
        var e = new Encaissement(societeId, Garde.NonVide(numero, "Le numéro"), moyen, montant, devise.Code, Nettoyer(documentType), Nettoyer(documentReference),
            Nettoyer(telephonePayeur), creeParId, maintenantUtc);

        // Les espèces sont dans la main du caissier : l'encaissement est acquis à la saisie. Le reste attend une preuve.
        if (moyen == MoyenPaiement.Especes)
        {
            e.Confirmer(montant, SourceConfirmation.Comptant, maintenantUtc);
        }

        return e;
    }

    public void AttacherReferenceExterne(string reference)
    {
        Garde.Verifier(ReferenceExterne is null, "RM-307", "Cet encaissement a déjà une référence chez le fournisseur.");
        ReferenceExterne = Garde.NonVide(reference, "La référence externe");
    }

    /// <summary>
    /// RM-307 : idempotent. Un encaissement déjà confirmé renvoie <see cref="IssueConfirmation.DejaConfirme"/> sans
    /// rien changer ni publier. Un montant différent de celui attendu est refusé : on ne « complète » pas une vente
    /// avec un paiement partiel silencieux.
    /// </summary>
    public IssueConfirmation Confirmer(decimal montantRecu, SourceConfirmation source, DateTime maintenantUtc)
    {
        if (Statut == StatutEncaissement.Confirme)
        {
            return IssueConfirmation.DejaConfirme;
        }

        Garde.Verifier(Statut == StatutEncaissement.EnAttente, "RM-307", "Cet encaissement a échoué : il ne peut plus être confirmé, en créer un nouveau.");
        Garde.Verifier(source != SourceConfirmation.Comptant || Moyen == MoyenPaiement.Especes, "RM-307", "Seules les espèces sont confirmées à la saisie.");
        Garde.Verifier(montantRecu == Montant, "RM-307", $"Montant reçu ({montantRecu:0.##}) différent du montant attendu ({Montant:0.##} {Devise}).");
        Statut = StatutEncaissement.Confirme;
        Source = source;
        ConfirmeLeUtc = maintenantUtc;
        return IssueConfirmation.Confirme;
    }

    public void Echouer(string motif)
    {
        Garde.Verifier(Statut == StatutEncaissement.EnAttente, "RM-307", "Seul un encaissement en attente peut échouer.");
        Statut = StatutEncaissement.Echoue;
        MotifEchec = Garde.NonVide(motif, "Le motif d'échec");
    }

    private static string? Nettoyer(string? valeur) => string.IsNullOrWhiteSpace(valeur) ? null : valeur.Trim();
}

/// <summary>
/// Notification brute reçue d'un fournisseur (webhook), conservée telle quelle en ajout seul : c'est la preuve en cas
/// de litige. Les notifications à signature invalide sont gardées aussi (enquête), mais n'ont aucun effet.
/// </summary>
public sealed class NotificationPasserelle : Entite, IEntiteSociete, IRegistreImmuable
{
    private NotificationPasserelle() { Fournisseur = IdNotification = PayloadBrut = string.Empty; }

    public NotificationPasserelle(Guid societeId, MoyenPaiement fournisseur, string idNotification, string? referenceExterne, string payloadBrut,
        bool signatureValide, DateTime recueLeUtc, string resultat)
    {
        SocieteId = societeId;
        Fournisseur = fournisseur.ToString();
        IdNotification = idNotification;
        ReferenceExterne = referenceExterne;
        PayloadBrut = payloadBrut;
        SignatureValide = signatureValide;
        RecueLeUtc = recueLeUtc;
        Resultat = resultat;
    }

    public Guid SocieteId { get; private set; }
    public string Fournisseur { get; private set; }

    /// <summary>Identifiant de la notification chez le fournisseur : la clé d'idempotence du webhook (RM-307).</summary>
    public string IdNotification { get; private set; }
    public string? ReferenceExterne { get; private set; }
    public string PayloadBrut { get; private set; }
    public bool SignatureValide { get; private set; }
    public DateTime RecueLeUtc { get; private set; }

    /// <summary>Ce que le système en a fait : Confirme, DejaConfirme, Rejetee, Doublon…</summary>
    public string Resultat { get; private set; } = string.Empty;
}
