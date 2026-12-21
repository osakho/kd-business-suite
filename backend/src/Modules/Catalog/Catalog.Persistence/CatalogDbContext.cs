using KdBusiness.Catalog.Domain;
using KdBusiness.Infrastructure.Persistence;
using KdBusiness.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace KdBusiness.Catalog.Persistence;

public sealed class CatalogDbContext(DbContextOptions<CatalogDbContext> options, IContexteExecution contexte, IHorloge horloge)
    : ModuleDbContext(options, contexte, horloge)
{
    public const string NomSchema = "catalog";

    public override string Schema => NomSchema;

    public DbSet<Unite> Unites => Set<Unite>();
    public DbSet<Categorie> Categories => Set<Categorie>();
    public DbSet<Article> Articles => Set<Article>();

    protected override void ConfigurerModule(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Unite>(e =>
        {
            e.ToTable("Unite");
            e.HasKey(x => x.Code);
            e.Property(x => x.Code).HasMaxLength(5);
            e.Property(x => x.Libelle).HasMaxLength(100);
        });

        modelBuilder.Entity<Categorie>(e =>
        {
            e.ToTable("Categorie");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Libelle).HasMaxLength(200);
            e.Property<byte[]>("Version").IsRowVersion();
            e.HasIndex(x => new { x.SocieteId, x.ParentId, x.Libelle }).IsUnique();
            e.HasOne<Categorie>().WithMany().HasForeignKey(x => x.ParentId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Article>(e =>
        {
            e.ToTable("Article", t =>
            {
                t.HasCheckConstraint("CK_Article_Statut", "[Statut] IN ('Actif','Suspendu','Archive')");
                t.HasCheckConstraint("CK_Article_Seuils", "[SeuilAlerte] IS NULL OR [SeuilCritique] IS NULL OR [SeuilCritique] <= [SeuilAlerte]");
            });
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Sku).HasMaxLength(40);
            e.Property(x => x.CodeBarres).HasMaxLength(50);
            e.Property(x => x.Designation).HasMaxLength(300);
            e.Property(x => x.UniteBase).HasMaxLength(5);
            e.Property(x => x.SeuilAlerte).HasPrecision(18, 4);
            e.Property(x => x.SeuilCritique).HasPrecision(18, 4);
            e.Property(x => x.TauxTaxe).HasPrecision(5, 2);
            e.Property(x => x.Statut).HasConversion<string>().HasMaxLength(20);
            e.Property<byte[]>("Version").IsRowVersion();
            e.HasIndex(x => new { x.SocieteId, x.Sku }).IsUnique();
            e.HasIndex(x => new { x.SocieteId, x.CodeBarres }).IsUnique().HasFilter("[CodeBarres] IS NOT NULL");
            e.HasOne<Unite>().WithMany().HasForeignKey(x => x.UniteBase).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Categorie>().WithMany().HasForeignKey(x => x.CategorieId).OnDelete(DeleteBehavior.Restrict);
            e.Ignore(x => x.Evenements);

            e.HasMany(x => x.Conversions).WithOne().HasForeignKey(x => x.ArticleId).OnDelete(DeleteBehavior.Restrict);
            e.Navigation(x => x.Conversions).UsePropertyAccessMode(PropertyAccessMode.Field).HasField("_conversions");
            e.HasMany(x => x.Prix).WithOne().HasForeignKey(x => x.ArticleId).OnDelete(DeleteBehavior.Restrict);
            e.Navigation(x => x.Prix).UsePropertyAccessMode(PropertyAccessMode.Field).HasField("_prix");
        });

        modelBuilder.Entity<ConversionUnite>(e =>
        {
            e.ToTable("ConversionUnite", t => t.HasCheckConstraint("CK_ConversionUnite_Facteur", "[FacteurVersBase] > 0"));
            e.HasKey(x => new { x.ArticleId, x.Unite });
            e.Property(x => x.Unite).HasMaxLength(5);
            e.Property(x => x.FacteurVersBase).HasPrecision(18, 6);
            e.HasOne<Unite>().WithMany().HasForeignKey(x => x.Unite).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PrixArticle>(e =>
        {
            e.ToTable("PrixArticle", t =>
            {
                t.HasCheckConstraint("CK_PrixArticle_Type", "[Type] IN ('AchatReference','VenteDetail','VenteGros','VentePro')");
                t.HasCheckConstraint("CK_PrixArticle_Valeur", "[Valeur] >= 0");
                t.HasCheckConstraint("CK_PrixArticle_Periode", "[FinUtc] IS NULL OR [FinUtc] > [DebutUtc]");
            });
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Valeur).HasPrecision(19, 4);
            e.Property(x => x.Devise).HasMaxLength(3).IsFixedLength();
            e.Property(x => x.DebutUtc).HasColumnType("datetime2(3)");
            e.Property(x => x.FinUtc).HasColumnType("datetime2(3)");
            e.Property<byte[]>("Version").IsRowVersion();
            e.Ignore(x => x.Montant);
            // Un seul prix en vigueur par article et par type : la base le garantit même sous concurrence.
            e.HasIndex(x => new { x.ArticleId, x.Type }).IsUnique().HasFilter("[FinUtc] IS NULL").HasDatabaseName("UX_PrixArticle_EnVigueur");
            e.HasIndex(x => new { x.SocieteId, x.ArticleId, x.Type, x.DebutUtc });
        });
    }
}

public sealed class FabriqueConceptionCatalogue : FabriqueConceptionModule<CatalogDbContext>
{
    protected override string Schema => CatalogDbContext.NomSchema;

    protected override CatalogDbContext Creer(DbContextOptions<CatalogDbContext> options, IContexteExecution contexte, IHorloge horloge)
        => new(options, contexte, horloge);
}
