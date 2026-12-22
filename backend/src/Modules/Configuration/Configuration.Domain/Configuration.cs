using System.Globalization;
using System.Text.RegularExpressions;
using KdBusiness.SharedKernel;

namespace KdBusiness.Configuration.Domain;

/// <summary>
/// Paramètre métier d'une société (seuils, formats, délais). Les valeurs « à valider » (D1–D12) vivent ici,
/// jamais en dur dans le code. Chaque modification est auditée (RM-001) et validée (matrice : PDG).
/// </summary>
public sealed class Parametre : Entite, IEntiteSociete
{
    private Parametre() { Cle = Valeur = string.Empty; }

    public Parametre(Guid societeId, string cle, string valeur, string? description = null)
    {
        SocieteId = societeId;
        Cle = Garde.NonVide(cle, "La clé du paramètre");
        Valeur = valeur;
        Description = description;
    }

    public Guid SocieteId { get; private set; }
    public string Cle { get; private set; }
    public string Valeur { get; private set; }
    public string? Description { get; private set; }

    public void Modifier(string valeur, string? motif)
    {
        Garde.Verifier(!string.IsNullOrWhiteSpace(motif), "RM-001", "Un motif est obligatoire pour modifier un paramètre métier.");
        Valeur = valeur;
    }
}

/// <summary>Clés et valeurs par défaut (décisions D1–D12 acceptées par Sakho le 19/12/2026, modifiables par paramètre).</summary>
public static class ParametresParDefaut
{
    public const string CleFormatNumero = "numerotation.format";
    public const string CleHeureClotureJournaliere = "cloture.journaliere.heure";
    public const string CleClotureHebdo = "cloture.hebdomadaire";
    public const string CleCreditEcheanceJours = "credit.echeance.jours";
    public const string CleCreditBlocageRetardJours = "credit.blocage.retard.jours";
    public const string CleValorisationStock = "stock.valorisation";
    public const string CleStockNegatifAutorise = "stock.negatif.autorise";
    public const string CleToleranceRapprochementPrix = "achats.rapprochement.tolerance.prix";
    public const string CleSeuilPdgRemboursementProvision = "provisions.remboursement.seuil.pdg";
    public const string CleValiditeDerogationCreditHeures = "credit.derogation.validite.heures";
    public const string CleRemisePlafondVendeur = "ventes.remise.plafond.vendeur";
    public const string CleRemiseSeuilPdgPourcent = "ventes.remise.seuil.pdg.pourcent";
    public const string CleRemiseSeuilPdgMontant = "ventes.remise.seuil.pdg.montant";

    public static IReadOnlyDictionary<string, (string Valeur, string Description)> Tous { get; } = new Dictionary<string, (string, string)>
    {
        [CleFormatNumero] = ("{SOCIETE}-{TYPE}-{ANNEE}-{NUMERO:6}", "D8 : format des numéros de documents"),
        [CleHeureClotureJournaliere] = ("18:30", "D3 : ouverture de la clôture journalière (heure locale)"),
        [CleClotureHebdo] = ("Saturday 20:00", "D4 : clôture hebdomadaire (jour et heure locale)"),
        [CleCreditEcheanceJours] = ("30", "D2 : échéance par défaut des ventes à crédit"),
        [CleCreditBlocageRetardJours] = ("15", "D2 : blocage automatique après N jours de retard"),
        [CleValorisationStock] = ("CMP", "D7 : coût moyen pondéré"),
        [CleStockNegatifAutorise] = ("false", "RM-106 : stock négatif interdit (true = autorisé pour la société, audité)"),
        [CleToleranceRapprochementPrix] = ("0", "RM-202 : écart de prix toléré (%) entre facture fournisseur et bon de commande"),
        [CleSeuilPdgRemboursementProvision] = ("50000", "RM-504 : au-delà de ce montant, seul le PDG valide un remboursement de provision"),
        [CleValiditeDerogationCreditHeures] = ("24", "RM-501 : validité (heures) d'une dérogation de crédit accordée par le PDG (à valider, D15)"),
        [CleRemisePlafondVendeur] = ("5", "RM-302 / D1 : remise (%) que le vendeur accorde seul"),
        [CleRemiseSeuilPdgPourcent] = ("10", "RM-302 / D1 : remise (%) au-delà de laquelle seul le PDG valide"),
        [CleRemiseSeuilPdgMontant] = ("50000", "RM-302 / D1 : remise (montant) au-delà de laquelle seul le PDG valide"),
    };
}

/// <summary>
/// Format de numéro de document (RM-901, D8). Jetons : {SOCIETE}, {TYPE}, {ANNEE}, {NUMERO:n} (n chiffres).
/// Exemple : « {SOCIETE}-{TYPE}-{ANNEE}-{NUMERO:6} » → KDM-FAC-2027-000123.
/// </summary>
public sealed partial class FormatNumero
{
    private readonly string _modele;

    public FormatNumero(string modele)
    {
        Garde.Verifier(JetonNumero().IsMatch(modele), "RM-901", "Le format doit contenir le jeton {NUMERO:n}.");
        _modele = modele;
    }

    public string Formater(string codeSociete, string typeDocument, int exercice, long numero)
    {
        Garde.Verifier(numero > 0, "RM-901", "Le numéro doit être positif.");
        var resultat = _modele
            .Replace("{SOCIETE}", codeSociete, StringComparison.Ordinal)
            .Replace("{TYPE}", typeDocument, StringComparison.Ordinal)
            .Replace("{ANNEE}", exercice.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        return JetonNumero().Replace(resultat, m => numero.ToString(CultureInfo.InvariantCulture).PadLeft(int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), '0'));
    }

    [GeneratedRegex(@"\{NUMERO:(\d{1,2})\}")]
    private static partial Regex JetonNumero();
}
