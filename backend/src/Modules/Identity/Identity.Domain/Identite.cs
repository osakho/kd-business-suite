using KdBusiness.SharedKernel;

namespace KdBusiness.Identity.Domain;

/// <summary>Permission « ressource.action » (ADR-0005). EstFinanciere : touche à l'argent, aux prix, aux montants.</summary>
public sealed record Permission
{
    public Permission(string code, bool estFinanciere)
    {
        var morceaux = Garde.NonVide(code, "Le code de permission").Split('.');
        Garde.Verifier(morceaux.Length == 2 && morceaux.All(m => m.Length > 0), "RM-000", $"Permission « {code} » invalide : format attendu ressource.action.");
        Code = code;
        Ressource = morceaux[0];
        Action = morceaux[1];
        EstFinanciere = estFinanciere;
    }

    public string Code { get; }
    public string Ressource { get; }
    public string Action { get; }
    public bool EstFinanciere { get; }
}

/// <summary>Rôle = ensemble de permissions. Un rôle technique ne peut JAMAIS recevoir de permission financière (RM-008).</summary>
public sealed class Role : RacineAgregat
{
    private readonly HashSet<Permission> _permissions = [];

    public Role(string code, string libelle, bool estTechnique, bool exigeMfa)
    {
        Code = Garde.NonVide(code, "Le code du rôle").ToUpperInvariant();
        Libelle = Garde.NonVide(libelle, "Le libellé du rôle");
        EstTechnique = estTechnique;
        ExigeMfa = exigeMfa;
    }

    public string Code { get; }
    public string Libelle { get; }
    public bool EstTechnique { get; }

    /// <summary>RM-703 : MFA obligatoire pour les rôles financiers ou validateurs.</summary>
    public bool ExigeMfa { get; private set; }

    public bool EstFinancier => _permissions.Any(p => p.EstFinanciere);

    public IReadOnlyCollection<Permission> Permissions => _permissions;

    public void Accorder(Permission permission)
    {
        // Contrôle CODÉ, pas seulement paramétré : même un administrateur ne peut pas le contourner par la configuration.
        Garde.Verifier(!(EstTechnique && permission.EstFinanciere), "RM-008",
            $"Le rôle technique {Code} ne peut pas recevoir la permission financière « {permission.Code} ».");
        if (_permissions.Add(permission) && permission.EstFinanciere)
        {
            ExigeMfa = true;
        }
    }
}

public enum StatutAffectation { EnAttenteValidationPdg, Active, Revoquee }

/// <summary>Affectation (utilisateur × rôle × société). L'attribution d'un rôle financier exige la validation du PDG.</summary>
public sealed class Affectation : Entite, IEntiteSociete
{
    private Affectation(Guid utilisateurId, string codeRole, Guid societeId, Guid attribueParId, StatutAffectation statut)
    {
        UtilisateurId = utilisateurId;
        CodeRole = codeRole;
        SocieteId = societeId;
        AttribueParId = attribueParId;
        Statut = statut;
    }

    public Guid UtilisateurId { get; }
    public string CodeRole { get; }
    public Guid SocieteId { get; }
    public Guid AttribueParId { get; }
    public Guid? ValideeParId { get; private set; }
    public StatutAffectation Statut { get; private set; }

    /// <summary>
    /// Crée l'affectation en vérifiant les incompatibilités (matrice §4) :
    /// un détenteur d'un rôle technique ne peut pas avoir de rôle financier, et inversement (RM-008) ;
    /// on ne s'attribue pas un rôle à soi-même (RM-007).
    /// </summary>
    public static Affectation Creer(Guid utilisateurId, Role role, Guid societeId, Guid attribueParId, IEnumerable<Role> rolesActuels)
    {
        Garde.Verifier(utilisateurId != attribueParId, "RM-007", "Personne ne peut s'attribuer un rôle à soi-même.");
        var actuels = rolesActuels.ToList();
        Garde.Verifier(!(role.EstFinancier && actuels.Any(r => r.EstTechnique)), "RM-008",
            "Un administrateur technique ne peut pas détenir de rôle financier.");
        Garde.Verifier(!(role.EstTechnique && actuels.Any(r => r.EstFinancier)), "RM-008",
            "Un détenteur de rôle financier ne peut pas devenir administrateur technique.");
        var statut = role.EstFinancier ? StatutAffectation.EnAttenteValidationPdg : StatutAffectation.Active;
        return new Affectation(utilisateurId, role.Code, societeId, attribueParId, statut);
    }

    public void ValiderParPdg(Guid pdgId, bool estPdg)
    {
        Garde.Verifier(Statut == StatutAffectation.EnAttenteValidationPdg, "RM-000", "Cette affectation n'attend pas de validation.");
        Garde.Verifier(estPdg, "RM-702", "Seul le PDG valide l'attribution d'un rôle financier.");
        Garde.Verifier(pdgId != AttribueParId, "RM-007", "Celui qui attribue le rôle ne peut pas valider sa propre attribution.");
        ValideeParId = pdgId;
        Statut = StatutAffectation.Active;
    }
}
