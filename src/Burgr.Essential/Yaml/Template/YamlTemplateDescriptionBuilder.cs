using SolidOps.Burgr.Core;
using SolidOps.Burgr.Core.Generators;
using SolidOps.Burgr.Core.Template;

namespace SolidOps.Burgr.Essential.Yaml.Template;

public class YamlTemplateDescriptionBuilder
{
    private const string FileKindGenerated = "generated";
    private const string FileKindFramework = "framework";

    private readonly string templateSpecDirectory;
    private readonly List<string> templateDirectoryPaths;
    private readonly List<string> templateZipPaths;

    public YamlTemplateDescriptionBuilder(string templateSpecDirectory, List<string> templateDirectoryPaths, List<string> templateZipPaths)
    {
        this.templateSpecDirectory = templateSpecDirectory;
        this.templateDirectoryPaths = templateDirectoryPaths;
        this.templateZipPaths = templateZipPaths;
    }

    public List<Core.Template.SourceTemplate> BuildTemplateDescription(Dictionary<string, IGenerator> generators, string filter)
    {
        List<Core.Template.SourceTemplate> sourceTemplates = new();

        foreach (var templateDirectory in templateDirectoryPaths)
        {
            Console.WriteLine(templateDirectory);
            string overrideDestination = null;
            foreach (KeyValuePair<string, string> kvp in GeneratorOptions.OverrideDestinations)
            {
                if (templateDirectory.EndsWith("." + kvp.Key, StringComparison.Ordinal))
                {
                    overrideDestination = kvp.Value;
                    break;
                }
            }

            var content = File.ReadAllText(Path.Combine(templateDirectory, "burgr.yaml"));
            var yamlContent = new YamlDotNet.Serialization.Deserializer().Deserialize<YamlTemplateContentV1>(content);
            string projectFileTemplate = null;
            if (yamlContent.project_file != null)
            {
                var projectFilePath = Path.Combine(templateDirectory, yamlContent.project_file);
                if (!File.Exists(projectFilePath))
                {
                    throw new InvalidOperationException($"project_file '{yamlContent.project_file}' not found in {templateDirectory}");
                }
                projectFileTemplate = Utilities.NormalizeNewLines(File.ReadAllText(projectFilePath));
            }

            foreach (var source_template in yamlContent.source_templates)
            {
                string fileContent = Utilities.NormalizeNewLines(File.ReadAllText(Path.Combine(templateDirectory, source_template.Value.source)));
                if (source_template.Value.file_name != null
                    && (source_template.Value.file_suffix != null || source_template.Value.is_generate_per_model_description || source_template.Value.file_kind == FileKindFramework))
                {
                    throw new InvalidOperationException($"file_name of '{source_template.Key}' in {Path.Combine(templateDirectory, "burgr.yaml")} names a file per module: not with file_suffix, is_generate_per_model_description or file_kind framework");
                }
                var sourceTemplate = new Core.Template.SourceTemplate(fileContent)
                {
                    FileSuffix = source_template.Value.file_name ?? source_template.Value.file_suffix,
                    IsWholeFileName = source_template.Value.file_name != null,
                    DestinationPath = source_template.Value.destination_path ?? GeneratorOptions.BuildingDirectory,
                    OverrideDestinationFolder = overrideDestination,
                    DestinationSuffix = source_template.Value.destination_suffix,
                    ForceSeparateDll = source_template.Value.force_separate_dll,
                    DestinationLanguage = source_template.Value.destination_language,
                    PathStyle = source_template.Value.path_style,
                    IsGereratePerModelDescription = source_template.Value.is_generate_per_model_description,
                    ChildrenLevel = source_template.Value.children_level,
                    ProjectFileTemplate = projectFileTemplate,
                    IsFramework = source_template.Value.file_kind switch
                    {
                        null or FileKindGenerated => false,
                        FileKindFramework => true,
                        _ => throw new InvalidOperationException($"Unknown file_kind '{source_template.Value.file_kind}' for '{source_template.Key}' in {Path.Combine(templateDirectory, "burgr.yaml")}, use {FileKindGenerated} or {FileKindFramework}"),
                    },
                };
                if (source_template.Value.options != null)
                {
                    sourceTemplate.SourceTemplateOptions = new SourceTemplateOptions() 
                    {
                        ModelPrefix = source_template.Value.options.model_prefix,
                        ModelSuffix = source_template.Value.options.model_suffix ?? string.Empty
                    };
                }
                sourceTemplates.Add(sourceTemplate);
            }
        }

        SourceTemplateFiller stf = new(generators);
        stf.FillSourceTemplates(sourceTemplates, filter);

        return sourceTemplates;
    }
}
