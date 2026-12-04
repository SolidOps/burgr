using SolidOps.Burgr.Core;

namespace SolidOps.Burgr.Essential.Tests;

// The module tokens of burgr-templates.json in the paths of burgr.yaml (destination_suffix, file_suffix).
[TestClass]
public class ModuleTokenPathTests
{
    private const string Manifest = """
        { "Tokens": { "ModuleNamespace": "_MODULE_NAMESPACE_", "Module": "_MODULE_", "ModuleSlug": "_MODULE_SLUG_" } }
        """;

    [TestMethod]
    public void TheModuleTokenOfADestinationSuffixIsTheModuleName()
    {
        DeterminismTests.InWorkDirectory(work =>
        {
            var specs = Prepare(work, "destination_suffix: Domain|_MODULE_", "file_suffix: Entity.cs");

            DeterminismTests.RunBurgr(specs, "/templateSpecDirectory:" + Path.Combine(work, "templates"));

            Assert.IsTrue(File.Exists(Path.Combine(work, "output", "Shop", "Domain", "Shop", "ShopEntity.g.cs")));
            Assert.IsFalse(Directory.Exists(Path.Combine(work, "output", "Shop", "Domain", "_MODULE_")));
        });
    }

    [TestMethod]
    public void TheModuleTokenOfAFileSuffixIsTheModuleName()
    {
        DeterminismTests.InWorkDirectory(work =>
        {
            var specs = Prepare(work, "destination_suffix: Domain", "file_suffix: _MODULE_Entity.cs");

            DeterminismTests.RunBurgr(specs, "/templateSpecDirectory:" + Path.Combine(work, "templates"));

            Assert.IsTrue(File.Exists(Path.Combine(work, "output", "Shop", "Domain", "ShopShopEntity.g.cs")));
        });
    }

    private static string Prepare(string work, string destinationSuffix, string fileSuffix)
    {
        var templates = Path.Combine(work, "templates");
        DeterminismTests.CopyDirectory(Path.Combine(DeterminismTests.GetMetadata("ReferenceDirectory"), "templates"), templates);
        File.WriteAllText(Path.Combine(templates, TemplateManifest.FileName), Manifest);
        var domain = Path.Combine(templates, "Domain", "burgr.yaml");
        string yaml = File.ReadAllText(domain);
        string entity = "    file_suffix: Entity.cs\n    destination_suffix: Domain\n";
        if (!yaml.Replace("\r\n", "\n").Contains(entity, StringComparison.Ordinal))
        {
            Assert.Fail("the entity template of the reference case has changed");
        }
        File.WriteAllText(domain, yaml.Replace("\r\n", "\n").Replace(entity, $"    {fileSuffix}\n    {destinationSuffix}\n"));

        var specs = Path.Combine(work, "specs");
        Directory.CreateDirectory(specs);
        File.WriteAllText(Path.Combine(specs, "burgr.json"), """
            {
              "ProjectName": "Shop",
              "NamespaceName": "Acme",
              "BuildingDirectory": "../output/",
              "Templates": [ "Domain" ],
              "Generators": [
                "SolidOps.Burgr.Essential.Generators.Enums.EnumGenerator, SolidOps.Burgr.Essential",
                "SolidOps.Burgr.Essential.Generators.Objects.ObjectGenerator, SolidOps.Burgr.Essential",
                "SolidOps.Burgr.Essential.Generators.Services.ServiceGenerator, SolidOps.Burgr.Essential",
                "SolidOps.Burgr.Essential.Generators.Rights.RightGenerator, SolidOps.Burgr.Essential"
              ]
            }
            """);
        File.Copy(Path.Combine(DeterminismTests.GetMetadata("ReferenceDirectory"), "specs", "Aggregates.yaml"), Path.Combine(specs, "model.yaml"));
        return specs;
    }
}
