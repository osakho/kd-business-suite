using KdBusiness.Inventory.Domain;
using KdBusiness.SharedKernel;

namespace Inventory.Domain.Tests;

public class SoldeStockTests
{
    private static readonly Guid Acteur = Guid.CreateVersion7();
    private static readonly DateTime T0 = new(2027, 1, 10, 8, 0, 0, DateTimeKind.Utc);

    private static SoldeStock Nouveau() => SoldeStock.Ouvrir(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());

    private static MouvementStock Appliquer(SoldeStock solde, DemandeMouvement d, bool negatifAutorise = false)
        => solde.Mouvementer(d, Acteur, T0, "correlation", negatifAutorise);

    [Fact]
    public void Entree_PuisSortie_SoldeEgalLaSommeDesMouvements_RM101()
    {
        var solde = Nouveau();
        var mouvements = new[]
        {
            Appliquer(solde, new DemandeMouvement(TypeMouvement.EntreeAchat, 100m, "Réception BC-1", 50m)),
            Appliquer(solde, new DemandeMouvement(TypeMouvement.SortieVente, 30m, "Vente V-1")),
            Appliquer(solde, new DemandeMouvement(TypeMouvement.Casse, 2m, "Sacs déchirés")),
            Appliquer(solde, new DemandeMouvement(TypeMouvement.AjustementInventaire, -3m, "Inventaire tournant")),
        };
        Assert.Equal(65m, solde.Quantite);
        Assert.Equal(solde.Quantite, mouvements.Sum(m => m.Quantite));
        Assert.Equal([100m, -30m, -2m, -3m], mouvements.Select(m => m.Quantite));
        Assert.Equal(65m, mouvements[^1].SoldeApres);
    }

    [Fact]
    public void Mouvement_PorteActeurMotifDateEtJustificatif_RM103()
    {
        var solde = Nouveau();
        var m = Appliquer(solde, new DemandeMouvement(TypeMouvement.EntreeAchat, 10m, "Réception", 5m, "Reception", "REC-0001"));
        Assert.Equal(Acteur, m.ActeurId);
        Assert.Equal("Réception", m.Motif);
        Assert.Equal(T0, m.DateUtc);
        Assert.Equal("REC-0001", m.DocumentReference);
        Assert.Equal(solde.SiteId, m.SiteId);
    }

    [Fact]
    public void SansMotif_EstRefuse_RM103()
        => Assert.Equal("RM-103", Assert.Throws<RegleMetierException>(() => Appliquer(Nouveau(), new DemandeMouvement(TypeMouvement.EntreeAchat, 1m, " ", 1m))).Regle);

    [Fact]
    public void Sortie_AuDelaDuStock_EstRefusee_RM106()
    {
        var solde = Nouveau();
        Appliquer(solde, new DemandeMouvement(TypeMouvement.EntreeAchat, 1m, "Réception", 10m));
        var ex = Assert.Throws<RegleMetierException>(() => Appliquer(solde, new DemandeMouvement(TypeMouvement.SortieVente, 2m, "Vente")));
        Assert.Equal("RM-106", ex.Regle);
        Assert.Equal(1m, solde.Quantite); // rien n'a bougé
    }

    [Fact]
    public void Sortie_AuDelaDuStock_AcceptéeSiLaSocieteLAutorise_RM106()
    {
        var solde = Nouveau();
        Appliquer(solde, new DemandeMouvement(TypeMouvement.SortieVente, 2m, "Vente"), negatifAutorise: true);
        Assert.Equal(-2m, solde.Quantite);
    }

    [Fact]
    public void QuantiteNegative_PourUnTypeASensFixe_EstRefusee_RM102()
        => Assert.Equal("RM-102", Assert.Throws<RegleMetierException>(() => Appliquer(Nouveau(), new DemandeMouvement(TypeMouvement.SortieVente, -5m, "Astuce"))).Regle);

    [Fact]
    public void EntreeAchat_SansCout_EstRefusee()
        => Assert.Equal("RM-102", Assert.Throws<RegleMetierException>(() => Appliquer(Nouveau(), new DemandeMouvement(TypeMouvement.EntreeAchat, 5m, "Réception"))).Regle);

    [Fact]
    public void QuantiteAvecPlusDe4Decimales_EstRefusee_RM105()
        => Assert.Equal("RM-105", Assert.Throws<RegleMetierException>(() => Appliquer(Nouveau(), new DemandeMouvement(TypeMouvement.EntreeAchat, 1.00001m, "Réception", 1m))).Regle);

    [Fact]
    public void CoutMoyenPondere_RecalculeALEntree_InchangeALaSortie_D7()
    {
        var solde = Nouveau();
        Appliquer(solde, new DemandeMouvement(TypeMouvement.EntreeAchat, 100m, "BC-1", 50m));
        Appliquer(solde, new DemandeMouvement(TypeMouvement.EntreeAchat, 50m, "BC-2", 56m));
        Assert.Equal(52m, solde.CoutMoyenPondere); // (100×50 + 50×56) / 150
        var sortie = Appliquer(solde, new DemandeMouvement(TypeMouvement.SortieVente, 30m, "Vente"));
        Assert.Equal(52m, sortie.CoutUnitaire);
        Assert.Equal(52m, solde.CoutMoyenPondere);
    }

    [Fact]
    public void CoutMoyenPondere_EstArrondiExplicitementA4Decimales_RM005()
    {
        var solde = Nouveau();
        Appliquer(solde, new DemandeMouvement(TypeMouvement.EntreeAchat, 3m, "BC-1", 10m));
        Appliquer(solde, new DemandeMouvement(TypeMouvement.EntreeAchat, 3m, "BC-2", 10.0001m));
        Assert.Equal(10.0001m, solde.CoutMoyenPondere); // 10,00005 arrondi « demi vers l'extérieur »
    }

    [Fact]
    public void Contrepassation_AnnuleLaQuantiteEtLeCout()
    {
        var solde = Nouveau();
        Appliquer(solde, new DemandeMouvement(TypeMouvement.EntreeAchat, 100m, "BC-1", 50m));
        var erreur = Appliquer(solde, new DemandeMouvement(TypeMouvement.EntreeAchat, 50m, "BC-2 saisi deux fois", 56m));
        var inverse = Appliquer(solde, new DemandeMouvement(TypeMouvement.Contrepassation, -erreur.Quantite, "Doublon", erreur.CoutUnitaire, MouvementLieId: erreur.Id));
        Assert.Equal(100m, solde.Quantite);
        Assert.Equal(50m, solde.CoutMoyenPondere);
        Assert.Equal(erreur.Id, inverse.MouvementLieId);
    }

    [Fact]
    public void Contrepassation_SansReference_EstRefusee_RM002()
        => Assert.Equal("RM-002", Assert.Throws<RegleMetierException>(() => Appliquer(Nouveau(), new DemandeMouvement(TypeMouvement.Contrepassation, 1m, "?"))).Regle);

    [Fact]
    public void Contrepassation_DUneEntreeDejaVendue_EstRefusee_RM106()
    {
        var solde = Nouveau();
        var entree = Appliquer(solde, new DemandeMouvement(TypeMouvement.EntreeAchat, 10m, "BC-1", 5m));
        Appliquer(solde, new DemandeMouvement(TypeMouvement.SortieVente, 8m, "Vente"));
        Assert.Equal("RM-106", Assert.Throws<RegleMetierException>(() =>
            Appliquer(solde, new DemandeMouvement(TypeMouvement.Contrepassation, -entree.Quantite, "Erreur", entree.CoutUnitaire, MouvementLieId: entree.Id))).Regle);
    }

    [Theory]
    [InlineData(TypeMouvement.EntreeAchat, SensMouvement.Entree)]
    [InlineData(TypeMouvement.RetourClient, SensMouvement.Entree)]
    [InlineData(TypeMouvement.SortieVente, SensMouvement.Sortie)]
    [InlineData(TypeMouvement.RetourFournisseur, SensMouvement.Sortie)]
    [InlineData(TypeMouvement.Casse, SensMouvement.Sortie)]
    [InlineData(TypeMouvement.AjustementInventaire, SensMouvement.Signe)]
    [InlineData(TypeMouvement.Contrepassation, SensMouvement.Signe)]
    public void LeSensEstDeduitDuType_RM102(TypeMouvement type, SensMouvement sens) => Assert.Equal(sens, TypesMouvement.Sens(type));

    [Fact]
    public void ToutTypeDeRM102_AUnSens()
        => Assert.All(Enum.GetValues<TypeMouvement>(), t => Assert.True(Enum.IsDefined(TypesMouvement.Sens(t))));
}
