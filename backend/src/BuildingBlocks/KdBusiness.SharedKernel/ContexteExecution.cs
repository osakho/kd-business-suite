namespace KdBusiness.SharedKernel;

/// <summary>
/// Qui agit, pour quelles sociétés, dans quelle session et quelle corrélation. Alimente l'audit (RM-001),
/// le filtre multi-sociétés (RM-003) et les contrôles de séparation des tâches (RM-007).
/// </summary>
public interface IContexteExecution
{
    Guid? UtilisateurId { get; }
    string? SessionId { get; }
    string CorrelationId { get; }
    string? AdresseIp { get; }

    /// <summary>Motif saisi par l'utilisateur pour l'opération en cours (obligatoire pour les opérations sensibles).</summary>
    string? Motif { get; }

    /// <summary>Sociétés auxquelles l'utilisateur est rattaché. Liste vide = aucune donnée visible.</summary>
    IReadOnlyCollection<Guid> SocietesAutorisees { get; }

    IReadOnlySet<string> Permissions { get; }
}

/// <summary>Contexte explicite pour les traitements système (amorçage, worker) : jamais de contournement implicite.</summary>
public sealed record ContexteSysteme(IReadOnlyCollection<Guid> SocietesAutorisees, string Nom = "systeme") : IContexteExecution
{
    /// <summary>Identifiant fixe de l'acteur « système » dans le journal d'audit.</summary>
    public static readonly Guid IdentifiantSysteme = new("00000000-0000-0000-0000-00000000a001");

    public Guid? UtilisateurId => IdentifiantSysteme;
    public string? SessionId => Nom;
    public string CorrelationId { get; init; } = Guid.NewGuid().ToString("N");
    public string? AdresseIp => null;
    public string? Motif { get; init; }
    public IReadOnlySet<string> Permissions { get; } = new HashSet<string>();
}
