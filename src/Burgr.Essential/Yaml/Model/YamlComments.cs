using YamlDotNet.Core;
using YamlDotNet.Core.Events;

namespace SolidOps.Burgr.Essential.Yaml.Model;

// The comment at the end of a line of the model ("speed: int # in thousands of km/h") describes
// what that line declares: a property or a rule. A comment on a line of its own describes
// nothing. The comments reach the templates through _DESCRIPTION_.
public static class YamlComments
{
    private static readonly string[] ObjectSections = ["aggregate_roots", "entities", "transients", "value_objects", "events"];

    // The end-of-line comments of a YAML document, by the path of the node written on their line:
    // the keys from the root, and the value for a sequence item.
    public static List<(string[] Path, string Text)> Read(string yaml)
    {
        var comments = new List<(string[] Path, string Text)>();
        var pathByLine = new Dictionary<long, string[]>();
        var stack = new Stack<Node>();
        var parser = new Parser(new Scanner(new StringReader(yaml), skipComments: false));

        while (parser.MoveNext())
        {
            switch (parser.Current)
            {
                case Scalar scalar when stack.Count > 0:
                    var node = stack.Peek();
                    if (node.IsMapping && node.ExpectingKey)
                    {
                        node.Key = scalar.Value;
                        node.ExpectingKey = false;
                        pathByLine[scalar.Start.Line] = [.. node.Path, scalar.Value];
                    }
                    else if (node.IsMapping)
                    {
                        node.ExpectingKey = true;
                        pathByLine[scalar.Start.Line] = [.. node.Path, node.Key];
                    }
                    else
                    {
                        pathByLine[scalar.Start.Line] = [.. node.Path, scalar.Value];
                    }
                    break;
                case MappingStart or SequenceStart:
                    string[] path = [];
                    if (stack.Count > 0)
                    {
                        var parent = stack.Peek();
                        if (parent.IsMapping)
                        {
                            path = [.. parent.Path, parent.Key];
                            parent.ExpectingKey = true;
                        }
                        else
                        {
                            path = [.. parent.Path, (parent.Index++).ToString(System.Globalization.CultureInfo.InvariantCulture)];
                        }
                    }
                    stack.Push(new Node { Path = path, IsMapping = parser.Current is MappingStart, ExpectingKey = true });
                    break;
                case MappingEnd or SequenceEnd:
                    stack.Pop();
                    break;
                case Comment comment when comment.IsInline && pathByLine.TryGetValue(comment.Start.Line, out var commented):
                    var text = comment.Value.Trim();
                    if (text.Length > 0)
                    {
                        comments.Add((commented, text));
                    }
                    break;
            }
        }

        return comments;
    }

    // Puts the comments of properties and rules on the objects of the model that declare them.
    public static void Attach(YamlModelContentV1 content, List<(string[] Path, string Text)> comments)
    {
        foreach (var (path, text) in comments)
        {
            if (path.Length < 4 || !ObjectSections.Contains(path[0]))
            {
                continue;
            }

            var @object = Find(content, path[0], path[1]);
            if (@object == null)
            {
                continue;
            }

            if (path.Length == 4 && path[2] == "properties")
            {
                @object.PropertyComments[path[3]] = text;
            }
            else if (path.Length == 5 && path[2] == "rules")
            {
                // A rule run at several moments may be commented once, or the same way each time.
                var rule = path[4];
                if (@object.RuleComments.TryGetValue(rule, out var existing) && existing != text)
                {
                    throw new Exception($"rule {rule} of {path[1]} has two different comments: \"{existing}\" and \"{text}\"");
                }
                @object.RuleComments[rule] = text;
            }
        }
    }

    private static BaseObject Find(YamlModelContentV1 content, string section, string name)
    {
        return section switch
        {
            "aggregate_roots" => content.aggregate_roots?.GetValueOrDefault(name),
            "entities" => content.entities?.GetValueOrDefault(name),
            "transients" => content.transients?.GetValueOrDefault(name),
            "value_objects" => content.value_objects?.GetValueOrDefault(name),
            "events" => content.events?.GetValueOrDefault(name),
            _ => null,
        };
    }

    private sealed class Node
    {
        public string[] Path { get; init; }
        public bool IsMapping { get; init; }
        public bool ExpectingKey { get; set; }
        public string Key { get; set; }
        public int Index { get; set; }
    }
}
