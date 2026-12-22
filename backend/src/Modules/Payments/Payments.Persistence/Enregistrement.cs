using KdBusiness.Contracts.Payments;
using KdBusiness.Infrastructure.Persistence;
using KdBusiness.Payments.Application;
using KdBusiness.Payments.Domain;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace KdBusiness.Payments.Persistence;

public static class Enregistrement
{
    /// <summary>
    /// Les quatre fournisseurs mobiles sont branchés sur le simulateur (RM-010). Le jour où un accès officiel existe,
    /// seule la ligne du fournisseur concerné change ici : le reste du système ne voit que <see cref="IPasserellePaiement"/>.
    /// </summary>
    public static IServiceCollection AjouterPersistencePaiements(this IServiceCollection services, IConfiguration configuration)
    {
        services.AjouterModuleDbContext<PaymentsDbContext>(configuration, PaymentsDbContext.NomSchema);
        services.AddScoped<IDepotPaiements, DepotPaiements>();
        services.AddScoped<ILectureEncaissements, LectureEncaissements>();
        services.Configure<OptionsSimulation>(configuration.GetSection("Paiements:Simulation"));
        services.AddSingleton<EtatSimulateur>();
        foreach (var fournisseur in new[] { MoyenPaiement.Bankily, MoyenPaiement.Masrvi, MoyenPaiement.Seddad, MoyenPaiement.BIMBANK })
        {
            services.AddSingleton<IPasserellePaiement>(sp => new PasserelleSimulee(fournisseur, sp.GetRequiredService<EtatSimulateur>(), sp.GetRequiredService<IOptions<OptionsSimulation>>()));
        }

        return services;
    }
}
