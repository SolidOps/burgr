using SolidOps.Burgr.Core;
using SolidOps.Burgr.Core.Descriptors;
using System.Globalization;

namespace SolidOps.Burgr.Essential.Generators.ConversionServices;

// _SQLTYPE_: the SQL Server column type of a simple, enum or reference property, without
// NULL / NOT NULL. The SqlTypes of burgr-templates.json replace a type, named as in the YAML
// model ("datetime"), "enum" or "reference"; {size} in a string type is the field size. A
// reference has the type of the referenced key (IdentityKeysType) without "reference".
public static class SqlServerTypes
{
    public const string EnumKey = "enum";
    public const string ReferenceKey = "reference";
    private const string Size = "{size}";

    private static readonly Dictionary<Type, string> Defaults = new()
    {
        { typeof(byte), "TINYINT" },
        { typeof(sbyte), "SMALLINT" },
        { typeof(short), "SMALLINT" },
        { typeof(ushort), "INT" },
        { typeof(int), "INT" },
        { typeof(uint), "BIGINT" },
        { typeof(long), "BIGINT" },
        { typeof(ulong), "DECIMAL(20,0)" },
        { typeof(float), "REAL" },
        { typeof(double), "FLOAT" },
        { typeof(decimal), "DECIMAL(18,2)" },
        { typeof(bool), "BIT" },
        { typeof(char), "NCHAR(1)" },
        { typeof(string), "NVARCHAR(" + Size + ")" },
        { typeof(DateTime), "DATETIME2" },
        { typeof(TimeSpan), "TIME" },
        { typeof(Guid), "UNIQUEIDENTIFIER" },
    };

    public static string Get(ModelDescriptor property)
    {
        CheckOverrides();

        if (property.Is("List"))
        {
            throw new InvalidOperationException($"No SQL Server type for the list {property.Parent?.Name}.{property.Name}: a list is not a column.");
        }

        if (property.Get("PropertyType") == "Model" || property.Get("PropertyType") == "ReferencedModel")
        {
            return Reference(property);
        }

        if (property.Get("PropertyType") == "Enum")
        {
            return GeneratorOptions.SqlTypes.TryGetValue(EnumKey, out var enumType) ? enumType : "INT";
        }

        var name = property.Get("SimpleType");
        var type = BaseConversionService.ReverseAliases[name];
        if (!GeneratorOptions.SqlTypes.TryGetValue(name, out var sqlType) && !Defaults.TryGetValue(type, out sqlType))
        {
            throw new InvalidOperationException($"No SQL Server type for '{name}': add it to the SqlTypes of {TemplateManifest.FileName}.");
        }
        return sqlType.Replace(Size, FieldSize(property));
    }

    private static string Reference(ModelDescriptor property)
    {
        if (property.GetRelated("Object")?.Get("DomainType") == DomainType.ValueObject.ToString())
        {
            throw new InvalidOperationException($"No SQL Server type for {property.Parent?.Name}.{property.Name}: a value object is not a column.");
        }
        if (GeneratorOptions.SqlTypes.TryGetValue(ReferenceKey, out var referenceType))
        {
            return referenceType;
        }
        var keyType = (property.Get("IdentityKeysType") ?? GeneratorOptions.IdentityKeysType ?? "Guid").ToLowerInvariant();
        return BaseConversionService.ReverseAliases.TryGetValue(keyType, out var type) && Defaults.TryGetValue(type, out var sqlType)
            ? sqlType
            : throw new InvalidOperationException($"No SQL Server type for the key type '{keyType}' of {property.Parent?.Name}.{property.Name}: add '{ReferenceKey}' to the SqlTypes of {TemplateManifest.FileName}.");
    }

    private static string FieldSize(ModelDescriptor property)
    {
        var fieldSize = property.Get<int?>("FieldSize");
        if (fieldSize.HasValue && fieldSize.Value > 0)
        {
            return fieldSize.Value.ToString(CultureInfo.InvariantCulture);
        }
        return property.Is("MaxSize") ? "MAX" : Constants.StandardMaxSize.ToString(CultureInfo.InvariantCulture);
    }

    private static void CheckOverrides()
    {
        var unknown = GeneratorOptions.SqlTypes.Keys
            .Where(k => k != EnumKey && k != ReferenceKey && !BaseConversionService.ReverseAliases.ContainsKey(k))
            .Order(StringComparer.Ordinal)
            .ToList();
        if (unknown.Count > 0)
        {
            throw new InvalidOperationException($"SqlTypes of {TemplateManifest.FileName}: unknown type {string.Join(", ", unknown)}. Use a simple type of the YAML model, '{EnumKey}' or '{ReferenceKey}'.");
        }
    }
}
