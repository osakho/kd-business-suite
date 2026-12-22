using System.Reflection;
using KdBusiness.SharedKernel;

namespace Architecture.Tests;

/// <summary>
/// Règles d'architecture (ADR-0002, CLAUDE.md) vérifiées à chaque build : si un développeur — ou un agent IA —
/// ajoute une dépendance interdite, la CI casse. C'est la documentation d'architecture rendue exécutable.
/// </summary>
public class ReglesArchitectureTests
{
    private static readonly string[] FrameworksInterditsDansDomain = ["Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "Microsoft.Data.SqlClient", "System.Data"];
    private static readonly string[] Modules = ["Organization", "Configuration", "Identity", "Approvals", "Catalog", "Inventory", "Procurement", "Sales", "Payments"];

    private static IEnumerable<Assembly> AssembliesSolution()
    {
        var dossier = AppContext.BaseDirectory;
        return Directory.GetFiles(dossier, "*.dll")
            .Where(f => Path.GetFileName(f) is var n && (n.StartsWith("KdBusiness.", StringComparison.Ordinal) || Modules.Any(m => n.StartsWith(m + ".", StringComparison.Ordinal))))
            .Where(f => !Path.GetFileName(f).Contains("Tests", StringComparison.Ordinal))
            .Select(f => Assembly.LoadFrom(f));
    }

    public static TheoryData<string> AssembliesDomain()
    {
        var data = new TheoryData<string>();
        foreach (var a in AssembliesSolution().Where(a => a.GetName().Name!.EndsWith(".Domain", StringComparison.Ordinal) || a.GetName().Name == "KdBusiness.SharedKernel"))
        {
            data.Add(a.GetName().Name!);
        }

        return data;
    }

    private static Assembly Charger(string nom) => AssembliesSolution().Single(a => a.GetName().Name == nom);

    [Fact]
    public void LaSolutionContientBienLesAssembliesAttendues()
    {
        var noms = AssembliesSolution().Select(a => a.GetName().Name).ToList();
        Assert.Contains("Organization.Domain", noms);
        Assert.Contains("Approvals.Domain", noms);
        Assert.Contains("Identity.Domain", noms);
        Assert.Contains("Catalog.Domain", noms);
        Assert.Contains("Inventory.Domain", noms);
        Assert.Contains("Inventory.Persistence", noms);
        Assert.Contains("Procurement.Domain", noms);
        Assert.Contains("Sales.Domain", noms);
        Assert.Contains("Sales.Persistence", noms);
        Assert.Contains("Payments.Domain", noms);
        Assert.Contains("KdBusiness.SharedKernel", noms);
    }

    [Theory]
    [MemberData(nameof(AssembliesDomain))]
    public void Domain_NeDependDAucunFramework(string assembly)
    {
        var references = Charger(assembly).GetReferencedAssemblies().Select(r => r.Name!).ToList();
        Assert.DoesNotContain(references, r => FrameworksInterditsDansDomain.Any(f => r.StartsWith(f, StringComparison.Ordinal)));
        Assert.DoesNotContain(references, r => r.EndsWith(".Persistence", StringComparison.Ordinal) || r.EndsWith(".Api", StringComparison.Ordinal) || r == "KdBusiness.Infrastructure");
    }

    [Fact]
    public void Application_NeDependPasDEfCore()
    {
        foreach (var a in AssembliesSolution().Where(a => a.GetName().Name!.EndsWith(".Application", StringComparison.Ordinal)))
        {
            Assert.DoesNotContain(a.GetReferencedAssemblies(), r => r.Name!.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void UnModule_NeReferenceJamaisLInterieurDUnAutreModule()
    {
        foreach (var a in AssembliesSolution())
        {
            var module = Modules.FirstOrDefault(m => a.GetName().Name!.StartsWith(m + ".", StringComparison.Ordinal));
            if (module is null)
            {
                continue;
            }

            var interdits = a.GetReferencedAssemblies().Select(r => r.Name!)
                .Where(r => Modules.Any(autre => autre != module && r.StartsWith(autre + ".", StringComparison.Ordinal)))
                .ToList();
            Assert.True(interdits.Count == 0, $"{a.GetName().Name} référence {string.Join(", ", interdits)} : passer par KdBusiness.Contracts ou un événement.");
        }
    }

    [Fact]
    public void Domain_NUtiliseJamaisDoubleNiFloat_RM005()
    {
        var fautifs = AssembliesSolution()
            .Where(a => a.GetName().Name!.EndsWith(".Domain", StringComparison.Ordinal) || a.GetName().Name == "KdBusiness.SharedKernel")
            .SelectMany(a => a.GetTypes())
            .SelectMany(t => t.GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
                .Select(p => (t, nom: p.Name, type: p.PropertyType))
                .Concat(t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
                    .Select(f => (t, nom: f.Name, type: f.FieldType))))
            .Where(x => x.type == typeof(double) || x.type == typeof(float) || x.type == typeof(double?) || x.type == typeof(float?))
            .Select(x => $"{x.t.FullName}.{x.nom}")
            .ToList();
        Assert.True(fautifs.Count == 0, "double/float interdits (RM-005) : " + string.Join(", ", fautifs));
    }

    [Fact]
    public void Registres_NOntAucunSetterPublic_RM101_RM002()
    {
        var fautifs = AssembliesSolution().SelectMany(a => a.GetTypes())
            .Where(t => typeof(IRegistreImmuable).IsAssignableFrom(t) && !t.IsInterface)
            .SelectMany(t => t.GetProperties().Where(p => p.SetMethod is { IsPublic: true } && !p.SetMethod.ReturnParameter.GetRequiredCustomModifiers().Any(m => m.Name == "IsExternalInit")))
            .Select(p => $"{p.DeclaringType!.Name}.{p.Name}")
            .ToList();
        Assert.True(fautifs.Count == 0, "Setter public interdit sur un registre : " + string.Join(", ", fautifs));
    }

    [Fact]
    public void Soldes_NOntAucunSetterPublic_RM101()
    {
        // Un solde (stock, provision, caisse…) est une projection du registre : il ne varie que par une méthode qui crée le mouvement.
        var soldes = AssembliesSolution().SelectMany(a => a.GetTypes())
            .Where(t => t.Namespace?.EndsWith(".Domain", StringComparison.Ordinal) == true && t.Name.StartsWith("Solde", StringComparison.Ordinal) && t.IsClass)
            .ToList();
        Assert.Contains(soldes, t => t.Name == "SoldeStock");
        Assert.Contains(soldes, t => t.Name == "SoldeProvision");
        var fautifs = soldes.SelectMany(t => t.GetProperties().Where(p => p.SetMethod is { IsPublic: true })).Select(p => $"{p.DeclaringType!.Name}.{p.Name}").ToList();
        Assert.True(fautifs.Count == 0, "Setter public interdit sur un solde : " + string.Join(", ", fautifs));
    }

    [Fact]
    public void EntitesSociete_ExposentSocieteIdSansSetterPublic_RM003()
    {
        var fautifs = AssembliesSolution().SelectMany(a => a.GetTypes())
            .Where(t => typeof(IEntiteSociete).IsAssignableFrom(t) && !t.IsInterface)
            .Where(t => t.GetProperty(nameof(IEntiteSociete.SocieteId))?.SetMethod is { IsPublic: true } s
                        && !s.ReturnParameter.GetRequiredCustomModifiers().Any(m => m.Name == "IsExternalInit"))
            .Select(t => t.FullName)
            .ToList();
        Assert.True(fautifs.Count == 0, "SocieteId ne doit pas être modifiable : " + string.Join(", ", fautifs));
    }
}
