using SolidOps.Burgr.Essential.Yaml.Model;

namespace SolidOps.Burgr.Essential.Tests;

// The end-of-line comments of the model describe the property or the rule of their line.
[TestClass]
public class YamlCommentsTests
{
    private const string Model = """
        aggregate_roots:
          mission:
            # a comment on a line of its own describes nothing
            properties:
              name: # shown in the lists
                is_label: true # an option, not a property
              passengers: int # people on board
              duration: =int # in hours
              distance: int? # in millions of km
              crew: int
            rules:
              before_add:
                - assert_capacity_is_ok # passengers <= spaceship.capacity
                - assert_route_is_ok
              before_update:
                - assert_capacity_is_ok
                - assert_route_is_ok # from != to
        enums:
          status: # not an object
            values:
              Draft: 0 # not a property
        """;

    [TestMethod]
    public void TheCommentOfAPropertyLineDescribesIt()
    {
        var mission = Attach(Model).aggregate_roots["mission"];

        Assert.AreEqual("shown in the lists", mission.PropertyComments["name"]);
        Assert.AreEqual("people on board", mission.PropertyComments["passengers"]);
        Assert.AreEqual("in hours", mission.PropertyComments["duration"]);
        Assert.AreEqual("in millions of km", mission.PropertyComments["distance"]);
        Assert.IsFalse(mission.PropertyComments.ContainsKey("crew"));
        Assert.HasCount(4, mission.PropertyComments);
    }

    [TestMethod]
    public void TheCommentOfARuleLineDescribesIt()
    {
        var mission = Attach(Model).aggregate_roots["mission"];

        Assert.AreEqual("passengers <= spaceship.capacity", mission.RuleComments["assert_capacity_is_ok"]);
        Assert.AreEqual("from != to", mission.RuleComments["assert_route_is_ok"]);
    }

    [TestMethod]
    public void ARuleCommentedDifferentlyAtTwoMomentsIsRefused()
    {
        var exception = Assert.ThrowsExactly<Exception>(() => Attach("""
            aggregate_roots:
              mission:
                rules:
                  before_add:
                    - assert_route_is_ok # from != to
                  before_update:
                    - assert_route_is_ok # to != from
            """));

        StringAssert.Contains(exception.Message, "assert_route_is_ok");
    }

    [TestMethod]
    public void ARuleCommentedTheSameWayAtTwoMomentsIsAccepted()
    {
        var mission = Attach("""
            aggregate_roots:
              mission:
                rules:
                  before_add:
                    - assert_route_is_ok # from != to
                  before_update:
                    - assert_route_is_ok # from != to
            """).aggregate_roots["mission"];

        Assert.AreEqual("from != to", mission.RuleComments["assert_route_is_ok"]);
    }

    private static YamlModelContentV1 Attach(string yaml)
    {
        var content = new YamlDotNet.Serialization.Deserializer().Deserialize<YamlModelContentV1>(yaml);
        YamlComments.Attach(content, YamlComments.Read(yaml));
        return content;
    }
}
