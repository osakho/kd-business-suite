using KdBusiness.Infrastructure.Persistence;
using KdBusiness.Procurement.Domain;
using KdBusiness.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace KdBusiness.Procurement.Persistence;

public sealed class ProcurementDbContext(DbContextOptions<ProcurementDbContext> options, IContexteExecution contexte, IHorloge horloge)
    : ModuleDbContext(options, contexte, horloge)
{
    public const string NomSchema = "procurement";

    public override string Schema => NomSchema;

    public DbSet<Fournisseur> Fournisseurs => Set<Fournisseur>();
    public DbSet<BonCommande> BonsCommande => Set<BonCommande>();
    public DbSet<Reception> Receptions => Set<Reception>();
    public DbSet<FactureFournisseur> Factures => Set<FactureFournisseur>();

    protected override void ConfigurerModule(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Fournisseur>(e =>
        {
            e.ToTable("Fournisseur", t => t.HasCheckConstraint("CK_Fournisseur_Statut", "[Statut] IN ('EnAttenteValidation','Actif','Suspendu')"));
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Code).HasMaxLength(20);
            e.Property(x => x.RaisonSociale).HasMaxLength(200);
            e.Property(x => x.Nif).HasMaxLength(30);
            e.Property(x => x.Telephone).HasMaxLength(30);
            e.Property(x => x.CoordonneesBancaires).HasMaxLength(100);
            e.Property(x => x.Statut).HasConversion<string>().HasMaxLength(30);
            e.Property(x => x.ValideLeUtc).HasColumnType("datetime2(3)");
            e.Property<byte[]>("Version").IsRowVersion();
            e.Ignore(x => x.Evenements);
            e.Ignore(x => x.EstActif);
            e.Ignore(x => x.CoordonneesMasquees);
            e.HasIndex(x => new { x.SocieteId, x.Code }).IsUnique();
        });

        modelBuilder.Entity<BonCommande>(e =>
        {
            e.ToTable("BonCommande", t => t.HasCheckConstraint("CK_BonCommande_Statut", "[Statut] IN ('EnAttenteValidation','Valide','PartiellementRecu','Recu','Annule')"));
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Numero).HasMaxLength(40);
            e.Property(x => x.Devise).HasMaxLength(3).IsFixedLength();
            e.Property(x => x.Statut).HasConversion<string>().HasMaxLength(30);
            e.Property(x => x.MotifAnnulation).HasMaxLength(500);
            e.Property(x => x.CreeLeUtc).HasColumnType("datetime2(3)");
            e.Property(x => x.ValideLeUtc).HasColumnType("datetime2(3)");
            // Deux réceptions ou deux factures simultanées sur la même commande : une seule gagne (concurrence optimiste).
            e.Property<byte[]>("Version").IsRowVersion();
            e.Ignore(x => x.Evenements);
            e.Ignore(x => x.Total);
            e.HasIndex(x => new { x.SocieteId, x.Numero }).IsUnique();
            e.HasOne<Fournisseur>().WithMany().HasForeignKey(x => x.FournisseurId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Lignes).WithOne().HasForeignKey(x => x.BonCommandeId).OnDelete(DeleteBehavior.Restrict);
            e.Navigation(x => x.Lignes).UsePropertyAccessMode(PropertyAccessMode.Field).HasField("_lignes");
        });

        modelBuilder.Entity<LigneBonCommande>(e =>
        {
            e.ToTable("LigneBonCommande", t =>
            {
                t.HasCheckConstraint("CK_LigneBonCommande_Quantites", "[Quantite] > 0 AND [QuantiteRecue] >= 0 AND [QuantiteRecue] <= [Quantite]");
                t.HasCheckConstraint("CK_LigneBonCommande_Prix", "[PrixUnitaire] >= 0");
            });
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Designation).HasMaxLength(400);
            e.Property(x => x.Quantite).HasPrecision(18, 4);
            e.Property(x => x.QuantiteRecue).HasPrecision(18, 4);
            e.Property(x => x.PrixUnitaire).HasPrecision(19, 4);
            e.Property<byte[]>("Version").IsRowVersion();
        });

        modelBuilder.Entity<Reception>(e =>
        {
            e.ToTable("Reception");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Numero).HasMaxLength(40);
            e.Property(x => x.DateUtc).HasColumnType("datetime2(3)");
            e.Ignore(x => x.Evenements);
            e.HasIndex(x => new { x.SocieteId, x.Numero }).IsUnique();
            e.HasIndex(x => x.BonCommandeId);
            e.HasOne<BonCommande>().WithMany().HasForeignKey(x => x.BonCommandeId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Lignes).WithOne().HasForeignKey(x => x.ReceptionId).OnDelete(DeleteBehavior.Restrict);
            e.Navigation(x => x.Lignes).UsePropertyAccessMode(PropertyAccessMode.Field).HasField("_lignes");
        });

        modelBuilder.Entity<LigneReception>(e =>
        {
            e.ToTable("LigneReception", t => t.HasCheckConstraint("CK_LigneReception_Quantite", "[Quantite] > 0"));
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Quantite).HasPrecision(18, 4);
            e.Property(x => x.CoutUnitaire).HasPrecision(19, 4);
            e.HasOne<LigneBonCommande>().WithMany().HasForeignKey(x => x.LigneBonCommandeId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<FactureFournisseur>(e =>
        {
            e.ToTable("FactureFournisseur", t => t.HasCheckConstraint("CK_FactureFournisseur_Statut", "[Statut] IN ('Rapprochee','EnEcart','PaiementAutorise')"));
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.NumeroFournisseur).HasMaxLength(60);
            e.Property(x => x.Devise).HasMaxLength(3).IsFixedLength();
            e.Property(x => x.Statut).HasConversion<string>().HasMaxLength(30);
            e.Property(x => x.Ecarts).HasMaxLength(4000);
            e.Property(x => x.SaisieLeUtc).HasColumnType("datetime2(3)");
            e.Property(x => x.AutoriseLeUtc).HasColumnType("datetime2(3)");
            e.Property<byte[]>("Version").IsRowVersion();
            e.Ignore(x => x.Evenements);
            e.Ignore(x => x.Total);
            // Une facture fournisseur n'est saisie qu'une fois (double paiement).
            e.HasIndex(x => new { x.FournisseurId, x.NumeroFournisseur }).IsUnique();
            e.HasIndex(x => x.BonCommandeId);
            e.HasOne<BonCommande>().WithMany().HasForeignKey(x => x.BonCommandeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Fournisseur>().WithMany().HasForeignKey(x => x.FournisseurId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Lignes).WithOne().HasForeignKey(x => x.FactureId).OnDelete(DeleteBehavior.Restrict);
            e.Navigation(x => x.Lignes).UsePropertyAccessMode(PropertyAccessMode.Field).HasField("_lignes");
        });

        modelBuilder.Entity<LigneFacture>(e =>
        {
            e.ToTable("LigneFacture", t => t.HasCheckConstraint("CK_LigneFacture_Valeurs", "[Quantite] > 0 AND [PrixUnitaire] >= 0"));
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Quantite).HasPrecision(18, 4);
            e.Property(x => x.PrixUnitaire).HasPrecision(19, 4);
            e.HasOne<LigneBonCommande>().WithMany().HasForeignKey(x => x.LigneBonCommandeId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}

public sealed class FabriqueConceptionAchats : FabriqueConceptionModule<ProcurementDbContext>
{
    protected override string Schema => ProcurementDbContext.NomSchema;

    protected override ProcurementDbContext Creer(DbContextOptions<ProcurementDbContext> options, IContexteExecution contexte, IHorloge horloge)
        => new(options, contexte, horloge);
}
