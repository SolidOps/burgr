using SolidOps.Burgr.Core;
using SolidOps.Burgr.Core.Descriptors;
using SolidOps.Burgr.Core.Generators;
using SolidOps.Burgr.Essential.Generators.ConversionServices;
using System.Text.RegularExpressions;

namespace SolidOps.Burgr.Essential.Generators.Objects;

public partial class PropertyGenerator : BaseBurgrGenerator, IGenerator
{
    public static string Name = "Property";
    private const string SqlTypeToken = "_SQLTYPE_";
    private const string SqlNameToken = "_SQLNAME_";
    private const string SqlNullToken = "_SQLNULL_";
    private const string SqlDefaultToken = "_SQLDEFAULT_";
    private const string SqlReferencedTableToken = "_SQLREFTABLE_";
    public override string DescriptorType => Name;

    public List<string> KnownSuffixes { get; set; } = new() { "Data", "Aggregate", "Entity", "DTO", "Model", "" };

    public PropertyGenerator()
    {
        TemplateParser = new PropertyTemplateParser();
    }

    public override void BeforeGenerate(List<ModelDescriptor> models, TemplateDescriptor template)
    {
        base.BeforeGenerate(models, template);

        List<string> domainTypes = new();
        if (template.Is("Aggregate"))
        {
            domainTypes.Add("Aggregate");
        }

        if (template.Is("Entity"))
        {
            domainTypes.Add("Entity");
        }

        if (template.Is("Transient"))
        {
            domainTypes.Add("Transient");
        }

        if (template.Is("ValueObject"))
        {
            domainTypes.Add("ValueObject");
        }

        if (domainTypes.Count > 0)
        {
            template.Set("DomainTypes", string.Join("|", domainTypes));
        }

        if ((template.Is("SingleNavigation") && template.Is("ListNavigation")) || template.Is("BothNavigation"))
        {
            template.Set("Navigation", NavigationType.Both.ToString());
        }
        else if (template.Is("SingleNavigation"))
        {
            template.Set("Navigation", NavigationType.Single.ToString());
        }
        else if (template.Is("ListNavigation"))
        {
            template.Set("Navigation", NavigationType.List.ToString());
        }
        else
        {
            template.Set("Navigation", NavigationType.None.ToString());
        }

        // column_order first, in its order, then the others in YAML order: a stable sort of
        // the list the loop then goes through
        if (models.Any(m => m.Get("ColumnOrder") != null))
        {
            var ordered = models
                .OrderBy(m => m.Get("ColumnOrder") == null ? 1 : 0)
                .ThenBy(m => m.Get<int?>("ColumnOrder") ?? 0)
                .ToList();
            models.Clear();
            models.AddRange(ordered);
        }
    }

    protected override string CheckIfApply(ModelDescriptor model, TemplateDescriptor template)
    {
        if (model.Is("Disabled") && !template.Is("IncludeDisabled"))
        {
            return "property is disabled";
        }

        if (model.Get("SpecialType") == SpecialType.Calculated.ToString() && !template.Is("Calculated"))
        {
            return "template not calculated";
        }

        bool templateIsNavigation = template.Get("Navigation") != null && template.Get("Navigation") != NavigationType.None.ToString();

        bool templateIsNormal = template.Is("Normal") || (!template.Is("Calculated") && !template.Is("NonPersisted") && !templateIsNavigation);

        if (model.Get("SpecialType") == SpecialType.Navigation.ToString())
        {
            if (!templateIsNavigation)
            {
                return "property is navigation";
            }

            if (model.Is("List") && template.Get("Navigation") != NavigationType.List.ToString() && template.Get("Navigation") != NavigationType.Both.ToString())
            {
                return "template is not list";
            }

            if (!model.Is("List") && template.Get("Navigation") != NavigationType.Single.ToString() && template.Get("Navigation") != NavigationType.Both.ToString())
            {
                return "property is not list";
            }
        }
        else
        {
            if (template.Get("Navigation") == NavigationType.List.ToString() || template.Get("Navigation") == NavigationType.Single.ToString())
            {
                return "template is only for navigation";
            }
        }

        if (model.Get("SpecialType") == SpecialType.NonPersisted.ToString() && !template.Is("NonPersisted"))
        {
            return "template is not not persisted";
        }

        if ((string.IsNullOrEmpty(model.Get("SpecialType")) || model.Get("SpecialType") == SpecialType.DBAlias.ToString()) && !templateIsNormal)
        {
            return "template is not normal";
        }

        if (model.Is("Private") && template.Is("PublicOnly"))
        {
            return "template is public only";
        }

        if (!model.Is("Private") && template.Is("PrivateOnly"))
        {
            return "template is private only";
        }

        if (model.Is("ReadOnly") && template.Is("Editable"))
        {
            return "template is editable only";
        }

        if (!model.Is("ReadOnly") && template.Is("ReadOnlyOnly"))
        {
            return "template is read only";
        }

        if (model.Is("List") && template.Is("NonArray"))
        {
            return "template is only non array";
        }

        if (!model.Is("List") && template.Is("Array"))
        {
            return "template is only array";
        }

        if (!model.Is("Synchronized") && template.Is("Synchronized"))
        {
            return "property is not synchronized";
        }

        if (model.Is("Synchronized") && template.Is("NonSynchronized"))
        {
            return "property is synchronized";
        }

        if (!HasBackLink(model) && template.Is("BackLink"))
        {
            return "navigation has no back link";
        }

        if (HasBackLink(model) && template.Is("NonBackLink"))
        {
            return "navigation has a back link";
        }

        if (!model.Is("ParentLink") && template.Is("ParentLink"))
        {
            return "property is not the parent link";
        }

        if (model.Is("ParentLink") && template.Is("NonParentLink"))
        {
            return "property is the parent link";
        }

        if (!HasJoin(model) && template.Is("Join"))
        {
            return "navigation has no join";
        }

        if (HasJoin(model) && template.Is("NonJoin"))
        {
            return "navigation has a join";
        }

        if (!model.Is("Key") && template.Is("Key"))
        {
            return "property is not part of the key";
        }

        if (model.Is("Key") && template.Is("NonKey"))
        {
            return "property is part of the key";
        }

        if (model.Is("MaxSize") && template.Is("NonLongText"))
        {
            return "template is only non array";
        }

        if (!model.Is("MaxSize") && template.Is("LongText"))
        {
            return "template is only array";
        }

        bool modelIsBoolean = model.Get("SimpleType") == "bool";

        if (!modelIsBoolean && template.Is("Boolean"))
        {
            return "template is only boolean";
        }

        if (modelIsBoolean && template.Is("NonBoolean"))
        {
            return "template is only non boolean";
        }

        if (template.Is("NullableOnly") && !model.Is("Null"))
        {
            return "property is not null";
        }

        if (template.Is("NonNullableOnly") && model.Is("Null"))
        {
            return "template is not nullable";
        }

        if (template.Is("Simple") && model.Get("PropertyType") != "Simple")
        {
            return "Property is not simple";
        }

        if (template.Is("Enum") && model.Get("PropertyType") != "Enum")
        {
            return "Property is not enum";
        }

        if (template.Is("Model") && template.Is("ReferencedModel"))
        {
            if (model.Get("PropertyType") != "Model" && model.Get("PropertyType") != "ReferencedModel")
            {
                return "Property is not model or referenced model";
            }
        }
        else if (template.Is("Model"))
        {
            if (model.Get("PropertyType") != "Model")
            {
                return "Property is not model";
            }
        }
        else if (template.Is("ReferencedModel"))
        {
            if (model.Get("PropertyType") != "ReferencedModel")
            {
                return "Property is not referenced model";
            }
        }

        if (template.Is("ReferencedModel"))
        {
            if (template.Is("InternalReference") && !model.Is("InternalReference"))
            {
                return "property is external reference";
            }
            if (template.Is("ExternalReference") && model.Is("InternalReference"))
            {
                return "property is internal reference";
            }
        }

        var related = model.GetRelated("Object");
        if (model.Get("PropertyType") == "Model" && template.Is("Model"))
        {
            List<string> domainTypes = template.GetList("DomainTypes");
            if (domainTypes.Count > 0)
            {
                if (!domainTypes.Contains(related.Get("DomainType")))
                {
                    return "DomainType incorrect";
                }
            }
        }

        if (model.Get("PropertyType") == "ReferencedModel" && template.Is("ReferencedModel"))
        {
            if (template.GetList("DomainTypes").Count > 0)
            {
                if (!template.GetList("DomainTypes").Contains(related.Get("DomainType")))
                {
                    return "DomainType incorrect";
                }
            }
        }

        return null;
    }

    public override string Generate(string content, ModelDescriptor model, TemplateDescriptor template, string modelPrefix, string modelSuffix)
    {
        var conversionService = ConversionServices[template.DestinationLanguage];
        string result = base.Generate(content, model, template, modelPrefix, modelSuffix);
        if (result == string.Empty)
            return result;
        result = DescriptionRegions.Apply(result, model);
        string language = template.DestinationLanguage;

        bool templateNullable = template.Is("NullableOnly") || !template.Is("NonNullableOnly");

        result = ReplaceSqlTokens(result, model, conversionService);

        if (model.Get("PropertyType") == "Simple" && template.Is("Simple"))
        {
            result = result.Replace("_SIMPLE_", "");
            result = result.Replace("_TYPE_", model.GetPropertyType(conversionService, null, null, false));
            result = result.Replace("_DEFAULT_VALUE_", model.GetDefaultValue(conversionService, null, null, false));
            result = result.Replace("_DEFAULT_PATCH_VALUE_", model.GetDefaultPatchValue(conversionService, null, null, false));

            string type = model.Get("SimpleType");
            Type simpleType = conversionService.GetSimpleType(type);
            type = simpleType.Name;
            if (model.Is("Null") && type != "String")
            {
                type = "Nullable" + type;
            }

            if (type == "Byte[]")
            {
                type = "ArrayOfByte";
            }
            result = result.Replace("_CONVERTER_", "");
            result = result.Replace("_PROPERTYTYPE_", type);
            result = result.Replace("_PROPERTYINTERFACE_", type);
        }
        if (model.Get("PropertyType") == "Enum" && template.Is("Enum"))
        {
            result = result.Replace("_ENUM_", "");
            foreach (string suffix in KnownSuffixes)
            {
                result = result.Replace("_ENUMNULLABLETYPE_" + suffix, model.GetPropertyType(conversionService, null, suffix, true));
            }

            result = result.Replace("_ENUMTYPE_", ConversionHelper.ConvertToPascalCase(model.Get("EnumType")));
            result = result.Replace("_ISLIST_", model.Is("List") ? "List" : string.Empty);
            result = result.Replace("_ISQUERY_", model.Is("List") ? "Query" : "Get");
            result = result.Replace("DEPENDENCYNAMESPACE", model.FullModuleName);
            result = result.Replace("INTERNALMODULE", model.InternalModuleName);
        }
        if (model.Get("PropertyType") == "Model" && template.Is("Model"))
        {
            if (model.Is("Null") || model.Is("List") && templateNullable)
            {
                result = result.Replace("_NULL_", "");
            }

            foreach (string suffix in KnownSuffixes)
            {
                result = result.Replace("_PROPERTYFULLTYPE_" + suffix, model.GetPropertyType(conversionService, string.Empty, suffix, false));
                result = result.Replace("_PROPERTYFULLINTERFACE_" + suffix, model.GetPropertyType(conversionService, "I", suffix, true));
            }
            result = result.Replace("_PROPERTYTYPE_", ConversionHelper.ConvertToPascalCase(model.GetRelated("Object").Name));
            result = result.Replace("_PROPERTYTYPES_", ConversionHelper.ConvertToPascalCase(model.GetRelated("Object").PluralName));
            result = result.Replace("_PROPERTYINTERFACE_", "I" + ConversionHelper.ConvertToPascalCase(model.GetRelated("Object").Name));

            result = result.Replace("_COLUMNNAME_", model.Get("ColumnName"));
            result = result.Replace("_ISLIST_", model.Is("List") ? "List" : string.Empty);
            result = result.Replace("_ISQUERY_", model.Is("List") ? "Query" : "Get");
            result = result.Replace("DEPENDENCYNAMESPACE", model.FullModuleName);
            result = result.Replace("INTERNALMODULE", model.InternalModuleName);

            result = result.Replace("_DEFAULT_VALUE_", model.GetDefaultValue(conversionService, null, null, false));
        }
        if (model.Get("PropertyType") == "ReferencedModel" && template.Is("ReferencedModel"))
        {
            if (model.Is("Null") || model.Is("List") && templateNullable)
            {
                result = result.Replace("_NULL_", "");
            }

            foreach (string suffix in KnownSuffixes)
            {
                result = result.Replace("_PROPERTYFULLTYPE_" + suffix, model.GetPropertyType(conversionService, string.Empty, suffix, false));
                result = result.Replace("_PROPERTYFULLINTERFACE_" + suffix, model.GetPropertyType(conversionService, "I", suffix, true));
            }
            result = result.Replace("_PROPERTYTYPE_", ConversionHelper.ConvertToPascalCase(model.GetRelated("Object").Name));
            result = result.Replace("_PROPERTYTYPES_", ConversionHelper.ConvertToPascalCase(model.GetRelated("Object").PluralName));
            result = result.Replace("_PROPERTYINTERFACE_", "I" + ConversionHelper.ConvertToPascalCase(model.GetRelated("Object").Name));

            result = result.Replace(Tags.Namespace, conversionService.ConvertModuleName(model.GetRelated("Object").FullModuleName));

            result = result.Replace("_COLUMNNAME_", model.Get("ColumnName"));
            result = result.Replace("_ISLIST_", model.Is("List") ? "List" : string.Empty);
            result = result.Replace("_ISQUERY_", model.Is("List") ? "Query" : "Get");
            result = result.Replace("DEPENDENCYNAMESPACE", model.GetRelated("Object").FullModuleName);
            result = result.Replace("INTERNALMODULE", model.GetRelated("Object").InternalModuleName);

            result = result.Replace("_REF_", "");

            result = result.Replace("_DEFAULT_VALUE_", model.GetDefaultValue(conversionService, null, null, false));

            var related = model.GetRelated("Object"); 
            result = result.Replace("_DEPENDENCYTABLENAME_", conversionService.ConvertToTableName(related.ModuleName, related.Name, GeneratorOptions.ForcedPrefix, related.Get("TableName")));
            result = result.Replace("_DEPENDENCYSCHEMANAME_", conversionService.ConvertToSchemaName(related.ModuleName, related.Name, GeneratorOptions.ForcedPrefix, related.Get("TableName")));
        }

        if (result.Contains("_BACKLINK_"))
        {
            result = model.Get("SpecialType") == SpecialType.Navigation.ToString() && model.Get("BackLinkNavigation") != null
                ? result.Replace("_BACKLINK_", ConversionHelper.ConvertToPascalCase(model.Get("BackLinkNavigation")))
                : result.Replace("_BACKLINK_", "_CLASSNAME_");
        }

        if (model.Is("Synchronized") && (result.Contains("_SYNCPARENTID_") || result.Contains("_SYNCKEYID_")))
        {
            var (parentId, keyId) = GetSynchronizedKeys(model);
            result = result.Replace("_SYNCPARENTID_", parentId).Replace("_SYNCKEYID_", keyId);
        }

        if (result.Contains("_FROMLISTID_"))
        {
            result = model.Get("SpecialType") == SpecialType.Navigation.ToString() && model.Get("JoinNavigation") != null
                ? result.Replace("_FROMLISTID_", model.Get("JoinNavigation"))
                : result.Replace("_FROMLISTID_", "Id");
        }

        if (result.Contains("_FROMID_"))
        {
            result = model.Get("SpecialType") == SpecialType.Navigation.ToString() && model.Get("JoinNavigation") != null
                ? result.Replace("_FROMID_", model.Get("JoinNavigation"))
                : result.Replace("_FROMID_", model.Get("PropertyName"));
        }

        result = result.Replace("_CALCULATED_", "");
        result = result.Replace("_NONPERSISTED_", "");
        result = result.Replace("_NAVIGATION_", "");
        result = result.Replace("_REF_", "");
        result = result.Replace("_FORLIST_", "");
        result = result.Replace("_COLUMNNAME_", model.Get("ColumnName"));
        result = result.Replace("_KEYINDEX_", model.Get("KeyIndex") ?? string.Empty);

        result = model.Get("PropertyType") == "Model" || model.Get("PropertyType") == "ReferencedModel"
            ? result.Replace("_SIMPLE__PROPERTYNAME_", conversionService.ConvertPropertyName(model.Get("IdPropertyName")))
            : result.Replace("_SIMPLE__PROPERTYNAME_", conversionService.ConvertPropertyName(model.Get("PropertyName")));

        result = result.Replace("_PROPERTYNAME_", conversionService.ConvertPropertyName(model.Get("PropertyName")));
        result = result.Replace("_FIELDNAME_", model.Get("FieldName"));
        result = result.Replace("_ISNULL_", model.Is("Null") ? "?" : string.Empty);
        result = result.Replace("_NULLABLE_", model.Is("Null") ? "Nullable" : string.Empty);

        bool patchNull = false;
        bool patchNullValue = false;
        if (model.Get("PropertyType") == "Simple" && !model.Is("Null"))
        {
            patchNull = true;
            Type type = conversionService.GetSimpleType(model.Get("SimpleType"));
            if (!type.IsClass)
            {
                patchNullValue = true;
            }
        }

        result = result.Replace("_ISPATCHNULL_", patchNull ? "?" : string.Empty);
        result = result.Replace("_ISPATCHNULLVALUE_", patchNullValue ? "!.Value" : patchNull ? "!" : string.Empty); 

        result = result.Replace("_VALUEOBJECT_", "");

        result = HandlePropertyValidationRules(model, template, result);

        // password fields, then the input type the property type actually needs:
        // a text input binds through Angular's default accessor and posts a string,
        // which a non-string DTO property rejects on the server side.
        string inputType = "text";
        if (model.Name == "password")
        {
            inputType = "password";
        }
        else if (model.Name == "email")
        {
            inputType = "email";
        }
        else
        {
            inputType = GetInputType(model.Get("SimpleType"), inputType);
        }
        result = result.Replace("INPUTTYPE", inputType);

        // entity type
        if (model.Get("PropertyType") == "Model")
        {
            var related = model.GetRelated("Object");
            result = DomainTypeHelper.ReplaceDomainType(result, related.Get("DomainType"));
        }

        if (model.Get("PropertyType") == "ReferencedModel")
        {
            var related = model.GetRelated("Object");
            result = DomainTypeHelper.ReplaceDomainType(result, related.Get("DomainType"));
        }

        result = result.Replace("[option]", conversionService.ConvertOption(model));

        if (model.Get("IdentityKeysType") != null)
        {
            result = conversionService.ReplaceIdentityType(result, model.Get("IdentityKeysType"));
        }

        return result;
    }

    // The column of any kind of property, for a single loop over the columns of a table.
    private static string ReplaceSqlTokens(string result, ModelDescriptor model, IConversionService conversionService)
    {
        if (result.Contains(SqlTypeToken, StringComparison.Ordinal))
        {
            result = result.Replace(SqlTypeToken, SqlServerTypes.Get(model));
        }
        if (result.Contains(SqlNameToken, StringComparison.Ordinal))
        {
            result = result.Replace(SqlNameToken, conversionService.ConvertPropertyName(model.Get("IdPropertyName") ?? model.Get("PropertyName")));
        }
        if (result.Contains(SqlNullToken, StringComparison.Ordinal))
        {
            result = result.Replace(SqlNullToken, model.Is("Null") ? "NULL" : "NOT NULL");
        }
        if (result.Contains(SqlDefaultToken, StringComparison.Ordinal))
        {
            // default_value is SQL, written as it is
            string defaultValue = model.Get("DefaultValue");
            result = result.Replace(SqlDefaultToken, string.IsNullOrEmpty(defaultValue) ? string.Empty : $" DEFAULT ({defaultValue})");
        }
        if (result.Contains(SqlReferencedTableToken, StringComparison.Ordinal))
        {
            result = result.Replace(SqlReferencedTableToken, ReferencedTable(model));
        }
        return result;
    }

    // The table of the referenced object: the one burgr.json names for an external object,
    // else the PascalCase plural, as _PROPERTYTYPES_ and _CLASSNAMES_ (table_name aside).
    private static string ReferencedTable(ModelDescriptor model)
    {
        var related = model.GetRelated("Object");
        if ((model.Get("PropertyType") != "Model" && model.Get("PropertyType") != "ReferencedModel") || related == null)
        {
            throw new InvalidOperationException($"_SQLREFTABLE_ is only for a reference, {model.Parent?.Name}.{model.Name} is not one");
        }
        return related.Get("ExternalTableName") ?? ConversionHelper.ConvertToPascalCase(related.PluralName);
    }

    // A back link names the child's reference to the parent, for a navigation whose child
    // references the parent more than once. A join navigation is matched on another column
    // and has no such reference.
    private static bool HasBackLink(ModelDescriptor model)
    {
        return model.Get("SpecialType") == SpecialType.Navigation.ToString()
            && model.Get("BackLinkNavigation") != null
            && model.Get("JoinNavigation") == null;
    }

    // A join navigation is matched on another column than the parent's id, which is no
    // foreign key the templates can map.
    private static bool HasJoin(ModelDescriptor model)
    {
        return model.Get("SpecialType") == SpecialType.Navigation.ToString()
            && model.Get("JoinNavigation") != null;
    }

    // Child key used to match payload and database rows: the other member of the child's
    // multiple_unique_constraint_with, or its Id when it has none.
    private static (string ParentId, string KeyId) GetSynchronizedKeys(ModelDescriptor model)
    {
        var child = model.GetRelated("Object");
        var owner = model.Parent;
        var childProperties = child.GetChildren(Name);

        var parentProperty = childProperties.FirstOrDefault(x =>
            x.Get("PropertyType") == "Model" && x.Get("SpecialType") == null && x.GetRelated("Object")?.Name == owner.Name)
            ?? throw new Exception($"synchronized navigation {owner.Name}.{model.Name}: {child.Name} has no property referencing {owner.Name}");

        var constrained = childProperties.FirstOrDefault(x => x.Is("MultipleUniqueConstraint"));
        if (constrained == null)
        {
            throw new Exception($"synchronized navigation {owner.Name}.{model.Name}: {child.Name} needs a multiple_unique_constraint_with to identify its rows");
        }

        var members = new List<string> { constrained.Name };
        members.AddRange(constrained.GetList("UniqueConstraintAdditionalMembers"));
        var keys = members.Where(x => x != parentProperty.Name).ToList();
        if (keys.Count != 1)
        {
            throw new Exception($"synchronized navigation {owner.Name}.{model.Name}: {child.Name} must have exactly one identity property besides {parentProperty.Name}");
        }

        var key = childProperties.Single(x => x.Name == keys[0]);
        return (parentProperty.Get("IdPropertyName"), key.Get("IdPropertyName") ?? key.Get("PropertyName"));
    }

    // The HTML input type drives which Angular value accessor binds the control, and so
    // the type of the value posted back. "datetime" is deliberately left as the default:
    // datetime-local only accepts - and only emits - its own value format, so it needs a
    // conversion on both sides rather than just another input type.
    private static string GetInputType(string simpleType, string defaultInputType)
    {
        switch (simpleType)
        {
            case "bool":
                return "checkbox";
            case "byte":
            case "sbyte":
            case "short":
            case "ushort":
            case "int":
            case "uint":
            case "long":
            case "ulong":
            case "float":
            case "double":
            case "decimal":
                return "number";
            default:
                return defaultInputType;
        }
    }

    private static string HandlePropertyValidationRules(ModelDescriptor model, TemplateDescriptor template, string result)
    {
        if (result.Contains("// VALIDATION RULE"))
        {
            if (result.Contains("// VALIDATION RULE - PROPERTY_IS_UNIQUE"))
            {
                if (!model.Is("Unique"))
                {
                    result = string.Empty;
                }
            }
            if (result.Contains("// VALIDATION RULE - MULTIPLE_UNIQUE_CONSTRAINT"))
            {
                result = !model.Is("MultipleUniqueConstraint") ? string.Empty : HandleMultipleUniqueConstraint(model, result);
            }
            if (result.Contains("// VALIDATION RULE - PROPERTY_HAS_MAX_SIZE"))
            {
                result = model.Get("SimpleType") == "string"
                    ? model.Get<int?>("FieldSize").HasValue && model.Get<int?>("FieldSize").Value > 0
                        ? result.Replace("FIELDSIZE", model.Get<int?>("FieldSize").ToString())
                        : !model.Is("MaxSize") ? result.Replace("FIELDSIZE", Constants.StandardMaxSize.ToString()) : string.Empty
                    : string.Empty;
            }
            if (result.Contains("// VALIDATION RULE - PROPERTY_HAS_MIN_SIZE"))
            {
                result = model.Get("SimpleType") == "string" && model.Get<int?>("MinSize").HasValue ? result.Replace("MINSIZE", model.Get<int?>("MinSize").ToString()) : string.Empty;
            }
            if (result.Contains("// VALIDATION RULE - NULLABLE_PROPERTY"))
            {
                if (ShouldCheckNull(model))
                {
                    // do nothing
                }
                else
                {
                    result = string.Empty;
                }
            }

            if (GeneratorOptions.Scaffold)
            {
                result = ValidationRuleMarker().Replace(result, string.Empty);
            }
            else if (template.CommentSyntax is { } comment && comment.Start != "// ")
            {
                // written // in every template, the rule line is a comment of the file it lands in
                result = ValidationRuleLine().Replace(result, m => m.Groups[1].Value + comment.Start + m.Groups[2].Value + comment.End);
            }
        }

        return result;
    }

    private static bool ShouldCheckNull(ModelDescriptor model)
    {
        if (model.Get("PropertyType") == "Simple")
        {
            return !model.Is("Null") && model.Get("SimpleType") == "string";
        }
        return !model.Is("Null");
    }

    private static string HandleMultipleUniqueConstraint(ModelDescriptor model, string result)
    {
        string constraintName = model.Get("PropertyName");
        string operation = "CriteriaOperation.Equal";
        if (model.Get("SimpleType") == "string")
        {
            operation = "CriteriaOperation.Like";
        }

        string constraintTuples = "(\"" + model.Get("PropertyName") + "\", " + operation + ", " + model.Get("FieldName") + ")";
        string constraintValues = "entity." + model.Get("QueryPropertyName");
        string constraintParams = "object " + model.Get("FieldName");
        foreach (string additionalPropertyName in model.GetList("UniqueConstraintAdditionalMembers"))
        {
            ModelDescriptor additionalPropertyDescriptor = model.Parent.GetChildren(PropertyGenerator.Name).Where(x => x.Name == additionalPropertyName).SingleOrDefault();
            if (additionalPropertyDescriptor != null)
            {
                //BaseProperty additionalProperty = BaseProperty.Instantiante(additionalPropertyDescriptor);
                operation = "CriteriaOperation.Equal";
                constraintName += "And" + additionalPropertyDescriptor.Get("PropertyName");
                if (additionalPropertyDescriptor.Get("SimpleType") == "string")
                {
                    operation = "CriteriaOperation.Like";
                }

                constraintTuples += ", (\"" + additionalPropertyDescriptor.Get("PropertyName") + "\", " + operation + ", " + additionalPropertyDescriptor.Get("FieldName") + ")";
                constraintValues += ", entity." + additionalPropertyDescriptor.Get("QueryPropertyName");
                constraintParams += ", object " + additionalPropertyDescriptor.Get("FieldName");
            }
        }

        result = result.Replace("_MULTIPLE_CONSTRAINT_", constraintName);
        result = result.Replace("_CONSTRAINT_TUPLES_", constraintTuples);
        result = result.Replace("_CONSTRAINT_VALUES_", constraintValues);
        result = result.Replace("_CONSTRAINT_PARAMS_", constraintParams);
        return result;
    }

    // the rule line only selects the block: scaffolded code carries no marker
    [GeneratedRegex(@"^[ \t]*// VALIDATION RULE - [A-Z_]+[ \t]*(\r?\n)?", RegexOptions.Multiline)]
    private static partial Regex ValidationRuleMarker();

    [GeneratedRegex(@"^([ \t]*)// (VALIDATION RULE - [A-Z_]+)[ \t]*(?=\r?$)", RegexOptions.Multiline)]
    private static partial Regex ValidationRuleLine();
}

public class PropertyTemplateParser : ITemplateParser
{
    public string LoopIdentifier => "foreach PROPERTY";
    public List<string> AdditionalLoopIdentifiers => DescriptionRegions.Identifiers;

    public List<TemplateOption> Options { get; } = new List<TemplateOption>();

    public PropertyTemplateParser()
    {
        // property types
        Options.Add(new TemplateOption() { Name = "Simple", Tag = "[S]", });
        Options.Add(new TemplateOption() { Name = "Enum", Tag = "[E]", });
        Options.Add(new TemplateOption() { Name = "Model", Tag = "[M]", });
        Options.Add(new TemplateOption() { Name = "ReferencedModel", Tag = "[R]", });
        Options.Add(new TemplateOption() { Name = "InternalReference", Tag = "[IR]", });
        Options.Add(new TemplateOption() { Name = "ExternalReference", Tag = "[ER]", });

        // model types
        Options.Add(new TemplateOption() { Name = "Aggregate", Tag = "[AG]", });
        Options.Add(new TemplateOption() { Name = "Entity", Tag = "[EN]", });
        Options.Add(new TemplateOption() { Name = "Transient", Tag = "[TR]", });
        Options.Add(new TemplateOption() { Name = "ValueObject", Tag = "[VO]", });

        // usage type
        Options.Add(new TemplateOption() { Name = "Normal", Tag = "[NO]" });
        Options.Add(new TemplateOption() { Name = "NonPersisted", Tag = "[NP]" });
        Options.Add(new TemplateOption() { Name = "Calculated", Tag = "[CA]", });
        Options.Add(new TemplateOption() { Name = "BothNavigation", Tag = "[NA]", });
        Options.Add(new TemplateOption() { Name = "SingleNavigation", Tag = "[SNA]", });
        Options.Add(new TemplateOption() { Name = "ListNavigation", Tag = "[LNA]", });

        // attributes
        // - nullable
        Options.Add(new TemplateOption() { Name = "NullableOnly", Tag = "[N]", });
        Options.Add(new TemplateOption() { Name = "NonNullableOnly", Tag = "[NN]", });
        // - public
        Options.Add(new TemplateOption() { Name = "PublicOnly", Tag = "[PUO]", });
        Options.Add(new TemplateOption() { Name = "PrivateOnly", Tag = "[PRO]", });
        // - server-owned
        Options.Add(new TemplateOption() { Name = "ReadOnlyOnly", Tag = "[RO]", });
        Options.Add(new TemplateOption() { Name = "Editable", Tag = "[NRO]", });
        // - array
        Options.Add(new TemplateOption() { Name = "Array", Tag = "[AR]", });
        Options.Add(new TemplateOption() { Name = "NonArray", Tag = "[NAR]", });
        // - synchronized navigation (~>)
        Options.Add(new TemplateOption() { Name = "Synchronized", Tag = "[SY]", });
        Options.Add(new TemplateOption() { Name = "NonSynchronized", Tag = "[NSY]", });
        // - part of a composite key
        Options.Add(new TemplateOption() { Name = "Key", Tag = "[K]", });
        Options.Add(new TemplateOption() { Name = "NonKey", Tag = "[NK]", });
        // - navigation with a back link (and no join)
        Options.Add(new TemplateOption() { Name = "BackLink", Tag = "[BL]", });
        Options.Add(new TemplateOption() { Name = "NonBackLink", Tag = "[NBL]", });
        // - child's reference to the parent of a list navigation
        Options.Add(new TemplateOption() { Name = "ParentLink", Tag = "[PL]", });
        Options.Add(new TemplateOption() { Name = "NonParentLink", Tag = "[NPL]", });
        // - navigation with a join
        Options.Add(new TemplateOption() { Name = "Join", Tag = "[JN]", });
        Options.Add(new TemplateOption() { Name = "NonJoin", Tag = "[NJN]", });
        // - array
        Options.Add(new TemplateOption() { Name = "LongText", Tag = "[LT]", });
        Options.Add(new TemplateOption() { Name = "NonLongText", Tag = "[NLT]", });
        // - boolean
        Options.Add(new TemplateOption() { Name = "Boolean", Tag = "[BO]", });
        Options.Add(new TemplateOption() { Name = "NonBoolean", Tag = "[NBO]", });
        // - disabled (is_disabled), left out of a loop without it
        Options.Add(new TemplateOption() { Name = "IncludeDisabled", Tag = "[DIS]", });
    }
}