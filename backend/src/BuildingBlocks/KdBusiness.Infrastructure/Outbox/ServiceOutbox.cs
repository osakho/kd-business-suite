using KdBusiness.Infrastructure.Persistence;
using KdBusiness.Infrastructure.Web;
using KdBusiness.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace KdBusiness.Infrastructure.Outbox;

/// <summary>Boucle du Worker : vide l'outbox de chaque module à intervalle court.</summary>
public sealed class ServiceOutbox(IServiceProvider services, IEnumerable<DescripteurModuleDb> modules, ILogger<ServiceOutbox> logger) : BackgroundService
{
    private static readonly TimeSpan Intervalle = TimeSpan.FromSeconds(2);

    public async Task<int> TraiterUneFoisAsync(CancellationToken ct)
    {
        var total = 0;
        foreach (var module in modules)
        {
            await using var scope = services.CreerPorteeAvecContexte(new ContexteSysteme([], "outbox"));
            var type = typeof(ProcesseurOutbox<>).MakeGenericType(module.TypeContexte);
            dynamic processeur = scope.ServiceProvider.GetRequiredService(type);
            total += await processeur.TraiterLotAsync(50, ct);
        }

        return total;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await TraiterUneFoisAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Erreur de traitement de l'outbox");
            }

            await Task.Delay(Intervalle, stoppingToken);
        }
    }
}
