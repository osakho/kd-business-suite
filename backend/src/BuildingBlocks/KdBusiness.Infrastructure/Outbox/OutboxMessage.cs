using KdBusiness.Infrastructure.Audit;
using Microsoft.EntityFrameworkCore;

namespace KdBusiness.Infrastructure.Outbox;

/// <summary>
/// Transactional Outbox : l'événement est écrit dans le schéma du module, dans la même transaction que le changement.
/// Le Worker le publie ensuite. Garantie : « au moins une fois » → gestionnaires idempotents.
/// </summary>
public sealed class OutboxMessage : INonAudite
{
    public Guid Id { get; init; }
    public required string Type { get; init; }
    public required string Contenu { get; init; }
    public DateTime SurvenuLeUtc { get; init; }
    public DateTime EnregistreLeUtc { get; init; }
    public DateTime? TraiteLeUtc { get; set; }
    public int Tentatives { get; set; }
    public string? DerniereErreur { get; set; }

    internal static void Configurer(ModelBuilder mb, string schema)
    {
        mb.Entity<OutboxMessage>(e =>
        {
            e.ToTable("Outbox", schema);
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Type).HasMaxLength(300);
            e.Property(x => x.SurvenuLeUtc).HasColumnType("datetime2(3)");
            e.Property(x => x.EnregistreLeUtc).HasColumnType("datetime2(3)");
            e.Property(x => x.TraiteLeUtc).HasColumnType("datetime2(3)");
            e.Property(x => x.DerniereErreur).HasMaxLength(2000);
            e.HasIndex(x => new { x.TraiteLeUtc, x.EnregistreLeUtc });
        });
    }
}
