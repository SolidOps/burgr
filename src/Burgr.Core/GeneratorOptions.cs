namespace SolidOps.Burgr.Core
{
    public enum SimpleTypeNames
    {
        // System.String, System.Int32
        FullName,
        // string, int: C# keywords, the other types keep their full name (System.DateTime)
        Keyword,
    }

    public static class GeneratorOptions
    {
        public class Tags
        {
            public const string StartLoopKeyword = "#region ";
            public const string EndLoopKeyword = "#endregion ";
        }
        public static string BuildingDirectory { get; set; }

        public static string NamespaceName { get; set; }

        public static readonly string[] SupportedIdentityKeysTypes = ["Guid", "long"];

        public static string IdentityKeysType { get; set; }

        public static Dictionary<string, string> ExternalModuleKeysTypes { get; set; } = new();

        public static string GetExternalIdentityKeysType(string fullModuleName)
        {
            return ExternalModuleKeysTypes.TryGetValue(fullModuleName, out var type) ? type : "Guid";
        }

        public static Dictionary<string, string[]> ExternalModuleTransients { get; set; } = new();

        // Tables of external objects, by module then object name, from ExternalModules.<module>.Tables
        public static Dictionary<string, Dictionary<string, string>> ExternalModuleTables { get; set; } = new();

        public static string GetExternalTableName(string fullModuleName, string objectName)
        {
            return ExternalModuleTables.TryGetValue(fullModuleName, out var tables) && tables.TryGetValue(objectName, out var table) ? table : null;
        }

        public static bool IsExternalTransient(string fullModuleName, string objectName)
        {
            return ExternalModuleTransients.TryGetValue(fullModuleName, out var transients) && transients.Contains(objectName);
        }
        public static string ForcedPrefix { get; set; }
        // true: the default identifier (0) means "no reference" (databases without foreign
        // keys, such as PrestaShop's): it is written as is, and not checked for existence.
        public static bool ZeroIsNoReference { get; set; }
        public static Dictionary<string, string> OverrideDestinations { get; set; }

        public static bool OnlyOneDll { get; set; }

        public static bool Scaffold { get; set; }

        // type of an enum outside its own templates (method parameters and results...): <module namespace><prefix><Name><suffix>
        public static string EnumTypePrefix { get; set; } = TemplateEnumType.DefaultPrefix;
        public static string EnumTypeSuffix { get; set; } = TemplateEnumType.DefaultSuffix;

        public static SimpleTypeNames SimpleTypeNames { get; set; }

        // false: a nullable string is written string, not string? (C# without nullable reference types)
        public static bool NullableReferenceTypes { get; set; } = true;

        // SQL Server column types replacing the defaults of _SQLTYPE_, by YAML type name or "enum"
        public static Dictionary<string, string> SqlTypes { get; set; } = new();
    }
}
