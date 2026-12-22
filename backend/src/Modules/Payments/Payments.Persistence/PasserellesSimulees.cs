using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KdBusiness.Payments.Application;
using KdBusiness.Payments.Domain;
using Microsoft.Extensions.Options;

namespace KdBusiness.Payments.Persistence;

/// <summary>Configuration « Paiements:Simulation:SecretWebhook » (user-secrets en local, coffre en production ; jamais dans le dépôt).</summary>
public sealed class OptionsSimulation
{
    public string? SecretWebhook { get; set; }
}

/// <summary>
/// État des transactions simulées, partagé par les quatre fournisseurs (singleton). Remis à zéro au redémarrage :
/// c'est un simulateur, pas un fournisseur. Un encaissement simulé encore en attente se règle en le « payant » à
/// nouveau depuis le simulateur.
/// </summary>
public sealed class EtatSimulateur
{
    private readonly ConcurrentDictionary<string, (decimal Montant, EtatTransaction Etat)> _transactions = new();

    public void Ouvrir(string reference, decimal montant) => _transactions[reference] = (montant, EtatTransaction.EnAttente);

    /// <summary>Le client « valide sur son téléphone ». Montant payé = montant demandé sauf indication contraire (tests d'écart).</summary>
    public bool Payer(string reference, decimal? montantPaye = null)
    {
        if (!_transactions.TryGetValue(reference, out var t))
        {
            return false;
        }

        _transactions[reference] = (montantPaye ?? t.Montant, EtatTransaction.Payee);
        return true;
    }

    public bool Refuser(string reference) => _transactions.TryGetValue(reference, out var t) && _transactions.TryUpdate(reference, (t.Montant, EtatTransaction.Echouee), t);

    public StatutTransaction Etat(string reference)
        => _transactions.TryGetValue(reference, out var t) ? new StatutTransaction(t.Etat, t.Etat == EtatTransaction.Payee ? t.Montant : null, t.Etat == EtatTransaction.Echouee ? "Refusé par le client (simulation)" : null)
            : new StatutTransaction(EtatTransaction.Inconnue, null);
}

/// <summary>
/// Passerelle SIMULÉE (RM-010) : ni l'URL, ni le format, ni la signature de Bankily, Masrvi, Seddad ou BIMBANK ne
/// sont connus officiellement. Le format du webhook simulé est le nôtre : JSON { idNotification, referenceExterne,
/// statut, montant } signé en HMAC-SHA256 (hexadécimal) avec le secret configuré.
/// </summary>
public sealed class PasserelleSimulee(MoyenPaiement fournisseur, EtatSimulateur etat, IOptions<OptionsSimulation> options) : IPasserellePaiement
{
    public MoyenPaiement Fournisseur { get; } = fournisseur;

    public Task<InitiationPaiement> InitierAsync(Guid societeId, string numeroEncaissement, decimal montant, string devise, string telephonePayeur, CancellationToken ct)
    {
        var reference = $"SIM-{Fournisseur.ToString().ToUpperInvariant()}-{Guid.NewGuid():N}";
        etat.Ouvrir(reference, montant);
        return Task.FromResult(new InitiationPaiement(reference,
            $"SIMULATION {Fournisseur} : demande de {montant.ToString("0.##", CultureInfo.InvariantCulture)} {devise} envoyée au {telephonePayeur}."));
    }

    public Task<StatutTransaction> InterrogerAsync(string referenceExterne, CancellationToken ct) => Task.FromResult(etat.Etat(referenceExterne));

    public bool SignatureValide(string corps, string? signature)
    {
        var secret = options.Value.SecretWebhook;
        if (string.IsNullOrEmpty(secret) || string.IsNullOrEmpty(signature))
        {
            return false;
        }

        var attendue = Signer(corps, secret);
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(attendue), Encoding.ASCII.GetBytes(signature.Trim().ToLowerInvariant()));
    }

    public NotificationLue? Lire(string corps)
    {
        try
        {
            var n = JsonSerializer.Deserialize<NotificationSimulee>(corps, JsonSerializerOptions.Web);
            if (n is null || string.IsNullOrWhiteSpace(n.IdNotification) || string.IsNullOrWhiteSpace(n.ReferenceExterne))
            {
                return null;
            }

            var etatLu = n.Statut?.ToUpperInvariant() switch
            {
                "PAYE" => EtatTransaction.Payee,
                "ECHOUE" => EtatTransaction.Echouee,
                _ => EtatTransaction.EnAttente,
            };
            return new NotificationLue(n.IdNotification, n.ReferenceExterne, etatLu, n.Montant);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>HMAC-SHA256 du corps exact, en hexadécimal minuscule.</summary>
    public static string Signer(string corps, string secret)
        => Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(corps)));

    private sealed record NotificationSimulee(string? IdNotification, string? ReferenceExterne, string? Statut, decimal Montant);
}
