using KdBusiness.Catalog.Api;
using KdBusiness.Configuration.Api;
using KdBusiness.Infrastructure.Outbox;
using KdBusiness.Infrastructure.Persistence;
using KdBusiness.Infrastructure.Web;
using KdBusiness.Inventory.Api;
using KdBusiness.Procurement.Api;
using KdBusiness.Sales.Api;
using KdBusiness.Payments.Api;
using KdBusiness.Organization.Api;
using KdBusiness.Worker;
using Serilog;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddSerilog((_, cfg) => cfg.ReadFrom.Configuration(builder.Configuration).WriteTo.Console(formatProvider: System.Globalization.CultureInfo.InvariantCulture));

IModule[] modules = [new ModuleConfiguration(), new ModuleOrganisation(), new ModuleCatalogue(), new ModuleStock(), new ModuleAchats(), new ModuleVentes(), new ModulePaiements()];
builder.Services.AjouterContexteExecution();
builder.Services.AjouterSocleTransverse(builder.Configuration);
foreach (var module in modules)
{
    module.AjouterServices(builder.Services, builder.Configuration);
}

builder.Services.AddHostedService<ServiceOutbox>();
builder.Services.AddHostedService<TacheOuvertureClotureJournaliere>();
builder.Services.AddHostedService<TacheClotureHebdomadaire>();
builder.Services.AddHostedService<TacheVerificationAudit>();

await builder.Build().RunAsync();
