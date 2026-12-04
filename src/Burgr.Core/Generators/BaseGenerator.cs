using SolidOps.Burgr.Core;
using SolidOps.Burgr.Core.Descriptors;
using SolidOps.Burgr.Core.Generators;
using SolidOps.Burgr.Core.Template;

namespace SolidOps.Burgr.Core.Generators
{
    public abstract class BaseGenerator : IGenerator
    {
        public abstract string DescriptorType { get; }

        public virtual string AimedModelDescriptorType { get; } = null;

        public ITemplateParser TemplateParser { get; protected set; }

        public List<IGenerator> SubGenerators { get; private set; } = new List<IGenerator>();

        private int GenerateCount { get; set; }

        public virtual void BeforeGenerate(List<ModelDescriptor> models, TemplateDescriptor template)
        {
            GenerateCount = 0;
        }

        protected virtual string CheckIfApply(ModelDescriptor model, TemplateDescriptor template)
        {
            return null;
        }

        private IModelParser _modelParser = null;
        protected virtual IModelParser InstantiateModelParser(string modelParserType)
        {
            return null;
        }

        public string ModelParserType { get; private set; }

        public void SetModelParserType(string modelParserType)
        {
            ModelParserType = modelParserType;

            if (SubGenerators == null)
                return;

            foreach (var subGenerator in SubGenerators)
            {
                subGenerator?.SetModelParserType(modelParserType);
            }

        }

        public IModelParser GetModelParser(string modelParserType)
        {
            if (_modelParser == null)
            {
                _modelParser = InstantiateModelParser(modelParserType);
            }

            return _modelParser;
        }

        public virtual void ParseModel(IModelParserEngine modelParserEngine, ModelDescriptionsRepository modelsRepository, List<IGenerator> generators)
        {
            SetModelParserType(modelParserEngine.ModelParserType);

            _modelParser = GetModelParser(modelParserEngine.ModelParserType);

            _modelParser?.ParseModel(modelParserEngine, modelsRepository, generators);
        }

        public virtual string Generate(string content, ModelDescriptor model, TemplateDescriptor template, string modelPrefix, string modelSuffix)
        {
            string reason = CheckIfApply(model, template);
            if (reason == null)
            {
                GenerateCount++;
                List<TemplateDescriptor> templateChildren = template.GetChildren();
                List<ModelDescriptor> modelChildren = model.GetChildren();
                if (templateChildren != null && modelChildren != null)
                {
                    string templateResult = string.Empty;
                    foreach (TemplateDescriptor childTemplate in templateChildren)
                    {
                        IGenerator childGenerator = SubGenerators.SingleOrDefault(r => r.DescriptorType == childTemplate.DescriptorType);
                        if (childGenerator == null)
                        {
                            continue;
                        }

                        string generatorDescriptorType = childGenerator.DescriptorType;
                        if (childGenerator.AimedModelDescriptorType != null)
                            generatorDescriptorType = childGenerator.AimedModelDescriptorType;

                        List<ModelDescriptor> childrenModels = modelChildren.Where(md => md.DescriptorType == generatorDescriptorType).ToList();

                        childGenerator.BeforeGenerate(childrenModels, childTemplate);
                        string subResult = string.Empty;
                        foreach (ModelDescriptor childModel in childrenModels)
                        {
                            string childResult = childGenerator.Generate(childTemplate.Content, childModel, childTemplate, modelPrefix, modelSuffix) + Utilities.SingleNewLine;
                            childResult = childGenerator.Clean(childResult, childModel, template);
                            subResult += childResult;
                        }
                        subResult = childGenerator.AfterGenerate(subResult, childTemplate);
                        if (string.IsNullOrWhiteSpace(subResult))
                        {
                            content = RemoveIndentationBefore(content, childTemplate.Content);
                        }
                        content = content.Replace(childTemplate.Content, subResult + Utilities.SingleNewLine);
                    }
                }
                content = content.Replace("MODELNAME", model.Name);
                return content;
            }

            return string.Empty;
        }

        // A loop that writes nothing takes away the indentation of its region line, which
        // would otherwise stay as a line of whitespace, kept as a blank line.
        private static string RemoveIndentationBefore(string content, string region)
        {
            int index = content.IndexOf(region, StringComparison.Ordinal);
            while (index >= 0)
            {
                int lineStart = index == 0 ? 0 : content.LastIndexOf('\n', index - 1) + 1;
                string marker = content[lineStart..index];
                string indentation = marker[..(marker.Length - marker.TrimStart(' ', '\t').Length)];
                if (indentation.Length > 0 && marker[indentation.Length..].StartsWith(GeneratorOptions.Tags.StartLoopKeyword, StringComparison.Ordinal))
                {
                    content = content.Remove(lineStart, indentation.Length);
                    index -= indentation.Length;
                }
                index = content.IndexOf(region, index + region.Length, StringComparison.Ordinal);
            }
            return content;
        }

        public virtual string Clean(string content, ModelDescriptor model, TemplateDescriptor template)
        {
            IEnumerable<string> lines = content.Split("\n").Skip(1);
            string result = string.Join("\n", lines);
            return result;
        }

        public virtual string AfterGenerate(string content, TemplateDescriptor template)
        {
            if (GenerateCount == 0)
            {
                return Utilities.SingleNewLine;
            }
            string header = GetHeader(template);
            // the indentation of the region line is that of the header, or of the first line without it
            if (header.Length == 0)
            {
                content = content.TrimStart(' ', '\t');
            }
            return header + content + Utilities.SingleNewLine;
        }

        public virtual string GetHeader(TemplateDescriptor descriptor)
        {
            if (GeneratorOptions.Scaffold)
            {
                return string.Empty;
            }
            return GetCommentMarkerStart(descriptor.DestinationLanguage) + descriptor.DescriptorType + " " + descriptor.Headers + GetCommentMarkerEnd(descriptor.DestinationLanguage) + Utilities.SingleNewLine;
        }

        public static string GetCommentMarkerStart(string language)
        {
            return language switch
            {
                "MySQL" => "-- ",
                "HTML" => "<!--",
                "PUML" => "' ",
                _ => "// ",
            };
        }

        public static string GetCommentMarkerEnd(string language)
        {
            return language switch
            {
                "HTML" => "-->",
                _ => "",
            };
        }
    }

    public enum NavigationType
    {
        None = 0,
        Single = 1,
        List = 2,
        Both = 3
    }

    public enum ArrayOption
    {
        Both = 0,
        OnlyArray = 1,
        OnlyNonArray = 2
    }
}
