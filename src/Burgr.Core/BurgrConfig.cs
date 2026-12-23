using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SolidOps.Burgr.Core
{
    public class BurgrConfig
    {
        public string ProjectName { get; set; }
        public string NamespaceName { get; set; }
        public string ModelParserEngineType { get; set; }
        public string TemplateParserEngineType { get; set; }

        public string ModelSpecDirectory { get; set; }
        public string[] BinaryDirectories { get; set; }
        public string TemplateSpecDirectory { get; set; }
        public TemplatePackageConfig TemplatePackage { get; set; }
        public string BuildingDirectory { get; set; }
        public string IdentityKeysType { get; set; }
        public Dictionary<string, ExternalModuleConfig> ExternalModules { get; set; }
        public bool? OnlyOneDll { get; set; }
        public string ForcedPrefix { get; set; }
        public bool? ZeroIsNoReference { get; set; }
        public string OverrideDestination { get; set; }
        public string[] Templates { get; set; }
        public string[] Generators { get; set; }

        public string GeneratedFilePrefix { get; set; }

        public string GeneratedFileSuffix { get; set; }

        public string FrameworkFileSuffix { get; set; }

        public string ToRemoveAtGenerationIdentifier { get; set; }
        public string ToRemoveIfNoAPIIdentifier { get; set; }
    }

    public class TemplatePackageConfig
    {
        public string Id { get; set; }
        public string Version { get; set; }
        public string Source { get; set; }
    }

    public class ExternalModuleConfig
    {
        public string IdentityKeysType { get; set; }
        // Transients of the external module referenced by this one (anything else is an
        // aggregate root).
        public string[] Transients { get; set; }
        // Tables of the external objects whose table is not their PascalCase plural, by
        // object name as in the reference type ("service_category": "ServiceCategories").
        public Dictionary<string, string> Tables { get; set; }
    }
}
