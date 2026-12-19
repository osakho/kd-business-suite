using System.Data.Common;
using System.Text.Json;
using KdBusiness.SharedKernel;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace KdBusiness.Infrastructure.Persistence;

/// <summary>
/// Défense en profondeur (RM-003) : à chaque ouverture de connexion, pose dans SESSION_CONTEXT la liste des sociétés
/// autorisées, en lecture seule. Les politiques Row-Level Security SQL Server filtrent alors les lignes même si un
/// développeur oublie le filtre EF Core (ou utilise IgnoreQueryFilters).
/// </summary>
public sealed class ContexteSqlInterceptor(IContexteExecution contexte) : DbConnectionInterceptor
{
    public const string CleSocietes = "kd.societes";

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        using var commande = Creer(connection);
        commande.ExecuteNonQuery();
    }

    public override async Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        await using var commande = Creer(connection);
        await commande.ExecuteNonQueryAsync(cancellationToken);
    }

    private DbCommand Creer(DbConnection connection)
    {
        var commande = connection.CreateCommand();
        commande.CommandText = "EXEC sp_set_session_context @key = @cle, @value = @valeur, @read_only = 1;";
        var cle = commande.CreateParameter();
        cle.ParameterName = "@cle";
        cle.Value = CleSocietes;
        var valeur = commande.CreateParameter();
        valeur.ParameterName = "@valeur";
        valeur.Value = JsonSerializer.Serialize(contexte.SocietesAutorisees.Select(g => g.ToString()));
        commande.Parameters.Add(cle);
        commande.Parameters.Add(valeur);
        return commande;
    }
}
