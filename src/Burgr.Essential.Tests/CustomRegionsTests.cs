using SolidOps.Burgr.Core;

namespace SolidOps.Burgr.Essential.Tests;

// #region Custom NAME … #endregion Custom NAME: hand-written code that --rewrite keeps in a
// scaffolded file, found by its name.
[TestClass]
public class CustomRegionsTests
{
    private static readonly string Service = Lines(
        "public class Service",
        "{",
        "    #region Custom CheckName",
        "    private bool CheckName() => true;",
        "    #endregion Custom CheckName",
        "",
        "    #region Custom CheckSize",
        "    #endregion Custom CheckSize",
        "}");

    [TestMethod]
    public void RegionsAreReadInOrderWithTheirBodyAsWritten()
    {
        var regions = CustomRegions.Parse(Service);

        CollectionAssert.AreEqual(new[] { "CheckName", "CheckSize" }, regions.Select(r => r.Name).ToArray());
        Assert.AreEqual("    private bool CheckName() => true;\r\n", regions[0].Body);
        Assert.AreEqual("", regions[1].Body);
        Assert.AreEqual(Lines("    #region Custom CheckName", "    private bool CheckName() => true;", "    #endregion Custom CheckName"), regions[0].Text);
    }

    [TestMethod]
    public void TheNameIsTheRestOfTheMarkerLine()
    {
        var regions = CustomRegions.Parse("#region Custom  Check Name \t\n#endregion Custom Check Name\n");

        Assert.AreEqual("Check Name", regions.Single().Name);
    }

    [TestMethod]
    public void OnlyCustomRegionsCount()
    {
        var content = Lines(
            "#region Custom Rules",
            "#region Helpers",
            "#endregion Helpers",
            "#endregion Custom Rules",
            "#region CustomRules",
            "#region custom Rules",
            "#region foreach MODEL",
            "#endregion foreach MODEL");

        Assert.AreEqual("Rules", CustomRegions.Parse(content).Single().Name);
        Assert.AreEqual(Lines("#region Helpers", "#endregion Helpers"), CustomRegions.Parse(content).Single().Body);
        Assert.IsTrue(CustomRegions.Has(content));
        Assert.IsFalse(CustomRegions.Has(Lines("#region CustomRules", "#region custom Rules", "#endregion custom Rules")));
        Assert.IsTrue(CustomRegions.Has("    #endregion Custom Rules"));
    }

    [TestMethod]
    [DataRow("#region Custom A|x", "line 1: #region Custom A without its #endregion Custom A")]
    [DataRow("x|#endregion Custom A", "line 2: #endregion Custom A without its #region Custom A")]
    [DataRow("#region Custom A|#endregion Custom B", "line 2: #endregion Custom B closes #region Custom A (line 1)")]
    [DataRow("#region Custom A|#region Custom B|#endregion Custom B|#endregion Custom A", "line 2: #region Custom B inside #region Custom A (line 1): custom regions do not nest")]
    [DataRow("#region Custom A|#endregion Custom A|#region Custom A|#endregion Custom A", "line 3: #region Custom A appears twice: the name of a custom region is unique in its file")]
    [DataRow("#region Custom |#endregion Custom", "line 1: #region Custom without a name")]
    [DataRow("#region Custom A|#endregion Custom", "line 2: #endregion Custom without a name")]
    public void AMalformedRegionIsRefusedWithItsLine(string content, string message)
    {
        var exception = Assert.ThrowsExactly<CustomRegionException>(() => CustomRegions.Parse(Lines(content.Split('|'))));

        Assert.AreEqual(message, exception.Message);
    }

    [TestMethod]
    public void TheSkeletonEmptiesTheBodiesAndKeepsTheRest()
    {
        var filled = Service.Replace("    #endregion Custom CheckSize", "    private bool CheckSize() => false;\r\n    #endregion Custom CheckSize");
        var expected = Lines(
            "public class Service",
            "{",
            "    #region Custom CheckName",
            "    #endregion Custom CheckName",
            "",
            "    #region Custom CheckSize",
            "    #endregion Custom CheckSize",
            "}");

        Assert.AreEqual(expected, CustomRegions.Skeleton(Service));
        Assert.AreEqual(expected, CustomRegions.Skeleton(filled));
        Assert.AreNotEqual(expected, CustomRegions.Skeleton(filled.Replace("public class", "internal class")));
        Assert.AreEqual("no region\n", CustomRegions.Skeleton("no region\n"));
    }

    // the hand-written body is kept byte for byte, its indentation and line endings included
    [TestMethod]
    public void MergeKeepsTheBodiesByNameAndWritesNewRegionsWithTheirDefaultBody()
    {
        var existing = CustomRegions.Parse(Lines(
            "#region Custom CheckSize",
            "\tprivate bool CheckSize() => Size < 10;",
            "#endregion Custom CheckSize",
            "#region Custom CheckName") + "  // by hand\n" + Lines(
            "#endregion Custom CheckName"));
        var generated = Lines(
            "public sealed class Service",
            "{",
            "    #region Custom CheckName",
            "    private bool CheckName() => true;",
            "    #endregion Custom CheckName",
            "    #region Custom CheckSize",
            "    private bool CheckSize() => true;",
            "    #endregion Custom CheckSize",
            "    #region Custom CheckCode",
            "    private bool CheckCode() => true;",
            "    #endregion Custom CheckCode",
            "}");

        var merge = CustomRegions.Merge(generated, existing);

        Assert.AreEqual(Lines(
            "public sealed class Service",
            "{",
            "    #region Custom CheckName") + "  // by hand\n" + Lines(
            "    #endregion Custom CheckName",
            "    #region Custom CheckSize",
            "\tprivate bool CheckSize() => Size < 10;",
            "    #endregion Custom CheckSize",
            "    #region Custom CheckCode",
            "    private bool CheckCode() => true;",
            "    #endregion Custom CheckCode",
            "}"), merge.Content);
        Assert.AreEqual(0, merge.Orphans.Count);
    }

    [TestMethod]
    public void ARegionTheGeneratedContentNoLongerHasIsAnOrphanThatCanBeAppended()
    {
        var existing = CustomRegions.Parse(Service.Replace("    #endregion Custom CheckSize", "    private bool CheckSize() => false;\r\n    #endregion Custom CheckSize"));
        var generated = Lines(
            "public class Service",
            "{",
            "    #region Custom CheckName",
            "    #endregion Custom CheckName",
            "}");

        var merge = CustomRegions.Merge(generated, existing);

        Assert.AreEqual("CheckSize", merge.Orphans.Single().Name);
        Assert.AreEqual(Lines(
            "public class Service",
            "{",
            "    #region Custom CheckName",
            "    private bool CheckName() => true;",
            "    #endregion Custom CheckName",
            "}",
            "    #region Custom CheckSize",
            "    private bool CheckSize() => false;",
            "    #endregion Custom CheckSize"), CustomRegions.AppendOrphans(merge.Content, merge.Orphans));
        Assert.AreEqual("}\r\n#region Custom A\r\n#endregion Custom A\r\n", CustomRegions.AppendOrphans("}", CustomRegions.Parse(Lines("#region Custom A", "#endregion Custom A"))));
    }

    [TestMethod]
    public void GenerationKeepsTheDefaultBodyWithoutItsMarkerLines()
    {
        Assert.AreEqual(Lines(
            "public class Service",
            "{",
            "    private bool CheckName() => true;",
            "",
            "}"), CustomRegions.RemoveMarkerLines(Service));
        Assert.AreEqual("x\n", CustomRegions.RemoveMarkerLines("#region Custom A\nx\n#endregion Custom A"));
    }

    private static string Lines(params string[] lines)
    {
        return string.Concat(lines.Select(l => l + "\r\n"));
    }
}
