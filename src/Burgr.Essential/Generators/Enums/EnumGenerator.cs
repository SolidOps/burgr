using SolidOps.Burgr.Core;
using SolidOps.Burgr.Core.Descriptors;
using SolidOps.Burgr.Core.Generators;

namespace SolidOps.Burgr.Essential.Generators.Enums;

public class EnumGenerator : BaseBurgrGenerator, IGenerator
{
    public static string Name = "Enum";
    public override string DescriptorType => Name;

    public EnumGenerator()
    {
        TemplateParser = new EnumTemplateParser();
    }

    protected override IModelParser InstantiateModelParser(string modelParserType)
    {
        return new Yaml.Model.Enums.EnumModelParser();
    }

    public override string Generate(string content, ModelDescriptor model, TemplateDescriptor template, string modelPrefix, string modelSuffix)
    {
        string result = base.Generate(content, model, template, modelPrefix, modelSuffix);
        if (result == string.Empty)
            return result;
        bool firstDone = false;
        string enumValues = string.Empty;
        string separator = "," + Utilities.SingleNewLine + ValuesIndent(result);
        foreach (ModelDescriptor enumValue in model.GetChildren())
        {
            if (firstDone)
            {
                enumValues += separator;
            }

            enumValues += enumValue.Name + " = " + enumValue.Get("Key");

            if (!firstDone)
            {
                firstDone = true;
            }
        }

        result = result.Replace("VALUES", enumValues);
        result = result.Replace("_ENUMTYPE_", ConversionHelper.ConvertToPascalCase(model.Get("EnumType")));

        return result;
    }

    // each value is written at the indentation of the VALUES line
    private static string ValuesIndent(string content)
    {
        int index = content.IndexOf("VALUES", StringComparison.Ordinal);
        if (index < 0)
        {
            return string.Empty;
        }
        int lineStart = content.LastIndexOf('\n', index) + 1;
        string indent = content[lineStart..index];
        return string.IsNullOrWhiteSpace(indent) ? indent : string.Empty;
    }
}

public class EnumTemplateParser : ITemplateParser
{
    public string LoopIdentifier => "foreach ENUMTYPE";
    public List<string> AdditionalLoopIdentifiers => new List<string>();

    public List<TemplateOption> Options { get; } = new List<TemplateOption>();
}
