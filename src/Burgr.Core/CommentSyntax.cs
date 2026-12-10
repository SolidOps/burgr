namespace SolidOps.Burgr.Core
{
    // How a generated file writes the comments that mark its loops and rules (// Object [AG],
    // // VALIDATION RULE - …): the syntax of the file, from its extension, else that of the
    // destination language. destination_language also drives the type and name conversions:
    // a Razor view or a SQL script of a C# template set declares CS and still needs comments
    // that are valid in its own file.
    public sealed record CommentSyntax(string Start, string End)
    {
        public static CommentSyntax For(string fileName, string destinationLanguage)
        {
            return Path.GetExtension(fileName ?? string.Empty).ToLowerInvariant() switch
            {
                ".cs" or ".ts" or ".js" => new("// ", string.Empty),
                ".sql" => new("-- ", string.Empty),
                ".cshtml" or ".razor" => new("@* ", " *@"),
                ".html" or ".htm" or ".md" => new("<!--", "-->"),
                ".puml" => new("' ", string.Empty),
                _ => ForLanguage(destinationLanguage),
            };
        }

        public static CommentSyntax ForLanguage(string destinationLanguage)
        {
            return destinationLanguage switch
            {
                "MySQL" => new("-- ", string.Empty),
                "HTML" => new("<!--", "-->"),
                "PUML" => new("' ", string.Empty),
                _ => new("// ", string.Empty),
            };
        }
    }
}
