namespace SolidOps.Burgr.Essential.Tests;

// Code kept or removed according to the model: "to remove if" conditions on the label, the
// collections and the rules, and loops that write nothing.
[TestClass]
public class ModelConditionTests
{
    private const string Model = """
        burgr-model-version: 1.0.0

        aggregate_roots:
          product:
            properties:
              name:
                is_label: true
              status: $status
              moves: ->stock_move[]
          stock_move:
            properties:
              quantity: int

        enums:
          status:
            values:
              Draft: 0
              Published: 1
        """;

    private const string RulesModel = """
        burgr-model-version: 1.0.0

        aggregate_roots:
          product:
            properties:
              name:
            rules:
              before_add:
                - check_stock
          stock_move:
            properties:
              quantity: int
        """;

    [TestMethod]
    public void OnlyTheCodeMatchingTheLabelIsKept()
    {
        var (product, stockMove) = Generate("""
            #region foreach MODEL[AG]
            class CLASSNAME
            #region to remove if NO_LABEL
            ordered by _LABEL_
            #endregion to remove if NO_LABEL
            #region to remove if LABEL
            ordered by Id
            #endregion to remove if LABEL
            #endregion foreach MODEL
            """);

        StringAssert.Contains(product, "ordered by Name");
        Assert.IsFalse(product.Contains("ordered by Id"), product);
        StringAssert.Contains(stockMove, "ordered by Id");
        Assert.IsFalse(stockMove.Contains("ordered by _LABEL_") || stockMove.Contains("ordered by Name"), stockMove);
    }

    [TestMethod]
    public void OnlyTheCodeMatchingTheCollectionsIsKept()
    {
        var (product, stockMove) = Generate("""
            #region foreach MODEL[AG]
            class CLASSNAME
            #region to remove if NO_COLLECTION
            loaded with its collections
            #endregion to remove if NO_COLLECTION
            #region to remove if COLLECTION
            loaded alone
            #endregion to remove if COLLECTION
            #endregion foreach MODEL
            """);

        StringAssert.Contains(product, "loaded with its collections");
        Assert.IsFalse(product.Contains("loaded alone"), product);
        StringAssert.Contains(stockMove, "loaded alone");
        Assert.IsFalse(stockMove.Contains("loaded with its collections"), stockMove);
    }

    [TestMethod]
    public void OnlyTheCodeMatchingTheRulesIsKept()
    {
        var (product, stockMove) = Generate("""
            #region foreach MODEL[AG]
            #region to remove if NO_RULE
            partial class CLASSNAME
            #endregion to remove if NO_RULE
            #region to remove if RULE
            class CLASSNAME
            #endregion to remove if RULE
            #endregion foreach MODEL
            """, RulesModel);

        StringAssert.Contains(product, "partial class Product");
        Assert.AreEqual(1, product.Split("class Product").Length - 1, product);
        StringAssert.Contains(stockMove, "class StockMove");
        Assert.IsFalse(stockMove.Contains("partial"), stockMove);
    }

    private const string RemoveRulesModel = """
        burgr-model-version: 1.0.0

        aggregate_roots:
          product:
            properties:
              name:
            rules:
              before_add:
                - check_stock
          stock_move:
            properties:
              quantity: int
            rules:
              after_remove:
                - restore_stock
        """;

    [TestMethod]
    public void OnlyTheCodeMatchingTheRemoveRulesIsKept()
    {
        var (product, stockMove) = Generate("""
            #region foreach MODEL[AG]
            class CLASSNAME
            #region to remove if NO_REMOVE_RULE
            loaded before delete
            #endregion to remove if NO_REMOVE_RULE
            #region to remove if REMOVE_RULE
            deleted directly
            #endregion to remove if REMOVE_RULE
            #endregion foreach MODEL
            """, RemoveRulesModel);

        StringAssert.Contains(product, "deleted directly");
        Assert.IsFalse(product.Contains("loaded before delete"), product);
        StringAssert.Contains(stockMove, "loaded before delete");
        Assert.IsFalse(stockMove.Contains("deleted directly"), stockMove);
    }

    private const string ComponentsModel = """
        burgr-model-version: 1.0.0

        aggregate_roots:
          product:
            properties:
              name:
            components:
              list:
                mandatory_right: ReadProducts
              details:
          stock_move:
            properties:
              quantity: int
        """;

    [TestMethod]
    public void AComponentRightIsCheckedWhenDeclaredAndTheLoginOtherwise()
    {
        var (product, stockMove) = Generate("""
            #region foreach MODEL[AG]
            class CLASSNAME
            #region to remove if NOT_LISTCOMPONENT
            list
            #region to remove if NO_LISTCOMPONENT_RIGHT
            list requires _LISTRIGHT_
            #endregion to remove if NO_LISTCOMPONENT_RIGHT
            #region to remove if LISTCOMPONENT_RIGHT
            list requires a login
            #endregion to remove if LISTCOMPONENT_RIGHT
            #region to remove if NOT_DETAILSCOMPONENT
            details
            #region to remove if NO_DETAILSCOMPONENT_RIGHT
            details requires _DETAILSRIGHT_
            #endregion to remove if NO_DETAILSCOMPONENT_RIGHT
            #region to remove if DETAILSCOMPONENT_RIGHT
            details requires a login
            #endregion to remove if DETAILSCOMPONENT_RIGHT
            #endregion to remove if NOT_DETAILSCOMPONENT
            #endregion to remove if NOT_LISTCOMPONENT
            #region to remove if NO_DETAILSCOMPONENT_RIGHT
            outside requires _DETAILSRIGHT_
            #endregion to remove if NO_DETAILSCOMPONENT_RIGHT
            #region to remove if LISTCOMPONENT_RIGHT
            outside requires a login
            #endregion to remove if LISTCOMPONENT_RIGHT
            #endregion foreach MODEL
            """, ComponentsModel);

        StringAssert.Contains(product, "list requires ReadProducts");
        StringAssert.Contains(product, "details requires a login");
        Assert.IsFalse(product.Contains("list requires a login") || product.Contains("_RIGHT") || product.Contains("RIGHT_"), product);
        Assert.IsFalse(product.Contains("outside"), product);
        Assert.IsFalse(stockMove.Contains("list") || stockMove.Contains("details") || stockMove.Contains("outside"), stockMove);
    }

    private const string CommentedModel = """
        burgr-model-version: 1.0.0

        aggregate_roots:
          product:
            properties:
              name: # shown in the lists
              weight: int # in grams
              stock: int
            rules:
              before_add:
                - check_stock # stock > 0 && weight != 0
              before_update:
                - check_stock
          stock_move:
            properties:
              quantity: int
        """;

    [TestMethod]
    public void ADescriptionRegionOpeningAnIndentedIterationLeavesNoBlankLine()
    {
        var (product, _) = Generate("""
            #region foreach MODEL[AG]
            class CLASSNAME
            {
                #region foreach PROPERTY
            #region to remove if NO_DESCRIPTION
                // _DESCRIPTION_
            #endregion to remove if NO_DESCRIPTION
                int _PROPERTYNAME_;
            #endregion foreach PROPERTY
            }
            #endregion foreach MODEL
            """, CommentedModel);

        StringAssert.Contains(product, "{\r\n    // shown in the lists\r\n    int Name;\r\n    // in grams\r\n    int Weight;\r\n    int Stock;\r\n}");
    }

    [TestMethod]
    public void TheCommentOfAPropertyOrARuleIsItsDescription()
    {
        var (product, _) = Generate("""
            #region foreach MODEL[AG]
            class CLASSNAME
            #region foreach PROPERTY
            #region to remove if NO_DESCRIPTION
            // _DESCRIPTION_
            #endregion to remove if NO_DESCRIPTION
            #region to remove if DESCRIPTION
            // undescribed
            #endregion to remove if DESCRIPTION
            property _PROPERTYNAME_
            documented [_DESCRIPTION_]
            #endregion foreach PROPERTY
            #region foreach RULE
            #region to remove if NO_DESCRIPTION
            // _DESCRIPTION_
            #endregion to remove if NO_DESCRIPTION
            rule _RULE_
            #endregion foreach RULE
            #endregion foreach MODEL
            """, CommentedModel);

        StringAssert.Contains(product, "// shown in the lists\r\nproperty Name");
        StringAssert.Contains(product, "// in grams\r\nproperty Weight");
        StringAssert.Contains(product, "// undescribed\r\nproperty Stock");
        StringAssert.Contains(product, "// stock > 0 && weight != 0\r\nrule CheckStock");
        StringAssert.Contains(product, "documented [in grams]");
        StringAssert.Contains(product, "documented []");
        Assert.IsFalse(product.Contains("DESCRIPTION", StringComparison.Ordinal), product);
    }

    [TestMethod]
    public void ARemovedRegionLeavesTheSameCodeElsewhere()
    {
        var (_, stockMove) = Generate("""
            #region foreach MODEL[AG]
            class CLASSNAME
            #region to remove if NO_LABEL
            load();
            #endregion to remove if NO_LABEL
            load();
            #endregion foreach MODEL
            """);

        StringAssert.Contains(stockMove, "load();");
    }

    [TestMethod]
    public void AnIndentedLoopWritingNothingLeavesNoBlankLine()
    {
        var (product, stockMove) = Generate("""
            #region foreach MODEL[AG]
            class CLASSNAME
            {
                int Id;
                #region foreach PROPERTY[E][NO][NAR]
                _ENUMTYPE_ _PROPERTYNAME_;
            #endregion foreach PROPERTY
            }
            #endregion foreach MODEL
            """);

        StringAssert.Contains(product, "    int Id;\r\n    Status Status;\r\n}");
        StringAssert.Contains(stockMove, "    int Id;\r\n}");
    }

    [TestMethod]
    public void AUsingWrittenByEachIterationOfALoopIsKeptOnce()
    {
        var (product, _) = Generate("""
            #region foreach MODEL[AG]
            #region foreach PROPERTY[NO][NAR]
            using Shop.Things;
            #endregion foreach PROPERTY
            class CLASSNAME
            #endregion foreach MODEL
            """);

        Assert.AreEqual(1, product.Split("using Shop.Things;").Length - 1, product);
    }

    private static (string Product, string StockMove) Generate(string template, string model = Model)
    {
        string product = null!;
        string stockMove = null!;
        DeterminismTests.InWorkDirectory(work =>
        {
            var templates = FrameworkFileTests.CopyMiniTemplates(work);
            var manifest = Path.Combine(templates, "burgr-templates.json");
            File.WriteAllText(manifest, File.ReadAllText(manifest).Replace("\"calculated_properties\"", "\"calculated_properties\", \"rules\", \"rights\", \"ui_components\""));
            File.WriteAllText(Path.Combine(templates, "Domain", "Condition.cs.tpl"), template);
            File.AppendAllText(Path.Combine(templates, "Domain", "burgr.yaml"), """

                  condition:
                    source: Condition.cs.tpl
                    file_suffix: Condition.cs
                    destination_suffix: Domain
                    destination_language: CS
                    is_generate_per_model_description: true

                """);
            var specs = Path.Combine(work, "specs");
            Directory.CreateDirectory(specs);
            File.WriteAllText(Path.Combine(specs, "burgr.json"), FrameworkFileTests.MinimalConfig);
            File.WriteAllText(Path.Combine(specs, "model.yaml"), model);

            DeterminismTests.RunBurgr(specs, "--scaffold", "--templateSpecDirectory=" + templates);

            var domain = Path.Combine(work, "output", "Shop", "Domain");
            product = File.ReadAllText(Path.Combine(domain, "ProductCondition.cs"));
            stockMove = File.ReadAllText(Path.Combine(domain, "StockMoveCondition.cs"));
        });
        return (product, stockMove);
    }
}
