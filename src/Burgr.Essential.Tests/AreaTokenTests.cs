using SolidOps.Burgr.Core;

namespace SolidOps.Burgr.Essential.Tests;

// The area of a model (area: at the top of a model file) in the area tokens of burgr-templates.json.
[TestClass]
public class AreaTokenTests
{
    private const string Manifest = """
        { "Tokens": { "ModuleNamespace": "_MODULE_NAMESPACE_", "Module": "_MODULE_", "ModuleSlug": "_MODULE_SLUG_", "Area": "_AREA_", "AreaSlug": "_AREA_SLUG_" } }
        """;

    [TestMethod]
    public void TheAreaTokensAreTheAreaOfTheModel()
    {
        DeterminismTests.InWorkDirectory(work =>
        {
            var specs = Prepare(work, "area: order_handling");

            DeterminismTests.RunBurgr(specs, "/templateSpecDirectory:" + Path.Combine(work, "templates"));

            var entity = Path.Combine(work, "output", "Shop", "Domain", "OrderHandling", "ShopEntity.g.cs");
            Assert.IsTrue(File.Exists(entity));
            string content = File.ReadAllText(entity);
            StringAssert.Contains(content, "namespace Acme.Shop.Domain.OrderHandling.Models");
            StringAssert.Contains(content, "// route api/shop/order-handling/products");
        });
    }

    [TestMethod]
    public void WithoutAreaTheAreaTokensGoWithTheSeparatorBeforeThem()
    {
        DeterminismTests.InWorkDirectory(work =>
        {
            var specs = Prepare(work, null);

            DeterminismTests.RunBurgr(specs, "/templateSpecDirectory:" + Path.Combine(work, "templates"));

            var entity = Path.Combine(work, "output", "Shop", "Domain", "ShopEntity.g.cs");
            Assert.IsTrue(File.Exists(entity));
            string content = File.ReadAllText(entity);
            StringAssert.Contains(content, "namespace Acme.Shop.Domain.Models");
            StringAssert.Contains(content, "// route api/shop/products");
            Assert.IsFalse(content.Contains("_AREA_", StringComparison.Ordinal));
        });
    }

    [TestMethod]
    public void TheModelFilesOfAModuleDeclareOneArea()
    {
        DeterminismTests.InWorkDirectory(work =>
        {
            var specs = Prepare(work, "area: order_handling");
            File.WriteAllText(Path.Combine(specs, "other.yaml"), "burgr-model-version: 1.0.0\narea: billing\n");

            var (exitCode, output) = DeterminismTests.StartBurgr(specs, "/templateSpecDirectory:" + Path.Combine(work, "templates"));

            Assert.IsTrue(exitCode != 0 || output.Contains("Error occurred", StringComparison.Ordinal), output);
            StringAssert.Contains(output, "declare one area");
        });
    }

    private static string Prepare(string work, string? area)
    {
        var templates = Path.Combine(work, "templates");
        DeterminismTests.CopyDirectory(Path.Combine(DeterminismTests.GetMetadata("ReferenceDirectory"), "templates"), templates);
        File.WriteAllText(Path.Combine(templates, TemplateManifest.FileName), Manifest);

        var domain = Path.Combine(templates, "Domain");
        string yaml = File.ReadAllText(Path.Combine(domain, "burgr.yaml")).Replace("\r\n", "\n");
        string entity = "    file_suffix: Entity.cs\n    destination_suffix: Domain\n";
        string template = File.ReadAllText(Path.Combine(domain, "Entity.cs.tpl")).Replace("\r\n", "\n");
        string entityNamespace = "namespace MetaCorp.Template.Domain\n";
        if (!yaml.Contains(entity, StringComparison.Ordinal) || !template.Contains(entityNamespace, StringComparison.Ordinal))
        {
            Assert.Fail("the entity template of the reference case has changed");
        }
        File.WriteAllText(Path.Combine(domain, "burgr.yaml"), yaml.Replace(entity, "    file_suffix: Entity.cs\n    destination_suffix: Domain|_AREA_\n"));
        File.WriteAllText(Path.Combine(domain, "Entity.cs.tpl"), template.Replace(entityNamespace,
            "// route api/_MODULE_SLUG_/_AREA_SLUG_/products\nnamespace _MODULE_NAMESPACE_.Domain._AREA_.Models\n"));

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
        string model = File.ReadAllText(Path.Combine(DeterminismTests.GetMetadata("ReferenceDirectory"), "specs", "Aggregates.yaml")).Replace("\r\n", "\n");
        if (area != null)
        {
            model = model.Replace("burgr-model-version: 1.0.0\n", $"burgr-model-version: 1.0.0\n{area}\n");
        }
        File.WriteAllText(Path.Combine(specs, "model.yaml"), model);
        return specs;
    }
}
