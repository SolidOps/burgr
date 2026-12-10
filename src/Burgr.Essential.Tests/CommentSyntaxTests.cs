using SolidOps.Burgr.Core;

namespace SolidOps.Burgr.Essential.Tests;

// The marker comments of a generated file (// Object [AG], // VALIDATION RULE - …) take the
// syntax of the file written, not only that of destination_language: a C# template set
// declares CS for its Razor views and SQL scripts, whose types and names are C# ones.
[TestClass]
public class CommentSyntaxTests
{
    private const string Model = """
        burgr-model-version: 1.0.0

        aggregate_roots:
          product:
            properties:
              name:
                is_unique: true
                field_size: 50
            api:
              get:
        """;

    [TestMethod]
    [DataRow("_CLASSNAMES_.sql", "CS", "-- ", "")]
    [DataRow("CLASSNAME/Index.cshtml", "CS", "@* ", " *@")]
    [DataRow("Api.md", "CS", "<!--", "-->")]
    [DataRow("Diagram.puml", "CS", "' ", "")]
    [DataRow("Model.cs", "CS", "// ", "")]
    [DataRow("dto.ts", "JS", "// ", "")]
    [DataRow(".sql.txt", "MySQL", "-- ", "")]
    [DataRow("install.sh", "JS", "// ", "")]
    [DataRow(null, "HTML", "<!--", "-->")]
    public void TheExtensionOfTheFileDecidesElseTheLanguage(string fileName, string language, string start, string end)
    {
        Assert.AreEqual(new CommentSyntax(start, end), CommentSyntax.For(fileName, language));
    }

    [TestMethod]
    public void GeneratedRazorViewAndSqlScriptOfACSharpSetCarryTheirOwnComments()
    {
        DeterminismTests.InWorkDirectory(work =>
        {
            var templates = FrameworkFileTests.CopyMiniTemplates(work);
            File.WriteAllText(Path.Combine(templates, "Domain", "Details.cshtml.tpl"), "#region foreach MODEL[AG]\n@model CLASSNAMEVM\n#endregion foreach MODEL\n");
            File.WriteAllText(Path.Combine(templates, "Domain", "Table.sql.tpl"), """
                #region foreach MODEL[AG]
                CREATE TABLE _CLASSNAMES_ (Id INT)
                #region foreach PROPERTY[S][NO][NAR]
                // VALIDATION RULE - PROPERTY_IS_UNIQUE
                CREATE UNIQUE INDEX IX__SIMPLE__PROPERTYNAME_ ON _CLASSNAMES_ (_SIMPLE__PROPERTYNAME_);
                #endregion foreach PROPERTY
                #endregion foreach MODEL

                """);
            File.AppendAllText(Path.Combine(templates, "Domain", "burgr.yaml"), """

                  details:
                    source: Details.cshtml.tpl
                    file_suffix: CLASSNAME/Details.cshtml
                    destination_suffix: Views
                    destination_language: CS
                    is_generate_per_model_description: true
                  table:
                    source: Table.sql.tpl
                    file_suffix: _CLASSNAMES_.sql
                    destination_suffix: Tables
                    destination_language: CS
                    is_generate_per_model_description: true

                """);
            var specs = Path.Combine(work, "specs");
            Directory.CreateDirectory(specs);
            File.WriteAllText(Path.Combine(specs, "burgr.json"), FrameworkFileTests.MinimalConfig);
            File.WriteAllText(Path.Combine(specs, "model.yaml"), Model);

            DeterminismTests.RunBurgr(specs, "--templateSpecDirectory=" + templates);

            var module = Path.Combine(work, "output", "Shop");
            var view = File.ReadAllText(Directory.GetFiles(Path.Combine(module, "Views"), "*.cshtml", SearchOption.AllDirectories).Single());
            StringAssert.StartsWith(view, "@* Object [AG] *@\r\n@model ProductVM");
            var table = File.ReadAllText(Directory.GetFiles(Path.Combine(module, "Tables"), "*.sql").Single());
            StringAssert.StartsWith(table, "-- Object [AG]\r\nCREATE TABLE Products (Id INT)\r\n-- Property ");
            StringAssert.Contains(table, "\r\n-- VALIDATION RULE - PROPERTY_IS_UNIQUE\r\nCREATE UNIQUE INDEX IX_Name ON Products (Name);");
            Assert.IsFalse(view.Contains("//") || table.Contains("//"), view + table);
        });
    }
}
