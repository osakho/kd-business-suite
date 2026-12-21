using KdBusiness.Catalog.Application;
using KdBusiness.Contracts.Catalog;
using KdBusiness.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace KdBusiness.Catalog.Persistence;

public static class Enregistrement
{
    /// <summary>Les implémentations restent internes : seul ce point d'entrée est public.</summary>
    public static IServiceCollection AjouterPersistenceCatalogue(this IServiceCollection services, IConfiguration configuration)
    {
        services.AjouterModuleDbContext<CatalogDbContext>(configuration, CatalogDbContext.NomSchema);
        services.AddScoped<IDepotCatalogue, DepotCatalogue>();
        services.AddScoped<ILectureArticles, LectureArticles>();
        return services;
    }
}
