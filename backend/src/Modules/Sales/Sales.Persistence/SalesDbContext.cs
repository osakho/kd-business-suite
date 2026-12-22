using KdBusiness.Infrastructure.Persistence;
using KdBusiness.Sales.Domain;
using KdBusiness.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace KdBusiness.Sales.Persistence;

public sealed class SalesDbContext(DbContextOptions<SalesDbContext> options, IContexteExecution contexte, IHorloge horloge)
    : ModuleDbContext(options, contexte, horloge)
{
    public const string NomSchema = "sales";

    public override string Schema => NomSchema;

    public DbSet<Client> Clients => Set<Client>();
    public DbSet<DerogationCredit> Derogations => Set<DerogationCredit>();
    public DbSet<MouvementProvision> MouvementsProvision => Set<MouvementProvision>();
    public DbSet<SoldeProvision> SoldesProvision => Set<SoldeProvision>();
    public DbSet<DemandeRemboursementProvision> DemandesRemboursement => Set<DemandeRemboursementProvision>();

    protected override void ConfigurerModule(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Client>(e =>
        {
            e.ToTable("Client", t =>
            {
                t.HasCheckConstraint("CK_Client_Type", "[Type] IN ('Particulier','Pro','Revendeur')");
                t.HasCheckConstraint("CK_Client_Plafond", "[PlafondCredit] >= 0 AND ([PlafondPropose] IS NULL OR [PlafondPropose] > [PlafondCredit])");
            });
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Code).HasMaxLength(20);
            e.Property(x => x.Nom).HasMaxLength(200);
            e.Property(x => x.Telephone).HasMaxLength(30);
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Devise).HasMaxLength(3).IsFixedLength();
            e.Property(x => x.PlafondCredit).HasPrecision(19, 2);
            e.Property(x => x.PlafondPropose).HasPrecision(19, 2);
            e.Property(x => x.MotifBlocage).HasMaxLength(500);
            e.Property(x => x.BloqueLeUtc).HasColumnType("datetime2(3)");
            e.Property(x => x.CreeLeUtc).HasColumnType("datetime2(3)");
            e.Property<byte[]>("Version").IsRowVersion();
            e.Ignore(x => x.Evenements);
            e.Ignore(x => x.Plafond);
            e.HasIndex(x => new { x.SocieteId, x.Code }).IsUnique();
            e.HasIndex(x => new { x.SocieteId, x.Nom });
        });

        modelBuilder.Entity<DerogationCredit>(e =>
        {
            e.ToTable("DerogationCredit", t =>
            {
                t.HasCheckConstraint("CK_DerogationCredit_Statut", "[Statut] IN ('EnAttente','Accordee','Refusee','Utilisee')");
                t.HasCheckConstraint("CK_DerogationCredit_Montant", "[Montant] > 0");
                t.HasCheckConstraint("CK_DerogationCredit_Decideur", "[DecideParId] IS NULL OR [DecideParId] <> [DemandeParId]");
            });
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Montant).HasPrecision(19, 2);
            e.Property(x => x.Devise).HasMaxLength(3).IsFixedLength();
            e.Property(x => x.Motif).HasMaxLength(500);
            e.Property(x => x.Statut).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.UtiliseePar).HasMaxLength(100);
            e.Property(x => x.DemandeLeUtc).HasColumnType("datetime2(3)");
            e.Property(x => x.DecideLeUtc).HasColumnType("datetime2(3)");
            e.Property(x => x.ExpireLeUtc).HasColumnType("datetime2(3)");
            // Une dérogation utilisée deux fois en même temps par deux ventes : une seule passe.
            e.Property<byte[]>("Version").IsRowVersion();
            e.Ignore(x => x.Evenements);
            e.HasIndex(x => new { x.SocieteId, x.ClientId, x.Statut });
            e.HasOne<Client>().WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<MouvementProvision>(e =>
        {
            e.ToTable("MouvementProvision", t =>
            {
                t.HasCheckConstraint("CK_MouvementProvision_Type", "[Type] IN ('Depot','Consommation','Remboursement')");
                // Le signe découle du type : un « dépôt négatif » est impossible même en SQL écrit à la main.
                t.HasCheckConstraint("CK_MouvementProvision_Signe", "([Type] = 'Depot' AND [Montant] > 0) OR ([Type] <> 'Depot' AND [Montant] < 0)");
                t.HasCheckConstraint("CK_MouvementProvision_SoldeApres", "[SoldeApres] >= 0");
            });
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Montant).HasPrecision(19, 2);
            e.Property(x => x.SoldeApres).HasPrecision(19, 2);
            e.Property(x => x.Devise).HasMaxLength(3).IsFixedLength();
            e.Property(x => x.DocumentType).HasMaxLength(40);
            e.Property(x => x.DocumentReference).HasMaxLength(100);
            e.Property(x => x.Motif).HasMaxLength(500);
            e.Property(x => x.DateUtc).HasColumnType("datetime2(3)");
            e.Property(x => x.CorrelationId).HasMaxLength(64);
            e.HasIndex(x => new { x.SocieteId, x.ClientId, x.DateUtc });
            // Une vente ne consomme la provision qu'une fois ; une demande ne rembourse qu'une fois.
            e.HasIndex(x => new { x.SocieteId, x.DocumentType, x.DocumentReference }).IsUnique()
                .HasFilter("[Type] IN ('Consommation','Remboursement')").HasDatabaseName("UX_MouvementProvision_Document");
            e.HasOne<Client>().WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SoldeProvision>(e =>
        {
            // RM-503 : même si le code avait un défaut, la base refuse un solde négatif.
            e.ToTable("SoldeProvision", t => t.HasCheckConstraint("CK_SoldeProvision_Positif", "[Solde] >= 0"));
            e.HasKey(x => new { x.SocieteId, x.ClientId });
            e.Property(x => x.Solde).HasPrecision(19, 2);
            e.Property(x => x.Devise).HasMaxLength(3).IsFixedLength();
            e.Property(x => x.DernierMouvementUtc).HasColumnType("datetime2(3)");
            // Concurrence optimiste : deux consommations lisent la même version, une seule peut l'écrire (RM-503).
            e.Property<byte[]>("Version").IsRowVersion();
            e.Ignore(x => x.Disponible);
            e.HasOne<Client>().WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<DemandeRemboursementProvision>(e =>
        {
            e.ToTable("DemandeRemboursementProvision", t =>
            {
                t.HasCheckConstraint("CK_DemandeRemboursement_Statut", "[Statut] IN ('EnAttente','Validee','Refusee')");
                t.HasCheckConstraint("CK_DemandeRemboursement_Montant", "[Montant] > 0");
                t.HasCheckConstraint("CK_DemandeRemboursement_Decideur", "[DecideParId] IS NULL OR [DecideParId] <> [DemandeParId]");
            });
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Montant).HasPrecision(19, 2);
            e.Property(x => x.Devise).HasMaxLength(3).IsFixedLength();
            e.Property(x => x.Motif).HasMaxLength(500);
            e.Property(x => x.MotifRefus).HasMaxLength(500);
            e.Property(x => x.Statut).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.DemandeLeUtc).HasColumnType("datetime2(3)");
            e.Property(x => x.DecideLeUtc).HasColumnType("datetime2(3)");
            // Deux validateurs simultanés : une seule décision passe.
            e.Property<byte[]>("Version").IsRowVersion();
            e.Ignore(x => x.Evenements);
            e.HasIndex(x => new { x.SocieteId, x.Statut });
            e.HasOne<Client>().WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}

public sealed class FabriqueConceptionVentes : FabriqueConceptionModule<SalesDbContext>
{
    protected override string Schema => SalesDbContext.NomSchema;

    protected override SalesDbContext Creer(DbContextOptions<SalesDbContext> options, IContexteExecution contexte, IHorloge horloge)
        => new(options, contexte, horloge);
}
