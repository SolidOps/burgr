using SolidOps.Burgr.Core;
using System.Text.Json.Nodes;

namespace SolidOps.Burgr.Essential.Tests;

// "NullableReferenceTypes": false in burgr-templates.json writes a nullable string without "?",
// for C# projects where nullable reference types are off; nullable value types keep it.
[TestClass]
public class NullableReferenceTypesTests
{
    private const string Model = """
        burgr-model-version: 1.0.0

        aggregate_roots:
          shop:
            properties:
              name:
              note: string?
              rank: int?
        """;
    private const string Template = """
        #region foreach MODEL[AG]
        #region foreach PROPERTY[S][NO][NAR]
        _SIMPLE__TYPE_ _SIMPLE__PROPERTYNAME_;
        #endregion foreach PROPERTY
        #endregion foreach MODEL
        """;

    [TestMethod]
    public void ANullableStringIsAnnotatedByDefault()
    {
        var output = Generate(null);

        StringAssert.Contains(output, "string? Note;");
        StringAssert.Contains(output, "int? Rank;");
        StringAssert.Contains(output, "string Name;");
    }

    [TestMethod]
    public void WithoutNullableReferenceTypesOnlyValueTypesAreAnnotated()
    {
        var output = Generate(false);

        StringAssert.Contains(output, "string Note;");
        StringAssert.Contains(output, "int? Rank;");
        StringAssert.Contains(output, "string Name;");
    }

    private static string Generate(bool? nullableReferenceTypes)
    {
        string? output = null;
        DeterminismTests.InWorkDirectory(work =>
        {
            var templates = FrameworkFileTests.CopyMiniTemplates(work);
            File.WriteAllText(Path.Combine(templates, "Domain", "Fields.txt.tpl"), Template);
            File.AppendAllText(Path.Combine(templates, "Domain", "burgr.yaml"), """

                  fields:
                    source: Fields.txt.tpl
                    file_suffix: CLASSNAMEFields.txt
                    destination_suffix: Fields
                    destination_language: CS
                    is_generate_per_model_description: true

                """);
            var manifestPath = Path.Combine(templates, TemplateManifest.FileName);
            var manifest = JsonNode.Parse(File.ReadAllText(manifestPath))!.AsObject();
            manifest["SimpleTypeNames"] = "Keyword";
            if (nullableReferenceTypes.HasValue)
            {
                manifest["NullableReferenceTypes"] = nullableReferenceTypes.Value;
            }
            File.WriteAllText(manifestPath, manifest.ToJsonString());

            var specs = Path.Combine(work, "specs");
            Directory.CreateDirectory(specs);
            File.WriteAllText(Path.Combine(specs, "burgr.json"), FrameworkFileTests.MinimalConfig);
            File.WriteAllText(Path.Combine(specs, "model.yaml"), Model);

            DeterminismTests.RunBurgr(specs, "--scaffold", "--templateSpecDirectory=" + templates);

            output = File.ReadAllText(Path.Combine(work, "output", "Shop", "Fields", "ShopFields.txt"));
        });
        return output!;
    }
}
