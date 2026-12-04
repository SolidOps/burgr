using SolidOps.Burgr.Core;
using System.Text.Json.Nodes;

namespace SolidOps.Burgr.Essential.Tests;

// _SQLTYPE_: the SQL Server column type of a simple or enum property, and the SqlTypes of
// burgr-templates.json that replace it.
[TestClass]
public class SqlTypesTests
{
    private const string Model = """
        burgr-model-version: 1.0.0

        aggregate_roots:
          product:
            properties:
              name:
                field_size: 50
              code:
              description: text?
              stock: int
              price: decimal
              available_from: datetime?
              opening_time: timespan
              status: $status

        enums:
          status:
            values:
              Draft: 0
              Published: 1
        """;
    private const string TableTemplate = """
        #region foreach MODEL[AG]
        #region foreach PROPERTY[S][NO][NAR]
        [_SIMPLE__PROPERTYNAME_] _SQLTYPE_
        #endregion foreach PROPERTY
        #region foreach PROPERTY[E][NO][NAR]
        [_ENUM__PROPERTYNAME_] _SQLTYPE_
        #endregion foreach PROPERTY
        #endregion foreach MODEL
        """;

    [TestMethod]
    public void SqlServerTypesByDefault()
    {
        var table = Generate(sqlTypes: null);

        StringAssert.Contains(table, "[Name] NVARCHAR(50)");
        StringAssert.Contains(table, "[Code] NVARCHAR(255)");
        StringAssert.Contains(table, "[Description] NVARCHAR(MAX)");
        StringAssert.Contains(table, "[Stock] INT");
        StringAssert.Contains(table, "[Price] DECIMAL(18,2)");
        StringAssert.Contains(table, "[AvailableFrom] DATETIME2");
        StringAssert.Contains(table, "[OpeningTime] TIME");
        StringAssert.Contains(table, "[Status] INT");
    }

    [TestMethod]
    public void SqlTypesOfTheManifestReplaceTheDefaults()
    {
        var table = Generate(new JsonObject
        {
            ["datetime"] = "DATETIME",
            ["timespan"] = "TIME (7)",
            ["string"] = "VARCHAR({size})",
            ["enum"] = "TINYINT",
        });

        StringAssert.Contains(table, "[Name] VARCHAR(50)");
        StringAssert.Contains(table, "[Description] VARCHAR(MAX)");
        StringAssert.Contains(table, "[AvailableFrom] DATETIME");
        StringAssert.Contains(table, "[OpeningTime] TIME (7)");
        StringAssert.Contains(table, "[Status] TINYINT");
        StringAssert.Contains(table, "[Stock] INT");
    }

    [TestMethod]
    public void AnUnknownTypeInSqlTypesIsRefused()
    {
        string output = null!;
        DeterminismTests.InWorkDirectory(work =>
        {
            var (templates, specs) = Prepare(work, new JsonObject { ["datetim"] = "DATETIME" });

            (_, output) = DeterminismTests.StartBurgr(specs, "--scaffold", "--templateSpecDirectory=" + templates);
        });

        StringAssert.Contains(output, "unknown type datetim");
    }

    private static string Generate(JsonObject? sqlTypes)
    {
        string table = null!;
        DeterminismTests.InWorkDirectory(work =>
        {
            var (templates, specs) = Prepare(work, sqlTypes);

            DeterminismTests.RunBurgr(specs, "--scaffold", "--templateSpecDirectory=" + templates);

            table = File.ReadAllText(Path.Combine(work, "output", "Shop", "Tables", "Products.sql"));
        });
        return table;
    }

    private static (string Templates, string Specs) Prepare(string work, JsonObject? sqlTypes)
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
        if (sqlTypes != null)
        {
            var manifestPath = Path.Combine(templates, TemplateManifest.FileName);
            var manifest = JsonNode.Parse(File.ReadAllText(manifestPath))!.AsObject();
            manifest["SqlTypes"] = sqlTypes;
            File.WriteAllText(manifestPath, manifest.ToJsonString());
        }

        var specs = Path.Combine(work, "specs");
        Directory.CreateDirectory(specs);
        File.WriteAllText(Path.Combine(specs, "burgr.json"), FrameworkFileTests.MinimalConfig);
        File.WriteAllText(Path.Combine(specs, "model.yaml"), Model);
        return (templates, specs);
    }
}
