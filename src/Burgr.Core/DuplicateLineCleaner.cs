using System.Text.RegularExpressions;

namespace SolidOps.Burgr.Core
{
    public static partial class DuplicateLineCleaner
    {
        [GeneratedRegex(@"^using [\w.]+;$")]
        private static partial Regex CsUsing();

        [GeneratedRegex(@"^import .*;(\s*//.*)?$")]
        private static partial Regex JsImport();

        // commentStart: the comments of the file (CommentSyntax), whose marker lines a loop may repeat
        public static string Clean(string content, string destinationLanguage, string commentStart = "// ")
        {
            if (destinationLanguage != "CS" && destinationLanguage != "JS")
            {
                return content;
            }

            Regex headerLine = destinationLanguage == "CS" ? CsUsing() : JsImport();
            HashSet<string> seen = new();
            List<string> lines = new();
            string previous = null;

            foreach (string line in content.Split('\n'))
            {
                string key = line.TrimEnd('\r');
                bool duplicate =
                    (headerLine.IsMatch(key) && !seen.Add(key)) ||
                    (key.StartsWith(commentStart, StringComparison.Ordinal) && key == previous);
                previous = key;
                if (!duplicate)
                {
                    lines.Add(line);
                }
            }

            return string.Join("\n", lines);
        }
    }
}
