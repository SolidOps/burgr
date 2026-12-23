using SolidOps.Burgr.Core;
using SolidOps.Burgr.Core.Generators;
using SolidOps.Burgr.Core.Outputs;
using SolidOps.Burgr.Core.Template;
using SolidOps.SubZero;
using System.Reflection;

namespace SolidOps.Burgr.Core
{
    public class GeneratorSettings
    {
        public string ProjectName { get; set; }
        public string NamespaceName { get; set; }
        public string BuildingDirectory { get; set; }
        public string TemplateSpecDirectory { get; set; }
        public string IdentityKeysType { get; set; } = "Guid";
        public Dictionary<string, string> ExternalModuleKeysTypes { get; set; } = new();
        public Dictionary<string, string[]> ExternalModuleTransients { get; set; } = new();
        public Dictionary<string, Dictionary<string, string>> ExternalModuleTables { get; set; } = new();
        public string ForcedPrefix { get; set; }
        public bool ZeroIsNoReference { get; set; }
        public string OverrideDestination { get; set; }
        public bool OnlyOneDll { get; set; } = true;
        public string Templates { get; set; } = null;
        // content of the project file created for a module that has none, MetaCorp.Template
        // standing for <namespace>.<module>; burgr's own when the template set has none
        public string ProjectFileTemplate { get; set; }
        public List<IGenerator> Generators { get; set; } = new List<IGenerator>();

        public IModelParserEngine ModelParserEngine { get; set; }
        public ITemplateParserEngine TemplateParserEngine { get; set; }

        public string GeneratedFilePrefix { get; set; }

        public string GeneratedFileSuffix { get; set; }

        public string FrameworkFileSuffix { get; set; }

        // written once under their plain name, without markers, then never deleted, nor
        // rewritten but by Rewrite, and only those listed in ScaffoldOutputPath
        public bool Scaffold { get; set; }
        public ScaffoldRewrite Rewrite { get; set; }
        public string ScaffoldOutputPath { get; set; }

        public TemplateTokens Tokens { get; set; } = new();

        public TemplateEnumType EnumType { get; set; } = new();

        public SimpleTypeNames SimpleTypeNames { get; set; }

        public bool NullableReferenceTypes { get; set; } = true;

        public Dictionary<string, string> SqlTypes { get; set; } = new();

        public string ToRemoveAtGenerationIdentifier { get; set; } = "to remove at generation";
        public string ToRemoveIfNoAPIIdentifier { get; set; } = "to remove if NO_API";

        // What only a generated file carries, such as a header saying it is rewritten at each
        // generation: a scaffolded file is ours, the region goes with its lines.
        public const string ToRemoveIfScaffoldIdentifier = "to remove if SCAFFOLD";

    }

    public class BurgrPlayer : IDisposable
    {
        private const string DefaultProjectFile = """
            <Project Sdk="Microsoft.NET.Sdk">

              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <AssemblyName>MetaCorp.Template</AssemblyName>
                <RootNamespace>MetaCorp.Template</RootNamespace>
              </PropertyGroup>

            </Project>

            """;

        private readonly List<Assembly> templateAssemblies = new();
        public readonly ModelDescriptionsRepository modelsRepository;
        private string templatesDirectory;
        private Dictionary<string, IGenerator> generators;
        private List<string> Templates = null;
        public List<SourceTemplate> sourceTemplates = null;
        private IModelParserEngine modelParserEngine;
        private ITemplateParserEngine templateParserEngine;

        private List<string> additionalLoopIdentifiers = new List<string>();

        private GeneratorSettings generatorSettings;

        public BurgrPlayer()
        {
            this.modelsRepository = new ModelDescriptionsRepository();
        }

        public void Init(GeneratorSettings settings)
        {
            generatorSettings = settings;

            additionalLoopIdentifiers.Add(settings.ToRemoveAtGenerationIdentifier);
            additionalLoopIdentifiers.Add(settings.ToRemoveIfNoAPIIdentifier);

            if (generatorSettings.GeneratedFilePrefix == null)
                generatorSettings.GeneratedFilePrefix = string.Empty;

            if (generatorSettings.GeneratedFileSuffix == null)
                generatorSettings.GeneratedFileSuffix = ".g";

            if (string.IsNullOrEmpty(generatorSettings.FrameworkFileSuffix))
                generatorSettings.FrameworkFileSuffix = ".f";

            generatorSettings.Tokens ??= new TemplateTokens();
            generatorSettings.Tokens.Check();

            generatorSettings.EnumType ??= new TemplateEnumType();
            GeneratorOptions.EnumTypePrefix = generatorSettings.EnumType.Prefix ?? string.Empty;
            GeneratorOptions.EnumTypeSuffix = generatorSettings.EnumType.Suffix ?? string.Empty;
            GeneratorOptions.SimpleTypeNames = generatorSettings.SimpleTypeNames;
            GeneratorOptions.NullableReferenceTypes = generatorSettings.NullableReferenceTypes;
            GeneratorOptions.SqlTypes = generatorSettings.SqlTypes ?? new();

            GeneratorOptions.Scaffold = generatorSettings.Scaffold;
            if (generatorSettings.Scaffold)
            {
                generatorSettings.GeneratedFilePrefix = string.Empty;
                generatorSettings.GeneratedFileSuffix = string.Empty;
                generatorSettings.FrameworkFileSuffix = string.Empty;
            }
            else if (generatorSettings.FrameworkFileSuffix == generatorSettings.GeneratedFileSuffix)
                throw new ArgumentException($"FrameworkFileSuffix and GeneratedFileSuffix are both '{generatorSettings.FrameworkFileSuffix}': framework files must be told apart from generated ones");

            GeneratorOptions.BuildingDirectory = settings.BuildingDirectory;

            GeneratorOptions.NamespaceName = settings.NamespaceName;

            foreach (var identityKeysType in settings.ExternalModuleKeysTypes.Values.Prepend(settings.IdentityKeysType))
            {
                if (!GeneratorOptions.SupportedIdentityKeysTypes.Contains(identityKeysType))
                {
                    throw new ArgumentException($"IdentityKeysType '{identityKeysType}' is not supported, use one of: {string.Join(", ", GeneratorOptions.SupportedIdentityKeysTypes)}");
                }
            }
            GeneratorOptions.IdentityKeysType = settings.IdentityKeysType;
            GeneratorOptions.ExternalModuleKeysTypes = settings.ExternalModuleKeysTypes;
            GeneratorOptions.ExternalModuleTransients = settings.ExternalModuleTransients;
            foreach (var (module, tables) in settings.ExternalModuleTables)
            {
                var empty = tables.Where(t => string.IsNullOrWhiteSpace(t.Value)).Select(t => t.Key).ToList();
                if (empty.Count > 0)
                {
                    throw new ArgumentException($"Tables of the external module {module}: no table name for {string.Join(", ", empty)}");
                }
            }
            GeneratorOptions.ExternalModuleTables = settings.ExternalModuleTables;
            GeneratorOptions.ForcedPrefix = settings.ForcedPrefix;
            GeneratorOptions.ZeroIsNoReference = settings.ZeroIsNoReference;

            GeneratorOptions.OverrideDestinations = new Dictionary<string, string>();
            if (!string.IsNullOrEmpty(settings.OverrideDestination))
            {
                string[] templateAndValues = settings.OverrideDestination.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string templateAndValue in templateAndValues)
                {
                    string[] parts = templateAndValue.Split(new char[] { '=' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length == 2)
                    {
                        string template = parts[0];
                        string value = parts[1];
                        GeneratorOptions.OverrideDestinations.Add(template, value);
                    }
                }
            }

            GeneratorOptions.OnlyOneDll = settings.OnlyOneDll;
            templatesDirectory = settings.TemplateSpecDirectory;
            if (string.IsNullOrEmpty(templatesDirectory))
            {
                templatesDirectory = Directory.GetCurrentDirectory();
            }

            if (settings.Templates != null)
            {
                Templates = settings.Templates.Split('|', StringSplitOptions.RemoveEmptyEntries).ToList();
            }

            modelParserEngine = settings.ModelParserEngine;
            templateParserEngine = settings.TemplateParserEngine;

            generators = new Dictionary<string, IGenerator>();
            foreach (IGenerator res in settings.Generators)
            {
                generators.Add(res.DescriptorType, res);
            }
        }

        public void ParseTemplates(string filter = null)
        {
            templateParserEngine.Init();
            sourceTemplates = templateParserEngine.Parse(templatesDirectory, Templates, generators, filter);
        }

        public void ParseModels(params string[] filters)
        {
            modelParserEngine.BeforeParsing();
            
            foreach (KeyValuePair<string, IGenerator> generator in generators)
            {
                generator.Value.ParseModel(modelParserEngine, modelsRepository, generators.Values.ToList());
            }

            modelParserEngine.AfterParsing(modelsRepository);

        }

        public void Generate()
        {
            OutputGenerator generator = new(modelsRepository.modelDescriptions, generators, generatorSettings);
            Dictionary<string, ModuleGenerationResult> moduleGenerationResults = generator.GenerateOutput(sourceTemplates);
            CleanGenerationResults(moduleGenerationResults);
            GenerateFiles(moduleGenerationResults);
        }

        private void CleanGenerationResults(Dictionary<string, ModuleGenerationResult> moduleGenerationResults)
        {
            foreach (KeyValuePair<string, ModuleGenerationResult> kvpModule in moduleGenerationResults)
            {
                foreach (KeyValuePair<string, FileGenerationResult> kvpFile in kvpModule.Value.FileGenerationResults)
                {
                    foreach (IGenerator generator in generators.Values)
                    {
                        Dictionary<string, Dictionary<string, FinalGenerationResult>> finalGenerationResults = kvpFile.Value.FinalGenerationResults;
                        if (!finalGenerationResults.ContainsKey(generator.DescriptorType) || finalGenerationResults[generator.DescriptorType].Values.Count == 0)
                        {
                            string finalContent = kvpFile.Value.InitialContent;
                            if (generator.TemplateParser != null && finalContent.Contains(Utilities.GetStartLoopIdentifier(generator.TemplateParser.LoopIdentifier)))
                            {
                                foreach (string rightTemplate in Utilities.GetInnerTemplates(finalContent, Utilities.GetLoopIdentifiers(generator.TemplateParser.LoopIdentifier)))
                                {
                                    finalContent = finalContent.Replace(rightTemplate, Utilities.SingleNewLine);
                                }
                            }

                            kvpFile.Value.InitialContent = finalContent;
                        }
                    }
                }
            }
        }

        private void GenerateFiles(Dictionary<string, ModuleGenerationResult> moduleGenerationResults)
        {
            List<string> emptiedFolder = new List<string>();
            List<string> emptiedFrameworkFolder = new List<string>();
            Dictionary<string, string> deletedFileContent = new Dictionary<string, string>();
            List<string> skippedFiles = new List<string>();
            List<string> editedFiles = new List<string>();
            List<string> customRegionFiles = new List<string>();
            List<string> customRegionErrors = new List<string>();
            ScaffoldOutput scaffoldOutput = generatorSettings.Scaffold ? ScaffoldOutput.Read(generatorSettings.ScaffoldOutputPath, generatorSettings.BuildingDirectory) : null;
            Dictionary<string, string> folderProjectFiles = GetFolderProjectFiles(moduleGenerationResults);

            foreach (KeyValuePair<string, ModuleGenerationResult> moduleResult in moduleGenerationResults)
            {
                foreach (KeyValuePair<string, FileGenerationResult> fileResult in moduleResult.Value.FileGenerationResults)
                {
                    FileGenerationResult result = fileResult.Value;
                    string fileContent = result.InitialContent;

                    foreach (KeyValuePair<string, Dictionary<string, FinalGenerationResult>> kvp in result.FinalGenerationResults)
                    {
                        foreach (KeyValuePair<string, FinalGenerationResult> kvp2 in kvp.Value)
                        {
                            FinalGenerationResult genResult = kvp2.Value;
                            fileContent = Utilities.ReplaceContent(fileContent, genResult, result.DestinationLanguage);
                        }
                    }

                    string shortModule = moduleResult.Key.Split(".").Last();
                    fileContent = generatorSettings.Tokens.Replace(fileContent, moduleResult.Key, shortModule, TextHelper.GenerateSlug(shortModule), moduleResult.Value.Area);
                    // /*_ISNULL_*/ keeps a template valid code; a framework file keeps its block comments
                    if (!result.IsFramework)
                    {
                        fileContent = fileContent.Replace("/*", string.Empty);
                        fileContent = fileContent.Replace("*/", string.Empty);
                    }
                    fileContent = fileContent.Replace("using SolidOps.Burgr.Core;", string.Empty);

                    fileContent = Utilities.RemoveRegions(fileContent, generatorSettings.ToRemoveAtGenerationIdentifier);

                    if (moduleResult.Value.NoneExposed)
                    {
                        fileContent = Utilities.RemoveRegions(fileContent, generatorSettings.ToRemoveIfNoAPIIdentifier);
                    }

                    fileContent = RemoveLoopIdentifiers(fileContent);

                    fileContent = fileContent.Replace(CommonTags.IdentityKeyType, GeneratorOptions.IdentityKeysType);

                    fileContent = RemoveLoopIdentifiers(fileContent);

                    // whole lines, once the loop markers are gone: the region usually opens a file or a
                    // loop, whose first line shares the line of the loop marker when scaffolding (no
                    // header line), and its own markers would leave empty lines
                    fileContent = generatorSettings.Scaffold
                        ? Utilities.RemoveRegionLines(fileContent, GeneratorSettings.ToRemoveIfScaffoldIdentifier)
                        : Utilities.RemoveRegionMarkerLines(fileContent, GeneratorSettings.ToRemoveIfScaffoldIdentifier);

                    bool hasCustomRegions = HasCustomRegions(fileResult.Key, fileContent);
                    if (hasCustomRegions)
                    {
                        try
                        {
                            if (generatorSettings.Scaffold)
                            {
                                _ = CustomRegions.Parse(fileContent);
                            }
                            else
                            {
                                fileContent = CustomRegions.RemoveMarkerLines(fileContent);
                            }
                        }
                        catch (CustomRegionException e)
                        {
                            customRegionErrors.Add($"{new FileInfo(fileResult.Key).FullName}, generated content {e.Message}");
                            continue;
                        }
                    }

                    // once the loop markers are gone: the first line a loop writes shares the line of its marker until then
                    fileContent = DuplicateLineCleaner.Clean(fileContent, fileResult.Value.DestinationLanguage, fileResult.Value.CommentSyntax.Start);

                    if (fileResult.Value.RemoveConsecutiveLineBreaks)
                    {
                        fileContent = BlankLineCleaner.Clean(fileContent);
                    }

                    string projectFilePath = GetProjectFilePath(fileResult.Key, fileResult.Value);
                    if (projectFilePath != null && !File.Exists(projectFilePath) && !HasProjectFile(Path.GetDirectoryName(projectFilePath)))
                    {
                        FileInfo fileInfo = new(projectFilePath);
                        if (!fileInfo.Directory.Exists)
                        {
                            fileInfo.Directory.Create();
                        }

                        // the module namespace token stands for the assembly name of the project
                        var projectFile = generatorSettings.Tokens.Replace(
                            folderProjectFiles.GetValueOrDefault(projectFilePath) ?? generatorSettings.ProjectFileTemplate ?? DefaultProjectFile,
                            $"{fileResult.Value.NamespaceName}.{fileResult.Value.ModuleName}",
                            fileResult.Value.ModuleBaseName,
                            TextHelper.GenerateSlug(fileResult.Value.ModuleBaseName.Split(".").Last()));
                        // the line endings of a multi-line literal are those of this source file
                        // when burgr was built: normalized, like everything burgr writes
                        File.AppendAllText(projectFilePath, Utilities.NormalizeNewLines(projectFile));
                    }

                    // Empty folder
                    string fileDirectory = new FileInfo(fileResult.Key).DirectoryName;
                    // emptied once per generation, before its first file is written: a folder
                    // that does not exist yet counts as emptied, or the next file of the same
                    // folder would delete the ones just written
                    if (result.EmptyFolder && !generatorSettings.Scaffold && !emptiedFolder.Contains(fileDirectory))
                    {
                        if (Directory.Exists(fileDirectory))
                        {
                            foreach (var file in FileSystemOrder.SortRecursive(Directory.GetFiles(fileDirectory, "*" + generatorSettings.GeneratedFileSuffix + ".*", SearchOption.AllDirectories), fileDirectory))
                            {
                                deletedFileContent.Add(file, File.ReadAllText(file));
                                File.Delete(file);
                            }
                        }
                        emptiedFolder.Add(fileDirectory);
                    }

                    // top level only: a subfolder may hold the framework files of another template folder
                    if (result.IsFramework && !generatorSettings.Scaffold && !emptiedFrameworkFolder.Contains(fileDirectory))
                    {
                        if (Directory.Exists(fileDirectory))
                        {
                            foreach (var file in FileSystemOrder.SortRecursive(Directory.GetFiles(fileDirectory, "*" + generatorSettings.FrameworkFileSuffix + ".*", SearchOption.TopDirectoryOnly), fileDirectory))
                            {
                                deletedFileContent.TryAdd(file, File.ReadAllText(file));
                                File.Delete(file);
                            }
                        }
                        emptiedFrameworkFolder.Add(fileDirectory);
                    }

                    if (!fileResult.Value.OverwriteIfExist && File.Exists(fileResult.Key))
                    {
                        continue;
                    }

                    var filePath = new FileInfo(fileResult.Key).FullName;

                    if (generatorSettings.Scaffold)
                    {
                        if (!ShouldFileBeWritten(fileContent, result.CommentSyntax))
                        {
                            continue;
                        }
                        // the registry hashes the file as the templates write it, default bodies included
                        string templateContent = fileContent;
                        string message = $"Create file {filePath}";
                        if (File.Exists(filePath))
                        {
                            if (generatorSettings.Rewrite == ScaffoldRewrite.None || !scaffoldOutput.Contains(filePath))
                            {
                                skippedFiles.Add(filePath);
                                Console.WriteLine($"Skip existing file {filePath}");
                                continue;
                            }
                            string existingContent = File.ReadAllText(filePath);
                            IReadOnlyList<CustomRegion> existingRegions = [];
                            if (HasCustomRegions(filePath, existingContent))
                            {
                                try
                                {
                                    existingRegions = CustomRegions.Parse(existingContent);
                                }
                                catch (CustomRegionException e)
                                {
                                    customRegionFiles.Add(filePath);
                                    Console.WriteLine($"Skip file with a malformed custom region {filePath}, {e.Message}");
                                    continue;
                                }
                            }
                            if (generatorSettings.Rewrite == ScaffoldRewrite.Unchanged && !scaffoldOutput.IsUnchangedOutsideCustomRegions(filePath, existingContent))
                            {
                                editedFiles.Add(filePath);
                                Console.WriteLine($"Skip file edited by hand {filePath}");
                                continue;
                            }
                            if (existingRegions.Count > 0)
                            {
                                CustomRegionMerge merge = CustomRegions.Merge(fileContent, existingRegions);
                                fileContent = merge.Content;
                                if (merge.Orphans.Count > 0)
                                {
                                    string orphans = string.Join(", ", merge.Orphans.Select(r => r.Name));
                                    if (generatorSettings.Rewrite == ScaffoldRewrite.Unchanged)
                                    {
                                        customRegionFiles.Add(filePath);
                                        Console.WriteLine($"Skip file with custom regions the templates no longer write {filePath}: {orphans}");
                                        continue;
                                    }
                                    fileContent = CustomRegions.AppendOrphans(fileContent, merge.Orphans);
                                    Console.WriteLine($"Keep at the end of the file the custom regions the templates no longer write {filePath}: {orphans}");
                                }
                            }
                            if (existingContent == fileContent)
                            {
                                scaffoldOutput.Record(filePath, templateContent, hasCustomRegions);
                                continue;
                            }
                            message = $"Rewrite file {filePath}";
                        }
                        _ = Directory.CreateDirectory(new FileInfo(filePath).DirectoryName);
                        File.WriteAllText(filePath, fileContent);
                        scaffoldOutput.Record(filePath, templateContent, hasCustomRegions);
                        Console.WriteLine(message);
                        continue;
                    }

                    if (!File.Exists(filePath) || File.ReadAllText(filePath) != fileContent)
                    {
                        if (fileContent.Trim().Length == 0)
                            continue;

                        string message = $"Create generated file {filePath}";
                        if (File.Exists(filePath) && !deletedFileContent.ContainsKey(filePath))
                        {
                            message = $"Update generated file {filePath}";
                            File.Delete(filePath);
                        }
                        FileInfo info = new(filePath);
                        _ = Directory.CreateDirectory(info.DirectoryName);

                        if (ShouldFileBeWritten(fileContent, result.CommentSyntax))
                        {
                            File.AppendAllText(filePath, fileContent);
                            if (!deletedFileContent.ContainsKey(filePath) || deletedFileContent[filePath] != fileContent)
                            {
                                Console.WriteLine(message);
                            }

                            if (deletedFileContent.ContainsKey(filePath))
                            {
                                deletedFileContent.Remove(filePath);
                            }
                        }
                    }
                }
            }

            foreach (var filePath in deletedFileContent)
            {
                Console.WriteLine($"Delete generated file {filePath.Key}");
            }

            if (skippedFiles.Count > 0)
            {
                Console.WriteLine(generatorSettings.Rewrite == ScaffoldRewrite.None
                    ? $"{skippedFiles.Count} existing file(s) skipped: scaffolding rewrites no file without --rewrite, complete them by hand if the model changed."
                    : $"{skippedFiles.Count} existing file(s) skipped: not written by scaffolding (absent from {ScaffoldOutput.FileName}), complete them by hand if the model changed.");
            }
            if (editedFiles.Count > 0)
            {
                Console.WriteLine($"{editedFiles.Count} file(s) edited by hand skipped: --rewrite=force rewrites them too.");
            }
            if (customRegionFiles.Count > 0)
            {
                Console.WriteLine($"{customRegionFiles.Count} file(s) skipped for their custom regions: fix them by hand, or --rewrite=force keeps the regions the templates no longer write at the end of the file.");
            }
            scaffoldOutput?.Save();

            if (customRegionErrors.Count > 0)
            {
                throw new InvalidOperationException("Malformed custom region in the templates, file(s) not written:" + Environment.NewLine + string.Join(Environment.NewLine, customRegionErrors));
            }
        }

        // C# only: #region is a C# directive
        private static bool HasCustomRegions(string filePath, string content)
        {
            return filePath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) && CustomRegions.Has(content);
        }

        // a folder that already holds a project (.csproj, .sqlproj…), under another name, is that project
        private static bool HasProjectFile(string directory)
        {
            return Directory.Exists(directory) && Directory.EnumerateFiles(directory, "*.*proj", SearchOption.TopDirectoryOnly).Any();
        }

        // a project for C# code only: a .md or .sql file of a CS template leaves its folder as it is
        private static string GetProjectFilePath(string filePath, FileGenerationResult result)
        {
            return result.DestinationLanguage == "CS" && filePath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
                ? Utilities.CombinePath(result.ModulePath, result.ModuleName) + ".csproj"
                : null;
        }

        // the project_file of the template folders, by project: chosen before any file is written,
        // so that it does not depend on which template writes to the project first
        private static Dictionary<string, string> GetFolderProjectFiles(Dictionary<string, ModuleGenerationResult> moduleGenerationResults)
        {
            Dictionary<string, string> projectFiles = new();
            foreach (var (filePath, result) in moduleGenerationResults.Values.SelectMany(m => m.FileGenerationResults))
            {
                string projectFilePath = GetProjectFilePath(filePath, result);
                if (projectFilePath == null || result.ProjectFileTemplate == null)
                {
                    continue;
                }
                if (projectFiles.TryGetValue(projectFilePath, out var other) && other != result.ProjectFileTemplate)
                {
                    throw new InvalidOperationException($"Two template folders declare a different project_file for {projectFilePath}: keep one, or write to separate projects");
                }
                projectFiles[projectFilePath] = result.ProjectFileTemplate;
            }
            return projectFiles;
        }

        private bool ShouldFileBeWritten(string content, CommentSyntax comment)
        {
            if (content.Trim().Length == 0)
                return false;

            foreach (var line in content.Split("\r\n"))
            {
                if (!line.Trim().StartsWith(comment.Start, StringComparison.Ordinal))
                    return true;
            }

            return false;
        }

        private string RemoveLoopIdentifiers(string fileContent)
        {
            foreach (string identifier in additionalLoopIdentifiers)
            {
                fileContent = fileContent.Replace(Utilities.GetStartLoopIdentifier(identifier), @"");
                fileContent = fileContent.Replace(Utilities.GetEndLoopIdentifier(identifier), @"");
            }

            foreach (IGenerator generator in generators.Values)
            {
                fileContent = CleanForGenerator(generator, fileContent);
            }

            return fileContent;
        }

        public string CleanForGenerator(IGenerator generator, string fileContent)
        {
            if (generator.TemplateParser != null)
            {
                fileContent = fileContent.Replace(Utilities.GetStartLoopIdentifier(generator.TemplateParser.LoopIdentifier), @"");
                fileContent = fileContent.Replace(Utilities.GetEndLoopIdentifier(generator.TemplateParser.LoopIdentifier), @"");
                foreach (var additionalIdentifier in generator.TemplateParser.AdditionalLoopIdentifiers)
                {
                    fileContent = fileContent.Replace(Utilities.GetStartLoopIdentifier(additionalIdentifier), @"");
                    fileContent = fileContent.Replace(Utilities.GetEndLoopIdentifier(additionalIdentifier), @"");
                }
                if (generator.SubGenerators != null && generator.SubGenerators.Count > 0)
                {
                    foreach (var sg in generator.SubGenerators)
                    {
                        if (sg.TemplateParser != null)
                        {
                            fileContent = CleanForGenerator(sg, fileContent);
                        }
                    }
                }
            }

            return fileContent;
        }

        public void Dispose()
        {
            this.modelParserEngine.Dispose();
        }
    }
}
