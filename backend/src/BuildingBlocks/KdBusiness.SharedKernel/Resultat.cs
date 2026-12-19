namespace KdBusiness.SharedKernel;

/// <summary>Erreur métier attendue, renvoyée sans exception (validation d'entrée, ressource introuvable…).</summary>
public sealed record Erreur(string Code, string Message)
{
    public static Erreur Introuvable(string quoi) => new("introuvable", $"{quoi} introuvable.");
    public static Erreur Conflit(string message) => new("conflit", message);
    public static Erreur Validation(string message) => new("validation", message);
}

public sealed class Resultat<T>
{
    private Resultat(T? valeur, Erreur? erreur)
    {
        Valeur = valeur;
        Erreur = erreur;
    }

    public T? Valeur { get; }
    public Erreur? Erreur { get; }
    public bool EstSucces => Erreur is null;

    public static Resultat<T> Succes(T valeur) => new(valeur, null);
    public static Resultat<T> Echec(Erreur erreur) => new(default, erreur);

    public static implicit operator Resultat<T>(T valeur) => Succes(valeur);
    public static implicit operator Resultat<T>(Erreur erreur) => Echec(erreur);

    public Resultat<T> ToResultat() => this;
}
