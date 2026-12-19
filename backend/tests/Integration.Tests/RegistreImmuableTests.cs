using KdBusiness.Infrastructure.Persistence;
using KdBusiness.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Integration.Tests;

/// <summary>RM-002 : le garde-fou s'applique AVANT tout accès base, à n'importe quel registre de n'importe quel module.</summary>
public class RegistreImmuableTests
{
    private sealed class MouvementTest : Entite, IRegistreImmuable, IEntiteSociete
    {
        public MouvementTest(Guid societeId, decimal quantite) { SocieteId = societeId; Quantite = quantite; }
        public Guid SocieteId { get; private set; }
        public decimal Quantite { get; private set; }
        public void Falsifier() => Quantite = 0m;
    }

    private sealed class ContexteTest(DbContextOptions options, IContexteExecution contexte) : ModuleDbContext(options, contexte, new HorlogeSysteme())
    {
        public override string Schema => "test";
        protected override void ConfigurerModule(ModelBuilder modelBuilder) => modelBuilder.Entity<MouvementTest>();
    }

    private static readonly Guid Societe = Guid.NewGuid();

    private static ContexteTest Creer(params Guid[] societes) => new(
        new DbContextOptionsBuilder().UseSqlServer("Server=inexistant;Database=x;TrustServerCertificate=True").Options,
        new ContexteSysteme(societes));

    [Fact]
    public async Task ModifierUnMouvement_EstRefuse()
    {
        await using var db = Creer(Societe);
        var mouvement = new MouvementTest(Societe, 10m);
        db.Attach(mouvement);
        mouvement.Falsifier();
        var ex = await Assert.ThrowsAsync<RegleMetierException>(() => db.SaveChangesAsync(TestContext.Current.CancellationToken));
        Assert.Equal("RM-002", ex.Regle);
    }

    [Fact]
    public async Task SupprimerUnMouvement_EstRefuse()
    {
        await using var db = Creer(Societe);
        var mouvement = new MouvementTest(Societe, 10m);
        db.Attach(mouvement);
        db.Remove(mouvement);
        var ex = await Assert.ThrowsAsync<RegleMetierException>(() => db.SaveChangesAsync(TestContext.Current.CancellationToken));
        Assert.Equal("RM-002", ex.Regle);
    }

    [Fact]
    public async Task EcrirePourUneSocieteNonAutorisee_EstRefuse_RM003()
    {
        await using var db = Creer(Guid.NewGuid());
        db.Add(new MouvementTest(Societe, 10m));
        var ex = await Assert.ThrowsAsync<RegleMetierException>(() => db.SaveChangesAsync(TestContext.Current.CancellationToken));
        Assert.Equal("RM-003", ex.Regle);
    }

    [Fact]
    public void SaveChangesSynchrone_EstInterdit()
    {
        using var db = Creer(Societe);
        Assert.Throws<NotSupportedException>(() => db.SaveChanges());
    }
}
