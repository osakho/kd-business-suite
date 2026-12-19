using Microsoft.EntityFrameworkCore;

namespace KdBusiness.Infrastructure.Audit;

/// <summary>Propriétaire du schéma [audit] : migrations et lecture/vérification de la chaîne. N'écrit jamais.</summary>
public sealed class AuditDbContext(DbContextOptions<AuditDbContext> options) : DbContext(options)
{
    public DbSet<JournalAudit> Journal => Set<JournalAudit>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(ConfigurationAudit.Schema);
        ConfigurationAudit.Configurer(modelBuilder, exclureDesMigrations: false);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
        => throw new InvalidOperationException("Le journal d'audit est en lecture seule ici : il est écrit par les modules, dans leur transaction.");

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        => throw new InvalidOperationException("Le journal d'audit est en lecture seule ici : il est écrit par les modules, dans leur transaction.");
}

public sealed record ResultatVerificationChaine(bool EstIntegre, long LignesVerifiees, long? PremiereLigneAlteree, string? Detail);

/// <summary>Recalcule toute la chaîne (job nocturne + endpoint auditeur). Détecte modification, suppression ou insertion.</summary>
public sealed class VerificateurChaineAudit(AuditDbContext db)
{
    public async Task<ResultatVerificationChaine> VerifierAsync(CancellationToken ct)
    {
        var precedent = string.Empty;
        long n = 0;
        await foreach (var ligne in db.Journal.AsNoTracking().OrderBy(j => j.Numero).AsAsyncEnumerable().WithCancellation(ct))
        {
            n++;
            if (ligne.Numero != n)
            {
                return new(false, n, ligne.Id, $"Numéro {n} manquant : une ligne a été supprimée.");
            }

            if (ligne.HashPrecedent != precedent)
            {
                return new(false, n, ligne.Id, "Chaînage rompu : une ligne précédente a été supprimée ou insérée.");
            }

            if (ligne.CalculerHash() != ligne.Hash)
            {
                return new(false, n, ligne.Id, "Contenu modifié : le hachage ne correspond plus.");
            }

            precedent = ligne.Hash;
        }

        return new(true, n, null, null);
    }
}
