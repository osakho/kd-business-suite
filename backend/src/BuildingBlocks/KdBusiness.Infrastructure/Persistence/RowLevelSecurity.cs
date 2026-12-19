namespace KdBusiness.Infrastructure.Persistence;

/// <summary>Génère le SQL des politiques Row-Level Security, à appeler depuis les migrations des modules.</summary>
public static class RowLevelSecurity
{
    /// <summary>Fonction prédicat du schéma : vraie si la société de la ligne est dans SESSION_CONTEXT('kd.societes').</summary>
    public static string CreerPredicat(string schema) => $"""
        CREATE FUNCTION [{schema}].[fn_PredicatSociete](@SocieteId uniqueidentifier)
        RETURNS TABLE
        WITH SCHEMABINDING
        AS
        RETURN SELECT 1 AS Autorise
               FROM OPENJSON(CAST(SESSION_CONTEXT(N'{ContexteSqlInterceptor.CleSocietes}') AS nvarchar(max)))
               WHERE TRY_CAST([value] AS uniqueidentifier) = @SocieteId;
        """;

    /// <summary>Politique : filtre en lecture et bloque l'écriture pour une société non autorisée.</summary>
    public static string CreerPolitique(string schema, params (string Table, string Colonne)[] tables)
    {
        var clauses = tables.SelectMany(t => new[]
        {
            $"ADD FILTER PREDICATE [{schema}].[fn_PredicatSociete]([{t.Colonne}]) ON [{schema}].[{t.Table}]",
            $"ADD BLOCK PREDICATE [{schema}].[fn_PredicatSociete]([{t.Colonne}]) ON [{schema}].[{t.Table}] AFTER INSERT",
            $"ADD BLOCK PREDICATE [{schema}].[fn_PredicatSociete]([{t.Colonne}]) ON [{schema}].[{t.Table}] AFTER UPDATE",
        });
        return $"CREATE SECURITY POLICY [{schema}].[PolitiqueSociete]\n    {string.Join(",\n    ", clauses)}\n    WITH (STATE = ON);";
    }

    public static string SupprimerPolitique(string schema)
        => $"DROP SECURITY POLICY IF EXISTS [{schema}].[PolitiqueSociete]; DROP FUNCTION IF EXISTS [{schema}].[fn_PredicatSociete];";
}
