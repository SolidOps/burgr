using SolidOps.Burgr.Core.Generators;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace SolidOps.Burgr.Core
{
    public static class BurgrLauncher
    {
        public const string DefaultTemplatePackageId = "Burgr.Templates.Mini";
        public const string DefaultModelParserEngineType = "SolidOps.Burgr.Essential.Yaml.ModelParserEngine, SolidOps.Burgr.Essential";
        public const string DefaultTemplateParserEngineType = "SolidOps.Burgr.Essential.Yaml.TemplateParserEngine, SolidOps.Burgr.Essential";
        public static readonly string[] DefaultGenerators =
        [
            "SolidOps.Burgr.Essential.Generators.Enums.EnumGenerator, SolidOps.Burgr.Essential",
            "SolidOps.Burgr.Essential.Generators.Objects.ObjectGenerator, SolidOps.Burgr.Essential",
            "SolidOps.Burgr.Essential.Generators.Services.ServiceGenerator, SolidOps.Burgr.Essential",
            "SolidOps.Burgr.Essential.Generators.Rights.RightGenerator, SolidOps.Burgr.Essential"
        ];

        private static readonly string[] OptionNames =
        [
            "projectDir", "buildingDir", "dllFolderPath", "identityKeysType", "forcedPrefix",
            "overrideDestination", "onlyOneDll", "templateSpecDirectory", "harness", "scaffold", "rewrite", "reset"
        ];

        // options written without a value: --scaffold stands for --scaffold=true
        private static readonly string[] FlagNames = ["scaffold", "rewrite", "reset"];

        private static List<Assembly> referencedAssemblies = new List<Assembly>();
        public static int Launch(params string[] args)
        {
            args = NormalizeOptions(args);
            string projectName = string.Empty;
            string namespaceName = string.Empty;
            string buildingDir = string.Empty;
            string modelSpecDirectory = Directory.GetCurrentDirectory();
            var binaryDirectories = new List<string>();
            string templateSpecDirectory = null;
            TemplatePackageConfig templatePackage = null;

            string identityKeysType = "Guid";
            string forcedPrefix = null;
            bool zeroIsNoReference = false;
            string overrideDestination = null;
            Dictionary<string, string> externalModuleKeysTypes = new();
            Dictionary<string, string[]> externalModuleTransients = new();
            Dictionary<string, Dictionary<string, string>> externalModuleTables = new();
            string modelTypeParserEngineType = DefaultModelParserEngineType;
            string templateTypeParserEngineType = DefaultTemplateParserEngineType;
            bool onlyOneDll = true;
            string generatedFilePrefix = "";
            string generatedFileSuffix = ".g";
            string frameworkFileSuffix = ".f";

            string toRemoveAtGenerationIdentifier = "to remove at generation";
            string toRemoveIfNoAPIIdentifier = "to remove if NO_API";

            string[] templates;
            string[] generatorTypeNames;

            string callerDirectory = Directory.GetCurrentDirectory();
            // the specs directory, unless the first argument is the configuration itself or an
            // option (/name:value); an absolute path starts with / too outside Windows.
            if (args.Length >= 1 && !args[0].StartsWith("{", StringComparison.Ordinal) && !IsOption(args[0]))
            {
                WriteStarterIfEmpty(args[0], callerDirectory, args);
                Environment.CurrentDirectory = args[0];
            }
            // models are read from the specs directory by default, not from where burgr is run
            modelSpecDirectory = Directory.GetCurrentDirectory();
            // where burgr.json is read, and burgr.output written
            string specsDirectory = Directory.GetCurrentDirectory();

            string jsonFileContent = null;
            if (args.Length >= 1 && args[0].StartsWith("{", StringComparison.Ordinal))
            {
                jsonFileContent = args[0];
            }
            else if (FindConfigFile() is string configFile)
            {
                jsonFileContent = File.ReadAllText(configFile);
            }

            if (!string.IsNullOrEmpty(jsonFileContent))
            {
                JsonElement json = JsonDocument.Parse(jsonFileContent).RootElement.Clone();
                BurgrConfig config = json.Deserialize<BurgrConfig>();
                projectName = config.ProjectName;
                namespaceName = config.NamespaceName;
                buildingDir = Path.Combine(Directory.GetCurrentDirectory(), config.BuildingDirectory ?? string.Empty);
                templates = config.Templates;
                generatorTypeNames = config.Generators;
                generatedFilePrefix = config.GeneratedFilePrefix ?? generatedFilePrefix;
                generatedFileSuffix = config.GeneratedFileSuffix ?? generatedFileSuffix;
                frameworkFileSuffix = config.FrameworkFileSuffix ?? frameworkFileSuffix;
                toRemoveAtGenerationIdentifier = config.ToRemoveAtGenerationIdentifier ?? "to remove at generation";
                toRemoveIfNoAPIIdentifier = config.ToRemoveIfNoAPIIdentifier ?? "to remove if NO_API";
                overrideDestination = config.OverrideDestination;

                if (config.ModelSpecDirectory != null)
                {
                    modelSpecDirectory = config.ModelSpecDirectory;
                    if (!Path.IsPathRooted(modelSpecDirectory))
                    {
                        modelSpecDirectory = Path.Combine(Directory.GetCurrentDirectory(), modelSpecDirectory);
                    }
                }
                if (config.BinaryDirectories != null)
                {
                    foreach (var binaryDirectory in config.BinaryDirectories)
                    {
                        var dir = binaryDirectory;
                        if (!Path.IsPathRooted(dir))
                        {
                            dir = Path.Combine(Directory.GetCurrentDirectory(), dir);
                        }
                        binaryDirectories.Add(dir);
                    }
                }
                if (config.TemplateSpecDirectory != null)
                {
                    templateSpecDirectory = config.TemplateSpecDirectory;
                    if (!Path.IsPathRooted(templateSpecDirectory))
                    {
                        templateSpecDirectory = Path.Combine(Directory.GetCurrentDirectory(), templateSpecDirectory);
                    }
                }
                templatePackage = config.TemplatePackage;
                if (config.IdentityKeysType != null)
                {
                    identityKeysType = config.IdentityKeysType;
                }
                if (config.ExternalModules != null)
                {
                    externalModuleKeysTypes = config.ExternalModules.ToDictionary(m => m.Key, m => m.Value.IdentityKeysType ?? "Guid");
                    externalModuleTransients = config.ExternalModules.ToDictionary(m => m.Key, m => m.Value.Transients ?? []);
                    externalModuleTables = config.ExternalModules.ToDictionary(m => m.Key, m => m.Value.Tables ?? new Dictionary<string, string>());
                }
                if (config.ForcedPrefix != null)
                {
                    forcedPrefix = config.ForcedPrefix;
                }
                if (config.ZeroIsNoReference.HasValue)
                {
                    zeroIsNoReference = config.ZeroIsNoReference.Value;
                }
                if (config.OnlyOneDll.HasValue)
                {
                    onlyOneDll = config.OnlyOneDll.Value;
                }
                if (config.ModelParserEngineType != null)
                {
                    modelTypeParserEngineType = config.ModelParserEngineType;
                }
                if (config.TemplateParserEngineType != null)
                {
                    templateTypeParserEngineType = config.TemplateParserEngineType;
                }
                if (config.OverrideDestination != null)
                {
                    overrideDestination = config.OverrideDestination;
                }
            }
            else
            {
                foreach (string arg in args)
                {
                    if (arg.StartsWith("/projectDir:", StringComparison.Ordinal))
                    {
                        string projectDir = arg.Replace("/projectDir:", string.Empty);
                        projectName = new DirectoryInfo(projectDir).Name;
                    }
                    if (arg.StartsWith("/buildingDir:", StringComparison.Ordinal))
                    {
                        buildingDir = arg.Replace("/buildingDir:", string.Empty);
                    }
                    if (arg.StartsWith("/dllFolderPath:", StringComparison.Ordinal))
                    {
                        binaryDirectories = arg.Replace("/dllFolderPath:", string.Empty).Split("|").ToList();
                    }
                    if (arg.StartsWith("/identityKeysType:", StringComparison.Ordinal))
                    {
                        identityKeysType = arg.Replace("/identityKeysType:", string.Empty);
                    }
                    if (arg.StartsWith("/forcedPrefix:", StringComparison.Ordinal))
                    {
                        forcedPrefix = arg.Replace("/forcedPrefix:", string.Empty);
                    }
                    if (arg.StartsWith("/overrideDestination:", StringComparison.Ordinal))
                    {
                        overrideDestination = arg.Replace("/overrideDestination:", string.Empty);
                    }
                    if (arg.StartsWith("/onlyOneDll:", StringComparison.Ordinal))
                    {
                        if (bool.TryParse(arg.Replace("/onlyOneDll:", string.Empty), out bool tempOnlyOneDll))
                        {
                            onlyOneDll = tempOnlyOneDll;
                        }
                    }
                }

                templates = new string[] {};

                generatorTypeNames = new string[] {};
            }

            var scaffold = ScaffoldOption(args);
            var rewrite = RewriteOption(args);
            if (rewrite != ScaffoldRewrite.None && !scaffold)
            {
                throw new ArgumentException($"--rewrite only applies to --scaffold: it rewrites the scaffolded files listed in {ScaffoldOutput.FileName}.");
            }
            var reset = ResetOption(args);
            if (reset != ScaffoldReset.None)
            {
                if (!scaffold)
                {
                    throw new ArgumentException($"--reset only applies to --scaffold: it deletes the scaffolded files listed in {ScaffoldOutput.FileName}.");
                }
                if (rewrite != ScaffoldRewrite.None)
                {
                    throw new ArgumentException("--reset and --rewrite cannot be used together: --reset deletes the scaffolded files, and writes none.");
                }
                // neither models nor templates: burgr.output alone says what to delete
                ScaffoldOutput.Read(Path.Combine(specsDirectory, ScaffoldOutput.FileName), buildingDir).Reset(reset);
                return 0;
            }

            templateSpecDirectory = TemplateSpecDirectoryOption(args, callerDirectory) ?? templateSpecDirectory;
            if (templateSpecDirectory == null)
            {
                templateSpecDirectory = TemplatePackageResolver.Resolve(templatePackage ?? DefaultTemplatePackage());
            }

            // burgr.json first, then the template set's manifest, then burgr's defaults
            var manifest = TemplateManifest.Read(templateSpecDirectory);
            manifest?.CheckBurgrVersion();
            templates ??= manifest?.Templates ?? throw new ArgumentException($"No Templates in burgr.json nor in the {TemplateManifest.FileName} of {templateSpecDirectory}");
            generatorTypeNames ??= manifest?.Generators ?? DefaultGenerators;

            var harnessArg = args.FirstOrDefault(a => a.StartsWith("/harness:", StringComparison.Ordinal));
            if (harnessArg != null)
            {
                if (scaffold)
                {
                    throw new ArgumentException("--scaffold and --harness cannot be used together: the harness keeps AI agents out of generated files, and scaffolded files are not generated ones.");
                }
                var harnessTarget = Path.GetFullPath(harnessArg.Replace("/harness:", string.Empty), callerDirectory);
                (manifest ?? new TemplateManifest()).InstallHarness(templateSpecDirectory, harnessTarget);
            }

            foreach (string arg in args)
            {
                Console.Write(arg + " ");
            }

            if (!binaryDirectories.Any() && !string.IsNullOrEmpty(modelSpecDirectory))
            {
                binaryDirectories.Add(modelSpecDirectory);
            }

            Console.WriteLine("/dllFolderPath:" + string.Join('|', binaryDirectories));

            foreach (string dll in Directory.GetFiles(AppDomain.CurrentDomain.BaseDirectory, "*.dll"))
                referencedAssemblies.Add(Assembly.LoadFrom(dll));

            foreach (var binaryDirectory in binaryDirectories)
            {
                foreach (string dll in Directory.GetFiles(binaryDirectory, "*.dll"))
                    referencedAssemblies.Add(Assembly.LoadFrom(dll));
            }

            AppDomain.CurrentDomain.AssemblyResolve += ResolveAssembliesForLauncher;

            Type modelParserEngineType = Type.GetType(modelTypeParserEngineType);
            if (modelParserEngineType == null)
            {
                throw new ArgumentException($"{modelTypeParserEngineType} could not be found");
            }

            Type templateParserEngineType = Type.GetType(templateTypeParserEngineType);
            if (templateParserEngineType == null)
            {
                throw new ArgumentException($"{templateTypeParserEngineType} could not be found");
            }

            List<IGenerator> generators = new List<IGenerator>();
            foreach (var generatorTypeName in generatorTypeNames)
            {
                var type = Type.GetType(generatorTypeName);
                if (type == null)
                {
                    throw new ArgumentException($"{generatorTypeName} could not be found");
                }
                generators.Add(Activator.CreateInstance(type) as IGenerator);
            }

            IModelParserEngine modelParserEngine = Activator.CreateInstance(modelParserEngineType) as IModelParserEngine;
            modelParserEngine.ModelsDirectory = modelSpecDirectory;
            modelParserEngine.ProjectName = projectName;
            modelParserEngine.NamespaceName = namespaceName;

            ITemplateParserEngine templateParserEngine = Activator.CreateInstance(templateParserEngineType) as ITemplateParserEngine;
            templateParserEngine.TemplatesDirectory = templateSpecDirectory;
            templateParserEngine.ProjectName = projectName;
            templateParserEngine.NamespaceName = namespaceName;

            AppDomain.CurrentDomain.AssemblyResolve -= ResolveAssembliesForLauncher;

            GeneratorSettings settings = new()
            {
                // input
                ProjectName = projectName,
                NamespaceName = namespaceName,
                TemplateSpecDirectory = templateSpecDirectory,
                ProjectFileTemplate = manifest?.ProjectFile == null ? null : File.ReadAllText(Path.Combine(templateSpecDirectory, manifest.ProjectFile)),
                // internal
                IdentityKeysType = identityKeysType,
                ExternalModuleKeysTypes = externalModuleKeysTypes,
                ExternalModuleTransients = externalModuleTransients,
                ExternalModuleTables = externalModuleTables,
                ForcedPrefix = forcedPrefix,
                ZeroIsNoReference = zeroIsNoReference,
                OverrideDestination = overrideDestination,
                BuildingDirectory = buildingDir,
                Templates = string.Join("|", templates),
                OnlyOneDll = onlyOneDll,
                ModelParserEngine = modelParserEngine,
                TemplateParserEngine = templateParserEngine,
                Generators = generators,
                GeneratedFilePrefix = generatedFilePrefix,
                GeneratedFileSuffix = generatedFileSuffix,
                FrameworkFileSuffix = frameworkFileSuffix,
                Scaffold = scaffold,
                Rewrite = rewrite,
                ScaffoldOutputPath = Path.Combine(specsDirectory, ScaffoldOutput.FileName),
                Tokens = manifest?.Tokens ?? new TemplateTokens(),
                EnumType = manifest?.EnumType ?? new TemplateEnumType(),
                SimpleTypeNames = manifest?.GetSimpleTypeNames() ?? SimpleTypeNames.FullName,
                NullableReferenceTypes = manifest?.NullableReferenceTypes ?? true,
                SqlTypes = manifest?.SqlTypes ?? new(),
                ToRemoveAtGenerationIdentifier = toRemoveAtGenerationIdentifier,
                ToRemoveIfNoAPIIdentifier = toRemoveIfNoAPIIdentifier
            };
            BurgrPlayer Burgr = new();
            Burgr.Init(settings);
            Burgr.ParseModels();
            if (manifest?.SupportedFeatures != null && modelParserEngine is IModelFeatures modelFeatures)
            {
                manifest.CheckFeatures(modelFeatures.GetUsedFeatures());
            }
            Console.WriteLine($"Models parsed: {Burgr.modelsRepository.modelDescriptions.Values.SelectMany(v => v.ModelDescriptors).Count()}");
            Burgr.ParseTemplates();
            Console.WriteLine($"Templates parsed: {Burgr.sourceTemplates.Count()}");
            Burgr.Generate();

            return 0;
        }

        // --name=value is the same option as /name:value. Git Bash rewrites an argument such as
        // /harness:. into a Windows path list (C:\Program Files\Git\harness;.), but leaves
        // --harness=. alone. An argument burgr does not know is refused, not ignored: a
        // rewritten or misspelt option would otherwise do nothing, silently.
        private static string[] NormalizeOptions(string[] args)
        {
            var normalized = args.Select(arg =>
            {
                if (arg.StartsWith("--", StringComparison.Ordinal) && FlagNames.Contains(arg[2..], StringComparer.Ordinal))
                {
                    return "/" + arg[2..] + ":true";
                }
                var equals = arg.IndexOf('=');
                return arg.StartsWith("--", StringComparison.Ordinal) && equals > 2
                    ? "/" + arg[2..equals] + ":" + arg[(equals + 1)..]
                    : arg;
            }).ToArray();

            for (var i = 0; i < normalized.Length; i++)
            {
                var arg = normalized[i];
                // the configuration itself, or the specs directory (no path has a ; but a rewritten one)
                if (i == 0 && (arg.StartsWith("{", StringComparison.Ordinal) || (!IsOption(arg) && !arg.Contains(';'))))
                {
                    continue;
                }
                var option = System.Text.RegularExpressions.Regex.Match(arg, "^/([A-Za-z]+):");
                if (option.Success && OptionNames.Contains(option.Groups[1].Value, StringComparer.Ordinal))
                {
                    continue;
                }

                var message = $"Unknown argument '{args[i]}'. burgr takes the specs directory first, then options written --name=value or /name:value: {string.Join(", ", OptionNames.Select(n => "--" + n))}.";
                if (arg.Contains(';'))
                {
                    message += " Git Bash rewrites an argument such as /harness:. into a Windows path: write --harness=. instead.";
                }
                throw new ArgumentException(message);
            }
            return normalized;
        }

        private static bool IsOption(string arg)
        {
            return arg.StartsWith("/", StringComparison.Ordinal) && !Directory.Exists(arg)
                && System.Text.RegularExpressions.Regex.IsMatch(arg, "^/[A-Za-z]+:");
        }

        private static string TemplateSpecDirectoryOption(string[] args, string callerDirectory)
        {
            var arg = args.FirstOrDefault(a => a.StartsWith("/templateSpecDirectory:", StringComparison.Ordinal));
            return arg == null ? null : Path.GetFullPath(arg.Replace("/templateSpecDirectory:", string.Empty), callerDirectory);
        }

        private static bool ScaffoldOption(string[] args)
        {
            var arg = args.FirstOrDefault(a => a.StartsWith("/scaffold:", StringComparison.Ordinal));
            if (arg == null)
            {
                return false;
            }
            return bool.TryParse(arg.Replace("/scaffold:", string.Empty), out var scaffold)
                ? scaffold
                : throw new ArgumentException($"'{arg}': --scaffold takes no value, or true / false.");
        }

        private static ScaffoldRewrite RewriteOption(string[] args)
        {
            var arg = args.FirstOrDefault(a => a.StartsWith("/rewrite:", StringComparison.Ordinal));
            return arg?.Replace("/rewrite:", string.Empty) switch
            {
                null or "false" => ScaffoldRewrite.None,
                "true" => ScaffoldRewrite.Unchanged,
                "force" => ScaffoldRewrite.Force,
                _ => throw new ArgumentException($"'{arg}': --rewrite takes no value, or true / false / force."),
            };
        }

        private static ScaffoldReset ResetOption(string[] args)
        {
            var arg = args.FirstOrDefault(a => a.StartsWith("/reset:", StringComparison.Ordinal));
            return arg?.Replace("/reset:", string.Empty) switch
            {
                null or "false" => ScaffoldReset.None,
                "true" => ScaffoldReset.Unchanged,
                "force" => ScaffoldReset.Force,
                _ => throw new ArgumentException($"'{arg}': --reset takes no value, or true / false / force."),
            };
        }

        // A specs directory missing or empty gets the starter model of the template set given on
        // the command line, or of the default set: `dotnet burgr specs/` works in an empty folder.
        // There is no burgr.json yet to pick another set from.
        private static void WriteStarterIfEmpty(string specsDirectory, string callerDirectory, string[] args)
        {
            if (Directory.Exists(specsDirectory) && Directory.EnumerateFileSystemEntries(specsDirectory).Any())
            {
                return;
            }

            var templateSpecDirectory = TemplateSpecDirectoryOption(args, callerDirectory) ?? TemplatePackageResolver.Resolve(DefaultTemplatePackage());
            var manifest = TemplateManifest.Read(templateSpecDirectory) ?? new TemplateManifest();
            manifest.CheckBurgrVersion();
            manifest.WriteStarter(templateSpecDirectory, Path.GetFullPath(specsDirectory, callerDirectory));
        }

        // without any template source, the default set at burgr's own version
        private static TemplatePackageConfig DefaultTemplatePackage()
        {
            var version = TemplateManifest.CurrentBurgrVersion()
                ?? throw new InvalidOperationException($"No template source: set TemplateSpecDirectory or TemplatePackage in burgr.json, or pass --templateSpecDirectory=. A development build of burgr has no version to pick the default set {DefaultTemplatePackageId} with.");
            return new TemplatePackageConfig { Id = DefaultTemplatePackageId, Version = version.ToString(3) };
        }

        // burgr.json, whatever its case: file systems other than Windows' are case-sensitive.
        private static string FindConfigFile()
        {
            return Directory.GetFiles(Directory.GetCurrentDirectory(), "*.json")
                .Where(f => string.Equals(Path.GetFileName(f), "burgr.json", StringComparison.OrdinalIgnoreCase))
                .OrderBy(f => f, StringComparer.Ordinal)
                .FirstOrDefault();
        }

        private static Assembly ResolveAssembliesForLauncher(object sender, ResolveEventArgs args)
        {
            foreach (var assembly in referencedAssemblies)
            {
                string assemblySimplifiedName = assembly.FullName.Split(",")[0];
                string argSimplifiedName = args.Name.Split(",")[0];
                if (assemblySimplifiedName == argSimplifiedName)
                    return assembly;
            }

            throw new Exception("Could not load assembly " + args.Name + " requested by " + args.RequestingAssembly);
        }
    }
}
