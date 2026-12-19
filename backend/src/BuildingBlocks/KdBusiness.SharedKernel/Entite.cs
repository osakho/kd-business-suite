namespace KdBusiness.SharedKernel;

/// <summary>Entité identifiée par un GUID v7 généré côté application (ordonné dans le temps, utilisable hors ligne).</summary>
public abstract class Entite
{
    protected Entite() => Id = Identifiant.Nouveau();

    protected Entite(Guid id) => Id = id;

    public Guid Id { get; protected set; }
}

/// <summary>Racine d'agrégat : seule porte d'entrée pour modifier l'agrégat ; collecte les événements de domaine.</summary>
public abstract class RacineAgregat : Entite
{
    private readonly List<IEvenementDomaine> _evenements = [];

    protected RacineAgregat() { }

    protected RacineAgregat(Guid id) : base(id) { }

    public IReadOnlyCollection<IEvenementDomaine> Evenements => _evenements.AsReadOnly();

    protected void Lever(IEvenementDomaine evenement) => _evenements.Add(evenement);

    public void ViderEvenements() => _evenements.Clear();
}

/// <summary>Entité rattachée à une société : filtrée automatiquement (RM-003).</summary>
public interface IEntiteSociete
{
    Guid SocieteId { get; }
}

/// <summary>
/// Marqueur des tables registre (mouvements de stock, de trésorerie, de provision, lignes d'écriture) :
/// ajout seul, toute modification ou suppression est refusée par l'infrastructure (RM-002, RM-403).
/// </summary>
public interface IRegistreImmuable;

public static class Identifiant
{
    /// <summary>GUID v7 : préfixe horodaté, donc index SQL peu fragmentés.</summary>
    public static Guid Nouveau() => Guid.CreateVersion7();
}
