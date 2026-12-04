using SolidOps.Burgr.Core;

namespace SolidOps.Burgr.Essential.Tests;

// SimpleTypeNames of burgr-templates.json: the C# type burgr writes for a simple property.
[TestClass]
public class SimpleTypeNamesTests
{
    private const string Model = """
        burgr-model-version: 1.0.0

        aggregate_roots:
          product:
            properties:
              name:
              description: string?
              stock: int
              price: decimal
              available_from: datetime
              opening_time: timespan?
        """;

    [TestMethod]
    public void SimplePropertyTypesAreFullNamesByDefault()
    {
        var entity = Generate(manifest: null);

        StringAssert.Contains(entity, "public System.String Name { get; set; } = string.Empty;");
        StringAssert.Contains(entity, "public String? Description { get; set; } = null;");
        StringAssert.Contains(entity, "public System.Int32 Stock { get; set; } = default(System.Int32);");
        StringAssert.Contains(entity, "public System.DateTime AvailableFrom { get; set; } = default(System.DateTime);");
        StringAssert.Contains(entity, "public TimeSpan? OpeningTime { get; set; } = null;");
    }

    [TestMethod]
    public void SimplePropertyTypesAreKeywordsWhenTheManifestSaysSo()
    {
        var entity = Generate("""{ "SimpleTypeNames": "Keyword" }""");

        StringAssert.Contains(entity, "public string Name { get; set; } = string.Empty;");
        StringAssert.Contains(entity, "public string? Description { get; set; } = null;");
        StringAssert.Contains(entity, "public int Stock { get; set; } = default(int);");
        StringAssert.Contains(entity, "public decimal Price { get; set; } = default(decimal);");
        // no keyword: the full name, which needs no using
        StringAssert.Contains(entity, "public System.DateTime AvailableFrom { get; set; } = default(System.DateTime);");
        StringAssert.Contains(entity, "public System.TimeSpan? OpeningTime { get; set; } = null;");
    }

    [TestMethod]
    public void AnUnknownSimpleTypeNamesIsRefused()
    {
        string output = null!;
        DeterminismTests.InWorkDirectory(work =>
        {
            var (templates, specs) = Prepare(work, """{ "SimpleTypeNames": "Alias" }""");

            (_, output) = DeterminismTests.StartBurgr(specs, "/templateSpecDirectory:" + templates);
        });

        StringAssert.Contains(output, "SimpleTypeNames 'Alias'");
    }

    private static string Generate(string? manifest)
    {
        string entity = null!;
        DeterminismTests.InWorkDirectory(work =>
        {
            var (templates, specs) = Prepare(work, manifest);

            DeterminismTests.RunBurgr(specs, "/templateSpecDirectory:" + templates);

            entity = File.ReadAllText(Path.Combine(work, "output", "Shop", "Domain", "ShopEntity.g.cs"));
        });
        return entity;
    }

    private static (string Templates, string Specs) Prepare(string work, string? manifest)
    {
        var templates = Path.Combine(work, "templates");
        DeterminismTests.CopyDirectory(Path.Combine(DeterminismTests.GetMetadata("ReferenceDirectory"), "templates"), templates);
        if (manifest != null)
        {
            File.WriteAllText(Path.Combine(templates, TemplateManifest.FileName), manifest);
        }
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
        File.WriteAllText(Path.Combine(specs, "model.yaml"), Model);
        return (templates, specs);
    }
}
