using KdBusiness.SharedKernel;

namespace KdBusiness.Sales.Domain;

public enum TypeClient { Particulier, Pro, Revendeur }

/// <summary>
/// Client d'une société (V-07). Le plafond de crédit est un engagement financier : l'AUGMENTER est une proposition
/// validée par une autre personne (RM-007, menace « vendeur qui ouvre du crédit à un proche ») ; le BAISSER réduit le
/// risque et s'applique tout de suite. Le blocage est immédiat ; le déblocage exige le PDG (contrôlé par permission)
/// et une autre personne que celle qui a bloqué.
/// </summary>
public sealed class Client : RacineAgregat, IEntiteSociete
{
    private Client() { Code = Nom = Devise = string.Empty; }

    private Client(Guid societeId, string code, string nom, TypeClient type, string devise, Guid creeParId, DateTime creeLeUtc)
    {
        SocieteId = societeId;
        Code = code;
        Nom = nom;
        Type = type;
        Devise = devise;
        CreeParId = creeParId;
        CreeLeUtc = creeLeUtc;
    }

    public Guid SocieteId { get; private set; }
    public string Code { get; private set; }
    public string Nom { get; private set; }
    public string? Telephone { get; private set; }
    public TypeClient Type { get; private set; }

    /// <summary>Devise du plafond et des provisions : celle de la société à la création.</summary>
    public string Devise { get; private set; }

    /// <summary>Plafond de crédit EN VIGUEUR (0 = pas de crédit). Seule valeur utilisée par le contrôle RM-501.</summary>
    public decimal PlafondCredit { get; private set; }

    /// <summary>Hausse de plafond en attente de validation : sans effet tant qu'elle n'est pas validée.</summary>
    public decimal? PlafondPropose { get; private set; }
    public Guid? PlafondProposeParId { get; private set; }
    public Guid? PlafondValideParId { get; private set; }
    public bool Bloque { get; private set; }
    public string? MotifBlocage { get; private set; }
    public Guid? BloqueParId { get; private set; }
    public DateTime? BloqueLeUtc { get; private set; }
    public Guid CreeParId { get; private set; }
    public DateTime CreeLeUtc { get; private set; }

    public Montant Plafond => new(PlafondCredit, new Devise(Devise));

    public static Client Creer(Guid societeId, string code, string nom, TypeClient type, Devise devise, Guid creeParId, DateTime maintenantUtc,
        string? telephone = null, decimal plafondDemande = 0m)
    {
        var codeNormalise = Garde.NonVide(code, "Le code client").ToUpperInvariant();
        Garde.Verifier(codeNormalise.Length <= 20, "RM-000", "Le code client fait au plus 20 caractères.");
        var client = new Client(societeId, codeNormalise, Garde.NonVide(nom, "Le nom du client"), type, devise.Code, creeParId, maintenantUtc)
        {
            Telephone = string.IsNullOrWhiteSpace(telephone) ? null : telephone.Trim(),
        };

        // Même à la création, un plafond n'est pas « offert » par celui qui saisit la fiche : il part en validation.
        if (plafondDemande != 0m)
        {
            client.ModifierPlafond(plafondDemande, creeParId);
        }

        return client;
    }

    /// <summary>
    /// Hausse → proposition à valider par une autre personne. Baisse (ou égalité) → effet immédiat et annule toute
    /// proposition en cours : on ne peut jamais AUGMENTER le risque sans deuxième regard.
    /// </summary>
    public void ModifierPlafond(decimal nouveauPlafond, Guid auteurId)
    {
        VerifierMontant(nouveauPlafond, "Le plafond de crédit");
        if (nouveauPlafond <= PlafondCredit)
        {
            PlafondCredit = nouveauPlafond;
            PlafondPropose = null;
            PlafondProposeParId = null;
            Lever(new PlafondCreditModifie(Id, SocieteId, nouveauPlafond, Devise, auteurId, null));
            return;
        }

        PlafondPropose = nouveauPlafond;
        PlafondProposeParId = auteurId;
        Lever(new HaussePlafondProposee(Id, SocieteId, PlafondCredit, nouveauPlafond, Devise, auteurId));
    }

    public void ValiderPlafond(Guid validateurId)
    {
        Garde.Verifier(PlafondPropose is not null, "RM-501", "Aucune hausse de plafond n'est en attente pour ce client.");
        Garde.Verifier(validateurId != PlafondProposeParId, "RM-007", "Celui qui propose une hausse de plafond ne peut pas la valider.");
        PlafondCredit = PlafondPropose!.Value;
        PlafondValideParId = validateurId;
        Lever(new PlafondCreditModifie(Id, SocieteId, PlafondCredit, Devise, PlafondProposeParId!.Value, validateurId));
        PlafondPropose = null;
        PlafondProposeParId = null;
    }

    public void Bloquer(string? motif, Guid auteurId, DateTime maintenantUtc)
    {
        Garde.Verifier(!Bloque, "RM-501", "Ce client est déjà bloqué.");
        MotifBlocage = Garde.NonVide(motif, "Le motif du blocage");
        Bloque = true;
        BloqueParId = auteurId;
        BloqueLeUtc = maintenantUtc;
        Lever(new ClientBloque(Id, SocieteId, MotifBlocage, auteurId));
    }

    /// <summary>Déblocage : réservé au PDG (permission <c>credit.debloquer</c>), jamais par celui qui a bloqué (RM-007).</summary>
    public void Debloquer(Guid auteurId)
    {
        Garde.Verifier(Bloque, "RM-501", "Ce client n'est pas bloqué.");
        Garde.Verifier(auteurId != BloqueParId, "RM-007", "Celui qui a bloqué un client ne peut pas le débloquer lui-même.");
        Bloque = false;
        Lever(new ClientDebloque(Id, SocieteId, MotifBlocage!, auteurId));
        MotifBlocage = null;
        BloqueParId = null;
        BloqueLeUtc = null;
    }

    /// <summary>
    /// Nombre de ventes à crédit. L'incrémenter modifie la version du client : deux ventes à crédit simultanées ne
    /// peuvent pas toutes deux passer sous le plafond (la seconde relit l'encours et est recontrôlée).
    /// </summary>
    public int NombreVentesCredit { get; private set; }

    public void EnregistrerVenteCredit(ControleCredit controle)
    {
        Garde.Verifier(controle.Accorde, "RM-501", controle.Message);
        NombreVentesCredit++;
    }

    internal static void VerifierMontant(decimal montant, string quoi)
    {
        Garde.Verifier(montant >= 0m, "RM-005", $"{quoi} ne peut pas être négatif.");
        Garde.Verifier(decimal.Round(montant, 2) == montant, "RM-005", $"{quoi} a au plus 2 décimales.");
    }
}

public enum StatutDerogation { EnAttente, Accordee, Refusee, Utilisee }

/// <summary>
/// Validation exceptionnelle PDG (RM-501) : autorise UNE vente à crédit hors plafond ou pour un client bloqué, pour un
/// montant maximal et une durée limitée. Demandée par un vendeur, décidée par une autre personne (le PDG), utilisée
/// une seule fois par la vente (POS, lot suivant). Une dérogation n'élargit jamais le plafond de façon durable.
/// </summary>
public sealed class DerogationCredit : RacineAgregat, IEntiteSociete
{
    private DerogationCredit() { Motif = Devise = string.Empty; }

    private DerogationCredit(Client client, decimal montant, string motif, Guid demandeParId, DateTime maintenantUtc)
    {
        SocieteId = client.SocieteId;
        ClientId = client.Id;
        Montant = montant;
        Devise = client.Devise;
        Motif = motif;
        DemandeParId = demandeParId;
        DemandeLeUtc = maintenantUtc;
        Statut = StatutDerogation.EnAttente;
    }

    public Guid SocieteId { get; private set; }
    public Guid ClientId { get; private set; }
    public decimal Montant { get; private set; }
    public string Devise { get; private set; }
    public string Motif { get; private set; }
    public StatutDerogation Statut { get; private set; }
    public Guid DemandeParId { get; private set; }
    public DateTime DemandeLeUtc { get; private set; }
    public Guid? DecideParId { get; private set; }
    public DateTime? DecideLeUtc { get; private set; }
    public DateTime? ExpireLeUtc { get; private set; }

    /// <summary>Document (vente) qui a utilisé la dérogation.</summary>
    public string? UtiliseePar { get; private set; }

    public static DerogationCredit Demander(Client client, decimal montant, string? motif, Guid demandeParId, DateTime maintenantUtc)
    {
        Client.VerifierMontant(montant, "Le montant de la dérogation");
        Garde.Verifier(montant > 0m, "RM-501", "Une dérogation porte sur un montant positif.");
        var derogation = new DerogationCredit(client, montant, Garde.NonVide(motif, "Le motif de la dérogation"), demandeParId, maintenantUtc);
        derogation.Lever(new DerogationCreditDemandee(derogation.Id, client.SocieteId, client.Id, montant, client.Devise, demandeParId));
        return derogation;
    }

    public void Accorder(Guid decideurId, DateTime maintenantUtc, TimeSpan validite)
    {
        Decider(decideurId, maintenantUtc);
        Garde.Verifier(validite > TimeSpan.Zero, "RM-501", "La durée de validité d'une dérogation est positive.");
        Statut = StatutDerogation.Accordee;
        ExpireLeUtc = maintenantUtc + validite;
        Lever(new DerogationCreditDecidee(Id, SocieteId, ClientId, true, decideurId));
    }

    public void Refuser(Guid decideurId, DateTime maintenantUtc)
    {
        Decider(decideurId, maintenantUtc);
        Statut = StatutDerogation.Refusee;
        Lever(new DerogationCreditDecidee(Id, SocieteId, ClientId, false, decideurId));
    }

    public bool Couvre(decimal montant, DateTime maintenantUtc) => Statut == StatutDerogation.Accordee && maintenantUtc < ExpireLeUtc && montant <= Montant;

    /// <summary>Consommée par une vente : une dérogation ne sert qu'une fois (rejouer la même dérogation = fraude).</summary>
    public void Utiliser(decimal montant, string document, DateTime maintenantUtc)
    {
        Garde.Verifier(Couvre(montant, maintenantUtc), "RM-501", "Cette dérogation n'est pas utilisable pour ce montant (non accordée, expirée, déjà utilisée ou insuffisante).");
        Statut = StatutDerogation.Utilisee;
        UtiliseePar = Garde.NonVide(document, "Le document qui utilise la dérogation");
    }

    private void Decider(Guid decideurId, DateTime maintenantUtc)
    {
        Garde.Verifier(Statut == StatutDerogation.EnAttente, "RM-501", "Cette dérogation a déjà été décidée.");
        Garde.Verifier(decideurId != DemandeParId, "RM-007", "Celui qui demande une dérogation ne peut pas la décider.");
        DecideParId = decideurId;
        DecideLeUtc = maintenantUtc;
    }
}

public enum DecisionCredit { Accorde, AccordeParDerogation, RefuseClientBloque, RefusePlafondDepasse }

/// <param name="Encours">Crédit déjà consommé et non réglé.</param>
/// <param name="Disponible">Plafond − encours (jamais négatif).</param>
public sealed record ControleCredit(DecisionCredit Decision, decimal Montant, decimal Plafond, decimal Encours, decimal Disponible, Guid? DerogationId, string Message)
{
    public bool Accorde => Decision is DecisionCredit.Accorde or DecisionCredit.AccordeParDerogation;
}

/// <summary>
/// RM-501 : une vente à crédit est refusée si le client est bloqué ou si l'encours dépasserait le plafond, sauf
/// dérogation accordée par le PDG. Fonction pure : la même règle servira au POS (V-09) et à l'application mobile.
/// </summary>
public static class RegleCredit
{
    public static ControleCredit Controler(Client client, decimal encours, decimal montant, DateTime maintenantUtc, DerogationCredit? derogation = null)
    {
        Client.VerifierMontant(montant, "Le montant à crédit");
        Garde.Verifier(encours >= 0m, "RM-501", "L'encours de crédit ne peut pas être négatif.");
        var disponible = Math.Max(client.PlafondCredit - encours, 0m);

        if (derogation is not null && derogation.ClientId == client.Id && derogation.Couvre(montant, maintenantUtc))
        {
            return new(DecisionCredit.AccordeParDerogation, montant, client.PlafondCredit, encours, disponible, derogation.Id,
                "Crédit accordé par dérogation exceptionnelle du PDG.");
        }

        if (client.Bloque)
        {
            return new(DecisionCredit.RefuseClientBloque, montant, client.PlafondCredit, encours, disponible, null,
                $"Client bloqué ({client.MotifBlocage}) : vente à crédit impossible sans dérogation du PDG.");
        }

        return encours + montant <= client.PlafondCredit
            ? new(DecisionCredit.Accorde, montant, client.PlafondCredit, encours, disponible, null, "Crédit accordé dans le plafond.")
            : new(DecisionCredit.RefusePlafondDepasse, montant, client.PlafondCredit, encours, disponible, null,
                $"Plafond dépassé : {disponible:0.##} {client.Devise} disponible(s), {montant:0.##} demandé(s). Dérogation du PDG nécessaire.");
    }
}

public sealed record HaussePlafondProposee(Guid ClientId, Guid SocieteId, decimal PlafondActuel, decimal PlafondPropose, string Devise, Guid ProposeParId) : EvenementDomaine;

public sealed record PlafondCreditModifie(Guid ClientId, Guid SocieteId, decimal Plafond, string Devise, Guid ProposeParId, Guid? ValideParId) : EvenementDomaine;

public sealed record ClientBloque(Guid ClientId, Guid SocieteId, string Motif, Guid ParId) : EvenementDomaine;

public sealed record ClientDebloque(Guid ClientId, Guid SocieteId, string MotifBlocage, Guid ParId) : EvenementDomaine;

public sealed record DerogationCreditDemandee(Guid DerogationId, Guid SocieteId, Guid ClientId, decimal Montant, string Devise, Guid DemandeParId) : EvenementDomaine;

public sealed record DerogationCreditDecidee(Guid DerogationId, Guid SocieteId, Guid ClientId, bool Accordee, Guid DecideParId) : EvenementDomaine;
