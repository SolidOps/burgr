namespace SolidOps.Burgr.Essential.Tests;

// file_name in burgr.yaml: one file per module under its own name, written to a folder given by
// OverrideDestination, and no project file for a folder that receives no C# code.
[TestClass]
public class WholeFileNameTests
{
    private const string Model = """
        burgr-model-version: 1.0.0

        aggregate_roots:
          product:
            properties:
              name:
            api:
              get:
          order:
            properties:
              quantity: int
            api:
              get:
        """;

    private const string Template = """
        # API _MODULE_
        #region foreach MODEL[AG][R]
        ## CLASSNAME
        #endregion foreach MODEL
        """;

    [TestMethod]
    public void AFileNameIsTheWholeNameOfTheFileOfTheModule()
    {
        DeterminismTests.InWorkDirectory(work =>
        {
            var specs = Prepare(work, "    file_name: api.md");

            DeterminismTests.RunBurgr(specs, "--scaffold", "--templateSpecDirectory=" + Path.Combine(work, "templates"));

            var docs = Path.Combine(work, "output", "docs", "api");
            var api = File.ReadAllText(Path.Combine(docs, "api.md"));
            StringAssert.Contains(api, "# API Shop");
            StringAssert.Contains(api, "## Product");
            StringAssert.Contains(api, "## Order");
            CollectionAssert.AreEqual(new[] { "api.md" }, Directory.GetFiles(docs).Select(Path.GetFileName).ToArray(), "no project file next to a Markdown file");
        });
    }

    [TestMethod]
    public void AFileNameIsRefusedWithAFileSuffix()
    {
        DeterminismTests.InWorkDirectory(work =>
        {
            var specs = Prepare(work, "    file_name: api.md\n    file_suffix: api.md");

            var (_, output) = DeterminismTests.StartBurgr(specs, "--scaffold", "--templateSpecDirectory=" + Path.Combine(work, "templates"));

            StringAssert.Contains(output, "file_name of 'api'");
            Assert.IsFalse(Directory.Exists(Path.Combine(work, "output", "docs")), output);
        });
    }

    private static string Prepare(string work, string fileName)
    {
        var templates = FrameworkFileTests.CopyMiniTemplates(work);
        var docs = Path.Combine(templates, "Shop.Docs");
        Directory.CreateDirectory(docs);
        File.WriteAllText(Path.Combine(docs, "Api.md.tpl"), Template);
        File.WriteAllText(Path.Combine(docs, "burgr.yaml"), $"""
            source_templates:
              api:
                source: Api.md.tpl
            {fileName}
                destination_suffix: ""
                destination_language: CS

            """);

        var specs = Path.Combine(work, "specs");
        Directory.CreateDirectory(specs);
        File.WriteAllText(Path.Combine(specs, "burgr.json"), """
            { "ProjectName": "Shop", "NamespaceName": "Acme", "BuildingDirectory": "../output/", "Templates": [ "Domain", "Shop.Docs" ], "OverrideDestination": "Docs=docs/api" }
            """);
        File.WriteAllText(Path.Combine(specs, "model.yaml"), Model);
        return specs;
    }
}
