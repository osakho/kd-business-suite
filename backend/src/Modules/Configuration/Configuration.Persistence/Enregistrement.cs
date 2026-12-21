using KdBusiness.Contracts.Configuration;
using KdBusiness.Infrastructure.Persistence;
using KdBusiness.Infrastructure.Web;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace KdBusiness.Configuration.Persistence;

public static class Enregistrement
{
    public static IServiceCollection AjouterPersistenceConfiguration(this IServiceCollection services, IConfiguration configuration)
    {
        services.AjouterModuleDbContext<ConfigurationDbContext>(configuration, ConfigurationDbContext.NomSchema);
        services.AddScoped<INumeroteurDocuments, NumeroteurDocuments>();
        services.AddScoped<IMagasinIdempotence, MagasinIdempotenceSql>();
        services.AddScoped<ILectureParametres, LectureParametres>();
        return services;
    }
}
