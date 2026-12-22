using KdBusiness.Contracts.Organization;
using KdBusiness.Infrastructure.Persistence;
using KdBusiness.Organization.Application;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace KdBusiness.Organization.Persistence;

public static class Enregistrement
{
    /// <summary>Les implémentations restent internes : seul ce point d'entrée est public.</summary>
    public static IServiceCollection AjouterPersistenceOrganisation(this IServiceCollection services, IConfiguration configuration)
    {
        services.AjouterModuleDbContext<OrganizationDbContext>(configuration, OrganizationDbContext.NomSchema);
        services.AddScoped<IDepotOrganisation, DepotOrganisation>();
        services.AddScoped<ILectureSocietes, LectureSocietes>();
        services.AddScoped<ILectureSites, LectureSites>();
        return services;
    }
}
