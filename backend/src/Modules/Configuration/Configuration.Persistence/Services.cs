using KdBusiness.Configuration.Domain;
using KdBusiness.Contracts.Configuration;
using KdBusiness.Infrastructure.Web;
using KdBusiness.SharedKernel;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace KdBusiness.Configuration.Persistence;

/// <summary>
/// F-10 / RM-901 : numéros uniques sous concurrence. Une seule instruction MERGE … WITH (HOLDLOCK) incrémente
/// et renvoie la valeur : pas de « lire puis écrire » qui donnerait deux fois le même numéro.
/// </summary>
internal sealed class NumeroteurDocuments(ConfigurationDbContext db, IContexteExecution contexte) : INumeroteurDocuments
{
    private const string Sql = """
        MERGE [config].[SequenceDocument] WITH (HOLDLOCK) AS c
        USING (SELECT @societe AS SocieteId, @type AS TypeDocument, @exercice AS Exercice) AS s
           ON c.SocieteId = s.SocieteId AND c.TypeDocument = s.TypeDocument AND c.Exercice = s.Exercice
        WHEN MATCHED THEN UPDATE SET Prochain = c.Prochain + 1
        WHEN NOT MATCHED THEN INSERT (SocieteId, TypeDocument, Exercice, Prochain) VALUES (s.SocieteId, s.TypeDocument, s.Exercice, 2)
        OUTPUT CAST(inserted.Prochain - 1 AS bigint) AS [Value];
        """;

    public async Task<string> ProchainNumeroAsync(Guid societeId, string codeSociete, string typeDocument, int exercice, CancellationToken ct)
    {
        Garde.Verifier(contexte.SocietesAutorisees.Contains(societeId), "RM-003", "Société non autorisée.");
        var numero = (await db.Database.SqlQueryRaw<long>(Sql,
                new SqlParameter("@societe", societeId),
                new SqlParameter("@type", typeDocument),
                new SqlParameter("@exercice", exercice))
            .ToListAsync(ct)).Single();

        var modele = await db.Parametres.AsNoTracking()
            .Where(p => p.SocieteId == societeId && p.Cle == ParametresParDefaut.CleFormatNumero)
            .Select(p => p.Valeur)
            .FirstOrDefaultAsync(ct) ?? ParametresParDefaut.Tous[ParametresParDefaut.CleFormatNumero].Valeur;
        return new FormatNumero(modele).Formater(codeSociete, typeDocument, exercice, numero);
    }
}

/// <summary>Implémentation SQL de <see cref="IMagasinIdempotence"/> : la clé primaire (Cle, UtilisateurId) arbitre la concurrence.</summary>
internal sealed class MagasinIdempotenceSql(ConfigurationDbContext db, IHorloge horloge) : IMagasinIdempotence
{
    private static readonly TimeSpan Retention = TimeSpan.FromDays(7);

    public async Task<ReservationIdempotence> ReserverAsync(string cle, Guid utilisateurId, string empreinte, CancellationToken ct)
    {
        var maintenant = horloge.MaintenantUtc.UtcDateTime;
        db.RequetesIdempotentes.Add(new RequeteIdempotente
        {
            Cle = cle,
            UtilisateurId = utilisateurId,
            Empreinte = empreinte,
            CreeLeUtc = maintenant,
            ExpireLeUtc = maintenant.Add(Retention),
        });
        try
        {
            await db.SaveChangesAsync(ct);
            return new(IssueReservation.Nouvelle);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2627 or 2601 })
        {
            db.ChangeTracker.Clear();
            var existante = await db.RequetesIdempotentes.AsNoTracking().SingleAsync(r => r.Cle == cle && r.UtilisateurId == utilisateurId, ct);
            if (existante.Empreinte != empreinte)
            {
                return new(IssueReservation.EmpreinteDifferente);
            }

            return existante.Statut == "Terminee"
                ? new(IssueReservation.Rejouer, existante.ReponseStatut, existante.ReponseCorps)
                : new(IssueReservation.EnCours);
        }
    }

    public async Task EnregistrerReponseAsync(string cle, Guid utilisateurId, int statut, string? corps, CancellationToken ct)
    {
        var requete = await db.RequetesIdempotentes.SingleAsync(r => r.Cle == cle && r.UtilisateurId == utilisateurId, ct);
        requete.Statut = "Terminee";
        requete.ReponseStatut = statut;
        requete.ReponseCorps = corps;
        await db.SaveChangesAsync(ct);
    }

    public async Task LibererAsync(string cle, Guid utilisateurId, CancellationToken ct)
        => await db.RequetesIdempotentes.Where(r => r.Cle == cle && r.UtilisateurId == utilisateurId && r.Statut == "EnCours").ExecuteDeleteAsync(ct);
}

/// <summary>Valeur effective d'un paramètre : celle de la société si elle existe, sinon la valeur proposée (D1–D12).</summary>
internal sealed class LectureParametres(ConfigurationDbContext db) : ILectureParametres
{
    public async Task<string> ValeurAsync(Guid societeId, string cle, CancellationToken ct)
        => await db.Parametres.AsNoTracking()
               .Where(p => p.SocieteId == societeId && p.Cle == cle)
               .Select(p => p.Valeur)
               .FirstOrDefaultAsync(ct)
           ?? (ParametresParDefaut.Tous.TryGetValue(cle, out var defaut)
               ? defaut.Valeur
               : throw new InvalidOperationException($"Paramètre inconnu : « {cle} »."));
}
