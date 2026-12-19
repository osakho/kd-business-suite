using System.Text.Json;
using KdBusiness.Contracts;
using KdBusiness.Infrastructure.Persistence;
using KdBusiness.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace KdBusiness.Infrastructure.Outbox;

/// <summary>Distribue un événement à tous les gestionnaires enregistrés (en mémoire ; un broker seulement si besoin réel).</summary>
public sealed class PublicateurEvenements(IServiceProvider services)
{
    public async Task PublierAsync(IEvenement evenement, CancellationToken ct)
    {
        var typeGestionnaire = typeof(IGestionnaireEvenement<>).MakeGenericType(evenement.GetType());
        var methode = typeGestionnaire.GetMethod(nameof(IGestionnaireEvenement<IEvenement>.TraiterAsync))!;
        foreach (var gestionnaire in services.GetServices(typeGestionnaire))
        {
            await (Task)methode.Invoke(gestionnaire, [evenement, ct])!;
        }
    }
}

/// <summary>
/// Lit les messages non traités de l'outbox d'un module et les publie.
/// UPDLOCK + READPAST : deux workers concurrents ne prennent jamais le même message → publié une seule fois (F-09).
/// </summary>
public sealed class ProcesseurOutbox<TContext>(TContext db, PublicateurEvenements publicateur, IHorloge horloge, ILogger<ProcesseurOutbox<TContext>> logger)
    where TContext : ModuleDbContext
{
    public const int TentativesMax = 10;

    public async Task<int> TraiterLotAsync(int taille, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Le schéma vient d'une constante de code (jamais d'une saisie) ; les valeurs sont paramétrées.
#pragma warning disable EF1002
        var messages = await db.Set<OutboxMessage>()
            .FromSqlRaw($"SELECT TOP (@taille) * FROM [{db.Schema}].[Outbox] WITH (UPDLOCK, READPAST, ROWLOCK) WHERE [TraiteLeUtc] IS NULL AND [Tentatives] < @max ORDER BY [EnregistreLeUtc]",
                new Microsoft.Data.SqlClient.SqlParameter("@taille", taille), new Microsoft.Data.SqlClient.SqlParameter("@max", TentativesMax))
            .ToListAsync(ct);
#pragma warning restore EF1002

        foreach (var message in messages)
        {
            try
            {
                var type = System.Type.GetType(message.Type, throwOnError: true)!;
                var evenement = (IEvenement)JsonSerializer.Deserialize(message.Contenu, type)!;
                await publicateur.PublierAsync(evenement, ct);
                message.TraiteLeUtc = horloge.MaintenantUtc.UtcDateTime;
            }
            catch (Exception ex)
            {
                message.Tentatives++;
                message.DerniereErreur = ex.Message.Length > 2000 ? ex.Message[..2000] : ex.Message;
                logger.LogError(ex, "Échec de publication du message outbox {MessageId} ({Type})", message.Id, message.Type);
            }
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return messages.Count;
    }
}
