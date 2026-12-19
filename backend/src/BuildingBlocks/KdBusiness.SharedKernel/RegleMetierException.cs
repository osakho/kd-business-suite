namespace KdBusiness.SharedKernel;

/// <summary>Violation d'une règle métier numérotée (ex. « RM-007 »). Traduite en HTTP 422 par l'API.</summary>
public sealed class RegleMetierException : Exception
{
    public RegleMetierException(string regle, string message) : base(message) => Regle = regle;

    public RegleMetierException() : this("RM-000", "Règle métier violée.") { }

    public RegleMetierException(string message) : this("RM-000", message) { }

    public RegleMetierException(string message, Exception inner) : base(message, inner) => Regle = "RM-000";

    public string Regle { get; }
}

public static class Garde
{
    public static void Verifier(bool condition, string regle, string message)
    {
        if (!condition)
        {
            throw new RegleMetierException(regle, message);
        }
    }

    public static string NonVide(string? valeur, string nom)
    {
        if (string.IsNullOrWhiteSpace(valeur))
        {
            throw new RegleMetierException("RM-000", $"{nom} est obligatoire.");
        }

        return valeur.Trim();
    }
}
