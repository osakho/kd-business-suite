using KdBusiness.Catalog.Application;
using KdBusiness.Catalog.Domain;
using KdBusiness.Infrastructure.Web;
using KdBusiness.Inventory.Application;
using KdBusiness.Inventory.Domain;
using KdBusiness.Organization.Application;
using KdBusiness.Organization.Domain;
using KdBusiness.Procurement.Application;
using KdBusiness.Procurement.Domain;
using KdBusiness.Sales.Application;
using KdBusiness.Sales.Domain;
using KdBusiness.SharedKernel;

namespace KdBusiness.Api.Demo;

/// <summary>
/// Données FICTIVES de démonstration. Elles passent par les mêmes cas d'utilisation que l'API, avec une personne
/// différente à chaque étape : audit (RM-001), registre de stock (RM-101) et séparation des tâches (RM-007) s'appliquent.
/// Chaque lot ne s'ajoute que s'il manque : une base de démonstration plus ancienne reçoit les nouveautés sans être effacée.
/// </summary>
public static class AmorceurDemo
{
    private static readonly Guid Kdm = IdentifiantsReference.KdMarket;
    private static readonly Guid Kdb = IdentifiantsReference.KdBriqueterie;

    private sealed record ArticleDemo(string Sku, string Designation, string Unite, string? Categorie, decimal Cout, decimal Prix, decimal Alerte, decimal Critique, decimal StockMagasin, decimal StockDepot);

    private static readonly ArticleDemo[] Quincaillerie =
    [
        new("CIM-50", "Ciment CPJ 45, sac 50 kg", "SAC", "Ciment", 235m, 285m, 300m, 100m, 412m, 900m),
        new("FER-10", "Fer HA Ø10, barre 12 m", "BAR", "Fers", 262m, 320m, 100m, 40m, 260m, 340m),
        new("FER-12", "Fer HA Ø12, barre 12 m", "BAR", "Fers", 371m, 450m, 100m, 30m, 158m, 0m),
        new("TOL-2", "Tôle ondulée 2 m", "PCE", "Tôles", 318m, 390m, 80m, 25m, 150m, 200m),
        new("PEI-20", "Peinture acrylique blanche, seau 20 L", "PCE", "Peinture", 1480m, 1850m, 20m, 8m, 24m, 36m),
        new("ELE-25", "Câble électrique 2,5 mm²", "M", "Électricité", 12.5m, 18m, 500m, 200m, 1800m, 0m),
        new("PLB-RB", "Robinet laiton 1/2", "PCE", "Plomberie", 178m, 240m, 25m, 10m, 9m, 0m),
        new("OUT-BR", "Brouette de chantier 90 L", "PCE", "Outils", 1150m, 1490m, 10m, 4m, 14m, 6m),
    ];

    private static readonly ArticleDemo[] Briqueterie =
    [
        new("BRQ-15", "Brique creuse 15", "PCE", null, 15.2m, 22m, 5000m, 2000m, 8600m, 0m),
        new("BRQ-20", "Brique creuse 20", "PCE", null, 18.4m, 27m, 5000m, 2000m, 4200m, 0m),
        new("HOU-16", "Hourdis 16", "PCE", null, 24m, 35m, 1500m, 500m, 2300m, 0m),
    ];

    public static async Task AmorcerAsync(IServiceProvider services, CancellationToken ct = default)
    {
        await AmorcerMarchandisesAsync(services, ct);
        await AmorcerClientsAsync(services, ct);
    }

    private static async Task AmorcerMarchandisesAsync(IServiceProvider services, CancellationToken ct)
    {
        if ((await Agir<ServiceCatalogue, IReadOnlyList<ArticleDto>>(services, "MAG", "Lecture", s => s.ListerArticlesAsync(Kdm, null, ct))).Count > 0)
        {
            return;
        }

        var sitesKdm = await Agir<ServiceOrganisation, IReadOnlyList<SiteDto>>(services, "MAG", "Lecture", s => s.ListerSitesAsync(Kdm, ct));
        var magasin = sitesKdm.Single(s => s.Type == nameof(TypeSite.Magasin)).Id;
        var depot = sitesKdm.Single(s => s.Type == nameof(TypeSite.Depot)).Id;
        var usine = (await Agir<ServiceOrganisation, IReadOnlyList<SiteDto>>(services, "MAG", "Lecture", s => s.ListerSitesAsync(Kdb, ct))).Single().Id;

        var articles = await CreerArticlesAsync(services, Kdm, Quincaillerie, magasin, depot, ct);
        await CreerArticlesAsync(services, Kdb, Briqueterie, usine, null, ct);
        await MouvementerAsync(services, articles, magasin, depot, ct);
        await AcheterAsync(services, articles, depot, ct);
    }

    private static async Task<Dictionary<string, Guid>> CreerArticlesAsync(IServiceProvider services, Guid societe, ArticleDemo[] modeles, Guid site, Guid? depot, CancellationToken ct)
    {
        var categories = await Agir<ServiceCatalogue, IReadOnlyList<CategorieDto>>(services, "MAG", "Lecture", s => s.ListerCategoriesAsync(societe, ct));
        var ids = new Dictionary<string, Guid>();
        foreach (var m in modeles)
        {
            var categorie = categories.FirstOrDefault(c => c.Libelle == m.Categorie)?.Id;
            var article = await Agir<ServiceCatalogue, ArticleDto>(services, "MAG", "Création de l'article (démo)",
                s => s.CreerArticleAsync(new CreerArticleCommande(societe, m.Sku, m.Designation, m.Unite, categorie, null, 0m, m.Alerte, m.Critique, null), ct));
            ids[m.Sku] = article.Id;
            await Agir<ServiceCatalogue, ArticleDto>(services, "PDG", "Prix de lancement (démo)",
                s => s.DefinirPrixAsync(new DefinirPrixCommande(societe, article.Id, TypePrix.VenteDetail, m.Prix, null, null), ct));
            await EntrerAsync(site, m.StockMagasin);
            if (depot is { } d && m.StockDepot > 0m)
            {
                await EntrerAsync(d, m.StockDepot);
            }

            Task EntrerAsync(Guid lieu, decimal quantite) => Agir<ServiceStock, MouvementDto>(services, "MAG", "Reprise du stock d'ouverture (démo)",
                s => s.EnregistrerAsync(new EnregistrerMouvementCommande(societe, article.Id, lieu, TypeMouvement.EntreeAchat, quantite, null, m.Cout, "StockInitial", "OUVERTURE"), ct));
        }

        return ids;
    }

    private static async Task MouvementerAsync(IServiceProvider services, Dictionary<string, Guid> articles, Guid magasin, Guid depot, CancellationToken ct)
    {
        (string Sku, TypeMouvement Type, decimal Quantite, string Motif, string Document)[] mouvements =
        [
            ("CIM-50", TypeMouvement.SortieVente, 40m, "Vente comptoir", "T-DEMO-001"),
            ("FER-12", TypeMouvement.SortieVente, 120m, "Vente chantier Tevragh Zeina", "T-DEMO-002"),
            ("CIM-50", TypeMouvement.RetourClient, 5m, "Excédent de chantier", "AV-DEMO-001"),
            ("TOL-2", TypeMouvement.Casse, 6m, "Tôles pliées au déchargement", "PV-DEMO-001"),
            ("PEI-20", TypeMouvement.SortieVente, 6m, "Vente comptoir", "T-DEMO-003"),
        ];
        foreach (var m in mouvements)
        {
            await Agir<ServiceStock, MouvementDto>(services, "MAG", m.Motif,
                s => s.EnregistrerAsync(new EnregistrerMouvementCommande(Kdm, articles[m.Sku], magasin, m.Type, m.Quantite, null, null, "Justificatif", m.Document), ct));
        }

        await Agir<ServiceStock, IReadOnlyList<MouvementDto>>(services, "MAG", "Réassort du magasin",
            s => s.TransfererAsync(new TransfererCommande(Kdm, articles["CIM-50"], depot, magasin, 100m, null, "BT-DEMO-001"), ct));
    }

    private static async Task AcheterAsync(IServiceProvider services, Dictionary<string, Guid> articles, Guid depot, CancellationToken ct)
    {
        var ciment = await FournisseurAsync("SAHEL", "Sahel Ciment (démo)", valide: true);
        var acier = await FournisseurAsync("ACIER", "Aciers du Port (démo)", valide: true);
        await FournisseurAsync("PLOMB", "Plomberie Générale (démo)", valide: false);

        var recu = await CommanderAsync(ciment, valide: true, new LigneCommandeSaisie(articles["CIM-50"], 600m, 232m));
        await Agir<ServiceAchats, ReceptionDto>(services, "MAG", "Livraison partielle (démo)", s => s.RecevoirAsync(Kdm, recu.Id, [new QuantiteLigne(recu.Lignes[0].Id, 400m)], ct));
        await CommanderAsync(acier, valide: true, new LigneCommandeSaisie(articles["TOL-2"], 120m, 315m));
        await CommanderAsync(acier, valide: false, new LigneCommandeSaisie(articles["FER-12"], 400m, 368m), new LigneCommandeSaisie(articles["FER-10"], 200m, 259m));

        async Task<Guid> FournisseurAsync(string code, string nom, bool valide)
        {
            var f = await Agir<ServiceAchats, FournisseurDto>(services, "ACH", "Nouveau fournisseur (démo)",
                s => s.CreerFournisseurAsync(new CreerFournisseurCommande(Kdm, code, nom, null, null, null), ct));
            if (valide)
            {
                await Agir<ServiceAchats, FournisseurDto>(services, "FIN", "Dossier vérifié (démo)", s => s.ValiderFournisseurAsync(Kdm, f.Id, ct));
            }

            return f.Id;
        }

        async Task<BonCommandeDto> CommanderAsync(Guid fournisseur, bool valide, params LigneCommandeSaisie[] lignes)
        {
            var bc = await Agir<ServiceAchats, BonCommandeDto>(services, "ACH", "Réapprovisionnement (démo)",
                s => s.CreerBonCommandeAsync(new CreerBonCommandeCommande(Kdm, fournisseur, depot, lignes), ct));
            return valide ? await Agir<ServiceAchats, BonCommandeDto>(services, "PDG", "Commande approuvée (démo)", s => s.ValiderBonCommandeAsync(Kdm, bc.Id, ct)) : bc;
        }
    }

    /// <summary>Quatre situations : crédit en règle avec hausse à valider, client bloqué, petit remboursement, remboursement réservé au PDG.</summary>
    private static async Task AmorcerClientsAsync(IServiceProvider services, CancellationToken ct)
    {
        if ((await Agir<ServiceClients, IReadOnlyList<ClientDto>>(services, "VTE", "Lecture", s => s.ListerAsync(Kdm, null, ct))).Count > 0)
        {
            return;
        }

        var btp = await CreerAsync("BTP-001", "Ould Ahmed BTP (démo)", TypeClient.Pro, 150_000m);
        await DeposerAsync(btp, 20_000m, "RP-DEMO-001");
        await DeposerAsync(btp, 30_000m, "RP-DEMO-002");
        await DeposerAsync(btp, 50_000m, "RP-DEMO-003");
        await Agir<ServiceProvisions, MouvementProvisionDto>(services, "VTE", "Achat ciment et fer", s => s.ConsommerAsync(Kdm, btp, 65_000m, "FA-DEMO-001", ct));
        await Agir<ServiceClients, ClientDto>(services, "VTE", "Nouveau chantier à Nouadhibou", s => s.ModifierPlafondAsync(Kdm, btp, 210_000m, ct));

        var revendeur = await CreerAsync("REV-001", "Quincaillerie du Ksar (démo)", TypeClient.Revendeur, 80_000m);
        await Agir<ServiceClients, ClientDto>(services, "FIN", "Échéance dépassée de 45 jours", s => s.BloquerAsync(Kdm, revendeur, ct));

        var particulier = await CreerAsync("PAR-001", "Client particulier (démo)", TypeClient.Particulier, 0m);
        await DeposerAsync(particulier, 12_000m, "RP-DEMO-004");
        await RembourserAsync(particulier, 5_000m, "Travaux annulés");

        var promoteur = await CreerAsync("PRO-001", "Sahel Promotion (démo)", TypeClient.Pro, 100_000m);
        await DeposerAsync(promoteur, 90_000m, "RP-DEMO-005");
        await RembourserAsync(promoteur, 60_000m, "Projet reporté");

        async Task<Guid> CreerAsync(string code, string nom, TypeClient type, decimal plafond)
        {
            var client = await Agir<ServiceClients, ClientDto>(services, "VTE", "Nouveau client (démo)", s => s.CreerAsync(new CreerClientCommande(Kdm, code, nom, type, null, plafond), ct));
            if (plafond > 0m)
            {
                await Agir<ServiceClients, ClientDto>(services, "FIN", "Dossier de crédit vérifié (démo)", s => s.ValiderPlafondAsync(Kdm, client.Id, ct));
            }

            return client.Id;
        }

        Task DeposerAsync(Guid client, decimal montant, string recu)
            => Agir<ServiceProvisions, MouvementProvisionDto>(services, "CAIS", "Versement d'avance", s => s.DeposerAsync(Kdm, client, montant, recu, ct));

        Task RembourserAsync(Guid client, decimal montant, string motif)
            => Agir<ServiceProvisions, DemandeRemboursementDto>(services, "VTE", motif, s => s.DemanderRemboursementAsync(Kdm, client, montant, ct));
    }

    /// <summary>Exécute un cas d'utilisation au nom d'un profil, dans sa propre portée (comme une requête HTTP).</summary>
    private static async Task<T> Agir<TService, T>(IServiceProvider services, string role, string motif, Func<TService, Task<Resultat<T>>> action)
        where TService : notnull
    {
        await using var scope = services.CreerPorteeAvecContexte(new ContexteDemo(ProfilDemo.Pour(role), motif));
        var resultat = await action(scope.ServiceProvider.GetRequiredService<TService>());
        return resultat.EstSucces ? resultat.Valeur! : throw new InvalidOperationException($"Données de démonstration ({motif}) : {resultat.Erreur!.Message}");
    }

    private sealed class ContexteDemo(ProfilDemo profil, string motif) : IContexteExecution
    {
        public Guid? UtilisateurId => profil.UtilisateurId;
        public string? SessionId => "amorcage-demo";
        public string CorrelationId { get; } = Guid.NewGuid().ToString("N");
        public string? AdresseIp => null;
        public string? Motif => motif;
        public IReadOnlyCollection<Guid> SocietesAutorisees => profil.Societes;
        public IReadOnlySet<string> Permissions => profil.Permissions;
    }
}
