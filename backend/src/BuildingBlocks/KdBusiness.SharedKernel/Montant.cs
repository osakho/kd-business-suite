using System.Globalization;

namespace KdBusiness.SharedKernel;

/// <summary>Code devise ISO 4217 (3 lettres). MRU = ouguiya mauritanien, devise par défaut.</summary>
public readonly record struct Devise
{
    public static readonly Devise MRU = new("MRU");
    public static readonly Devise EUR = new("EUR");
    public static readonly Devise USD = new("USD");

    public Devise(string code)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Length != 3 || !code.All(char.IsAsciiLetterUpper))
        {
            throw new RegleMetierException("RM-005", $"Code devise invalide : « {code} ».");
        }

        Code = code;
    }

    public string Code { get; }

    public override string ToString() => Code;
}

/// <summary>
/// Montant monétaire = valeur décimale + devise (RM-005). Jamais de double/float.
/// Les opérations entre devises différentes sont interdites : la conversion passe par un taux daté explicite.
/// L'arrondi est toujours explicite (<see cref="Arrondir"/>), jamais implicite.
/// </summary>
public readonly record struct Montant : IComparable<Montant>
{
    public Montant(decimal valeur, Devise devise)
    {
        Valeur = valeur;
        Devise = devise;
    }

    public decimal Valeur { get; }
    public Devise Devise { get; }

    public static Montant Zero(Devise devise) => new(0m, devise);

    public static Montant Mru(decimal valeur) => new(valeur, Devise.MRU);

    public bool EstNegatif => Valeur < 0m;

    /// <summary>Arrondi explicite. Par défaut : 2 décimales, demi vers l'extérieur (arrondi commercial).</summary>
    public Montant Arrondir(int decimales = 2, MidpointRounding mode = MidpointRounding.AwayFromZero)
        => new(Math.Round(Valeur, decimales, mode), Devise);

    public Montant Convertir(Devise cible, decimal taux)
    {
        Garde.Verifier(taux > 0m, "RM-005", "Le taux de change doit être strictement positif.");
        return new Montant(Valeur * taux, cible);
    }

    public static Montant operator +(Montant a, Montant b)
    {
        MemeDevise(a, b);
        return new Montant(a.Valeur + b.Valeur, a.Devise);
    }

    public static Montant operator -(Montant a, Montant b)
    {
        MemeDevise(a, b);
        return new Montant(a.Valeur - b.Valeur, a.Devise);
    }

    public static Montant operator -(Montant a) => new(-a.Valeur, a.Devise);

    public static Montant operator *(Montant a, decimal facteur) => new(a.Valeur * facteur, a.Devise);

    public static bool operator <(Montant a, Montant b) => a.CompareTo(b) < 0;
    public static bool operator >(Montant a, Montant b) => a.CompareTo(b) > 0;
    public static bool operator <=(Montant a, Montant b) => a.CompareTo(b) <= 0;
    public static bool operator >=(Montant a, Montant b) => a.CompareTo(b) >= 0;

    public static Montant Add(Montant a, Montant b) => a + b;
    public static Montant Subtract(Montant a, Montant b) => a - b;
    public static Montant Negate(Montant a) => -a;
    public static Montant Multiply(Montant a, decimal facteur) => a * facteur;

    public int CompareTo(Montant other)
    {
        MemeDevise(this, other);
        return Valeur.CompareTo(other.Valeur);
    }

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Valeur:0.00##} {Devise}");

    private static void MemeDevise(Montant a, Montant b)
    {
        if (a.Devise != b.Devise)
        {
            throw new RegleMetierException("RM-005", $"Opération entre devises différentes ({a.Devise} / {b.Devise}) : convertir d'abord avec un taux daté.");
        }
    }
}
