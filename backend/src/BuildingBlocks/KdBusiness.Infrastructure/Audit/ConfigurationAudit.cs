using Microsoft.EntityFrameworkCore;

namespace KdBusiness.Infrastructure.Audit;

public static class ConfigurationAudit
{
    public const string Schema = "audit";

    /// <summary>
    /// Mappe audit.JournalAudit. Chaque DbContext de module le mappe (pour écrire l'audit dans SA transaction),
    /// mais seul <see cref="AuditDbContext"/> le crée dans ses migrations.
    /// </summary>
    public static void Configurer(ModelBuilder mb, bool exclureDesMigrations)
    {
        mb.Entity<JournalAudit>(e =>
        {
            e.ToTable("JournalAudit", Schema, t =>
            {
                if (exclureDesMigrations)
                {
                    t.ExcludeFromMigrations();
                }
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).UseIdentityColumn();
            e.Property(x => x.DateServeurUtc).HasColumnType("datetime2(3)");
            e.Property(x => x.SessionId).HasMaxLength(100);
            e.Property(x => x.CorrelationId).HasMaxLength(64);
            e.Property(x => x.Action).HasMaxLength(20);
            e.Property(x => x.Entite).HasMaxLength(200);
            e.Property(x => x.EntiteId).HasMaxLength(200);
            e.Property(x => x.Motif).HasMaxLength(500);
            e.Property(x => x.AdresseIp).HasMaxLength(64);
            e.Property(x => x.HashPrecedent).HasMaxLength(64).IsUnicode(false); // pas de char(64) : le bourrage par espaces casserait la chaîne
            e.Property(x => x.Hash).HasMaxLength(64).IsUnicode(false);
            e.HasIndex(x => x.Numero).IsUnique();
            e.HasIndex(x => new { x.SocieteId, x.DateServeurUtc });
            e.HasIndex(x => new { x.Entite, x.EntiteId });
        });
    }
}
