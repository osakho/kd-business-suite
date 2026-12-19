using KdBusiness.Infrastructure.Web;
using KdBusiness.Organization.Application;
using KdBusiness.Organization.Domain;
using KdBusiness.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace KdBusiness.Organization.Persistence;

/// <summary>
/// F-04 : amorce le groupe et les 2 sociétés (KDM, KDB) avec un site chacune. Idempotent.
/// Passe par SaveChanges (donc par l'audit, RM-001) sous un contexte « système » explicite, jamais par du SQL direct.
/// </summary>
public static class AmorceurOrganisation
{
    public static async Task AmorcerAsync(IServiceProvider services, CancellationToken ct = default)
    {
        var contexte = new ContexteSysteme([IdentifiantsReference.KdMarket, IdentifiantsReference.KdBriqueterie], "amorcage") { Motif = "Amorçage initial (F-04)" };
        await using var scope = services.CreerPorteeAvecContexte(contexte);
        var db = scope.ServiceProvider.GetRequiredService<OrganizationDbContext>();
        if (await db.Groupes.AnyAsync(ct))
        {
            return;
        }

        db.Groupes.Add(new Groupe(IdentifiantsReference.GroupeKd, "KD", "Groupe KD"));
        var kdm = Societe.Creer(IdentifiantsReference.KdMarket, IdentifiantsReference.GroupeKd, "KDM", "KD MARKET");
        var kdb = Societe.Creer(IdentifiantsReference.KdBriqueterie, IdentifiantsReference.GroupeKd, "KDB", "KD BRIQUETERIE");
        db.Societes.AddRange(kdm, kdb);
        var magasin = Site.Creer(kdm, TypeSite.Magasin, "Magasin principal", "Nouakchott");
        db.Sites.AddRange(magasin, Site.Creer(kdm, TypeSite.Depot, "Dépôt principal", "Nouakchott"), Site.Creer(kdb, TypeSite.Usine, "Usine de briques", "Nouakchott"));
        db.Caisses.Add(Caisse.Creer(magasin, "CAISSE-01"));
        foreach (var e in kdm.Evenements.Concat(kdb.Evenements).OfType<SocieteCreee>())
        {
            db.Publier(TraductionEvenements.VersIntegration(e));
        }

        await db.SaveChangesAsync(ct);
    }
}
