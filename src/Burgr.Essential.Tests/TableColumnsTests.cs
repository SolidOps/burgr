using SolidOps.Burgr.Core;
using System.Text.Json.Nodes;

namespace SolidOps.Burgr.Essential.Tests;

// The columns of a table in a single PROPERTY loop: is_disabled keeps a column in the table
// only ([DIS]), _SQLNAME_ / _SQLTYPE_ / _SQLNULL_ / _SQLDEFAULT_ hold for every kind of
// property, column_order orders the properties, and _SQLREFTABLE_ is the table of a reference,
// named in burgr.json for an external object.
[TestClass]
public class TableColumnsTests
{
    private const string Config = """
        {
          "ProjectName": "Shop", "NamespaceName": "Acme", "BuildingDirectory": "../output/",
          "ExternalModules": { "Acme.Suppliers": { "IdentityKeysType": "long" } }
        }
        """;
    private const string ConfigWithTables = """
        {
          "ProjectName": "Shop", "NamespaceName": "Acme", "BuildingDirectory": "../output/",
          "ExternalModules": { "Acme.Suppliers": { "IdentityKeysType": "long", "Tables": { "supplier": "SupplierCompanies" } } }
        }
        """;
    private const string Model = """
        burgr-model-version: 1.0.0

        aggregate_roots:
          category:
            plural: ies|-1
            properties:
              name: string
          product:
            properties:
              name:
                field_size: 50
                column_order: 1
              old_code:
                type: string?
                field_size: 20
                is_disabled: true
              legacy_flag:
                type: bool
                is_disabled: true
                default_value: 0
              status: $status
              category: category?
              supplier: Acme.Suppliers.supplier
              brand: Acme.Suppliers.brand?
              stock:
                type: int
                column_order: 2
              price: =decimal

        enums:
          status:
            values:
              Draft: 0
              Published: 1
        """;
    private const string TableTemplate = """
        #region foreach MODEL[AG]
        -- table _CLASSNAMES_
        #region foreach PROPERTY[NO][NAR][DIS]
        [_SQLNAME_] _SQLTYPE_ _SQLNULL__SQLDEFAULT_,
        #endregion foreach PROPERTY
        -- used
        #region foreach PROPERTY[NO][NAR]
        used _SQLNAME_
        #endregion foreach PROPERTY
        -- references
        #region foreach PROPERTY[M][NO][NAR][DIS]
        ref _SQLNAME_ [_SQLREFTABLE_]
        #endregion foreach PROPERTY
        #region foreach PROPERTY[R][NO][NAR][DIS]
        ref _SQLNAME_ [_SQLREFTABLE_]
        #endregion foreach PROPERTY
        #endregion foreach MODEL
        """;

    [TestMethod]
    public void ASingleLoopWritesEveryColumnInColumnOrder()
    {
        var table = Generate(Model, sqlTypes: null, "--scaffold");

        AssertLinesInOrder(table,
            "[Name] NVARCHAR(50) NOT NULL,",
            "[Stock] INT NOT NULL,",
            "[OldCode] NVARCHAR(20) NULL,",
            "[LegacyFlag] BIT NOT NULL DEFAULT (0),",
            "[Status] INT NOT NULL,",
            "[CategoryId] UNIQUEIDENTIFIER NULL,",
            "[SupplierId] BIGINT NOT NULL,");
        Assert.IsFalse(table.Contains("Price"), "a calculated property is no column:\n" + table);
    }

    [TestMethod]
    public void ADisabledPropertyIsOnlyInALoopWithDis()
    {
        var table = Generate(Model, sqlTypes: null, "--scaffold");

        var used = table[table.IndexOf("-- used", StringComparison.Ordinal)..];
        AssertLinesInOrder(used, "used Name", "used Stock", "used Status", "used CategoryId", "used SupplierId");
        Assert.IsFalse(used.Contains("OldCode") || used.Contains("LegacyFlag"), "a disabled property is in a loop without [DIS]:\n" + used);
    }

    [TestMethod]
    public void ADisabledPropertyIsLeftOutOfTheOtherTemplates()
    {
        DeterminismTests.InWorkDirectory(work =>
        {
            var (templates, specs) = Prepare(work, Model, sqlTypes: null);

            DeterminismTests.RunBurgr(specs, "--scaffold", "--templateSpecDirectory=" + templates);

            var files = Directory.GetFiles(Path.Combine(work, "output"), "*.cs", SearchOption.AllDirectories);
            var entity = files.Select(File.ReadAllText).First(c => c.Contains("Stock", StringComparison.Ordinal));
            Assert.IsFalse(entity.Contains("OldCode") || entity.Contains("LegacyFlag"), "a disabled property is in a Mini file:\n" + entity);
        });
    }

    [TestMethod]
    public void TheGeneratedTableHasTheSameColumns()
    {
        var table = Generate(Model, sqlTypes: null);

        AssertLinesInOrder(table, "[Name] NVARCHAR(50) NOT NULL,", "[Stock] INT NOT NULL,", "[OldCode] NVARCHAR(20) NULL,", "[LegacyFlag] BIT NOT NULL DEFAULT (0),");
    }

    [TestMethod]
    public void SqlTypesReferenceReplacesTheKeyType()
    {
        var table = Generate(Model, new JsonObject { ["reference"] = "INT" }, "--scaffold");

        StringAssert.Contains(table, "[CategoryId] INT NULL,");
        StringAssert.Contains(table, "[SupplierId] INT NOT NULL,");
    }

    [TestMethod]
    public void TheReferencedTableIsThePluralWithoutTables()
    {
        var table = Generate(Model, sqlTypes: null, "--scaffold");

        AssertLinesInOrder(table, "ref CategoryId [Categories]", "ref SupplierId [Suppliers]", "ref BrandId [Brands]");
    }

    [TestMethod]
    public void TablesOfBurgrJsonNameTheTableOfAnExternalObject()
    {
        var table = GenerateWithConfig(Model, sqlTypes: null, ConfigWithTables, "--scaffold");

        AssertLinesInOrder(table, "ref CategoryId [Categories]", "ref SupplierId [SupplierCompanies]", "ref BrandId [Brands]");
    }

    [TestMethod]
    public void AnEmptyTableNameIsRefused()
    {
        AssertRefused(Model, ConfigWithTables.Replace("\"SupplierCompanies\"", "\"\"", StringComparison.Ordinal),
            "Tables of the external module Acme.Suppliers: no table name for supplier");
    }

    [TestMethod]
    public void SqlRefTableIsRefusedOnASimpleProperty()
    {
        string output = null!;
        DeterminismTests.InWorkDirectory(work =>
        {
            var (templates, specs) = Prepare(work, Model, sqlTypes: null, Config);
            File.WriteAllText(Path.Combine(templates, "Domain", "Table.sql.tpl"), """
                #region foreach MODEL[AG]
                #region foreach PROPERTY[S][NO][NAR]
                ref _SQLNAME_ [_SQLREFTABLE_]
                #endregion foreach PROPERTY
                #endregion foreach MODEL
                """);

            (_, output) = DeterminismTests.StartBurgr(specs, "--scaffold", "--templateSpecDirectory=" + templates);
        });

        StringAssert.Contains(output, "_SQLREFTABLE_ is only for a reference, category.name is not one");
    }

    [TestMethod]
    public void WithoutColumnOrderTheOrderIsTheYamlOne()
    {
        var table = Generate("""
            burgr-model-version: 1.0.0

            aggregate_roots:
              product:
                properties:
                  stock: int
                  name: string
                  code: string?
            """, sqlTypes: null, "--scaffold");

        AssertLinesInOrder(table, "[Stock] INT NOT NULL,", "[Name] NVARCHAR(255) NOT NULL,", "[Code] NVARCHAR(255) NULL,");
    }

    [TestMethod]
    public void ANotNullableDisabledPropertyNeedsADefaultValue()
    {
        AssertRefused(Product("""
                  old_code:
                    type: string
                    is_disabled: true
            """), "disabled property product.old_code is not nullable and has no default_value");
    }

    [TestMethod]
    public void ADisabledPropertyMustBeAColumn()
    {
        AssertRefused(Product("""
                  price:
                    type: =decimal?
                    is_disabled: true
            """), "is_disabled is only for a column, product.price is not one");
    }

    [TestMethod]
    public void ADisabledPropertyCannotBeUnique()
    {
        AssertRefused(Product("""
                  code:
                    type: string?
                    is_unique: true
                    is_disabled: true
            """), "disabled property product.code cannot be unique");
    }

    [TestMethod]
    public void ADisabledPropertyCannotBePartOfTheKey()
    {
        AssertRefused("""
            burgr-model-version: 1.0.0

            aggregate_roots:
              category:
                properties:
                  name: string
              category_product:
                key: [category, day]
                properties:
                  category: category
                  day:
                    type: int
                    is_disabled: true
                    default_value: 0
            """, "disabled property category_product.day cannot be part of the key");
    }

    [TestMethod]
    public void ADisabledPropertyCannotBeTheParentLink()
    {
        AssertRefused("""
            burgr-model-version: 1.0.0

            aggregate_roots:
              order:
                properties:
                  number: string
                  lines: ->order_line[]

            entities:
              order_line:
                properties:
                  order:
                    type: order?
                    is_disabled: true
                  quantity: int
            """, "disabled property order_line.order cannot be the link of a navigation");
    }

    [TestMethod]
    public void TwoEqualColumnOrdersAreRefused()
    {
        AssertRefused(Product("""
                  code:
                    type: string
                    column_order: 1
            """), "column_order 1 is given to more than one property of product: name, code");
    }

    [TestMethod]
    public void ColumnOrderMustBeOnAColumn()
    {
        AssertRefused(Product("""
                  price:
                    type: =decimal
                    column_order: 2
            """), "column_order is only for a column, product.price is not one");
    }

    // a product with a name (column_order: 1), then the given properties
    private static string Product(string properties) => """
        burgr-model-version: 1.0.0

        aggregate_roots:
          product:
            properties:
              name:
                column_order: 1

        """ + properties;

    private static void AssertRefused(string model, string message) => AssertRefused(model, Config, message);

    private static void AssertRefused(string model, string config, string message)
    {
        string output = null!;
        int exitCode = 0;
        DeterminismTests.InWorkDirectory(work =>
        {
            var (templates, specs) = Prepare(work, model, sqlTypes: null, config);

            (exitCode, output) = DeterminismTests.StartBurgr(specs, "--scaffold", "--templateSpecDirectory=" + templates);
        });

        StringAssert.Contains(output, message);
        Assert.IsFalse(exitCode == 0 && !output.Contains("Error occurred in Generation"), "burgr did not fail:\n" + output);
    }

    private static void AssertLinesInOrder(string content, params string[] lines)
    {
        var actual = content.Split('\n').Select(l => l.Trim()).Where(lines.Contains).ToList();
        CollectionAssert.AreEqual(lines, actual, "in:\n" + content);
    }

    private static string Generate(string model, JsonObject? sqlTypes, params string[] options) => GenerateWithConfig(model, sqlTypes, Config, options);

    private static string GenerateWithConfig(string model, JsonObject? sqlTypes, string config, params string[] options)
    {
        string table = null!;
        DeterminismTests.InWorkDirectory(work =>
        {
            var (templates, specs) = Prepare(work, model, sqlTypes, config);

            DeterminismTests.RunBurgr(specs, [.. options, "--templateSpecDirectory=" + templates]);

            // Products.sql when scaffolding, Products.g.sql when generating
            table = File.ReadAllText(Directory.GetFiles(Path.Combine(work, "output", "Shop", "Tables"), "Products*.sql").Single());
        });
        return table;
    }

    private static (string Templates, string Specs) Prepare(string work, string model, JsonObject? sqlTypes, string? config = null)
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
        // Mini does not declare external references, which only the table template writes here
        var manifestPath = Path.Combine(templates, TemplateManifest.FileName);
        var manifest = JsonNode.Parse(File.ReadAllText(manifestPath))!.AsObject();
        manifest["SupportedFeatures"]!.AsArray().Add("external_references");
        if (sqlTypes != null)
        {
            manifest["SqlTypes"] = sqlTypes;
        }
        File.WriteAllText(manifestPath, manifest.ToJsonString());

        var specs = Path.Combine(work, "specs");
        Directory.CreateDirectory(specs);
        File.WriteAllText(Path.Combine(specs, "burgr.json"), config ?? Config);
        File.WriteAllText(Path.Combine(specs, "model.yaml"), model);
        return (templates, specs);
    }
}
