using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace KdBusiness.Infrastructure.Web;

/// <summary>Contrat d'un module métier pour l'hôte : il s'enregistre et expose ses endpoints, rien de plus.</summary>
public interface IModule
{
    string Nom { get; }
    void AjouterServices(IServiceCollection services, IConfiguration configuration);
    void MapperEndpoints(IEndpointRouteBuilder endpoints);
}
