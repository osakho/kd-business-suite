using KdBusiness.Contracts;
using KdBusiness.Contracts.Inventory;
using KdBusiness.Contracts.Procurement;
using KdBusiness.Infrastructure.Persistence;
using KdBusiness.Inventory.Application;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace KdBusiness.Inventory.Persistence;

public static class Enregistrement
{
    /// <summary>Les implémentations restent internes : seul ce point d'entrée est public.</summary>
    public static IServiceCollection AjouterPersistenceStock(this IServiceCollection services, IConfiguration configuration)
    {
        services.AjouterModuleDbContext<InventoryDbContext>(configuration, InventoryDbContext.NomSchema);
        services.AddScoped<IDepotStock, DepotStock>();
        services.AddScoped<IStockVentes, StockVentes>();
        services.AddScoped<IGestionnaireEvenement<ReceptionEnregistreeIntegration>, GestionnaireReceptionEnregistree>();
        return services;
    }
}
