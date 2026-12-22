using System.Linq.Expressions;
using System.Text.Json;
using System.Text.Json.Serialization;
using KdBusiness.Infrastructure.Audit;
using KdBusiness.Infrastructure.Outbox;
using KdBusiness.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage;

namespace KdBusiness.Infrastructure.Persistence;

/// <summary>
/// DbContext de base de chaque module. Il concentre les règles non négociables pour qu'aucun module ne puisse les oublier :
/// <list type="bullet">
/// <item>filtre global par société sur toute entité <see cref="IEntiteSociete"/> (RM-003) ;</item>
/// <item>refus d'écrire pour une société non autorisée ;</item>
/// <item>refus de modifier/supprimer une entité <see cref="IRegistreImmuable"/> (RM-002) ;</item>
/// <item>journal d'audit chaîné écrit dans la même transaction (RM-001, RM-704) ;</item>
/// <item>événements écrits dans l'outbox du module dans la même transaction.</item>
/// </list>
/// </summary>
public abstract class ModuleDbContext : DbContext
{
    private static readonly JsonSerializerOptions OptionsJson = new() { WriteIndented = false };

    /// <summary>Audit : statuts et types écrits en toutes lettres, lisibles sans le code (« Valide », pas « 1 »).</summary>
    private static readonly JsonSerializerOptions OptionsJsonAudit = new() { WriteIndented = false, Converters = { new JsonStringEnumConverter() } };
    private readonly List<IEvenement> _evenementsAPublier = [];

    protected ModuleDbContext(DbContextOptions options, IContexteExecution contexte, IHorloge horloge) : base(options)
    {
        Contexte = contexte;
        Horloge = horloge;
    }

    /// <summary>Schéma SQL du module : un module n'écrit que dans son schéma (+ audit et outbox).</summary>
    public abstract string Schema { get; }

    protected IContexteExecution Contexte { get; }
    protected IHorloge Horloge { get; }

    /// <summary>Lu par le filtre global à chaque requête (paramétré par instance de contexte).</summary>
    public IReadOnlyCollection<Guid> SocietesAutorisees => Contexte.SocietesAutorisees;

    /// <summary>Ajoute un événement d'intégration à publier si et seulement si la transaction réussit.</summary>
    public void Publier(IEvenement evenement) => _evenementsAPublier.Add(evenement);

    protected abstract void ConfigurerModule(ModelBuilder modelBuilder);

    protected sealed override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        ConfigurerModule(modelBuilder);
        OutboxMessage.Configurer(modelBuilder, Schema);
        ConfigurationAudit.Configurer(modelBuilder, exclureDesMigrations: true);
        AppliquerFiltresSociete(modelBuilder);
    }

    private void AppliquerFiltresSociete(ModelBuilder modelBuilder)
    {
        foreach (var type in modelBuilder.Model.GetEntityTypes().Where(t => t.BaseType is null && typeof(IEntiteSociete).IsAssignableFrom(t.ClrType)))
        {
            // e => this.SocietesAutorisees.Contains(e.SocieteId) ; « this » est remplacé par l'instance courante à l'exécution.
            var e = Expression.Parameter(type.ClrType, "e");
            var societeId = Expression.Property(e, nameof(IEntiteSociete.SocieteId));
            var autorisees = Expression.Property(Expression.Constant(this), nameof(SocietesAutorisees));
            var contient = Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), [typeof(Guid)], autorisees, societeId);
            modelBuilder.Entity(type.ClrType).HasQueryFilter(Expression.Lambda(contient, e));
        }
    }

    public sealed override int SaveChanges(bool acceptAllChangesOnSuccess)
        => throw new NotSupportedException("Utiliser SaveChangesAsync : l'audit chaîné et l'outbox exigent le chemin asynchrone.");

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ChangeTracker.DetectChanges();
        var entrees = ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Where(e => e.Entity is not INonAudite and not JournalAudit)
            .ToList();

        VerifierRegistresImmuables(entrees);
        VerifierSocietes(entrees);

        var maintenant = TronquerMs(Horloge.MaintenantUtc.UtcDateTime);
        var audits = entrees.Select(e => ConstruireAudit(e, maintenant)).ToList();
        AjouterOutbox(maintenant);

        if (audits.Count == 0)
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        var transactionPropre = Database.CurrentTransaction is null;
        IDbContextTransaction? transaction = transactionPropre ? await Database.BeginTransactionAsync(cancellationToken) : null;
        try
        {
            await ChainerAsync(audits, cancellationToken);
            Set<JournalAudit>().AddRange(audits);
            var n = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            return n;
        }
        finally
        {
            if (transaction is not null)
            {
                await transaction.DisposeAsync();
            }
        }
    }

    private static void VerifierRegistresImmuables(List<EntityEntry> entrees)
    {
        var interdite = entrees.FirstOrDefault(e => e.Entity is IRegistreImmuable && e.State != EntityState.Added);
        if (interdite is not null)
        {
            throw new RegleMetierException("RM-002",
                $"{interdite.Metadata.ClrType.Name} est un registre en ajout seul : corriger par un mouvement inverse avec motif, jamais par {(interdite.State == EntityState.Deleted ? "suppression" : "modification")}.");
        }
    }

    private void VerifierSocietes(List<EntityEntry> entrees)
    {
        foreach (var e in entrees)
        {
            if (e.Entity is IEntiteSociete s && !Contexte.SocietesAutorisees.Contains(s.SocieteId))
            {
                throw new RegleMetierException("RM-003", $"Écriture refusée : société {s.SocieteId} non autorisée pour cet utilisateur.");
            }
        }
    }

    private JournalAudit ConstruireAudit(EntityEntry e, DateTime maintenant)
    {
        var proprietes = e.Properties.Where(p => !p.Metadata.IsConcurrencyToken && !p.Metadata.IsShadowProperty() || p.Metadata.IsForeignKey()).ToList();
        Dictionary<string, object?>? anciennes = null;
        Dictionary<string, object?>? nouvelles = null;
        switch (e.State)
        {
            case EntityState.Added:
                nouvelles = proprietes.ToDictionary(p => p.Metadata.Name, p => p.CurrentValue);
                break;
            case EntityState.Deleted:
                anciennes = proprietes.ToDictionary(p => p.Metadata.Name, p => p.OriginalValue);
                break;
            default:
                var modifiees = proprietes.Where(p => p.IsModified).ToList();
                anciennes = modifiees.ToDictionary(p => p.Metadata.Name, p => p.OriginalValue);
                nouvelles = modifiees.ToDictionary(p => p.Metadata.Name, p => p.CurrentValue);
                break;
        }

        var cle = e.Metadata.FindPrimaryKey()!.Properties.Select(p => e.Property(p.Name).CurrentValue?.ToString());
        return new JournalAudit
        {
            SocieteId = e.Entity is IEntiteSociete s ? s.SocieteId : null,
            DateServeurUtc = maintenant,
            UtilisateurId = Contexte.UtilisateurId,
            SessionId = Contexte.SessionId,
            CorrelationId = Contexte.CorrelationId,
            Action = e.State switch { EntityState.Added => "Creation", EntityState.Deleted => "Suppression", _ => "Modification" },
            Entite = $"{Schema}.{e.Metadata.ClrType.Name}",
            EntiteId = string.Join('|', cle),
            AnciennesValeurs = anciennes is null ? null : JsonSerializer.Serialize(anciennes, OptionsJsonAudit),
            NouvellesValeurs = nouvelles is null ? null : JsonSerializer.Serialize(nouvelles, OptionsJsonAudit),
            Motif = Contexte.Motif,
            AdresseIp = Contexte.AdresseIp,
        };
    }

    /// <summary>
    /// Sérialise l'accès à la fin de chaîne (verrou applicatif SQL Server lié à la transaction) puis chaîne les nouvelles lignes.
    /// Coût : les écritures auditées sont sérialisées au moment du commit ; acceptable pour le volume visé, à mesurer.
    /// </summary>
    private async Task ChainerAsync(List<JournalAudit> audits, CancellationToken ct)
    {
        if (Database.IsSqlServer())
        {
            var code = (await Database.SqlQueryRaw<int>(
                "DECLARE @r int; EXEC @r = sp_getapplock @Resource = N'kd.audit.chaine', @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 15000; SELECT @r AS [Value];")
                .ToListAsync(ct)).Single();
            if (code < 0)
            {
                throw new InvalidOperationException($"Verrou de chaîne d'audit non obtenu (code {code}).");
            }
        }

        var dernier = await Set<JournalAudit>().OrderByDescending(j => j.Numero).Select(j => new { j.Numero, j.Hash }).FirstOrDefaultAsync(ct);
        var precedent = dernier?.Hash ?? string.Empty;
        var numero = dernier?.Numero ?? 0;
        foreach (var audit in audits)
        {
            audit.Numero = ++numero;
            audit.HashPrecedent = precedent;
            audit.Hash = audit.CalculerHash();
            precedent = audit.Hash;
        }
    }

    private void AjouterOutbox(DateTime maintenant)
    {
        var agregats = ChangeTracker.Entries<RacineAgregat>().Select(e => e.Entity).Where(a => a.Evenements.Count > 0).ToList();
        var evenements = agregats.SelectMany(a => a.Evenements).Cast<IEvenement>().Concat(_evenementsAPublier).ToList();
        foreach (var a in agregats)
        {
            a.ViderEvenements();
        }

        _evenementsAPublier.Clear();
        foreach (var ev in evenements)
        {
            var type = ev.GetType();
            Set<OutboxMessage>().Add(new OutboxMessage
            {
                Id = ev.Id,
                Type = $"{type.FullName}, {type.Assembly.GetName().Name}",
                Contenu = JsonSerializer.Serialize(ev, type, OptionsJson),
                SurvenuLeUtc = TronquerMs(ev.SurvenuLeUtc.UtcDateTime),
                EnregistreLeUtc = maintenant,
            });
        }
    }

    private static DateTime TronquerMs(DateTime d) => new(d.Ticks - (d.Ticks % TimeSpan.TicksPerMillisecond), DateTimeKind.Utc);
}
