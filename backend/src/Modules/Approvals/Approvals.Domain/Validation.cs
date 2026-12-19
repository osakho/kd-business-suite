using KdBusiness.SharedKernel;

namespace KdBusiness.Approvals.Domain;

/// <summary>
/// Règle de validation (RM-701) : pour un type d'opération d'une société, le circuit de rôles qui valident,
/// et le seuil au-delà duquel seul le PDG valide (RM-702). Seuils = paramètres (D1), modifiables par le PDG seulement.
/// </summary>
public sealed class RegleValidation : Entite, IEntiteSociete
{
    public const string RolePdg = "PDG";

    public RegleValidation(Guid societeId, string typeOperation, IReadOnlyList<string> circuit, Montant? seuilPdg, bool pdgToujours = false)
    {
        Garde.Verifier(pdgToujours || circuit.Count > 0, "RM-701", "Un circuit de validation doit contenir au moins un rôle.");
        SocieteId = societeId;
        TypeOperation = Garde.NonVide(typeOperation, "Le type d'opération");
        Circuit = circuit;
        SeuilPdg = seuilPdg;
        PdgToujours = pdgToujours;
    }

    public Guid SocieteId { get; }
    public string TypeOperation { get; }
    public IReadOnlyList<string> Circuit { get; }
    public Montant? SeuilPdg { get; }
    public bool PdgToujours { get; }

    /// <summary>Circuit effectif pour un montant : au-delà du seuil (strictement), seul le PDG valide.</summary>
    public IReadOnlyList<string> CircuitPour(Montant montant)
        => PdgToujours || (SeuilPdg is { } seuil && montant > seuil) ? [RolePdg] : Circuit;
}

public enum StatutDemande { EnAttente, Approuvee, Refusee }

public sealed record DecisionValidation(int Niveau, string Role, Guid ValidateurId, bool Approuve, string? Motif, DateTimeOffset DateUtc);

/// <summary>Demande de validation d'une opération sensible. L'opération reste « EnAttenteValidation » tant qu'elle n'est pas approuvée.</summary>
public sealed class DemandeValidation : RacineAgregat, IEntiteSociete
{
    private readonly List<DecisionValidation> _decisions = [];

    private DemandeValidation(Guid societeId, string typeOperation, Guid operationId, Montant montant, Guid demandeurId, IReadOnlyList<string> circuit)
    {
        SocieteId = societeId;
        TypeOperation = typeOperation;
        OperationId = operationId;
        Montant = montant;
        DemandeurId = demandeurId;
        Circuit = circuit;
        Statut = StatutDemande.EnAttente;
    }

    public Guid SocieteId { get; }
    public string TypeOperation { get; }
    public Guid OperationId { get; }
    public Montant Montant { get; }
    public Guid DemandeurId { get; }
    public IReadOnlyList<string> Circuit { get; }
    public StatutDemande Statut { get; private set; }
    public IReadOnlyList<DecisionValidation> Decisions => _decisions;

    /// <summary>Rôle attendu pour la prochaine décision (null si la demande est close).</summary>
    public string? RoleAttendu => Statut == StatutDemande.EnAttente ? Circuit[_decisions.Count] : null;

    public static DemandeValidation Creer(RegleValidation regle, Guid operationId, Montant montant, Guid demandeurId)
    {
        var demande = new DemandeValidation(regle.SocieteId, regle.TypeOperation, operationId, montant, demandeurId, regle.CircuitPour(montant));
        demande.Lever(new ValidationDemandee(demande.Id, demande.SocieteId, demande.TypeOperation, demande.OperationId, demande.Circuit[0]));
        return demande;
    }

    public void Decider(Guid validateurId, IReadOnlySet<string> rolesValidateur, bool approuve, string? motif, IHorloge horloge)
    {
        Garde.Verifier(Statut == StatutDemande.EnAttente, "RM-701", "Cette demande est déjà close.");
        Garde.Verifier(validateurId != DemandeurId, "RM-007", "Le créateur d'une opération ne peut pas la valider.");
        Garde.Verifier(_decisions.All(d => d.ValidateurId != validateurId), "RM-007", "Une même personne ne valide qu'un seul niveau du circuit.");
        var role = RoleAttendu!;
        Garde.Verifier(rolesValidateur.Contains(role), role == RegleValidation.RolePdg ? "RM-702" : "RM-701",
            role == RegleValidation.RolePdg ? "Au-delà du seuil, seul le PDG peut valider." : $"Ce niveau doit être validé par le rôle {role}.");
        Garde.Verifier(approuve || !string.IsNullOrWhiteSpace(motif), "RM-701", "Un refus doit être motivé.");

        _decisions.Add(new DecisionValidation(_decisions.Count + 1, role, validateurId, approuve, motif, horloge.MaintenantUtc));
        if (!approuve)
        {
            Statut = StatutDemande.Refusee;
            Lever(new ValidationTerminee(Id, OperationId, false));
        }
        else if (_decisions.Count == Circuit.Count)
        {
            Statut = StatutDemande.Approuvee;
            Lever(new ValidationTerminee(Id, OperationId, true));
        }
    }
}

public sealed record ValidationDemandee(Guid DemandeId, Guid SocieteId, string TypeOperation, Guid OperationId, string RoleAttendu) : EvenementDomaine;

public sealed record ValidationTerminee(Guid DemandeId, Guid OperationId, bool Approuvee) : EvenementDomaine;

/// <summary>Seuils proposés (matrice-roles.md §3, décision D1) utilisés comme valeurs initiales paramétrables.</summary>
public static class ReglesParDefaut
{
    public static IReadOnlyList<RegleValidation> Pour(Guid societeId) =>
    [
        new(societeId, "RemiseVente", ["VTE", "DIR"], Montant.Mru(50_000m)),
        new(societeId, "AnnulationVente", ["VTE", "DIR"], Montant.Mru(100_000m)),
        new(societeId, "RemboursementProvision", ["VTE", "FIN"], Montant.Mru(50_000m)),
        new(societeId, "VenteCreditHorsPlafond", [], null, pdgToujours: true),
        new(societeId, "BonCommande", ["ACH", "DIR"], Montant.Mru(500_000m)),
        new(societeId, "PaiementFournisseur", ["FIN"], Montant.Mru(1_000_000m)),
        new(societeId, "AjustementInventaire", ["DIR", "FIN"], Montant.Mru(100_000m)),
        new(societeId, "EcartClotureCaisse", ["VTE", "FIN"], Montant.Mru(10_000m)),
        new(societeId, "Charge", ["FIN", "DIR"], Montant.Mru(200_000m)),
        new(societeId, "AttributionRoleFinancier", [], null, pdgToujours: true),
        new(societeId, "ReouverturePeriode", ["CCPT", "FIN", "PDG"], null),
    ];
}
