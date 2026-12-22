using System.Text.Json;
using KdBusiness.Contracts.Identity;
using KdBusiness.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace KdBusiness.Infrastructure.Audit;

/// <param name="Domaine">Schéma du module (« sales », « inventory »…).</param>
/// <param name="Avant">Pagination : seulement les lignes de numéro strictement inférieur.</param>
public sealed record FiltreJournal(string? Domaine, string? Action, Guid? UtilisateurId, long? Avant);

public sealed record LigneJournalDto(long Numero, DateTime DateUtc, Guid? UtilisateurId, string CorrelationId, string Action, string Entite, string EntiteId,
    string? Motif, IReadOnlyDictionary<string, JsonElement>? AnciennesValeurs, IReadOnlyDictionary<string, JsonElement>? NouvellesValeurs);

/// <param name="ValeursVisibles">Faux sans la permission « audit.lire-valeurs » : motifs et valeurs, qui portent des montants, sont retirés.</param>
/// <param name="Suivant">Valeur de « avant » pour la page suivante, ou null à la fin.</param>
public sealed record PageJournalDto(IReadOnlyList<LigneJournalDto> Lignes, bool ValeursVisibles, long? Suivant);

/// <summary>
/// Lecture du journal d'une société (RM-001, RM-003), de la ligne la plus récente à la plus ancienne. La table d'audit
/// n'a pas de filtre global : la société est contrôlée ici. Les lignes sans société (référentiel du groupe) n'y figurent pas.
/// </summary>
public sealed class LecteurJournalAudit(AuditDbContext db, IContexteExecution contexte)
{
    public const int TaillePage = 50;

    /// <summary>Données masquées même dans l'audit (menace F4) : seuls les 4 derniers caractères restent lisibles.</summary>
    private static readonly HashSet<string> ChampsMasques = new(StringComparer.OrdinalIgnoreCase) { "CoordonneesBancaires" };

    public async Task<Resultat<PageJournalDto>> LireAsync(Guid societeId, FiltreJournal filtre, CancellationToken ct)
    {
        if (!contexte.SocietesAutorisees.Contains(societeId))
        {
            return Erreur.Introuvable("Société");
        }

        var requete = db.Journal.AsNoTracking().Where(j => j.SocieteId == societeId);
        if (!string.IsNullOrWhiteSpace(filtre.Domaine))
        {
            var prefixe = filtre.Domaine + ".";
            requete = requete.Where(j => j.Entite.StartsWith(prefixe));
        }

        if (!string.IsNullOrWhiteSpace(filtre.Action))
        {
            requete = requete.Where(j => j.Action == filtre.Action);
        }

        if (filtre.UtilisateurId is { } utilisateur)
        {
            requete = requete.Where(j => j.UtilisateurId == utilisateur);
        }

        if (filtre.Avant is { } avant)
        {
            requete = requete.Where(j => j.Numero < avant);
        }

        var lignes = await requete.OrderByDescending(j => j.Numero).Take(TaillePage + 1).ToListAsync(ct);
        var valeurs = contexte.Permissions.Contains(CodesPermission.AuditLireValeurs);
        var page = lignes.Take(TaillePage).Select(j => new LigneJournalDto(j.Numero, DateTime.SpecifyKind(j.DateServeurUtc, DateTimeKind.Utc), j.UtilisateurId,
            j.CorrelationId, j.Action, j.Entite, j.EntiteId, valeurs ? j.Motif : null,
            valeurs ? Deserialiser(j.AnciennesValeurs) : null, valeurs ? Deserialiser(j.NouvellesValeurs) : null)).ToList();
        return new PageJournalDto(page, valeurs, lignes.Count > TaillePage ? page[^1].Numero : null);
    }

    private static Dictionary<string, JsonElement>? Deserialiser(string? json)
    {
        if (json is null)
        {
            return null;
        }

        var valeurs = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json)!;
        foreach (var champ in valeurs.Keys.Where(ChampsMasques.Contains).ToList())
        {
            if (valeurs[champ].ValueKind == JsonValueKind.String)
            {
                var texte = valeurs[champ].GetString()!;
                valeurs[champ] = JsonSerializer.SerializeToElement(texte.Length > 4 ? "••••" + texte[^4..] : "••••");
            }
        }

        return valeurs;
    }
}
