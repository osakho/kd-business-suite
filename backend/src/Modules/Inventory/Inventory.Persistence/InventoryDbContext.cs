using KdBusiness.Infrastructure.Persistence;
using KdBusiness.Inventory.Domain;
using KdBusiness.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace KdBusiness.Inventory.Persistence;

public sealed class InventoryDbContext(DbContextOptions<InventoryDbContext> options, IContexteExecution contexte, IHorloge horloge)
    : ModuleDbContext(options, contexte, horloge)
{
    public const string NomSchema = "inventory";

    public override string Schema => NomSchema;

    public DbSet<MouvementStock> Mouvements => Set<MouvementStock>();
    public DbSet<SoldeStock> Soldes => Set<SoldeStock>();

    protected override void ConfigurerModule(ModelBuilder modelBuilder)
    {
        var types = string.Join(',', Enum.GetNames<TypeMouvement>().Select(n => $"'{n}'"));

        modelBuilder.Entity<MouvementStock>(e =>
        {
            e.ToTable("MouvementStock", t =>
            {
                t.HasCheckConstraint("CK_MouvementStock_Type", $"[Type] IN ({types})");
                t.HasCheckConstraint("CK_MouvementStock_Quantite", "[Quantite] <> 0");
                t.HasCheckConstraint("CK_MouvementStock_Cout", "[CoutUnitaire] >= 0");
            });
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(30);
            e.Property(x => x.Quantite).HasPrecision(18, 4);
            e.Property(x => x.CoutUnitaire).HasPrecision(19, 4);
            e.Property(x => x.SoldeApres).HasPrecision(18, 4);
            e.Property(x => x.DocumentType).HasMaxLength(40);
            e.Property(x => x.DocumentReference).HasMaxLength(100);
            e.Property(x => x.Motif).HasMaxLength(500);
            e.Property(x => x.DateUtc).HasColumnType("datetime2(3)");
            e.Property(x => x.CorrelationId).HasMaxLength(64);
            // ADR-0003 : index de lecture du registre.
            e.HasIndex(x => new { x.SocieteId, x.ArticleId, x.SiteId, x.DateUtc });
            // Une seule contrepassation par mouvement, garantie par la base même sous concurrence.
            // Un document source (réception) ne produit qu'une entrée par article et par site, même si l'outbox rejoue l'événement.
            e.HasIndex(x => new { x.DocumentType, x.DocumentReference, x.ArticleId, x.SiteId }).IsUnique()
                .HasFilter("[DocumentType] = 'Reception'").HasDatabaseName("UX_MouvementStock_Source");
            e.HasIndex(x => x.MouvementLieId).IsUnique().HasFilter("[Type] = 'Contrepassation'").HasDatabaseName("UX_MouvementStock_Contrepassation");
        });

        modelBuilder.Entity<SoldeStock>(e =>
        {
            e.ToTable("SoldeStock");
            e.HasKey(x => new { x.SocieteId, x.ArticleId, x.SiteId });
            e.Property(x => x.Quantite).HasPrecision(18, 4);
            e.Property(x => x.CoutMoyenPondere).HasPrecision(19, 4);
            e.Property(x => x.DernierMouvementUtc).HasColumnType("datetime2(3)");
            // Concurrence optimiste : deux ventes du dernier article lisent la même version, une seule peut l'écrire (V-03).
            e.Property<byte[]>("Version").IsRowVersion();
        });
    }
}

public sealed class FabriqueConceptionStock : FabriqueConceptionModule<InventoryDbContext>
{
    protected override string Schema => InventoryDbContext.NomSchema;

    protected override InventoryDbContext Creer(DbContextOptions<InventoryDbContext> options, IContexteExecution contexte, IHorloge horloge)
        => new(options, contexte, horloge);
}
