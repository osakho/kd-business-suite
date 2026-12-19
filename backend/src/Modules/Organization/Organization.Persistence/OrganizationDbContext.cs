using KdBusiness.Infrastructure.Persistence;
using KdBusiness.Organization.Domain;
using KdBusiness.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace KdBusiness.Organization.Persistence;

public sealed class OrganizationDbContext(DbContextOptions<OrganizationDbContext> options, IContexteExecution contexte, IHorloge horloge)
    : ModuleDbContext(options, contexte, horloge)
{
    public const string NomSchema = "org";

    public override string Schema => NomSchema;

    public DbSet<Groupe> Groupes => Set<Groupe>();
    public DbSet<Societe> Societes => Set<Societe>();
    public DbSet<Site> Sites => Set<Site>();
    public DbSet<Caisse> Caisses => Set<Caisse>();

    protected override void ConfigurerModule(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Groupe>(e =>
        {
            e.ToTable("Groupe");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Code).HasMaxLength(10);
            e.Property(x => x.Nom).HasMaxLength(200);
            e.HasIndex(x => x.Code).IsUnique();
        });

        modelBuilder.Entity<Societe>(e =>
        {
            e.ToTable("Societe");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Code).HasMaxLength(5);
            e.Property(x => x.RaisonSociale).HasMaxLength(200);
            e.Property(x => x.Nif).HasMaxLength(30);
            e.Property(x => x.DeviseParDefaut).HasMaxLength(3).IsFixedLength();
            e.Property(x => x.Fuseau).HasMaxLength(64);
            e.Property<byte[]>("Version").IsRowVersion();
            e.HasIndex(x => x.Code).IsUnique();
            e.HasOne<Groupe>().WithMany().HasForeignKey(x => x.GroupeId).OnDelete(DeleteBehavior.Restrict);
            // Une société n'est visible que par ses membres (RM-003) : le filtre porte sur son Id.
            e.HasQueryFilter(s => SocietesAutorisees.Contains(s.Id));
        });

        modelBuilder.Entity<Site>(e =>
        {
            e.ToTable("Site", t => t.HasCheckConstraint("CK_Site_Type", "[Type] IN ('Magasin','Depot','Usine','PointVente')"));
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Nom).HasMaxLength(200);
            e.Property(x => x.Adresse).HasMaxLength(500);
            e.Property<byte[]>("Version").IsRowVersion();
            e.HasIndex(x => new { x.SocieteId, x.Nom }).IsUnique();
            e.HasOne<Societe>().WithMany().HasForeignKey(x => x.SocieteId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Caisse>(e =>
        {
            e.ToTable("Caisse");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Code).HasMaxLength(20);
            e.Property<byte[]>("Version").IsRowVersion();
            e.HasIndex(x => new { x.SocieteId, x.Code }).IsUnique();
            e.HasOne<Site>().WithMany().HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}

public sealed class FabriqueConceptionOrganisation : FabriqueConceptionModule<OrganizationDbContext>
{
    protected override string Schema => OrganizationDbContext.NomSchema;

    protected override OrganizationDbContext Creer(DbContextOptions<OrganizationDbContext> options, IContexteExecution contexte, IHorloge horloge)
        => new(options, contexte, horloge);
}
