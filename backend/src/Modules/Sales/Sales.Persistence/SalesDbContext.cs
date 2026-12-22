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
    public DbSet<Vente> Ventes => Set<Vente>();
    public DbSet<EcheanceCredit> EcheancesCredit => Set<EcheanceCredit>();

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

        ConfigurerVentes(modelBuilder);
    }

    private static void ConfigurerVentes(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Vente>(e =>
        {
            e.ToTable("Vente", t =>
            {
                t.HasCheckConstraint("CK_Vente_Statut", "[Statut] IN ('Brouillon','EnAttenteValidation','Validee','Annulee')");
                t.HasCheckConstraint("CK_Vente_Type", "[Type] IN ('Detail','Gros')");
                t.HasCheckConstraint("CK_Vente_Totaux", "[TotalTTC] = [TotalHT] + [TotalTaxe] AND [TotalHT] = [MontantBrutHT] - [RemiseTotale] AND [RemiseTotale] >= 0");
                t.HasCheckConstraint("CK_Vente_Remise", "[RemiseValideeParId] IS NULL OR [RemiseValideeParId] <> [VendeurId]");
            });
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Numero).HasMaxLength(40);
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.Statut).HasConversion<string>().HasMaxLength(30);
            e.Property(x => x.Devise).HasMaxLength(3).IsFixedLength();
            e.Property(x => x.RemisePourcent).HasPrecision(5, 2);
            foreach (var p in new[] { nameof(Vente.MontantBrutHT), nameof(Vente.RemiseTotale), nameof(Vente.TotalHT), nameof(Vente.TotalTaxe), nameof(Vente.TotalTTC) })
            {
                e.Property(p).HasPrecision(19, 2);
            }

            e.Property(x => x.MotifAnnulation).HasMaxLength(500);
            e.Property(x => x.CreeLeUtc).HasColumnType("datetime2(3)");
            e.Property(x => x.ValideeLeUtc).HasColumnType("datetime2(3)");
            // Deux finalisations simultanées de la même vente : une seule passe.
            e.Property<byte[]>("Version").IsRowVersion();
            e.Ignore(x => x.Evenements);
            e.Ignore(x => x.MontantCredit);
            e.Ignore(x => x.MontantProvision);
            e.HasIndex(x => new { x.SocieteId, x.Numero }).IsUnique();
            e.HasIndex(x => new { x.SocieteId, x.CreeLeUtc });
            e.HasOne<Client>().WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Lignes).WithOne().HasForeignKey(x => x.VenteId).OnDelete(DeleteBehavior.Restrict);
            e.Navigation(x => x.Lignes).UsePropertyAccessMode(PropertyAccessMode.Field).HasField("_lignes");
            e.HasMany(x => x.Reglements).WithOne().HasForeignKey(x => x.VenteId).OnDelete(DeleteBehavior.Restrict);
            e.Navigation(x => x.Reglements).UsePropertyAccessMode(PropertyAccessMode.Field).HasField("_reglements");
        });

        modelBuilder.Entity<LigneVente>(e =>
        {
            e.ToTable("LigneVente", t => t.HasCheckConstraint("CK_LigneVente_Quantite", "[Quantite] > 0 AND [QuantiteBase] > 0"));
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Designation).HasMaxLength(300);
            e.Property(x => x.Unite).HasMaxLength(10);
            e.Property(x => x.Quantite).HasPrecision(18, 4);
            e.Property(x => x.QuantiteBase).HasPrecision(18, 4);
            e.Property(x => x.PrixUnitaire).HasPrecision(19, 4);
            e.Property(x => x.TauxTaxe).HasPrecision(5, 2);
            e.Property(x => x.CoutUnitaire).HasPrecision(19, 4);
            foreach (var p in new[] { nameof(LigneVente.MontantBrutHT), nameof(LigneVente.Remise), nameof(LigneVente.MontantHT), nameof(LigneVente.Taxe) })
            {
                e.Property(p).HasPrecision(19, 2);
            }
        });

        modelBuilder.Entity<ReglementVente>(e =>
        {
            e.ToTable("ReglementVente", t =>
            {
                t.HasCheckConstraint("CK_ReglementVente_Moyen", "[Moyen] IN ('Especes','Bankily','Masrvi','Seddad','BIMBANK','Provision','Credit')");
                t.HasCheckConstraint("CK_ReglementVente_Montant", "[Montant] > 0");
                // Argent reçu ⇔ encaissement : provision et crédit n'en ont pas, espèces et mobile en ont toujours un.
                t.HasCheckConstraint("CK_ReglementVente_Encaissement",
                    "([Moyen] IN ('Provision','Credit') AND [EncaissementId] IS NULL) OR ([Moyen] NOT IN ('Provision','Credit') AND [EncaissementId] IS NOT NULL)");
            });
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Moyen).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Montant).HasPrecision(19, 2);
            // Un encaissement ne règle qu'une seule vente (menace F6), même sous concurrence.
            e.HasIndex(x => x.EncaissementId).IsUnique().HasFilter("[EncaissementId] IS NOT NULL").HasDatabaseName("UX_ReglementVente_Encaissement");
        });

        modelBuilder.Entity<EcheanceCredit>(e =>
        {
            e.ToTable("EcheanceCredit", t =>
            {
                t.HasCheckConstraint("CK_EcheanceCredit_Statut", "[Statut] IN ('Ouverte','Reglee')");
                t.HasCheckConstraint("CK_EcheanceCredit_Montants", "[Montant] > 0 AND [MontantRegle] >= 0 AND [MontantRegle] <= [Montant]");
            });
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Montant).HasPrecision(19, 2);
            e.Property(x => x.MontantRegle).HasPrecision(19, 2);
            e.Property(x => x.Statut).HasConversion<string>().HasMaxLength(20);
            e.HasIndex(x => new { x.SocieteId, x.ClientId, x.Statut });
            e.HasIndex(x => x.VenteId).IsUnique();
            e.HasOne<Client>().WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Vente>().WithMany().HasForeignKey(x => x.VenteId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}

public sealed class FabriqueConceptionVentes : FabriqueConceptionModule<SalesDbContext>
{
    protected override string Schema => SalesDbContext.NomSchema;

    protected override SalesDbContext Creer(DbContextOptions<SalesDbContext> options, IContexteExecution contexte, IHorloge horloge)
        => new(options, contexte, horloge);
}
