using KdBusiness.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace KdBusiness.Infrastructure.Web;

/// <summary>
/// Permet à un traitement hors HTTP (amorçage, Worker) de fixer EXPLICITEMENT son contexte (ex. <see cref="ContexteSysteme"/>)
/// pour la portée DI courante. Sans cela, le contexte vient de la requête HTTP authentifiée.
/// </summary>
public sealed class PorteurContexte
{
    public IContexteExecution? Contexte { get; set; }
}

public static class ExtensionsContexte
{
    public static IServiceCollection AjouterContexteExecution(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<PorteurContexte>();
        services.AddScoped<IContexteExecution>(sp =>
            sp.GetRequiredService<PorteurContexte>().Contexte ?? new ContexteExecutionHttp(sp.GetRequiredService<IHttpContextAccessor>()));
        return services;
    }

    /// <summary>Ouvre une portée DI dont toutes les écritures sont attribuées au contexte fourni.</summary>
    public static AsyncServiceScope CreerPorteeAvecContexte(this IServiceProvider services, IContexteExecution contexte)
    {
        var scope = services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<PorteurContexte>().Contexte = contexte;
        return scope;
    }
}
