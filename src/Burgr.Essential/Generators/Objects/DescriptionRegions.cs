using SolidOps.Burgr.Core;
using SolidOps.Burgr.Core.Descriptors;
using System.Text.RegularExpressions;

namespace SolidOps.Burgr.Essential.Generators.Objects;

// The description of a property or a rule: the end-of-line comment of its line in the model.
// _DESCRIPTION_ gives it as written, or nothing; "to remove if NO_DESCRIPTION" holds the code
// that needs one.
public static class DescriptionRegions
{
    public const string TOREMOVEIFNODESCRIPTION = "to remove if NO_DESCRIPTION";
    public const string TOREMOVEIFDESCRIPTION = "to remove if DESCRIPTION";
    public const string DescriptionToken = "_DESCRIPTION_";

    public static List<string> Identifiers => [TOREMOVEIFNODESCRIPTION, TOREMOVEIFDESCRIPTION];

    // The regions go here with their whole lines, markers included: these regions often open an
    // iteration, where a marker left for the final clean-up would leave the indentation of the
    // loop line alone on its line, kept as a blank line.
    public static string Apply(string content, ModelDescriptor model)
    {
        var description = model.Get("Description");
        bool described = !string.IsNullOrEmpty(description);

        content = RemoveRegion(content, described ? TOREMOVEIFDESCRIPTION : TOREMOVEIFNODESCRIPTION);
        content = RemoveMarkerLines(content, described ? TOREMOVEIFNODESCRIPTION : TOREMOVEIFDESCRIPTION);
        return content.Replace(DescriptionToken, described ? description : string.Empty);
    }

    private static string RemoveRegion(string content, string identifier)
    {
        var pattern = @"^[ \t]*" + Regex.Escape(Utilities.GetStartLoopIdentifier(identifier)) + @"[ \t]*\r?\n"
            + @".*?"
            + @"^[ \t]*" + Regex.Escape(Utilities.GetEndLoopIdentifier(identifier)) + @"[ \t]*(\r?\n|$)";
        return Regex.Replace(content, pattern, string.Empty, RegexOptions.Multiline | RegexOptions.Singleline);
    }

    private static string RemoveMarkerLines(string content, string identifier)
    {
        var pattern = @"^[ \t]*(" + Regex.Escape(Utilities.GetStartLoopIdentifier(identifier))
            + "|" + Regex.Escape(Utilities.GetEndLoopIdentifier(identifier)) + @")[ \t]*(\r?\n|$)";
        return Regex.Replace(content, pattern, string.Empty, RegexOptions.Multiline);
    }
}
