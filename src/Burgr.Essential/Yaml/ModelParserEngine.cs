using SolidOps.Burgr.Core;
using SolidOps.Burgr.Core.Descriptors;
using SolidOps.Burgr.Core.Generators;
using SolidOps.Burgr.Essential.Generators;
using SolidOps.Burgr.Essential.Generators.Objects;
using SolidOps.Burgr.Essential.Generators.Services;
using SolidOps.Burgr.Essential.Yaml.Model;

namespace SolidOps.Burgr.Essential.Yaml;

public class ModelParserEngine : IModelParserEngine, IModelFeatures
{
    public bool IsInitialized { get; set; } = false;

    public string ModelParserType => "Yaml";

    public string ModelsDirectory { get; set; }
    public string ProjectName { get; set; }
    public string NamespaceName { get; set; }

    public Dictionary<string, YamlModelContentV1> YamlModelContentByModule { get; set; }

    public ModelParserEngine()
    {

    }

    public ModelParserEngine(string modelsDirectory, string moduleName, string namespaceName)
    {
        ModelsDirectory = modelsDirectory;
        ProjectName = moduleName;
        NamespaceName = namespaceName;
    }

    public void BeforeParsing()
    {
        if (!IsInitialized)
        {
            List<string> patterns = new()
            {
                "*.yaml"
            };
            List<string> specFiles = new();
            foreach (string pattern in patterns)
            {
                var files = Directory.GetFiles(ModelsDirectory, pattern, SearchOption.AllDirectories);
                specFiles.AddRange(FileSystemOrder.SortRecursive(files, ModelsDirectory));
            }

            if (specFiles.Count == 0)
            {
                throw new Exception("can't find any model in " + ModelsDirectory);
            }

            YamlModelContentByModule = new Dictionary<string, YamlModelContentV1>();

            foreach (string file in specFiles)
            {
                var fileInfo = new FileInfo(file);
                var directoryInfo = new DirectoryInfo(ModelsDirectory);

                string relativeDirectory = Path.GetRelativePath(directoryInfo.FullName, fileInfo.DirectoryName);
                string moduleName = relativeDirectory == "."
                    ? string.Empty
                    : relativeDirectory.Replace("\\", string.Empty).Replace("/", string.Empty);

                if (!YamlModelContentByModule.ContainsKey(moduleName))
                {
                    YamlModelContentByModule.Add(moduleName, new YamlModelContentV1());
                }
                YamlModelContentV1 yamlModelContent = YamlModelContentByModule[moduleName];

                var lines = File.ReadLines(file).ToList();
                var version = lines.First().Replace("burgr-model-version: ", string.Empty);

                lines.RemoveAt(0);

                if (version == "1.0.0")
                {
                    var yaml = String.Join("\r\n", lines);
                    var fileContent = new YamlDotNet.Serialization.Deserializer().Deserialize<YamlModelContentV1>(yaml);
                    YamlComments.Attach(fileContent, YamlComments.Read(yaml));
                    if (fileContent.area != null)
                    {
                        if (!System.Text.RegularExpressions.Regex.IsMatch(fileContent.area, "^[a-z][a-z0-9_]*$"))
                        {
                            throw new Exception($"area must be in lower case : {fileContent.area} in {fileInfo.Name}");
                        }
                        if (yamlModelContent.area != null && yamlModelContent.area != fileContent.area)
                        {
                            throw new Exception($"the model files of a module declare one area: {yamlModelContent.area} and {fileContent.area} in {fileInfo.Name}");
                        }
                        yamlModelContent.area = fileContent.area;
                    }
                    if (fileContent.enums != null)
                    {
                        foreach (var @enum in fileContent.enums)
                        {
                            yamlModelContent.enums.Add(@enum.Key, @enum.Value);
                        }
                    }
                    if (fileContent.entities != null)
                    {
                        foreach (var entity in fileContent.entities)
                        {
                            yamlModelContent.entities.Add(entity.Key, entity.Value);
                        }
                    }
                    if (fileContent.aggregate_roots != null)
                    {
                        foreach (var aggregate_root in fileContent.aggregate_roots)
                        {
                            yamlModelContent.aggregate_roots.Add(aggregate_root.Key, aggregate_root.Value);
                        }
                    }
                    if (fileContent.transients != null)
                    {
                        foreach (var transient in fileContent.transients)
                        {
                            yamlModelContent.transients.Add(transient.Key, transient.Value);
                        }
                    }
                    if (fileContent.services != null)
                    {
                        foreach (var service in fileContent.services)
                        {
                            yamlModelContent.services.Add(service.Key, service.Value);
                        }
                    }
                    if (fileContent.value_objects != null)
                    {
                        foreach (var value_object in fileContent.value_objects)
                        {
                            yamlModelContent.value_objects.Add(value_object.Key, value_object.Value);
                        }
                    }
                    if (fileContent.events != null)
                    {
                        foreach (var @event in fileContent.events)
                        {
                            yamlModelContent.events.Add(@event.Key, @event.Value);
                        }
                    }
                }
            }

            IsInitialized = true;
        }
    }

    public void AfterParsing(ModelDescriptionsRepository modelsRepository)
    {
        foreach (var kvpModule in YamlModelContentByModule.Where(m => m.Value.area != null))
        {
            string fullModuleName = NamespaceName + "." + ProjectName + (kvpModule.Key == string.Empty ? string.Empty : "." + kvpModule.Key);
            if (modelsRepository.modelDescriptions.TryGetValue(fullModuleName, out FullModelDescription description))
            {
                description.Area = ConversionHelper.ConvertToPascalCase(kvpModule.Value.area);
            }
        }

        // build exposed types
        List<string> exposedTypes = new();
        foreach (KeyValuePair<string, FullModelDescription> kvp in modelsRepository.modelDescriptions)
        {
            FullModelDescription description = kvp.Value;

            // for each model that has at least one resource
            foreach (ModelDescriptor model in description.ModelDescriptors.Where(m => m.DescriptorType == ObjectGenerator.Name))
            {
                if (model.GetChildren(DescriptorTypes.RESOURCE_DEFINITION_DESCRIPTOR).Count() > 0
                    || model.Get("DomainType") == DomainType.Transient.ToString()
                    || model.Is("ForceExposed"))
                {
                    AddType(exposedTypes, model, modelsRepository);
                }
            }

            // foreach model as output or param of a service
            foreach (ModelDescriptor service in description.ModelDescriptors.Where(m => m.DescriptorType == ServiceGenerator.Name))
            {
                string[] descriptors = new string[] {
                    VoidServiceMethodGenerator.Name,
                    SimpleServiceMethodGenerator.Name,
                    ModelServiceMethodGenerator.Name,
                    ModelListServiceMethodGenerator.Name,
                    IdentityServiceMethodGenerator.Name
                };
                foreach (ModelDescriptor method in service.GetChildren(descriptors))
                {
                    AddRelatedType(exposedTypes, method, modelsRepository);

                    foreach (ModelDescriptor parameter in method.GetChildren(DescriptorTypes.SERVICE_METHOD_PARAMETER_DESCRIPTOR))
                    {
                        AddRelatedType(exposedTypes, parameter, modelsRepository);
                    }
                }
            }
        }

        foreach (KeyValuePair<string, FullModelDescription> kvp in modelsRepository.modelDescriptions)
        {
            foreach (ModelDescriptor model in kvp.Value.ModelDescriptors.Where(m => m.DescriptorType == ObjectGenerator.Name))
            {
                model.Set("Exposed", exposedTypes.Contains(model.FullModuleName + "." + model.Name).ToString());
            }
        }
    }

    private void AddRelatedType(List<string> exposedTypes, ModelDescriptor descriptor, ModelDescriptionsRepository modelsRepository)
    {
        var related = descriptor.GetRelated("Object");
        if (related != null)
            AddType(exposedTypes, related, modelsRepository);
    }

    private void AddType(List<string> exposedTypes, ModelDescriptor descriptor, ModelDescriptionsRepository modelsRepository)
    {
        string type = descriptor.FullModuleName + "." + descriptor.Name;

        AddType(exposedTypes, type, modelsRepository);
    }

    private void AddType(List<string> exposedTypes, string type, ModelDescriptionsRepository modelsRepository)
    {
        if (type.EndsWith("[]", StringComparison.Ordinal))
        {
            AddType(exposedTypes, type.Replace("[]", ""), modelsRepository);
        }
        else if (!exposedTypes.Contains(type))
        {
            ModelDescriptor model = GetModelObjectInList(type, modelsRepository.modelDescriptions);
            if (model != null)
            {
                exposedTypes.Add(type);
                foreach (ModelDescriptor property in model.GetChildren(PropertyGenerator.Name))
                {
                    if (property.Get("PropertyType") == "Model")
                    {
                        if (!property.Is("Private"))
                        {
                            AddType(exposedTypes, property.GetRelated("Object"), modelsRepository);
                        }
                    }
                }
            }
        }
    }

    public static ModelDescriptor GetModelObjectInList(string fullType, Dictionary<string, FullModelDescription> modelDescriptions)
    {
        foreach (KeyValuePair<string, FullModelDescription> kvp in modelDescriptions)
        {
            foreach (ModelDescriptor mo in kvp.Value.ModelDescriptors.Where(m => m.DescriptorType == ObjectGenerator.Name))
            {
                if (mo.FullModuleName + "." + mo.Name == fullType)
                {
                    return mo;
                }
            }
        }

        return null;
    }

    public static string GetModuleName(TypeInfo typeInfo, string namespaceName, string moduleName)
    {
        var subModule = GetSubModule(typeInfo, namespaceName, moduleName);

        if (subModule != null)
            return moduleName + "." + subModule;

        return moduleName;
    }

    private static string GetSubModule(TypeInfo typeInfo, string namespaceName, string moduleName)
    {
        throw new NotImplementedException();
    }

    public IReadOnlyCollection<string> GetUsedFeatures() => ModelFeatures.Detect(YamlModelContentByModule);

    public void Dispose() { }
}
