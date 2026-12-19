using KdBusiness.Configuration.Domain;
using KdBusiness.Infrastructure.Audit;
using KdBusiness.Infrastructure.Persistence;
using KdBusiness.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace KdBusiness.Configuration.Persistence;

/// <summary>Compteur de numérotation : (société, type, exercice) → prochain numéro. Modifié uniquement par une instruction atomique.</summary>
public sealed class SequenceDocument : IEntiteSociete, INonAudite
{
    public Guid SocieteId { get; init; }
    public required string TypeDocument { get; init; }
    public int Exercice { get; init; }
    public long Prochain { get; init; }
}

/// <summary>Trace d'une requête idempotente (F-08). Technique : non auditée métier.</summary>
public sealed class RequeteIdempotente : INonAudite
{
    public required string Cle { get; init; }
    public Guid UtilisateurId { get; init; }
    public required string Empreinte { get; init; }
    public string Statut { get; set; } = "EnCours";
    public int? ReponseStatut { get; set; }
    public string? ReponseCorps { get; set; }
    public DateTime CreeLeUtc { get; init; }
    public DateTime ExpireLeUtc { get; init; }
}

public sealed class ConfigurationDbContext(DbContextOptions<ConfigurationDbContext> options, IContexteExecution contexte, IHorloge horloge)
    : ModuleDbContext(options, contexte, horloge)
{
    public const string NomSchema = "config";

    public override string Schema => NomSchema;

    public DbSet<Parametre> Parametres => Set<Parametre>();
    public DbSet<SequenceDocument> Sequences => Set<SequenceDocument>();
    public DbSet<RequeteIdempotente> RequetesIdempotentes => Set<RequeteIdempotente>();

    protected override void ConfigurerModule(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Parametre>(e =>
        {
            e.ToTable("Parametre");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Cle).HasMaxLength(100);
            e.Property(x => x.Valeur).HasMaxLength(2000);
            e.Property(x => x.Description).HasMaxLength(500);
            e.Property<byte[]>("Version").IsRowVersion();
            e.HasIndex(x => new { x.SocieteId, x.Cle }).IsUnique();
        });

        modelBuilder.Entity<SequenceDocument>(e =>
        {
            e.ToTable("SequenceDocument", t => t.HasCheckConstraint("CK_SequenceDocument_Prochain", "[Prochain] >= 1"));
            e.HasKey(x => new { x.SocieteId, x.TypeDocument, x.Exercice });
            e.Property(x => x.TypeDocument).HasMaxLength(10);
        });

        modelBuilder.Entity<RequeteIdempotente>(e =>
        {
            e.ToTable("RequeteIdempotente");
            e.HasKey(x => new { x.Cle, x.UtilisateurId });
            e.Property(x => x.Cle).HasMaxLength(100);
            e.Property(x => x.Empreinte).HasMaxLength(64).IsUnicode(false);
            e.Property(x => x.Statut).HasMaxLength(20);
            e.Property(x => x.CreeLeUtc).HasColumnType("datetime2(3)");
            e.Property(x => x.ExpireLeUtc).HasColumnType("datetime2(3)");
            e.HasIndex(x => x.ExpireLeUtc);
        });
    }
}

public sealed class FabriqueConceptionConfiguration : FabriqueConceptionModule<ConfigurationDbContext>
{
    protected override string Schema => ConfigurationDbContext.NomSchema;

    protected override ConfigurationDbContext Creer(DbContextOptions<ConfigurationDbContext> options, IContexteExecution contexte, IHorloge horloge)
        => new(options, contexte, horloge);
}
