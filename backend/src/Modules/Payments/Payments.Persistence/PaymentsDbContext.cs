using KdBusiness.Infrastructure.Persistence;
using KdBusiness.Payments.Domain;
using KdBusiness.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace KdBusiness.Payments.Persistence;

public sealed class PaymentsDbContext(DbContextOptions<PaymentsDbContext> options, IContexteExecution contexte, IHorloge horloge)
    : ModuleDbContext(options, contexte, horloge)
{
    public const string NomSchema = "payments";

    public override string Schema => NomSchema;

    public DbSet<Encaissement> Encaissements => Set<Encaissement>();
    public DbSet<NotificationPasserelle> Notifications => Set<NotificationPasserelle>();

    protected override void ConfigurerModule(ModelBuilder modelBuilder)
    {
        var moyens = string.Join(',', Enum.GetNames<MoyenPaiement>().Select(n => $"'{n}'"));
        modelBuilder.Entity<Encaissement>(e =>
        {
            e.ToTable("Encaissement", t =>
            {
                t.HasCheckConstraint("CK_Encaissement_Moyen", $"[Moyen] IN ({moyens})");
                t.HasCheckConstraint("CK_Encaissement_Statut", "[Statut] IN ('EnAttente','Confirme','Echoue')");
                t.HasCheckConstraint("CK_Encaissement_Montant", "[Montant] > 0");
                // Un encaissement confirmé l'a été par une source identifiée et à une date connue.
                t.HasCheckConstraint("CK_Encaissement_Confirmation", "[Statut] <> 'Confirme' OR ([Source] IS NOT NULL AND [ConfirmeLeUtc] IS NOT NULL)");
            });
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Numero).HasMaxLength(40);
            e.Property(x => x.Moyen).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Montant).HasPrecision(19, 2);
            e.Property(x => x.Devise).HasMaxLength(3).IsFixedLength();
            e.Property(x => x.DocumentType).HasMaxLength(40);
            e.Property(x => x.DocumentReference).HasMaxLength(100);
            e.Property(x => x.TelephonePayeur).HasMaxLength(30);
            e.Property(x => x.ReferenceExterne).HasMaxLength(100);
            e.Property(x => x.Statut).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Source).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.MotifEchec).HasMaxLength(500);
            e.Property(x => x.CreeLeUtc).HasColumnType("datetime2(3)");
            e.Property(x => x.ConfirmeLeUtc).HasColumnType("datetime2(3)");
            // Deux confirmations simultanées (webhook + interrogation) : une seule écrit (RM-307).
            e.Property<byte[]>("Version").IsRowVersion();
            e.Ignore(x => x.Evenements);
            e.Ignore(x => x.Valeur);
            e.HasIndex(x => new { x.SocieteId, x.Numero }).IsUnique();
            // Une transaction du fournisseur ne règle qu'un seul encaissement (menace F6).
            e.HasIndex(x => new { x.Moyen, x.ReferenceExterne }).IsUnique().HasFilter("[ReferenceExterne] IS NOT NULL").HasDatabaseName("UX_Encaissement_ReferenceExterne");
            e.HasIndex(x => new { x.SocieteId, x.DocumentType, x.DocumentReference });
        });

        modelBuilder.Entity<NotificationPasserelle>(e =>
        {
            e.ToTable("NotificationPasserelle");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Fournisseur).HasMaxLength(20);
            e.Property(x => x.IdNotification).HasMaxLength(100);
            e.Property(x => x.ReferenceExterne).HasMaxLength(100);
            e.Property(x => x.PayloadBrut).HasMaxLength(8000);
            e.Property(x => x.Resultat).HasMaxLength(200);
            e.Property(x => x.RecueLeUtc).HasColumnType("datetime2(3)");
            // Clé d'idempotence du webhook. Filtrée sur les signatures valides : un faux webhook envoyé en premier avec
            // l'identifiant d'une vraie notification ne peut pas la « bloquer ».
            e.HasIndex(x => new { x.Fournisseur, x.IdNotification }).IsUnique().HasFilter("[SignatureValide] = 1").HasDatabaseName("UX_NotificationPasserelle_Id");
            e.HasIndex(x => new { x.SocieteId, x.RecueLeUtc });
        });
    }
}

public sealed class FabriqueConceptionPaiements : FabriqueConceptionModule<PaymentsDbContext>
{
    protected override string Schema => PaymentsDbContext.NomSchema;

    protected override PaymentsDbContext Creer(DbContextOptions<PaymentsDbContext> options, IContexteExecution contexte, IHorloge horloge)
        => new(options, contexte, horloge);
}
