using KdBusiness.Infrastructure.Persistence;
using KdBusiness.Sales.Application;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace KdBusiness.Sales.Persistence;

public static class Enregistrement
{
    /// <summary>Les implémentations restent internes : seul ce point d'entrée est public.</summary>
    public static IServiceCollection AjouterPersistenceVentes(this IServiceCollection services, IConfiguration configuration)
    {
        services.AjouterModuleDbContext<SalesDbContext>(configuration, SalesDbContext.NomSchema);
        services.AddScoped<IDepotVentes, DepotVentes>();
        return services;
    }
}
