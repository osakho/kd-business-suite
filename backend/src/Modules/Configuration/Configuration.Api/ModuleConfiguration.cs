using KdBusiness.Configuration.Domain;
using KdBusiness.Configuration.Persistence;
using KdBusiness.Contracts.Identity;
using KdBusiness.Infrastructure.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace KdBusiness.Configuration.Api;

public sealed class ModuleConfiguration : IModule
{
    public string Nom => "Configuration";

    public void AjouterServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AjouterPersistenceConfiguration(configuration);
    }

    public void MapperEndpoints(IEndpointRouteBuilder endpoints)
    {
        var groupe = endpoints.MapGroup("/api/v1/configuration").WithTags(Nom);

        // Valeurs effectives : paramètre de la société s'il existe, sinon valeur proposée (D1–D12).
        groupe.MapGet("/societes/{societeId:guid}/parametres", async (Guid societeId, ConfigurationDbContext db, CancellationToken ct) =>
        {
            var definis = await db.Parametres.AsNoTracking().Where(p => p.SocieteId == societeId).ToDictionaryAsync(p => p.Cle, p => p.Valeur, ct);
            return Results.Ok(ParametresParDefaut.Tous.Select(kv => new
            {
                Cle = kv.Key,
                Valeur = definis.GetValueOrDefault(kv.Key, kv.Value.Valeur),
                kv.Value.Description,
                ParDefaut = !definis.ContainsKey(kv.Key),
            }));
        }).ExigerPermission(CodesPermission.ParametresLire);
    }
}
