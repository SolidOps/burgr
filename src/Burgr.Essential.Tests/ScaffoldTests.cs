using System.Text.RegularExpressions;

namespace SolidOps.Burgr.Essential.Tests;

// --scaffold: files written once under their plain name, without region markers, then
// never rewritten nor deleted. The code is the generated one.
[TestClass]
public class ScaffoldTests
{
    private const string Model = """
        burgr-model-version: 1.0.0

        aggregate_roots:
          product:
            properties:
              name:
                field_size: 50
            api:
              get:
        """;
    private const string CategoryModel = """

          category:
            properties:
              label:
                field_size: 50
            api:
              get:
        """;
    private const string EntityTemplate = """
        namespace _MODULE_NAMESPACE_.Domain;

        public abstract class Entity
        {
            public Guid Id { get; set; }
        }
        """;
    private const string ValidatorTemplate = """
        #region foreach MODEL[AG]
        namespace _MODULE_NAMESPACE_.Domain.Validators;

        public class CLASSNAMEValidator
        {
        }
        #endregion foreach MODEL
        """;

    private static readonly Regex Marker = new(@"^\s*(//|--|'|<!--) ?[A-Za-z]+ (\[[A-Za-z]+\])*\s*(-->)?$");

    // Each sample scaffolded from scratch gives back its committed generated and framework
    // files, under their plain name, without the marker lines.
    [TestMethod]
    [DataRow("2. User management API", "Onion")]
    [DataRow("3. Mini API", "Mini")]
    public void SampleScaffoldingWritesTheGeneratedCodeUnderPlainNames(string sample, string templateSet)
    {
        DeterminismTests.InWorkDirectory(work =>
        {
            DeterminismTests.CopyDirectory(Path.Combine(DeterminismTests.GetMetadata("SamplesDirectory"), sample), work);
            var generated = Directory.GetFiles(work, "*.g.*", SearchOption.AllDirectories)
                .Concat(Directory.GetFiles(work, "*.f.*", SearchOption.AllDirectories))
                .Where(f => !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar) && !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar))
                .ToDictionary(f => f, File.ReadAllText);
            Assert.AreNotEqual(0, generated.Count);
            foreach (var file in generated.Keys)
            {
                File.Delete(file);
            }

            // a hand-written part of a partial class takes the plain name of its generated part
            var handWritten = generated.Keys.Select(PlainName).Where(File.Exists).ToDictionary(f => f, File.ReadAllText);

            var output = DeterminismTests.RunBurgr(Path.Combine(work, "specs"), "--scaffold",
                "--templateSpecDirectory=" + Path.Combine(DeterminismTests.GetMetadata("TemplatesDirectory"), templateSet, "templates"));

            foreach (var (file, content) in handWritten)
            {
                Assert.AreEqual(content, File.ReadAllText(file), $"{file} rewritten");
                StringAssert.Contains(output, "Skip existing file " + file);
            }
            foreach (var (file, content) in generated.Where(g => !handWritten.ContainsKey(PlainName(g.Key))))
            {
                var plain = PlainName(file);
                Assert.IsTrue(File.Exists(plain), $"{plain} not scaffolded");
                Assert.IsFalse(File.Exists(file), $"{file} written with its suffix");
                var scaffolded = File.ReadAllText(plain);
                Assert.IsFalse(scaffolded.Split("\r\n").Any(Marker.IsMatch), $"{plain} has a region marker");
                CollectionAssert.AreEqual(CodeLines(content).Where(l => !Marker.IsMatch(l)).ToList(), CodeLines(scaffolded).ToList(), plain);
            }
        });
    }

    [TestMethod]
    public void FrameworkAndPerModelFilesAreScaffoldedWithoutSuffix()
    {
        DeterminismTests.InWorkDirectory(work =>
        {
            var templates = CopyTemplates(work);
            var specs = WriteSpecs(work, Model);

            var output = DeterminismTests.RunBurgr(specs, "--scaffold", "--templateSpecDirectory=" + templates);

            var domain = Path.Combine(work, "output", "Shop", "Domain");
            Assert.IsTrue(File.Exists(Path.Combine(domain, "ShopModel.cs")));
            Assert.IsTrue(File.Exists(Path.Combine(domain, "Entity.cs")));
            Assert.IsTrue(File.Exists(Path.Combine(domain, "Validators", "ProductValidator.cs")));
            Assert.AreEqual(0, Directory.GetFiles(Path.Combine(work, "output"), "*.g.*", SearchOption.AllDirectories).Length);
            Assert.AreEqual(0, Directory.GetFiles(Path.Combine(work, "output"), "*.f.*", SearchOption.AllDirectories).Length);
            StringAssert.Contains(output, "Create file");
            Assert.IsFalse(output.Contains("generated file"), output);
        });
    }

    [TestMethod]
    public void SecondScaffoldingOnlyAddsNewFiles()
    {
        DeterminismTests.InWorkDirectory(work =>
        {
            var templates = CopyTemplates(work);
            var specs = WriteSpecs(work, Model);
            DeterminismTests.RunBurgr(specs, "--scaffold", "--templateSpecDirectory=" + templates);

            var domain = Path.Combine(work, "output", "Shop", "Domain");
            var validators = Path.Combine(domain, "Validators");
            File.WriteAllText(Path.Combine(domain, "ShopModel.cs"), "edited by hand");
            File.WriteAllText(Path.Combine(domain, "Entity.cs"), "edited by hand");
            File.WriteAllText(Path.Combine(validators, "Rules.cs"), "hand-written");
            File.AppendAllText(Path.Combine(specs, "model.yaml"), CategoryModel);

            var output = DeterminismTests.RunBurgr(specs, "/scaffold:true", "--templateSpecDirectory=" + templates);

            Assert.AreEqual("edited by hand", File.ReadAllText(Path.Combine(domain, "ShopModel.cs")));
            Assert.AreEqual("edited by hand", File.ReadAllText(Path.Combine(domain, "Entity.cs")));
            Assert.AreEqual("hand-written", File.ReadAllText(Path.Combine(validators, "Rules.cs")));
            Assert.IsTrue(File.Exists(Path.Combine(validators, "ProductValidator.cs")));
            StringAssert.Contains(File.ReadAllText(Path.Combine(validators, "CategoryValidator.cs")), "public class CategoryValidator");
            StringAssert.Contains(output, "Skip existing file " + Path.Combine(domain, "ShopModel.cs"));
            StringAssert.Contains(output, "existing file(s) skipped");
            Assert.IsFalse(output.Contains("Delete"), output);
        });
    }

    [TestMethod]
    public void TwoTemplatesWritingTheSameFileAreRefused()
    {
        DeterminismTests.InWorkDirectory(work =>
        {
            var templates = FrameworkFileTests.CopyMiniTemplates(work);
            // ShopModel.g.cs and ShopModel.f.cs once generated, both ShopModel.cs once scaffolded
            FrameworkFileTests.AddFrameworkTemplate(templates, "shop_model", "ShopModel.cs", EntityTemplate);
            var specs = WriteSpecs(work, Model);
            DeterminismTests.RunBurgr(specs, "--templateSpecDirectory=" + templates);

            var (_, output) = DeterminismTests.StartBurgr(specs, "--scaffold", "--templateSpecDirectory=" + templates);

            StringAssert.Contains(output, "to the same file");
            Assert.IsFalse(File.Exists(Path.Combine(work, "output", "Shop", "Domain", "ShopModel.cs")));
        });
    }

    [TestMethod]
    public void ScaffoldingWithTheHarnessIsRefused()
    {
        DeterminismTests.InWorkDirectory(work =>
        {
            var templates = FrameworkFileTests.CopyMiniTemplates(work);
            var specs = WriteSpecs(work, Model);

            var (_, output) = DeterminismTests.StartBurgr(specs, "--scaffold", "--harness=" + work, "--templateSpecDirectory=" + templates);

            StringAssert.Contains(output, "--scaffold and --harness cannot be used together");
            Assert.IsFalse(Directory.Exists(Path.Combine(work, "output")));
        });
    }

    [TestMethod]
    public void ScaffoldValueOtherThanABooleanIsRefused()
    {
        DeterminismTests.InWorkDirectory(work =>
        {
            var templates = FrameworkFileTests.CopyMiniTemplates(work);
            var specs = WriteSpecs(work, Model);

            var (_, output) = DeterminismTests.StartBurgr(specs, "--scaffold=yes", "--templateSpecDirectory=" + templates);

            StringAssert.Contains(output, "--scaffold takes no value, or true / false");
        });
    }

    private static string PlainName(string generatedFile)
    {
        return Regex.Replace(generatedFile, @"\.[gf](\.[^.\\/]+)$", "$1");
    }

    private static IEnumerable<string> CodeLines(string content)
    {
        return content.Split("\r\n").Where(l => l.Trim().Length > 0);
    }

    private static string CopyTemplates(string work)
    {
        var templates = FrameworkFileTests.CopyMiniTemplates(work);
        FrameworkFileTests.AddFrameworkTemplate(templates, "entity", "Entity.cs", EntityTemplate);
        File.WriteAllText(Path.Combine(templates, "Domain", "Validator.cs.tpl"), ValidatorTemplate);
        File.AppendAllText(Path.Combine(templates, "Domain", "burgr.yaml"), """

              validator:
                source: Validator.cs.tpl
                file_suffix: Validator.cs
                destination_suffix: Domain|Validators
                destination_language: CS
                is_generate_per_model_description: true

            """);
        return templates;
    }

    private static string WriteSpecs(string work, string model)
    {
        var specs = Path.Combine(work, "specs");
        Directory.CreateDirectory(specs);
        File.WriteAllText(Path.Combine(specs, "burgr.json"), FrameworkFileTests.MinimalConfig);
        File.WriteAllText(Path.Combine(specs, "model.yaml"), model);
        return specs;
    }
}
