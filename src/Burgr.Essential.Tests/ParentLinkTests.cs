using SolidOps.Burgr.Core;
using System.Text.Json.Nodes;

namespace SolidOps.Burgr.Essential.Tests;

// A list navigation (->child[]) marks the child as a list element (model [CH]) and the child's
// reference to the parent as its parent link (property [PL]); back_link_navigation picks the
// link among several references to the parent.
[TestClass]
public class ParentLinkTests
{
    private const string Model = """
        burgr-model-version: 1.0.0

        aggregate_roots:
          supplier:
            properties:
              name:
          shop:
            properties:
              name:
              products: ->product[]
              openings: ->shop_opening[]
              outgoing_transfers:
                type: "->transfer[]"
                back_link_navigation: from_shop
          transfer:
            properties:
              from_shop: shop
              to_shop: shop
          shop_opening:
            key: [shop, day]
            properties:
              shop: shop
              day: datetime

        entities:
          product:
            properties:
              shop: shop
              supplier: supplier
              name:
        """;
    private const string Template = """
        #region foreach MODEL[AG][EN][CH]
        element CLASSNAME
        #endregion foreach MODEL
        #region foreach MODEL[AG][EN]
        #region foreach PROPERTY[M][NO][NAR][PL]
        link CLASSNAME._SIMPLE__PROPERTYNAME_
        #endregion foreach PROPERTY
        #region foreach PROPERTY[M][NO][NAR][NPL]
        other CLASSNAME._SIMPLE__PROPERTYNAME_
        #endregion foreach PROPERTY
        #endregion foreach MODEL
        """;

    [TestMethod]
    public void TheElementsOfAListNavigationAreMarked()
    {
        var output = Generate();

        StringAssert.Contains(output, "element Product");
        StringAssert.Contains(output, "element ShopOpening");
        StringAssert.Contains(output, "element Transfer");
        Assert.IsFalse(output.Contains("element Shop\n") || output.Contains("element Supplier"), output);
    }

    [TestMethod]
    public void TheReferenceToTheParentIsTheParentLink()
    {
        var output = Generate();

        StringAssert.Contains(output, "link Product.ShopId");
        StringAssert.Contains(output, "other Product.SupplierId");
        StringAssert.Contains(output, "link ShopOpening.ShopId");
    }

    [TestMethod]
    public void BackLinkNavigationPicksTheParentLink()
    {
        var output = Generate();

        StringAssert.Contains(output, "link Transfer.FromShopId");
        StringAssert.Contains(output, "other Transfer.ToShopId");
    }

    private static string Generate()
    {
        string? output = null;
        DeterminismTests.InWorkDirectory(work =>
        {
            var templates = FrameworkFileTests.CopyMiniTemplates(work);
            File.WriteAllText(Path.Combine(templates, "Domain", "Links.txt.tpl"), Template);
            File.AppendAllText(Path.Combine(templates, "Domain", "burgr.yaml"), """

                  links:
                    source: Links.txt.tpl
                    file_suffix: CLASSNAMELinks.txt
                    destination_suffix: Links
                    destination_language: CS
                    is_generate_per_model_description: true

                """);
            var manifestPath = Path.Combine(templates, TemplateManifest.FileName);
            var manifest = JsonNode.Parse(File.ReadAllText(manifestPath))!.AsObject();
            manifest["SupportedFeatures"]!.AsArray().Add("composite_keys");
            manifest["SupportedFeatures"]!.AsArray().Add("entities");
            File.WriteAllText(manifestPath, manifest.ToJsonString());

            var specs = Path.Combine(work, "specs");
            Directory.CreateDirectory(specs);
            File.WriteAllText(Path.Combine(specs, "burgr.json"), FrameworkFileTests.MinimalConfig);
            File.WriteAllText(Path.Combine(specs, "model.yaml"), Model);

            DeterminismTests.RunBurgr(specs, "--scaffold", "--templateSpecDirectory=" + templates);

            output = string.Join("\n", Directory.GetFiles(Path.Combine(work, "output", "Shop", "Links"), "*.txt")
                .Select(File.ReadAllText)).Replace("\r\n", "\n");
        });
        return output!;
    }
}
