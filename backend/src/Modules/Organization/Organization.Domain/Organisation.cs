using KdBusiness.SharedKernel;

namespace KdBusiness.Organization.Domain;

/// <summary>Le groupe KD : chapeau des sociétés, sert à la consolidation (lecture seule, RM-003).</summary>
public sealed class Groupe : RacineAgregat
{
    private Groupe() { Code = Nom = string.Empty; }

    public Groupe(Guid id, string code, string nom) : base(id)
    {
        Code = Garde.NonVide(code, "Le code du groupe").ToUpperInvariant();
        Nom = Garde.NonVide(nom, "Le nom du groupe");
    }

    public string Code { get; private set; }
    public string Nom { get; private set; }
}

/// <summary>Société du groupe (KD MARKET, KD BRIQUETERIE…). Toute donnée métier porte un SocieteId.</summary>
public sealed class Societe : RacineAgregat
{
    private Societe() { Code = RaisonSociale = DeviseParDefaut = Fuseau = string.Empty; }

    private Societe(Guid id, Guid groupeId, string code, string raisonSociale, string? nif, Devise devise, string fuseau) : base(id)
    {
        GroupeId = groupeId;
        Code = code;
        RaisonSociale = raisonSociale;
        Nif = nif;
        DeviseParDefaut = devise.Code;
        Fuseau = fuseau;
        Actif = true;
    }

    public Guid GroupeId { get; private set; }

    /// <summary>Code court (3 lettres) utilisé dans la numérotation des documents : KDM-FAC-2027-000123.</summary>
    public string Code { get; private set; }
    public string RaisonSociale { get; private set; }
    public string? Nif { get; private set; }
    public string DeviseParDefaut { get; private set; }
    public string Fuseau { get; private set; }
    public bool Actif { get; private set; }

    public static Societe Creer(Guid id, Guid groupeId, string code, string raisonSociale, string? nif = null, Devise? devise = null, string fuseau = HeureMetier.FuseauNouakchott)
    {
        var codeNormalise = Garde.NonVide(code, "Le code société").ToUpperInvariant();
        Garde.Verifier(codeNormalise.Length is >= 2 and <= 5 && codeNormalise.All(char.IsAsciiLetterUpper), "RM-901",
            "Le code société doit contenir 2 à 5 lettres (il apparaît dans les numéros de documents).");
        _ = HeureMetier.Fuseau(fuseau); // lève si le fuseau est inconnu
        var societe = new Societe(id, groupeId, codeNormalise, Garde.NonVide(raisonSociale, "La raison sociale"), nif, devise ?? Devise.MRU, fuseau);
        societe.Lever(new SocieteCreee(societe.Id, societe.Code, societe.RaisonSociale));
        return societe;
    }

    public void Desactiver()
    {
        Garde.Verifier(Actif, "RM-000", "La société est déjà inactive.");
        Actif = false;
    }
}

public sealed record SocieteCreee(Guid SocieteId, string Code, string RaisonSociale) : EvenementDomaine;

public enum TypeSite { Magasin, Depot, Usine, PointVente }

/// <summary>Lieu physique d'une société : magasin, dépôt, usine, point de vente. Les stocks sont rattachés aux emplacements d'un site.</summary>
public sealed class Site : Entite, IEntiteSociete
{
    private Site() { Nom = string.Empty; }

    private Site(Guid societeId, TypeSite type, string nom, string? adresse)
    {
        SocieteId = societeId;
        Type = type;
        Nom = nom;
        Adresse = adresse;
        Actif = true;
    }

    public Guid SocieteId { get; private set; }
    public TypeSite Type { get; private set; }
    public string Nom { get; private set; }
    public string? Adresse { get; private set; }
    public bool Actif { get; private set; }

    public static Site Creer(Societe societe, TypeSite type, string nom, string? adresse = null)
    {
        Garde.Verifier(societe.Actif, "RM-000", "Impossible de créer un site dans une société inactive.");
        return new Site(societe.Id, type, Garde.NonVide(nom, "Le nom du site"), adresse);
    }
}

/// <summary>Caisse physique d'un site. Les sessions de caisse (phase 4) s'y rattachent.</summary>
public sealed class Caisse : Entite, IEntiteSociete
{
    private Caisse() { Code = string.Empty; }

    private Caisse(Guid societeId, Guid siteId, string code)
    {
        SocieteId = societeId;
        SiteId = siteId;
        Code = code;
        Actif = true;
    }

    public Guid SocieteId { get; private set; }
    public Guid SiteId { get; private set; }
    public string Code { get; private set; }
    public bool Actif { get; private set; }

    public static Caisse Creer(Site site, string code)
    {
        Garde.Verifier(site.Actif, "RM-000", "Impossible de créer une caisse sur un site inactif.");
        Garde.Verifier(site.Type is TypeSite.Magasin or TypeSite.PointVente, "RM-000", "Une caisse se rattache à un magasin ou un point de vente.");
        return new Caisse(site.SocieteId, site.Id, Garde.NonVide(code, "Le code caisse").ToUpperInvariant());
    }
}

/// <summary>Identifiants stables des données d'amorçage (mêmes GUID sur tous les environnements).</summary>
public static class IdentifiantsReference
{
    public static readonly Guid GroupeKd = new("01940000-0000-7000-8000-000000000001");
    public static readonly Guid KdMarket = new("01940000-0000-7000-8000-0000000000a1");
    public static readonly Guid KdBriqueterie = new("01940000-0000-7000-8000-0000000000b1");
}
