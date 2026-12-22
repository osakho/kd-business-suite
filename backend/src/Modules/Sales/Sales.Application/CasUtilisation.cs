using System.Globalization;
using KdBusiness.Contracts.Configuration;
using KdBusiness.Contracts.Identity;
using KdBusiness.Contracts.Organization;
using KdBusiness.Sales.Domain;
using KdBusiness.SharedKernel;

namespace KdBusiness.Sales.Application;

/// <summary>Levée par la persistance quand une autre transaction a modifié la même ligne entre la lecture et l'écriture.</summary>
public sealed class ConflitConcurrenceException : Exception
{
    public ConflitConcurrenceException() : base("Conflit de concurrence.") { }

    public ConflitConcurrenceException(string message) : base(message) { }

    public ConflitConcurrenceException(string message, Exception inner) : base(message, inner) { }
}

/// <summary>Port de persistance du module Ventes (implémenté dans Sales.Persistence).</summary>
public interface IDepotVentes
{
    Task<bool> CodeClientExisteAsync(Guid societeId, string code, CancellationToken ct);
    Task<Client?> TrouverClientAsync(Guid societeId, Guid id, CancellationToken ct);
    Task<IReadOnlyList<Client>> ListerClientsAsync(Guid societeId, string? recherche, CancellationToken ct);
    Task<DerogationCredit?> TrouverDerogationAsync(Guid societeId, Guid id, CancellationToken ct);
    Task<IReadOnlyList<DerogationCredit>> DerogationsActivesAsync(Guid societeId, Guid clientId, CancellationToken ct);
    Task<IReadOnlyList<DerogationCredit>> ListerDerogationsAsync(Guid societeId, StatutDerogation? statut, Guid? clientId, CancellationToken ct);

    /// <summary>Crédit consommé et non réglé du client : somme des restes dus de ses échéances ouvertes.</summary>
    Task<decimal> EncoursCreditAsync(Guid societeId, Guid clientId, CancellationToken ct);
    Task<SoldeProvision?> TrouverSoldeAsync(Guid societeId, Guid clientId, CancellationToken ct);
    Task<IReadOnlyList<MouvementProvision>> ListerMouvementsAsync(Guid societeId, Guid clientId, int max, CancellationToken ct);
    Task<bool> DocumentDejaConsommeAsync(Guid societeId, string documentType, string documentReference, CancellationToken ct);
    Task<IReadOnlyList<EcartProvision>> VerifierProjectionAsync(Guid societeId, CancellationToken ct);
    Task<DemandeRemboursementProvision?> TrouverDemandeAsync(Guid societeId, Guid id, CancellationToken ct);
    Task<IReadOnlyList<DemandeRemboursementProvision>> ListerDemandesAsync(Guid societeId, StatutRemboursement? statut, CancellationToken ct);
    void Ajouter(Client client);
    void Ajouter(DerogationCredit derogation);
    void Ajouter(SoldeProvision solde);
    void Ajouter(MouvementProvision mouvement);
    void Ajouter(DemandeRemboursementProvision demande);
    Task<Vente?> TrouverVenteAsync(Guid societeId, Guid id, CancellationToken ct);
    Task<IReadOnlyList<Vente>> ListerVentesAsync(Guid societeId, DateTime depuisUtc, StatutVente? statut, CancellationToken ct);
    Task<bool> EncaissementDejaUtiliseAsync(Guid encaissementId, CancellationToken ct);
    void Ajouter(Vente vente);
    void Ajouter(EcheanceCredit echeance);

    /// <summary>Enregistre tout dans une transaction. Lève <see cref="ConflitConcurrenceException"/> en cas de course perdue.</summary>
    Task EnregistrerAsync(CancellationToken ct);

    /// <summary>Oublie les changements en cours (avant une nouvelle tentative).</summary>
    void Reinitialiser();
}

/// <summary>Écart entre la projection et la somme du registre : doit toujours être vide.</summary>
public sealed record EcartProvision(Guid ClientId, decimal Solde, decimal SommeMouvements);

public sealed record ClientDto(Guid Id, string Code, string Nom, string? Telephone, string Type, string Devise, decimal PlafondCredit, decimal? PlafondPropose,
    Guid? PlafondProposeParId, bool Bloque, string? MotifBlocage, Guid CreeParId)
{
    public static ClientDto De(Client c) => new(c.Id, c.Code, c.Nom, c.Telephone, c.Type.ToString(), c.Devise, c.PlafondCredit, c.PlafondPropose,
        c.PlafondProposeParId, c.Bloque, c.MotifBlocage, c.CreeParId);
}

public sealed record ControleCreditDto(string Decision, bool Accorde, decimal Montant, decimal Plafond, decimal Encours, decimal Disponible, Guid? DerogationId, string Message)
{
    public static ControleCreditDto De(ControleCredit c) => new(c.Decision.ToString(), c.Accorde, c.Montant, c.Plafond, c.Encours, c.Disponible, c.DerogationId, c.Message);
}

public sealed record DerogationDto(Guid Id, Guid ClientId, decimal Montant, string Devise, string Motif, string Statut, Guid DemandeParId, Guid? DecideParId, DateTime? ExpireLeUtc)
{
    public static DerogationDto De(DerogationCredit d) => new(d.Id, d.ClientId, d.Montant, d.Devise, d.Motif, d.Statut.ToString(), d.DemandeParId, d.DecideParId, d.ExpireLeUtc);
}

public sealed record MouvementProvisionDto(Guid Id, string Type, decimal Montant, decimal SoldeApres, string? DocumentType, string? DocumentReference,
    string Motif, Guid ActeurId, DateTime DateUtc, string CorrelationId)
{
    public static MouvementProvisionDto De(MouvementProvision m) => new(m.Id, m.Type.ToString(), m.Montant, m.SoldeApres, m.DocumentType, m.DocumentReference,
        m.Motif, m.ActeurId, m.DateUtc, m.CorrelationId);
}

public sealed record ProvisionDto(Guid ClientId, decimal Solde, string Devise, IReadOnlyList<MouvementProvisionDto> Mouvements);

public sealed record DemandeRemboursementDto(Guid Id, Guid ClientId, decimal Montant, string Devise, string Motif, bool ExigePdg, string Statut,
    Guid DemandeParId, Guid? DecideParId, string? MotifRefus, Guid? MouvementId)
{
    public static DemandeRemboursementDto De(DemandeRemboursementProvision d) => new(d.Id, d.ClientId, d.Montant, d.Devise, d.Motif, d.ExigePdg, d.Statut.ToString(),
        d.DemandeParId, d.DecideParId, d.MotifRefus, d.MouvementId);
}

public sealed record CreerClientCommande(Guid SocieteId, string Code, string Nom, TypeClient Type, string? Telephone, decimal PlafondCredit);

/// <summary>
/// Cas d'utilisation clients et crédit (V-07, RM-501). L'acteur vient du jeton, le motif de l'en-tête X-Motif : rien
/// de ce qui sert à la séparation des tâches ou à l'audit n'est lu dans le corps de la requête.
/// </summary>
public sealed class ServiceClients(
    IDepotVentes depot,
    ILectureSocietes societes,
    ILectureParametres parametres,
    IContexteExecution contexte,
    IHorloge horloge)
{
    public async Task<Resultat<IReadOnlyList<ClientDto>>> ListerAsync(Guid societeId, string? recherche, CancellationToken ct)
        => Visible(societeId) ? Resultat<IReadOnlyList<ClientDto>>.Succes((await depot.ListerClientsAsync(societeId, recherche, ct)).Select(ClientDto.De).ToList()) : Erreur.Introuvable("Société");

    public async Task<Resultat<ClientDto>> TrouverAsync(Guid societeId, Guid id, CancellationToken ct)
        => await depot.TrouverClientAsync(societeId, id, ct) is { } c ? ClientDto.De(c) : Erreur.Introuvable("Client");

    public async Task<Resultat<ClientDto>> CreerAsync(CreerClientCommande c, CancellationToken ct)
    {
        if (!Visible(c.SocieteId) || await societes.TrouverAsync(c.SocieteId, ct) is not { } societe)
        {
            return Erreur.Introuvable("Société");
        }

        if (await depot.CodeClientExisteAsync(c.SocieteId, c.Code.Trim().ToUpperInvariant(), ct))
        {
            return Erreur.Conflit($"Le code client « {c.Code} » existe déjà.");
        }

        var client = Client.Creer(c.SocieteId, c.Code, c.Nom, c.Type, new Devise(societe.DeviseParDefaut), Acteur(), Maintenant(), c.Telephone, c.PlafondCredit);
        depot.Ajouter(client);
        await depot.EnregistrerAsync(ct);
        return ClientDto.De(client);
    }

    public Task<Resultat<ClientDto>> ModifierPlafondAsync(Guid societeId, Guid id, decimal plafond, CancellationToken ct)
        => ModifierAsync(societeId, id, "modifier un plafond de crédit", c => c.ModifierPlafond(plafond, Acteur()), ct);

    public Task<Resultat<ClientDto>> ValiderPlafondAsync(Guid societeId, Guid id, CancellationToken ct)
        => ModifierAsync(societeId, id, null, c => c.ValiderPlafond(Acteur()), ct);

    public Task<Resultat<ClientDto>> BloquerAsync(Guid societeId, Guid id, CancellationToken ct)
        => ModifierAsync(societeId, id, null, c => c.Bloquer(contexte.Motif, Acteur(), Maintenant()), ct);

    public Task<Resultat<ClientDto>> DebloquerAsync(Guid societeId, Guid id, CancellationToken ct)
        => ModifierAsync(societeId, id, "débloquer un client", c => c.Debloquer(Acteur()), ct);

    /// <summary>RM-501 : peut-on vendre ce montant à crédit à ce client maintenant ? Le POS (V-09) appellera la même règle.</summary>
    public async Task<Resultat<ControleCreditDto>> ControlerCreditAsync(Guid societeId, Guid id, decimal montant, CancellationToken ct)
    {
        var client = await depot.TrouverClientAsync(societeId, id, ct);
        if (client is null)
        {
            return Erreur.Introuvable("Client");
        }

        var maintenant = Maintenant();
        var derogation = (await depot.DerogationsActivesAsync(societeId, id, ct)).Where(d => d.Couvre(montant, maintenant)).MinBy(d => d.Montant);
        var encours = await depot.EncoursCreditAsync(societeId, id, ct);
        return ControleCreditDto.De(RegleCredit.Controler(client, encours, montant, maintenant, derogation));
    }

    /// <summary>Liste des dérogations (écran PDG) : les plus récentes d'abord, filtrables par statut et par client.</summary>
    public async Task<Resultat<IReadOnlyList<DerogationDto>>> ListerDerogationsAsync(Guid societeId, StatutDerogation? statut, Guid? clientId, CancellationToken ct)
        => Visible(societeId)
            ? Resultat<IReadOnlyList<DerogationDto>>.Succes((await depot.ListerDerogationsAsync(societeId, statut, clientId, ct)).Select(DerogationDto.De).ToList())
            : Erreur.Introuvable("Société");

    public async Task<Resultat<DerogationDto>> DemanderDerogationAsync(Guid societeId, Guid clientId, decimal montant, CancellationToken ct)
    {
        var client = await depot.TrouverClientAsync(societeId, clientId, ct);
        if (client is null)
        {
            return Erreur.Introuvable("Client");
        }

        var derogation = DerogationCredit.Demander(client, montant, contexte.Motif, Acteur(), Maintenant());
        depot.Ajouter(derogation);
        await depot.EnregistrerAsync(ct);
        return DerogationDto.De(derogation);
    }

    public async Task<Resultat<DerogationDto>> DeciderDerogationAsync(Guid societeId, Guid id, bool accorder, CancellationToken ct)
    {
        var derogation = await depot.TrouverDerogationAsync(societeId, id, ct);
        if (derogation is null)
        {
            return Erreur.Introuvable("Dérogation");
        }

        if (accorder)
        {
            var heures = int.Parse(await parametres.ValeurAsync(societeId, ClesParametres.ValiditeDerogationCreditHeures, ct), CultureInfo.InvariantCulture);
            derogation.Accorder(Acteur(), Maintenant(), TimeSpan.FromHours(heures));
        }
        else
        {
            derogation.Refuser(Acteur(), Maintenant());
        }

        await depot.EnregistrerAsync(ct);
        return DerogationDto.De(derogation);
    }

    private async Task<Resultat<ClientDto>> ModifierAsync(Guid societeId, Guid id, string? actionAvecMotif, Action<Client> action, CancellationToken ct)
    {
        var client = await depot.TrouverClientAsync(societeId, id, ct);
        if (client is null)
        {
            return Erreur.Introuvable("Client");
        }

        if (actionAvecMotif is not null)
        {
            Garde.Verifier(!string.IsNullOrWhiteSpace(contexte.Motif), "RM-001", $"Un motif est obligatoire pour {actionAvecMotif} (en-tête X-Motif).");
        }

        action(client);
        await depot.EnregistrerAsync(ct);
        return ClientDto.De(client);
    }

    private bool Visible(Guid societeId) => contexte.SocietesAutorisees.Contains(societeId);

    private Guid Acteur() => contexte.UtilisateurId ?? throw new RegleMetierException("RM-001", "Opération sans utilisateur identifié.");

    private DateTime Maintenant() => Horodatage.Tronquer(horloge);
}

/// <summary>
/// Cas d'utilisation des provisions (V-08, RM-502..504). Même mécanique que le stock : lire le solde, appliquer la
/// règle dans le domaine, écrire avec contrôle de version, et réessayer si une autre opération a gagné la course.
/// </summary>
public sealed class ServiceProvisions(
    IDepotVentes depot,
    ILectureParametres parametres,
    IContexteExecution contexte,
    IHorloge horloge)
{
    public const int TentativesMax = 5;
    public const string DocumentVente = "Vente";

    public async Task<Resultat<ProvisionDto>> ConsulterAsync(Guid societeId, Guid clientId, CancellationToken ct)
    {
        var client = await depot.TrouverClientAsync(societeId, clientId, ct);
        if (client is null)
        {
            return Erreur.Introuvable("Client");
        }

        var solde = await depot.TrouverSoldeAsync(societeId, clientId, ct);
        var mouvements = await depot.ListerMouvementsAsync(societeId, clientId, 500, ct);
        return new ProvisionDto(clientId, solde?.Solde ?? 0m, client.Devise, mouvements.Select(MouvementProvisionDto.De).ToList());
    }

    /// <param name="reference">Reçu de caisse ou référence du versement (justificatif).</param>
    public Task<Resultat<MouvementProvisionDto>> DeposerAsync(Guid societeId, Guid clientId, decimal montant, string? reference, CancellationToken ct)
        => ExecuterSurSoldeAsync(societeId, clientId, (s, acteur, t, _) => Task.FromResult(s.Deposer(montant, reference, Motif(), acteur, t, contexte.CorrelationId)), ct);

    /// <summary>
    /// Une vente ne consomme la provision qu'une fois : la même référence rejouée est refusée. Le contrôle est refait
    /// à chaque tentative, et un index unique le garantit en base même sous concurrence.
    /// </summary>
    public Task<Resultat<MouvementProvisionDto>> ConsommerAsync(Guid societeId, Guid clientId, decimal montant, string documentReference, CancellationToken ct)
        => ExecuterSurSoldeAsync(societeId, clientId, async (s, acteur, t, ct2) =>
        {
            var reference = Garde.NonVide(documentReference, "La référence de la vente");
            Garde.Verifier(!await depot.DocumentDejaConsommeAsync(societeId, DocumentVente, reference, ct2), "RM-502",
                $"La vente « {reference} » a déjà consommé de la provision.");
            return s.Consommer(montant, DocumentVente, reference, Motif(), acteur, t, contexte.CorrelationId);
        }, ct);

    public async Task<Resultat<DemandeRemboursementDto>> DemanderRemboursementAsync(Guid societeId, Guid clientId, decimal montant, CancellationToken ct)
    {
        var client = await depot.TrouverClientAsync(societeId, clientId, ct);
        if (client is null)
        {
            return Erreur.Introuvable("Client");
        }

        var seuil = decimal.Parse(await parametres.ValeurAsync(societeId, ClesParametres.SeuilPdgRemboursementProvision, ct), NumberStyles.Number, CultureInfo.InvariantCulture);
        var demande = DemandeRemboursementProvision.Demander(client, montant, contexte.Motif, seuil, Acteur(), Maintenant());
        depot.Ajouter(demande);
        await depot.EnregistrerAsync(ct);
        return DemandeRemboursementDto.De(demande);
    }

    public async Task<Resultat<IReadOnlyList<DemandeRemboursementDto>>> ListerDemandesAsync(Guid societeId, StatutRemboursement? statut, CancellationToken ct)
        => Visible(societeId)
            ? Resultat<IReadOnlyList<DemandeRemboursementDto>>.Succes((await depot.ListerDemandesAsync(societeId, statut, ct)).Select(DemandeRemboursementDto.De).ToList())
            : Erreur.Introuvable("Société");

    /// <summary>
    /// Validation : la demande et le solde sont écrits dans la même transaction. Si deux validateurs cliquent en même
    /// temps, la version de la demande n'en laisse passer qu'un ; le second relit une demande déjà décidée.
    /// </summary>
    public async Task<Resultat<DemandeRemboursementDto>> DeciderRemboursementAsync(Guid societeId, Guid demandeId, bool valider, CancellationToken ct)
    {
        var acteur = Acteur();
        if (!valider)
        {
            var demande = await depot.TrouverDemandeAsync(societeId, demandeId, ct);
            if (demande is null)
            {
                return Erreur.Introuvable("Demande de remboursement");
            }

            demande.Refuser(acteur, contexte.Motif, Maintenant());
            await depot.EnregistrerAsync(ct);
            return DemandeRemboursementDto.De(demande);
        }

        var estPdg = contexte.Permissions.Contains(CodesPermission.ProvisionsValiderRemboursementMajeur);
        DemandeRemboursementProvision? validee = null;
        var resultat = await ExecuterAsync(societeId, async (t, ct2) =>
        {
            var demande = await depot.TrouverDemandeAsync(societeId, demandeId, ct2);
            if (demande is null)
            {
                return null;
            }

            demande.Valider(acteur, estPdg, t);
            var solde = await depot.TrouverSoldeAsync(societeId, demande.ClientId, ct2) ?? throw new RegleMetierException("RM-503", "Ce client n'a aucune provision à rembourser.");
            var mouvement = solde.Rembourser(demande, acteur, t, contexte.CorrelationId);
            demande.Rattacher(mouvement);
            validee = demande;
            return mouvement;
        }, "Demande de remboursement", ct);
        return resultat.EstSucces ? DemandeRemboursementDto.De(validee!) : resultat.Erreur!;
    }

    public async Task<Resultat<IReadOnlyList<EcartProvision>>> VerifierProjectionAsync(Guid societeId, CancellationToken ct)
        => Visible(societeId) ? Resultat<IReadOnlyList<EcartProvision>>.Succes(await depot.VerifierProjectionAsync(societeId, ct)) : Erreur.Introuvable("Société");

    private Task<Resultat<MouvementProvisionDto>> ExecuterSurSoldeAsync(Guid societeId, Guid clientId,
        Func<SoldeProvision, Guid, DateTime, CancellationToken, Task<MouvementProvision>> operation, CancellationToken ct)
        => ExecuterAsync(societeId, async (t, ct2) =>
        {
            var client = await depot.TrouverClientAsync(societeId, clientId, ct2);
            if (client is null)
            {
                return null;
            }

            var solde = await depot.TrouverSoldeAsync(societeId, clientId, ct2);
            if (solde is null)
            {
                solde = SoldeProvision.Ouvrir(client);
                depot.Ajouter(solde);
            }

            return await operation(solde, Acteur(), t, ct2);
        }, "Client", ct);

    /// <summary>
    /// Cœur de la concurrence (RM-503) : si une autre transaction a modifié le solde (ou la demande) entre notre lecture
    /// et notre écriture, on oublie tout, on relit et on réapplique la règle. La seconde consommation voit alors le
    /// solde réel et peut être refusée, au lieu de rendre la provision négative.
    /// </summary>
    private async Task<Resultat<MouvementProvisionDto>> ExecuterAsync(Guid societeId, Func<DateTime, CancellationToken, Task<MouvementProvision?>> operation,
        string introuvable, CancellationToken ct)
    {
        if (!Visible(societeId))
        {
            return Erreur.Introuvable("Société");
        }

        for (var tentative = 1; ; tentative++)
        {
            var mouvement = await operation(Maintenant(), ct);
            if (mouvement is null)
            {
                return Erreur.Introuvable(introuvable);
            }

            depot.Ajouter(mouvement);
            try
            {
                await depot.EnregistrerAsync(ct);
                return MouvementProvisionDto.De(mouvement);
            }
            catch (ConflitConcurrenceException) when (tentative < TentativesMax)
            {
                depot.Reinitialiser();
            }
            catch (ConflitConcurrenceException)
            {
                depot.Reinitialiser();
                return Erreur.Conflit("Provision très sollicitée : opération non enregistrée, réessayer.");
            }
        }
    }

    private string Motif() => contexte.Motif ?? throw new RegleMetierException("RM-001", "Un motif est obligatoire pour tout mouvement de provision (en-tête X-Motif).");

    private bool Visible(Guid societeId) => contexte.SocietesAutorisees.Contains(societeId);

    private Guid Acteur() => contexte.UtilisateurId ?? throw new RegleMetierException("RM-001", "Opération sans utilisateur identifié.");

    private DateTime Maintenant() => Horodatage.Tronquer(horloge);
}

internal static class Horodatage
{
    /// <summary>Tronqué à la milliseconde : la colonne datetime2(3) relue doit égaler la valeur écrite (chaîne d'audit).</summary>
    public static DateTime Tronquer(IHorloge horloge)
    {
        var d = horloge.MaintenantUtc.UtcDateTime;
        return new DateTime(d.Ticks - (d.Ticks % TimeSpan.TicksPerMillisecond), DateTimeKind.Utc);
    }
}
