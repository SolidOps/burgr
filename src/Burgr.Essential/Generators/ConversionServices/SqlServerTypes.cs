using SolidOps.Burgr.Core;
using SolidOps.Burgr.Core.Descriptors;
using System.Globalization;

namespace SolidOps.Burgr.Essential.Generators.ConversionServices;

// _SQLTYPE_: the SQL Server column type of a simple or enum property, without NULL / NOT NULL.
// The SqlTypes of burgr-templates.json replace a type, named as in the YAML model ("datetime")
// or "enum"; {size} in a string type is the field size.
public static class SqlServerTypes
{
    public const string EnumKey = "enum";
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
            .Where(k => k != EnumKey && !BaseConversionService.ReverseAliases.ContainsKey(k))
            .Order(StringComparer.Ordinal)
            .ToList();
        if (unknown.Count > 0)
        {
            throw new InvalidOperationException($"SqlTypes of {TemplateManifest.FileName}: unknown type {string.Join(", ", unknown)}. Use a simple type of the YAML model or '{EnumKey}'.");
        }
    }
}
