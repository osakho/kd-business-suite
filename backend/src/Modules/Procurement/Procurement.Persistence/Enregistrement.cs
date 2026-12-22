using KdBusiness.Infrastructure.Persistence;
using KdBusiness.Procurement.Application;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace KdBusiness.Procurement.Persistence;

public static class Enregistrement
{
    /// <summary>Les implémentations restent internes : seul ce point d'entrée est public.</summary>
    public static IServiceCollection AjouterPersistenceAchats(this IServiceCollection services, IConfiguration configuration)
    {
        services.AjouterModuleDbContext<ProcurementDbContext>(configuration, ProcurementDbContext.NomSchema);
        services.AddScoped<IDepotAchats, DepotAchats>();
        return services;
    }
}
