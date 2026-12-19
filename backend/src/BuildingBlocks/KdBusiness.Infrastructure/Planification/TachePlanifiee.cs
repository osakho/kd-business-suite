using KdBusiness.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace KdBusiness.Infrastructure.Planification;

/// <summary>
/// Tâche déclenchée à une heure LOCALE (fuseau métier), ex. ouverture de clôture journalière 18 h 30, hebdo samedi 20 h.
/// Volontairement minimal (pas de Hangfire/Quartz) : suffisant pour un seul Worker ; à remplacer si plusieurs instances.
/// </summary>
public abstract class TachePlanifiee(IServiceScopeFactory scopes, IHorloge horloge, ILogger logger) : BackgroundService
{
    protected abstract string Nom { get; }
    protected abstract TimeOnly HeureLocale { get; }
    protected virtual IReadOnlySet<DayOfWeek>? Jours => null;
    protected virtual TimeZoneInfo Fuseau => HeureMetier.Fuseau();

    protected abstract Task ExecuterAsync(IServiceProvider services, DateTimeOffset prevueLeUtc, CancellationToken ct);

    public DateTimeOffset ProchaineExecution(DateTimeOffset apresUtc) => HeureMetier.ProchaineOccurrence(apresUtc, HeureLocale, Fuseau, Jours);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var prochaine = ProchaineExecution(horloge.MaintenantUtc);
            logger.LogInformation("Tâche {Tache} : prochaine exécution {Prochaine:O} (UTC)", Nom, prochaine);
            var attente = prochaine - horloge.MaintenantUtc;
            if (attente > TimeSpan.Zero)
            {
                await Task.Delay(attente, stoppingToken);
            }

            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await ExecuterAsync(scope.ServiceProvider, prochaine, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Échec de la tâche planifiée {Tache}", Nom);
            }
        }
    }
}
