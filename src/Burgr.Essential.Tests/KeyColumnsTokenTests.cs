using SolidOps.Burgr.Core;
using System.Text.Json.Nodes;

namespace SolidOps.Burgr.Essential.Tests;

// _KEYCOLUMNS_: the key members of a model joined by ", " (FooId for a reference), Id without a key.
[TestClass]
public class KeyColumnsTokenTests
{
    private const string Model = """
        burgr-model-version: 1.0.0

        aggregate_roots:
          shop:
            properties:
              name:
          fee:
            id_column_name: id_fee
            properties:
              rate: decimal
          shop_opening:
            key: [shop, day]
            properties:
              shop: shop
              day: datetime
              hours: int
        """;
    private const string TableTemplate = """
        #region foreach MODEL[AG]
        PRIMARY KEY CLUSTERED (_KEYCOLUMNS_)
        #endregion foreach MODEL
        """;

    [TestMethod]
    public void KeyColumnsListTheKeyMembersInOrder()
    {
        var tables = Generate();

        StringAssert.Contains(tables["ShopOpenings"], "PRIMARY KEY CLUSTERED (ShopId, Day)");
    }

    [TestMethod]
    public void KeyColumnsIsTheIdColumnWithoutAKey()
    {
        var tables = Generate();

        StringAssert.Contains(tables["Shops"], "PRIMARY KEY CLUSTERED (Id)");
        StringAssert.Contains(tables["Fees"], "PRIMARY KEY CLUSTERED (IdFee)");
    }

    private static Dictionary<string, string> Generate()
    {
        var tables = new Dictionary<string, string>();
        DeterminismTests.InWorkDirectory(work =>
        {
            var templates = FrameworkFileTests.CopyMiniTemplates(work);
            File.WriteAllText(Path.Combine(templates, "Domain", "Table.sql.tpl"), TableTemplate);
            File.AppendAllText(Path.Combine(templates, "Domain", "burgr.yaml"), """

                  table:
                    source: Table.sql.tpl
                    file_suffix: _CLASSNAMES_.sql
                    destination_suffix: Tables
                    destination_language: CS
                    is_generate_per_model_description: true

                """);
            var manifestPath = Path.Combine(templates, TemplateManifest.FileName);
            var manifest = JsonNode.Parse(File.ReadAllText(manifestPath))!.AsObject();
            manifest["SupportedFeatures"]!.AsArray().Add("composite_keys");
            File.WriteAllText(manifestPath, manifest.ToJsonString());

            var specs = Path.Combine(work, "specs");
            Directory.CreateDirectory(specs);
            File.WriteAllText(Path.Combine(specs, "burgr.json"), FrameworkFileTests.MinimalConfig);
            File.WriteAllText(Path.Combine(specs, "model.yaml"), Model);

            DeterminismTests.RunBurgr(specs, "--scaffold", "--templateSpecDirectory=" + templates);

            foreach (var file in Directory.GetFiles(Path.Combine(work, "output", "Shop", "Tables"), "*.sql"))
            {
                tables[Path.GetFileNameWithoutExtension(file)] = File.ReadAllText(file);
            }
        });
        return tables;
    }
}
