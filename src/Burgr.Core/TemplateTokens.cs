namespace SolidOps.Burgr.Core
{
    // Names of the module tokens, replaced in the whole file (Tokens of burgr-templates.json).
    // The historical names by default, so that a template set without Tokens is unchanged.
    public class TemplateTokens
    {
        private static readonly string[] AreaSeparators = { ".", "|", "/", "\\" };

        public string ModuleNamespace { get; set; } = CommonTags.Namespace;
        public string Module { get; set; } = CommonTags.ShortModule;
        public string ModuleSlug { get; set; } = CommonTags.Slug + CommonTags.ShortModule;
        // area of the module (area: of the model): no default, only replaced when the set declares them
        public string Area { get; set; }
        public string AreaSlug { get; set; }

        public void Check()
        {
            var tokens = new[] { ModuleNamespace, Module, ModuleSlug };
            if (tokens.Any(string.IsNullOrEmpty) || tokens.Distinct(StringComparer.Ordinal).Count() < tokens.Length)
            {
                throw new InvalidOperationException($"Tokens of {TemplateManifest.FileName}: ModuleNamespace, Module and ModuleSlug must be set and different");
            }

            var all = tokens.Concat(new[] { Area, AreaSlug }.Where(t => t != null)).ToArray();
            if (all.Any(string.IsNullOrEmpty) || all.Distinct(StringComparer.Ordinal).Count() < all.Length)
            {
                throw new InvalidOperationException($"Tokens of {TemplateManifest.FileName}: Area and AreaSlug must not be empty, and must differ from each other and from the module tokens");
            }
        }

        public string Replace(string content, string moduleNamespace, string module, string moduleSlug, string area = null)
        {
            var replacements = new List<(string Token, string Value)> { (ModuleNamespace, moduleNamespace), (ModuleSlug, moduleSlug), (Module, module) };
            foreach (var (token, value) in new[] { (Area, area), (AreaSlug, string.IsNullOrEmpty(area) ? area : SubZero.TextHelper.GenerateSlug(area)) })
            {
                if (token == null)
                {
                    continue;
                }
                if (string.IsNullOrEmpty(value))
                {
                    // no area: the token goes with the separator before it, Business._AREA_.Services gives Business.Services
                    foreach (var separator in AreaSeparators)
                    {
                        replacements.Add((separator + token, string.Empty));
                    }
                }
                replacements.Add((token, value ?? string.Empty));
            }

            // longest first: a token may contain another one (_MODULE_ in _MODULE_NAMESPACE_)
            foreach (var (token, value) in replacements.OrderByDescending(t => t.Token.Length))
            {
                content = content.Replace(token, value);
            }
            return content;
        }
    }
}
