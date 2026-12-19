using KdBusiness.Approvals.Domain;
using KdBusiness.SharedKernel;

namespace Approvals.Domain.Tests;

public class ValidationTests
{
    private static readonly Guid Kdm = Guid.NewGuid();
    private static readonly IHorloge Horloge = new HorlogeSysteme();
    private static readonly HashSet<string> Vte = ["VTE"];
    private static readonly HashSet<string> Dir = ["DIR"];
    private static readonly HashSet<string> Pdg = ["PDG"];

    private static RegleValidation Remise() => ReglesParDefaut.Pour(Kdm).Single(r => r.TypeOperation == "RemiseVente");

    [Fact]
    public void LeCreateur_NePeutPasValider_RM007()
    {
        var demandeur = Guid.NewGuid();
        var demande = DemandeValidation.Creer(Remise(), Guid.NewGuid(), Montant.Mru(10_000m), demandeur);
        var ex = Assert.Throws<RegleMetierException>(() => demande.Decider(demandeur, Vte, true, null, Horloge));
        Assert.Equal("RM-007", ex.Regle);
    }

    [Fact]
    public void Scenario_SeuilPdg_AuDelaDuSeuil_SeulLePdgValide_RM702()
    {
        var demande = DemandeValidation.Creer(Remise(), Guid.NewGuid(), Montant.Mru(50_001m), Guid.NewGuid());
        Assert.Equal(["PDG"], demande.Circuit);

        var ex = Assert.Throws<RegleMetierException>(() => demande.Decider(Guid.NewGuid(), new HashSet<string> { "DIR", "FIN" }, true, null, Horloge));
        Assert.Equal("RM-702", ex.Regle);

        demande.Decider(Guid.NewGuid(), Pdg, true, null, Horloge);
        Assert.Equal(StatutDemande.Approuvee, demande.Statut);
    }

    [Fact]
    public void AuSeuilExact_LeCircuitNormalSApplique()
        => Assert.Equal(["VTE", "DIR"], DemandeValidation.Creer(Remise(), Guid.NewGuid(), Montant.Mru(50_000m), Guid.NewGuid()).Circuit);

    [Fact]
    public void Circuit_DeuxNiveaux_DansLOrdre()
    {
        var demande = DemandeValidation.Creer(Remise(), Guid.NewGuid(), Montant.Mru(10_000m), Guid.NewGuid());
        Assert.Throws<RegleMetierException>(() => demande.Decider(Guid.NewGuid(), Dir, true, null, Horloge));

        demande.Decider(Guid.NewGuid(), Vte, true, null, Horloge);
        Assert.Equal(StatutDemande.EnAttente, demande.Statut);
        Assert.Equal("DIR", demande.RoleAttendu);

        demande.Decider(Guid.NewGuid(), Dir, true, null, Horloge);
        Assert.Equal(StatutDemande.Approuvee, demande.Statut);
        Assert.Contains(demande.Evenements, e => e is ValidationTerminee { Approuvee: true });
    }

    [Fact]
    public void UneMemePersonne_NeValidePasDeuxNiveaux()
    {
        var validateur = Guid.NewGuid();
        var demande = DemandeValidation.Creer(Remise(), Guid.NewGuid(), Montant.Mru(10_000m), Guid.NewGuid());
        demande.Decider(validateur, new HashSet<string> { "VTE", "DIR" }, true, null, Horloge);
        Assert.Throws<RegleMetierException>(() => demande.Decider(validateur, new HashSet<string> { "VTE", "DIR" }, true, null, Horloge));
    }

    [Fact]
    public void UnRefus_DoitEtreMotive_EtCloturerLaDemande()
    {
        var demande = DemandeValidation.Creer(Remise(), Guid.NewGuid(), Montant.Mru(10_000m), Guid.NewGuid());
        Assert.Throws<RegleMetierException>(() => demande.Decider(Guid.NewGuid(), Vte, false, " ", Horloge));
        demande.Decider(Guid.NewGuid(), Vte, false, "Remise non justifiée", Horloge);
        Assert.Equal(StatutDemande.Refusee, demande.Statut);
        Assert.Throws<RegleMetierException>(() => demande.Decider(Guid.NewGuid(), Dir, true, null, Horloge));
    }

    [Fact]
    public void VenteCreditHorsPlafond_ToujoursPdg()
    {
        var regle = ReglesParDefaut.Pour(Kdm).Single(r => r.TypeOperation == "VenteCreditHorsPlafond");
        Assert.Equal(["PDG"], DemandeValidation.Creer(regle, Guid.NewGuid(), Montant.Mru(1m), Guid.NewGuid()).Circuit);
    }
}
