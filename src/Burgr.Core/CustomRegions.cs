using System.Text;
using System.Text.RegularExpressions;

namespace SolidOps.Burgr.Core
{
    public sealed record CustomRegion(string Name, string Body, string Text);

    public sealed record CustomRegionMerge(string Content, IReadOnlyList<CustomRegion> Orphans);

    public class CustomRegionException(string message) : Exception(message);

    // Code written by hand in a scaffolded C# file, between #region Custom NAME and
    // #endregion Custom NAME: --rewrite takes the rest of the file from the templates and keeps
    // the body of each region, found by its name. The template writes the default body.
    public static class CustomRegions
    {
        public const string Identifier = "Custom";

        private static readonly Regex AnyMarker = new(@"^[ \t]*#(end)?region " + Identifier + @"(?![^ \t\r\n])", RegexOptions.Multiline);
        private static readonly Regex Marker = new(@"^[ \t]*#(?<end>end)?region " + Identifier + @"(?:[ \t]+(?<name>.*?))?[ \t]*$");

        public static bool Has(string content)
        {
            return AnyMarker.IsMatch(content);
        }

        public static IReadOnlyList<CustomRegion> Parse(string content)
        {
            return Locate(content)
                .Select(r => new CustomRegion(r.Name, content[r.BodyStart..r.BodyEnd], content[r.Start..r.End]))
                .ToList();
        }

        // the content with each body emptied: what is left to compare once the hand-written code is out
        public static string Skeleton(string content)
        {
            var builder = new StringBuilder(content.Length);
            int index = 0;
            foreach (var region in Locate(content))
            {
                builder.Append(content, index, region.BodyStart - index);
                index = region.BodyEnd;
            }
            return builder.Append(content, index, content.Length - index).ToString();
        }

        // Each region of the generated content takes the body of the existing region of the same
        // name; a new region keeps its default body. Orphans: existing regions the generated
        // content no longer has.
        public static CustomRegionMerge Merge(string generated, IReadOnlyList<CustomRegion> existing)
        {
            var bodies = existing.ToDictionary(r => r.Name, r => r.Body, StringComparer.Ordinal);
            var regions = Locate(generated);
            var builder = new StringBuilder(generated.Length);
            int index = 0;
            foreach (var region in regions)
            {
                builder.Append(generated, index, region.BodyStart - index);
                builder.Append(bodies.TryGetValue(region.Name, out var body) ? body : generated[region.BodyStart..region.BodyEnd]);
                index = region.BodyEnd;
            }
            builder.Append(generated, index, generated.Length - index);

            var names = regions.Select(r => r.Name).ToHashSet(StringComparer.Ordinal);
            return new CustomRegionMerge(builder.ToString(), existing.Where(r => !names.Contains(r.Name)).ToList());
        }

        public static string AppendOrphans(string content, IReadOnlyList<CustomRegion> orphans)
        {
            var builder = new StringBuilder(content);
            foreach (var orphan in orphans)
            {
                if (builder.Length > 0 && builder[^1] != '\n')
                {
                    builder.Append(Utilities.SingleNewLine);
                }
                builder.Append(orphan.Text);
            }
            return builder.ToString();
        }

        // generation: the default body stays, its marker lines go whole
        public static string RemoveMarkerLines(string content)
        {
            var builder = new StringBuilder(content.Length);
            int index = 0;
            foreach (var region in Locate(content))
            {
                builder.Append(content, index, region.Start - index);
                builder.Append(content, region.BodyStart, region.BodyEnd - region.BodyStart);
                index = region.End;
            }
            return builder.Append(content, index, content.Length - index).ToString();
        }

        private readonly record struct Located(string Name, int Start, int BodyStart, int BodyEnd, int End);

        private static List<Located> Locate(string content)
        {
            var regions = new List<Located>();
            var names = new HashSet<string>(StringComparer.Ordinal);
            string openName = null;
            int openStart = 0, openBodyStart = 0, openLine = 0;
            int lineStart = 0, lineNumber = 0;
            while (lineStart < content.Length)
            {
                lineNumber++;
                int newLine = content.IndexOf('\n', lineStart);
                int lineEnd = newLine < 0 ? content.Length : newLine + 1;
                var match = Marker.Match(content[lineStart..lineEnd].TrimEnd('\r', '\n'));
                if (match.Success)
                {
                    var name = match.Groups["name"].Value;
                    if (!match.Groups["end"].Success)
                    {
                        if (name.Length == 0)
                        {
                            throw Error(lineNumber, "#region Custom without a name");
                        }
                        if (openName != null)
                        {
                            throw Error(lineNumber, $"#region Custom {name} inside #region Custom {openName} (line {openLine}): custom regions do not nest");
                        }
                        if (!names.Add(name))
                        {
                            throw Error(lineNumber, $"#region Custom {name} appears twice: the name of a custom region is unique in its file");
                        }
                        openName = name;
                        openStart = lineStart;
                        openBodyStart = lineEnd;
                        openLine = lineNumber;
                    }
                    else if (name.Length == 0)
                    {
                        throw Error(lineNumber, "#endregion Custom without a name");
                    }
                    else if (openName == null)
                    {
                        throw Error(lineNumber, $"#endregion Custom {name} without its #region Custom {name}");
                    }
                    else if (name != openName)
                    {
                        throw Error(lineNumber, $"#endregion Custom {name} closes #region Custom {openName} (line {openLine})");
                    }
                    else
                    {
                        regions.Add(new Located(name, openStart, openBodyStart, lineStart, lineEnd));
                        openName = null;
                    }
                }
                lineStart = lineEnd;
            }
            if (openName != null)
            {
                throw Error(openLine, $"#region Custom {openName} without its #endregion Custom {openName}");
            }
            return regions;
        }

        private static CustomRegionException Error(int line, string message)
        {
            return new CustomRegionException($"line {line}: {message}");
        }
    }
}
