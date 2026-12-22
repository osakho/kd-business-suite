using KdBusiness.Contracts.Configuration;
using KdBusiness.Contracts.Organization;
using KdBusiness.Contracts.Payments;
using KdBusiness.Payments.Domain;
using KdBusiness.SharedKernel;

namespace KdBusiness.Payments.Application;

/// <summary>Ce que la passerelle répond quand on lui demande où en est une transaction.</summary>
public enum EtatTransaction { EnAttente, Payee, Echouee, Inconnue }

public sealed record InitiationPaiement(string ReferenceExterne, string? Instructions);

public sealed record StatutTransaction(EtatTransaction Etat, decimal? MontantPaye, string? Motif = null);

/// <summary>Notification de webhook une fois lue selon le format propre au fournisseur.</summary>
public sealed record NotificationLue(string IdNotification, string ReferenceExterne, EtatTransaction Etat, decimal Montant);

/// <summary>
/// Contrat INTERNE d'un fournisseur de paiement mobile (architecture §4.10, RM-010). Bankily, Masrvi, Seddad et
/// BIMBANK sont simulés derrière cette interface tant que nous n'avons pas leur documentation officielle : aucun
/// format, URL ou signature réels n'est inventé. Chaque adaptateur réel implémentera ces quatre opérations.
/// </summary>
public interface IPasserellePaiement
{
    MoyenPaiement Fournisseur { get; }

    Task<InitiationPaiement> InitierAsync(Guid societeId, string numeroEncaissement, decimal montant, string devise, string telephonePayeur, CancellationToken ct);

    /// <summary>Re-vérification du statut auprès du fournisseur (menaces : altération de webhook).</summary>
    Task<StatutTransaction> InterrogerAsync(string referenceExterne, CancellationToken ct);

    /// <summary>Vérifie l'authenticité du corps reçu. Sans secret configuré : toujours faux (refus par défaut).</summary>
    bool SignatureValide(string corps, string? signature);

    /// <summary>Lit le corps d'un webhook ; null si illisible.</summary>
    NotificationLue? Lire(string corps);
}

/// <summary>Levée par la persistance quand une autre transaction a modifié le même encaissement.</summary>
public sealed class ConflitConcurrenceException : Exception
{
    public ConflitConcurrenceException() : base("Conflit de concurrence.") { }

    public ConflitConcurrenceException(string message) : base(message) { }

    public ConflitConcurrenceException(string message, Exception inner) : base(message, inner) { }
}

/// <summary>Levée quand une notification valide a déjà été reçue (même identifiant chez le même fournisseur).</summary>
public sealed class NotificationDejaRecueException(string message, Exception inner) : Exception(message, inner);

public interface IDepotPaiements
{
    Task<Encaissement?> TrouverAsync(Guid societeId, Guid id, CancellationToken ct);
    Task<Encaissement?> TrouverParReferenceAsync(Guid societeId, MoyenPaiement fournisseur, string referenceExterne, CancellationToken ct);
    Task<IReadOnlyList<Encaissement>> ListerAsync(Guid societeId, string? documentReference, CancellationToken ct);
    Task<bool> NotificationDejaRecueAsync(MoyenPaiement fournisseur, string idNotification, CancellationToken ct);
    void Ajouter(Encaissement encaissement);
    void Ajouter(NotificationPasserelle notification);
    void Publier(EncaissementConfirmeIntegration evenement);
    Task EnregistrerAsync(CancellationToken ct);
    void Reinitialiser();
}

public sealed record EncaissementDto(Guid Id, string Numero, string Moyen, decimal Montant, string Devise, string Statut, string? Source, string? ReferenceExterne,
    string? DocumentType, string? DocumentReference, string? Instructions, Guid CreeParId, DateTime CreeLeUtc, DateTime? ConfirmeLeUtc, string? MotifEchec)
{
    public static EncaissementDto De(Encaissement e, string? instructions = null) => new(e.Id, e.Numero, e.Moyen.ToString(), e.Montant, e.Devise, e.Statut.ToString(),
        e.Source?.ToString(), e.ReferenceExterne, e.DocumentType, e.DocumentReference, instructions, e.CreeParId, e.CreeLeUtc, e.ConfirmeLeUtc, e.MotifEchec);
}

public sealed record EncaisserCommande(Guid SocieteId, MoyenPaiement Moyen, decimal Montant, string? DocumentType, string? DocumentReference, string? TelephonePayeur);

/// <summary>Résultat d'un webhook, renvoyé au fournisseur : 200 dans tous les cas traités, pour qu'il cesse de réessayer.</summary>
public sealed record AccuseWebhook(string Resultat);

/// <summary>
/// Cas d'utilisation des encaissements (V-11, RM-301, RM-307, RM-010). Trois chemins mènent à « confirmé » :
/// la saisie d'espèces, le webhook signé du fournisseur, l'interrogation du fournisseur. Les trois passent par la
/// même méthode idempotente du domaine, sous contrôle de version : un paiement confirmé deux fois reste UN encaissement.
/// </summary>
public sealed class ServicePaiements(
    IDepotPaiements depot,
    IEnumerable<IPasserellePaiement> passerelles,
    ILectureSocietes societes,
    INumeroteurDocuments numeroteur,
    IContexteExecution contexte,
    IHorloge horloge)
{
    public const int TentativesMax = 5;

    public async Task<Resultat<IReadOnlyList<EncaissementDto>>> ListerAsync(Guid societeId, string? documentReference, CancellationToken ct)
        => Visible(societeId) ? Resultat<IReadOnlyList<EncaissementDto>>.Succes((await depot.ListerAsync(societeId, documentReference, ct)).Select(e => EncaissementDto.De(e)).ToList()) : Erreur.Introuvable("Société");

    public async Task<Resultat<EncaissementDto>> TrouverAsync(Guid societeId, Guid id, CancellationToken ct)
        => await depot.TrouverAsync(societeId, id, ct) is { } e ? EncaissementDto.De(e) : Erreur.Introuvable("Encaissement");

    public async Task<Resultat<EncaissementDto>> EncaisserAsync(EncaisserCommande c, CancellationToken ct)
    {
        if (!Visible(c.SocieteId) || await societes.TrouverAsync(c.SocieteId, ct) is not { } societe)
        {
            return Erreur.Introuvable("Société");
        }

        Garde.Verifier(c.Moyen != MoyenPaiement.Virement, "RM-301", "Les virements sont rapprochés avec le relevé bancaire (Trésorerie, phase 4), pas saisis en caisse.");
        var maintenant = Maintenant();
        var numero = await numeroteur.ProchainNumeroAsync(c.SocieteId, societe.Code, "ENC", maintenant.Year, ct);
        var encaissement = Encaissement.Creer(c.SocieteId, numero, c.Moyen, c.Montant, new Devise(societe.DeviseParDefaut), c.DocumentType, c.DocumentReference,
            c.TelephonePayeur, Acteur(), maintenant);
        string? instructions = null;
        if (MoyensPaiement.EstMobile(c.Moyen))
        {
            var initiation = await Passerelle(c.Moyen).InitierAsync(c.SocieteId, numero, c.Montant, encaissement.Devise, encaissement.TelephonePayeur!, ct);
            encaissement.AttacherReferenceExterne(initiation.ReferenceExterne);
            instructions = initiation.Instructions;
        }

        depot.Ajouter(encaissement);
        PublierSiConfirme(encaissement, IssueConfirmation.Confirme);
        await depot.EnregistrerAsync(ct);
        return EncaissementDto.De(encaissement, instructions);
    }

    /// <summary>
    /// Le caissier ne déclare pas qu'un paiement mobile est arrivé : il demande au fournisseur (menace F6). Utile quand
    /// le webhook tarde. Rejouer l'appel ne crée rien de plus (RM-307).
    /// </summary>
    public async Task<Resultat<EncaissementDto>> InterrogerAsync(Guid societeId, Guid id, CancellationToken ct)
    {
        var e = await depot.TrouverAsync(societeId, id, ct);
        if (e is null)
        {
            return Erreur.Introuvable("Encaissement");
        }

        if (e.Statut != StatutEncaissement.EnAttente || e.ReferenceExterne is null)
        {
            return EncaissementDto.De(e);
        }

        var statut = await Passerelle(e.Moyen).InterrogerAsync(e.ReferenceExterne, ct);
        var resultat = await AppliquerAsync(societeId, id, statut, SourceConfirmation.Interrogation, ct);
        return resultat.EstSucces ? EncaissementDto.De(resultat.Valeur!) : resultat.Erreur!;
    }

    /// <summary>
    /// Webhook d'un fournisseur. Ordre des contrôles : signature (sinon rejet, mais la preuve est gardée) → doublon
    /// de notification (clé d'idempotence = identifiant de notification) → re-vérification auprès du fournisseur →
    /// confirmation idempotente. Le webhook seul ne suffit jamais : un corps rejoué ou forgé ne confirme rien.
    /// </summary>
    public async Task<Resultat<AccuseWebhook>> TraiterWebhookAsync(Guid societeId, MoyenPaiement fournisseur, string corps, string? signature, CancellationToken ct)
    {
        if (!MoyensPaiement.EstMobile(fournisseur) || passerelles.All(p => p.Fournisseur != fournisseur))
        {
            return Erreur.Introuvable("Fournisseur");
        }

        var passerelle = Passerelle(fournisseur);
        var maintenant = Maintenant();
        var lue = passerelle.Lire(corps);
        var idNotification = lue?.IdNotification ?? $"illisible-{Guid.NewGuid():N}";
        if (!passerelle.SignatureValide(corps, signature) || lue is null)
        {
            depot.Ajouter(new NotificationPasserelle(societeId, fournisseur, idNotification, lue?.ReferenceExterne, Tronquer(corps), false, maintenant, "Rejetee"));
            await depot.EnregistrerAsync(ct);
            throw new RegleMetierException("RM-307", "Notification de paiement non authentifiée : ignorée.");
        }

        if (await depot.NotificationDejaRecueAsync(fournisseur, lue.IdNotification, ct))
        {
            return new AccuseWebhook("Doublon");
        }

        var encaissement = await depot.TrouverParReferenceAsync(societeId, fournisseur, lue.ReferenceExterne, ct);
        var resultat = "Inconnu";
        if (encaissement is not null)
        {
            // Ne jamais croire le corps du webhook sur parole : on redemande au fournisseur l'état de la transaction.
            var statut = await passerelle.InterrogerAsync(lue.ReferenceExterne, ct);
            var application = await AppliquerAsync(societeId, encaissement.Id, statut, SourceConfirmation.Webhook, ct);
            resultat = application.EstSucces ? application.Valeur!.Statut.ToString() : application.Erreur!.Message;
        }

        depot.Ajouter(new NotificationPasserelle(societeId, fournisseur, lue.IdNotification, lue.ReferenceExterne, Tronquer(corps), true, maintenant, resultat));
        try
        {
            await depot.EnregistrerAsync(ct);
        }
        catch (NotificationDejaRecueException)
        {
            depot.Reinitialiser();
            return new AccuseWebhook("Doublon");
        }

        return new AccuseWebhook(resultat);
    }

    /// <summary>Applique l'état du fournisseur à l'encaissement, avec nouvelles tentatives si une autre confirmation arrive en même temps.</summary>
    private async Task<Resultat<Encaissement>> AppliquerAsync(Guid societeId, Guid id, StatutTransaction statut, SourceConfirmation source, CancellationToken ct)
    {
        for (var tentative = 1; ; tentative++)
        {
            var e = await depot.TrouverAsync(societeId, id, ct);
            if (e is null)
            {
                return Erreur.Introuvable("Encaissement");
            }

            switch (statut.Etat)
            {
                case EtatTransaction.Payee when e.Statut != StatutEncaissement.Echoue:
                    PublierSiConfirme(e, e.Confirmer(statut.MontantPaye ?? 0m, source, Maintenant()));
                    break;
                case EtatTransaction.Echouee when e.Statut == StatutEncaissement.EnAttente:
                    e.Echouer(statut.Motif ?? "Refusé par le fournisseur");
                    break;
                default:
                    return e;
            }

            try
            {
                await depot.EnregistrerAsync(ct);
                return e;
            }
            catch (ConflitConcurrenceException) when (tentative < TentativesMax)
            {
                depot.Reinitialiser();
            }
            catch (ConflitConcurrenceException)
            {
                depot.Reinitialiser();
                return Erreur.Conflit("Encaissement très sollicité : réessayer.");
            }
        }
    }

    private void PublierSiConfirme(Encaissement e, IssueConfirmation issue)
    {
        if (issue == IssueConfirmation.Confirme && e.Statut == StatutEncaissement.Confirme)
        {
            depot.Publier(new EncaissementConfirmeIntegration(e.Id, e.SocieteId, e.Numero, e.Moyen.ToString(), e.Montant, e.Devise, e.DocumentType, e.DocumentReference,
                e.ReferenceExterne, e.Source!.Value.ToString()));
        }
    }

    private IPasserellePaiement Passerelle(MoyenPaiement moyen)
        => passerelles.FirstOrDefault(p => p.Fournisseur == moyen) ?? throw new RegleMetierException("RM-010", $"Aucune passerelle configurée pour {moyen}.");

    private static string Tronquer(string corps) => corps.Length <= 8000 ? corps : corps[..8000];

    private bool Visible(Guid societeId) => contexte.SocietesAutorisees.Contains(societeId);

    private Guid Acteur() => contexte.UtilisateurId ?? throw new RegleMetierException("RM-001", "Opération sans utilisateur identifié.");

    private DateTime Maintenant()
    {
        var d = horloge.MaintenantUtc.UtcDateTime;
        return new DateTime(d.Ticks - (d.Ticks % TimeSpan.TicksPerMillisecond), DateTimeKind.Utc);
    }
}
