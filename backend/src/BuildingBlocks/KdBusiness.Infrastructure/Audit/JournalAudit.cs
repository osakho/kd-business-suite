using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace KdBusiness.Infrastructure.Audit;

/// <summary>
/// Ligne du journal d'audit (RM-001, RM-704). Ajout seul : le compte SQL applicatif n'a que INSERT + SELECT.
/// Chaque ligne contient le hachage de la précédente : modifier ou supprimer une ligne casse la chaîne.
/// </summary>
public sealed class JournalAudit
{
    public long Id { get; private set; }

    /// <summary>Rang dans la chaîne, attribué sous verrou : continu (1, 2, 3…), un trou révèle une suppression.</summary>
    public long Numero { get; internal set; }
    public Guid? SocieteId { get; init; }
    public DateTime DateServeurUtc { get; init; }
    public Guid? UtilisateurId { get; init; }
    public string? SessionId { get; init; }
    public required string CorrelationId { get; init; }
    public required string Action { get; init; }
    public required string Entite { get; init; }
    public required string EntiteId { get; init; }
    public string? AnciennesValeurs { get; init; }
    public string? NouvellesValeurs { get; init; }
    public string? Motif { get; init; }
    public string? AdresseIp { get; init; }
    public string HashPrecedent { get; internal set; } = string.Empty;
    public string Hash { get; internal set; } = string.Empty;

    /// <summary>Hachage SHA-256 du contenu canonique de la ligne + hachage précédent.</summary>
    public string CalculerHash() => CalculerHash(HashPrecedent);

    public string CalculerHash(string hashPrecedent)
    {
        var canonique = string.Join('\u001f',
            Numero.ToString(CultureInfo.InvariantCulture),
            SocieteId?.ToString() ?? string.Empty,
            DateServeurUtc.ToString("yyyy-MM-ddTHH:mm:ss.fff", CultureInfo.InvariantCulture),
            UtilisateurId?.ToString() ?? string.Empty,
            SessionId ?? string.Empty,
            CorrelationId,
            Action,
            Entite,
            EntiteId,
            AnciennesValeurs ?? string.Empty,
            NouvellesValeurs ?? string.Empty,
            Motif ?? string.Empty,
            AdresseIp ?? string.Empty,
            hashPrecedent);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonique)));
    }
}

/// <summary>Marqueur des tables techniques qui ne produisent pas d'audit métier (outbox, idempotence).</summary>
public interface INonAudite;
