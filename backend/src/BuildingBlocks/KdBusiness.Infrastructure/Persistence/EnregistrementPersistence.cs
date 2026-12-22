using KdBusiness.Infrastructure.Audit;
using KdBusiness.Infrastructure.Outbox;
using KdBusiness.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace KdBusiness.Infrastructure.Persistence;

public static class EnregistrementPersistence
{
    public const string NomChaineConnexion = "KdBusiness";

    public static string ChaineConnexion(IConfiguration configuration)
        => configuration.GetConnectionString(NomChaineConnexion)
           ?? throw new InvalidOperationException($"Chaîne de connexion « {NomChaineConnexion} » absente (utiliser dotnet user-secrets ou une variable d'environnement).");

    /// <summary>Enregistre le DbContext d'un module avec son historique de migrations dans son propre schéma.</summary>
    public static IServiceCollection AjouterModuleDbContext<TContext>(this IServiceCollection services, IConfiguration configuration, string schema)
        where TContext : ModuleDbContext
    {
        services.AddDbContext<TContext>((sp, options) => options
            .UseSqlServer(ChaineConnexion(configuration), sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", schema))
            .AddInterceptors(new ContexteSqlInterceptor(sp.GetRequiredService<IContexteExecution>())));
        services.AddScoped<ProcesseurOutbox<TContext>>();
        services.AddSingleton(new DescripteurModuleDb(typeof(TContext)));
        return services;
    }

    public static IServiceCollection AjouterSocleTransverse(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IHorloge, HorlogeSysteme>();
        services.AddScoped<PublicateurEvenements>();
        services.AddDbContext<AuditDbContext>(o => o.UseSqlServer(ChaineConnexion(configuration),
            sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", ConfigurationAudit.Schema)));
        services.AddScoped<VerificateurChaineAudit>();
        services.AddScoped<LecteurJournalAudit>();
        return services;
    }

    /// <summary>Applique les migrations : audit d'abord (les modules y écrivent), puis chaque module.</summary>
    public static async Task AppliquerMigrationsAsync(IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AuditDbContext>().Database.MigrateAsync(ct);
        foreach (var descripteur in scope.ServiceProvider.GetServices<DescripteurModuleDb>())
        {
            var db = (DbContext)scope.ServiceProvider.GetRequiredService(descripteur.TypeContexte);
            await db.Database.MigrateAsync(ct);
        }
    }
}

public sealed record DescripteurModuleDb(Type TypeContexte);

/// <summary>Fabrique pour « dotnet ef migrations add » : aucun accès réel à la base n'est nécessaire.</summary>
public abstract class FabriqueConceptionModule<TContext> : IDesignTimeDbContextFactory<TContext> where TContext : ModuleDbContext
{
    protected abstract string Schema { get; }

    protected abstract TContext Creer(DbContextOptions<TContext> options, IContexteExecution contexte, IHorloge horloge);

    public TContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<TContext>()
            .UseSqlServer("Server=.;Database=KdBusiness_Conception;Trusted_Connection=True;TrustServerCertificate=True",
                sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", Schema))
            .Options;
        return Creer(options, new ContexteSysteme([], "conception"), new HorlogeSysteme());
    }
}

public sealed class FabriqueConceptionAudit : IDesignTimeDbContextFactory<AuditDbContext>
{
    public AuditDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<AuditDbContext>()
        .UseSqlServer("Server=.;Database=KdBusiness_Conception;Trusted_Connection=True;TrustServerCertificate=True",
            sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", ConfigurationAudit.Schema))
        .Options);
}
