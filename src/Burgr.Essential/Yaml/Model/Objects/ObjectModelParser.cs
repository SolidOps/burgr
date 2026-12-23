using SolidOps.Burgr.Core;
using SolidOps.Burgr.Core.Descriptors;
using SolidOps.Burgr.Core.Generators;
using SolidOps.Burgr.Essential.Generators;
using SolidOps.Burgr.Essential.Generators.Common;
using SolidOps.Burgr.Essential.Generators.Enums;
using SolidOps.Burgr.Essential.Generators.Objects;
using SolidOps.Burgr.Essential.Generators.Objects.Factory;
using SolidOps.Burgr.Essential.Generators.Rights;
using SolidOps.Burgr.Essential.Yaml.Model.Enums;
using System.Globalization;

namespace SolidOps.Burgr.Essential.Yaml.Model.Objects;

public class ObjectModelParser : BaseYamlModelParser, IModelParser
{
    private EnumModelParser enumParser;
    private ModelParserEngine modelParserEngine;

    public ObjectModelParser()
    {
        DefaultDescriptorType = ObjectGenerator.Name;
    }

    public virtual void ParseModel(IModelParserEngine parserEngine, ModelDescriptionsRepository modelsRepository, List<IGenerator> generators)
    {
        enumParser = generators.Single(g => g.DescriptorType == "Enum").GetModelParser(parserEngine.ModelParserType) as EnumModelParser;
        this.modelsRepository = modelsRepository;
        modelParserEngine = parserEngine as ModelParserEngine;

        foreach (var kvpModule in modelParserEngine.YamlModelContentByModule)
        {
            string moduleName = modelParserEngine.ProjectName;
            if (kvpModule.Key != string.Empty)
                moduleName += "." + kvpModule.Key;
            foreach (var kvp in kvpModule.Value.aggregate_roots)
            {
                _ = GetOrCreateObjectDescriptor(kvp.Key, kvp.Value, DomainType.Aggregate, parserEngine.NamespaceName, moduleName, null);
            }

            foreach (var kvp in kvpModule.Value.entities)
            {
                _ = GetOrCreateObjectDescriptor(kvp.Key, kvp.Value, DomainType.Entity, parserEngine.NamespaceName, moduleName, null);
            }

            foreach (var kvp in kvpModule.Value.transients)
            {
                _ = GetOrCreateObjectDescriptor(kvp.Key, kvp.Value, DomainType.Transient, parserEngine.NamespaceName, moduleName, null);
            }

            foreach (var kvp in kvpModule.Value.value_objects)
            {
                _ = GetOrCreateObjectDescriptor(kvp.Key, kvp.Value, DomainType.ValueObject, parserEngine.NamespaceName, moduleName, null);
            }

            foreach (var kvp in kvpModule.Value.events)
            {
                _ = GetOrCreateObjectDescriptor(kvp.Key, kvp.Value, DomainType.Event, parserEngine.NamespaceName, moduleName, new Dictionary<string, string>
            {
                { "OnlyEvent", "true" },
                { "EventDataType", kvp.Value.data_type }
            });

            }
        }

        CheckCompositeKeyReferences(modelsRepository);
        SetParentLinks(modelsRepository);
        CheckColumns(modelsRepository);
    }

    #region Object
    public ModelDescriptor GetOrCreateObjectDescriptor(string name, BaseObject value, DomainType domainType, string namespaceName, string moduleName, Dictionary<string, string> addedAttributes)
    {
        ModelDescriptor descriptor = FindModelDescriptor(namespaceName, moduleName, ObjectGenerator.Name, name);
        if (descriptor == null)
        {
            if (name.ToLowerInvariant() != name)
            {
                throw new Exception($"model object name must be in lower case : {name}");
            }

            descriptor = this.CreateDescriptor(name, ObjectGenerator.Name, namespaceName, moduleName);
        }

        if (descriptor.Is("WIP"))
        {
            if (addedAttributes != null)
            {
                foreach (var kvp in addedAttributes)
                {
                    descriptor.Set(kvp.Key, kvp.Value);
                }
            }

            descriptor.Set("IdColumnName", "id");
            descriptor.Set("TableName", null);

            if (value.id_column_name != null)
            {
                descriptor.Set("IdColumnName", value.id_column_name);
                descriptor.Set("ExplicitIdColumnName", "true");
            }
            if (value.table_name != null)
            {
                descriptor.Set("TableName", value.table_name);
            }
            if (!string.IsNullOrEmpty(value.forced_prefix))
            {
                descriptor.Set("ForcedPrefix", value.forced_prefix);
            }
            if (value.extends != null)
            {
                descriptor.Set("ExtensionOfType", value.extends);
            }
            descriptor.Set("DomainType", domainType.ToString());

            if (value.event_produced != null)
            {
                descriptor.Set("AlsoEvent", "true");
                descriptor.Set("EventDataType", descriptor.Name);

                foreach (var part in value.event_produced.Split("|"))
                {

                    descriptor.AddChild(new ModelDescriptor(part, DescriptorTypes.PRODUCED_EVENT_DESCRIPTOR)
                    {
                        NamespaceName = namespaceName,
                        ModuleName = moduleName
                    });
                }
            }

            if (value.is_id_private || domainType == DomainType.Transient)
            {
                descriptor.Set("PrivateId", "true");
            }

            if (value.is_exposed)
            {
                descriptor.Set("ForceExposed", "true");
            }

            if (value.cacheable)
            {
                descriptor.Set("Cacheable", "true");
            }

            if (value.enable_change_tracking)
            {
                descriptor.Set("TrackingChanges", "true");
            }

            if (value.@interface != null)
            {
                descriptor.Set("Interfaces", value.@interface);
            }

            if (value.plural != null)
            {
                var parts = value.plural.Split("|");
                descriptor.Set("Plural", parts[0]);
                if (parts.Length > 1)
                {
                    descriptor.Set("PluralIndex", parts[1]);
                }
            }

            FullModelDescription modelDescription = GetModelDescription(namespaceName, moduleName);

            if (value.properties != null)
            {
                foreach (var kvp in value.properties)
                {
                    if (kvp.Key.ToLowerInvariant() != kvp.Key)
                    {
                        throw new Exception($"property name must be in lower case : {kvp.Key} of {name}");
                    }

                    ModelDescriptor propertyDescriptor;

                    if (kvp.Value is Dictionary<object, object> dic)
                    {
                        var text = new YamlDotNet.Serialization.Serializer().Serialize(dic);
                        var property = new YamlDotNet.Serialization.Deserializer().Deserialize<Property>(text);
                        propertyDescriptor = GetOrCreateProperty(descriptor, kvp.Key, property, name, value);
                    }
                    else
                    {
                        propertyDescriptor = GetOrCreateProperty(descriptor, kvp.Key, new Property() { type = kvp.Value as string ?? "string" }, name, value);
                    }

                    if (value.PropertyComments.TryGetValue(kvp.Key, out var propertyComment))
                    {
                        propertyDescriptor.Set("Description", propertyComment);
                    }

                    if (propertyDescriptor.Is("Label"))
                    {
                        var label = descriptor.Get("Label");
                        if (label != null)
                        {
                            throw new Exception($"model has already a lable : {label} of {descriptor.Name}");
                        }
                        descriptor.Set("Label", propertyDescriptor.Name);
                    }
                }
            }

            if (value.key != null)
            {
                SetCompositeKey(descriptor, value);
            }

            if (value.api != null)
            {
                foreach (var kvp in value.api)
                {
                    if (descriptor.Get("DomainType") != DomainType.Aggregate.ToString())
                    {
                        throw new Exception($"API can only be set on Aggregate Roots, currently set on {name}");
                    }

                    var resourceAttribute = kvp.Value;

                    ModelDescriptor resourceDescriptor = FindModelDescriptor(descriptor.GetChildren(), DescriptorTypes.RESOURCE_DEFINITION_DESCRIPTOR, kvp.Key.ToString());
                    if (resourceDescriptor == null)
                    {
                        resourceDescriptor = new ModelDescriptor(kvp.Key.ToString(), DescriptorTypes.RESOURCE_DEFINITION_DESCRIPTOR)
                        {
                            NamespaceName = namespaceName,
                            ModuleName = moduleName
                        };
                        if (resourceAttribute != null)
                        {
                            resourceDescriptor.Set("Anonymous", resourceAttribute.is_anonymous.ToString());
                            resourceDescriptor.Set("MandatoryRight", resourceAttribute.mandatory_right);
                            resourceDescriptor.Set("OwnershipOverrideRight", resourceAttribute.ownership_override_right);
                            if (!string.IsNullOrEmpty(resourceAttribute.mandatory_right))
                            {
                                _ = GetOrCreateRightDescriptor(namespaceName, moduleName, modelDescription, resourceAttribute.mandatory_right);
                            }
                            if (!string.IsNullOrEmpty(resourceAttribute.ownership_override_right))
                            {
                                _ = GetOrCreateRightDescriptor(namespaceName, moduleName, modelDescription, resourceAttribute.ownership_override_right);
                            }
                        }
                        descriptor.AddChild(resourceDescriptor);
                    }
                }
            }

            if (value.event_consumers != null)
            {
                foreach (var event_full_type in value.event_consumers)
                {
                    descriptor.AddChild(new ModelDescriptor(event_full_type, ConsumedEventGenerator.Name)
                    {
                        NamespaceName = namespaceName,
                        ModuleName = moduleName
                    });
                }
            }

            if (value.factories != null)
            {
                foreach (var kvpMethods in value.factories)
                {
                    MethodDescription method = kvpMethods.Value ?? new MethodDescription();

                    ModelDescriptor modelFactoryMethod = new(kvpMethods.Key, FactoryMethodGenerator.Name)
                    {
                        NamespaceName = namespaceName,
                        ModuleName = moduleName
                    };
                    var typeInfo = new TypeInfo(descriptor.Name, moduleName);
                    
                    AddRelatedDescriptor(modelFactoryMethod, typeInfo, Generators.Objects.ObjectGenerator.Name);
                    
                    modelFactoryMethod.Set("ReturnType", ReturnType.Model.ToString());

                    descriptor.AddChild(modelFactoryMethod);

                    if (method.inputs != null)
                    {
                        foreach (var kvpInput in method.inputs)
                        {
                            if (kvpInput.Key.ToLowerInvariant() != kvpInput.Key)
                            {
                                throw new Exception($"factory parameter method name must be in lower case : {kvpInput.Key} of {kvpMethods.Key} of {name}");
                            }

                            ModelDescriptor modelFactoryMethodParameter = new(kvpInput.Key, DescriptorTypes.FACTORY_METHOD_PARAMETER_DESCRIPTOR)
                            {
                                NamespaceName = namespaceName,
                                ModuleName = moduleName
                            };

                            string inputValue = kvpInput.Value ?? "string";

                            var inputTypeInfo = new TypeInfo(inputValue, moduleName);

                            if (inputTypeInfo.IsEnum)
                            {
                                modelFactoryMethodParameter.Set("Enum", "true");
                                modelFactoryMethodParameter.Set("List", inputTypeInfo.IsArray.ToString());
                                modelFactoryMethodParameter.Set("Null", inputTypeInfo.IsNull.ToString());
                                AddRelatedDescriptor(modelFactoryMethodParameter, inputTypeInfo, Generators.Enums.EnumGenerator.Name);
                            }
                            else if (inputTypeInfo.TypeType != TypeType.Simple)
                            {
                                if (inputTypeInfo.TypeType == TypeType.Model)
                                {
                                    modelFactoryMethodParameter.Set("Model", "true");
                                    AddRelatedDescriptor(modelFactoryMethodParameter, inputTypeInfo, Generators.Objects.ObjectGenerator.Name);
                                    if (inputTypeInfo.IsArray)
                                    {
                                        modelFactoryMethodParameter.Set("List", "true");
                                    }
                                }
                                else
                                {
                                    modelFactoryMethodParameter.AddRelated("Object", CreateReferencedDescriptor(inputTypeInfo));
                                    modelFactoryMethodParameter.Set("PropertyType", "ReferencedModel");
                                }
                            }
                            else
                            {
                                modelFactoryMethodParameter.Set("SimpleType", inputTypeInfo.Name);
                                modelFactoryMethodParameter.Set("List", inputTypeInfo.IsArray.ToString());
                                modelFactoryMethodParameter.Set("Null", inputTypeInfo.IsNull.ToString());
                            }

                            modelFactoryMethod.AddChild(modelFactoryMethodParameter);
                        }
                    }
                }
            }

            // manage dependencies
            if (value.dependencies != null)
            {
                foreach (var kvpDependecy in value.dependencies)
                {
                    ModelDescriptor child = new(kvpDependecy.Key, DependencyGenerator.Name)
                    {
                        NamespaceName = namespaceName,
                        ModuleName = moduleName
                    };
                    AddRelatedDescriptor(child, new TypeInfo(kvpDependecy.Key, moduleName), "Object");
                    descriptor.AddChild(child);
                }
            }

            if (descriptor.Get("DomainType") != DomainType.Aggregate.ToString())
            {
                List<ModelDescriptor> properties = descriptor.GetChildren(PropertyGenerator.Name);
                foreach (ModelDescriptor propertyDescriptor in properties)
                {
                    switch (propertyDescriptor.Get("PropertyType"))
                    {
                        case "Model":
                        case "ReferencedModel":
                            ModelDescriptor dependencyObject = propertyDescriptor.GetRelated("Object");
                            if (dependencyObject != null && dependencyObject.Get("DomainType") == DomainType.Aggregate.ToString())
                            {
                                ModelDescriptor dependentForDescriptor = new(propertyDescriptor.Name, DependentForGenerator.Name)
                                {
                                    NamespaceName = dependencyObject.NamespaceName,
                                    ModuleName = dependencyObject.ModuleName
                                };
                                dependentForDescriptor.AddRelated("Object", descriptor);
                                dependencyObject.AddChild(dependentForDescriptor);
                            }
                            break;
                        default:
                            break;
                    }
                }
            }

            if (value.components != null)
            {
                if (descriptor.Get("DomainType") != DomainType.Aggregate.ToString())
                {
                    throw new Exception($"Components can only be set on Aggregate Roots, currently set on {name}");
                }

                foreach (var kvp in value.components)
                {
                    var componentType = kvp.Value;

                    ModelDescriptor componentDescriptor = FindModelDescriptor(descriptor.GetChildren(), DescriptorTypes.COMPONENT_DEFINITION_DESCRIPTOR, kvp.Key.ToString());
                    if (componentDescriptor == null)
                    {
                        componentDescriptor = new ModelDescriptor(kvp.Key.ToString(), DescriptorTypes.COMPONENT_DEFINITION_DESCRIPTOR)
                        {
                            NamespaceName = namespaceName,
                            ModuleName = moduleName
                        };
                        if (componentType != null)
                        {
                            componentDescriptor.Set("Includes", kvp.Value.includes);
                            componentDescriptor.Set("MandatoryRight", kvp.Value.mandatory_right);
                            if (!string.IsNullOrEmpty(kvp.Value.mandatory_right))
                            {
                                _ = GetOrCreateRightDescriptor(namespaceName, moduleName, modelDescription, kvp.Value.mandatory_right);
                            }
                        }
                        descriptor.AddChild(componentDescriptor);
                    }
                }

                descriptor.Set("Component", "true");
                List<ModelDescriptor> properties = descriptor.GetChildren(PropertyGenerator.Name);
                foreach (ModelDescriptor propertyDescriptor in properties)
                {
                    var related = propertyDescriptor.GetRelated("Object");
                    if (related != null)
                        related.Set("Component", "true");
                }
            }
            if (value.views != null)
            {
                if (descriptor.Get("DomainType") != DomainType.Aggregate.ToString())
                {
                    throw new Exception($"Views can only be set on Aggregate Roots, currently set on {name}");
                }

                foreach (var kvp in value.views)
                {
                    var viewType = kvp.Value;

                    ModelDescriptor viewDescriptor = FindModelDescriptor(descriptor.GetChildren(), DescriptorTypes.VIEW_DEFINITION_DESCRIPTOR, kvp.Key.ToString());
                    if (viewDescriptor == null)
                    {
                        viewDescriptor = new ModelDescriptor(kvp.Key.ToString(), DescriptorTypes.VIEW_DEFINITION_DESCRIPTOR)
                        {
                            NamespaceName = namespaceName,
                            ModuleName = moduleName
                        };
                        if (viewType != null)
                        {
                        }
                        descriptor.AddChild(viewDescriptor);
                    }
                }
            }

            if (value.rules != null)
            {
                foreach (var kvp in value.rules)
                {
                    var ruleType = kvp.Key;

                    foreach (var item in kvp.Value)
                    {
                        ModelDescriptor ruleDescriptor = FindModelDescriptor(descriptor.GetChildren(), RuleGenerator.Name, item);
                        if (ruleDescriptor == null)
                        {
                            ruleDescriptor = new ModelDescriptor(item, RuleGenerator.Name)
                            {
                                NamespaceName = namespaceName,
                                ModuleName = moduleName
                            };
                            ruleDescriptor.Set(ruleType, "true");
                            if (value.RuleComments.TryGetValue(item, out var ruleComment))
                            {
                                ruleDescriptor.Set("Description", ruleComment);
                            }
                            descriptor.AddChild(ruleDescriptor);
                        }
                        else
                        {
                            ruleDescriptor.Set(ruleType, "true");
                        }
                    }
                }
            }

            descriptor.Set("WIP", "false");
        }

        return descriptor;
    }

    private ModelDescriptor FindModelPropertyDescriptor(string namespaceName, string moduleName, string propertyType)
    {
        ModelDescriptor internalObject = FindModelDescriptor(namespaceName, moduleName, ObjectGenerator.Name, propertyType);

        if (internalObject != null)
        {
            return internalObject;
        }

        foreach (var kvpModule in modelParserEngine.YamlModelContentByModule)
        {
            string subModuleName = this.modelParserEngine.ProjectName;
            if (kvpModule.Key != string.Empty)
                subModuleName += "." + kvpModule.Key;

            if (subModuleName != moduleName)
                continue;

            foreach (var kvp in kvpModule.Value.aggregate_roots)
            {
                if (kvp.Key.Equals(propertyType, StringComparison.Ordinal))
                {
                    return GetOrCreateObjectDescriptor(kvp.Key, kvp.Value, DomainType.Aggregate, namespaceName, subModuleName, null);
                }
            }

            foreach (var kvp in kvpModule.Value.entities)
            {
                if (kvp.Key.Equals(propertyType, StringComparison.Ordinal))
                {
                    return GetOrCreateObjectDescriptor(kvp.Key, kvp.Value, DomainType.Entity, namespaceName, subModuleName, null);
                }
            }

            foreach (var kvp in kvpModule.Value.transients)
            {
                if (kvp.Key.Equals(propertyType, StringComparison.Ordinal))
                {
                    return GetOrCreateObjectDescriptor(kvp.Key, kvp.Value, DomainType.Transient, namespaceName, subModuleName, null);
                }
            }

            foreach (var kvp in kvpModule.Value.value_objects)
            {
                if (kvp.Key.Equals(propertyType, StringComparison.Ordinal))
                {
                    return GetOrCreateObjectDescriptor(kvp.Key, kvp.Value, DomainType.ValueObject, namespaceName, subModuleName, null);
                }
            }

            foreach (var kvp in kvpModule.Value.events)
            {
                if (kvp.Key.Equals(propertyType, StringComparison.Ordinal))
                {
                    return GetOrCreateObjectDescriptor(kvp.Key, kvp.Value, DomainType.Event, namespaceName, subModuleName, new Dictionary<string, string>
                {
                    { "OnlyEvent", "true" },
                    { "EventDataType", kvp.Value.data_type }
                });
                }

            }
        }

        return null;
    }

    private T GetValue<T>(Dictionary<object, object> dictionary, string key)
    {
        if (dictionary.ContainsKey(key))
        {
            return (T)dictionary[key];
        }
        else
        {
            return default;
        }
    }
    #endregion

    #region Right

    private static ModelDescriptor GetOrCreateRightDescriptor(string namespaceName, string moduleName, FullModelDescription modelDescription, string right)
    {
        ModelDescriptor descriptor = modelDescription.ModelDescriptors.Where(mr => mr.DescriptorType == RightGenerator.Name && mr.NamespaceName == namespaceName && mr.Name == right).SingleOrDefault();
        if (descriptor == null)
        {
            descriptor = new ModelDescriptor(right, RightGenerator.Name)
            {
                NamespaceName = namespaceName,
                ModuleName = moduleName
            };
            modelDescription.ModelDescriptors.Add(descriptor);
        }
        return descriptor;
    }
    #endregion

    #region Property
    private ModelDescriptor GetOrCreateProperty(ModelDescriptor objectDescriptor, string propName, Property property, string objectName, BaseObject baseObject)
    {
        ModelDescriptor descriptor = FindModelDescriptor(objectDescriptor.GetChildren(), "Property", propName);
        if (descriptor == null)
        {
            descriptor = CreatePropertyDescriptor(propName, property, objectDescriptor, objectName, baseObject);
            objectDescriptor.AddChild(descriptor);
        }
        return descriptor;
    }

    public ModelDescriptor CreatePropertyDescriptor(string propName, Property property, ModelDescriptor objectDescriptor, string objectName, BaseObject baseObject)
    {
        ModelDescriptor bProp = null;
        string propertyType = property.type ?? "string";

        string namespaceName = objectDescriptor.NamespaceName;
        string moduleName = objectDescriptor.ModuleName;

        var typeInfo = new TypeInfo(propertyType, moduleName);

        if (typeInfo.TypeType == TypeType.Model) // normal model
        {
            ModelDescriptor internalObject = FindModelPropertyDescriptor(namespaceName, moduleName, typeInfo.Name);

            if (internalObject != null)
            {
                bProp = new ModelDescriptor(propName, PropertyGenerator.Name)
                {
                    NamespaceName = namespaceName,
                    ModuleName = moduleName
                };
                bProp.AddRelated("Object", internalObject);
                bProp.Set("PropertyType", "Model");
                bProp.Set("ModelType", typeInfo.Name);
                SetBasePropertyParameter(bProp, propName, property, objectName, baseObject, objectDescriptor);
                if (typeInfo.IsNavigation)
                {
                    bProp.Set("SpecialType", "Navigation");
                }
                else if (typeInfo.IsCalculated)
                {
                    bProp.Set("SpecialType", "Calculated");
                }
                else if (typeInfo.IsNonPersisted)
                {
                    bProp.Set("SpecialType", "NonPersisted");
                }
            }
            else
            {
                throw new Exception("Unkown model " + typeInfo.Name);
            }
        }
        else if (typeInfo.TypeType == TypeType.ReferencedModel) // referenced model
        {
            bProp = new ModelDescriptor(propName, PropertyGenerator.Name)
            {
                NamespaceName = namespaceName,
                ModuleName = moduleName
            };
            bProp.AddRelated("Object", CreateReferencedDescriptor(typeInfo));

            bProp.Set("PropertyType", "ReferencedModel");
            if(modelsRepository.modelDescriptions.ContainsKey(typeInfo.ModuleName))
            {
                bProp.Set("InternalReference", "true");
            }
            else
            {
                bProp.Set("IdentityKeysType", GeneratorOptions.GetExternalIdentityKeysType(typeInfo.ModuleName));
            }
            SetBasePropertyParameter(bProp, propName, property, objectName, baseObject, objectDescriptor);
            if (typeInfo.IsNavigation)
            {
                bProp.Set("SpecialType", "Navigation");
            }
            else if (typeInfo.IsCalculated)
            {
                bProp.Set("SpecialType", "Calculated");
            }
            else if (typeInfo.IsNonPersisted)
            {
                bProp.Set("SpecialType", "NonPersisted");
            }

        }
        else if (typeInfo.IsEnum)
        {
            ModelDescriptor prop = FindModelDescriptor(objectDescriptor.NamespaceName, objectDescriptor.ModuleName, EnumGenerator.Name, typeInfo.Name);
            bProp = new ModelDescriptor(propName, PropertyGenerator.Name)
            {
                NamespaceName = namespaceName,
                ModuleName = moduleName
            };
            bProp.AddRelated("Object", prop);
            bProp.Set("PropertyType", "Enum");
            bProp.Set("EnumType", typeInfo.Name);
            SetBasePropertyParameter(bProp, propName, property, objectName, baseObject, objectDescriptor);
            if (typeInfo.IsCalculated)
            {
                bProp.Set("SpecialType", "Calculated");
            }
            else if (typeInfo.IsNonPersisted)
            {
                bProp.Set("SpecialType", "NonPersisted");
            }
        }
        else
        {
            bProp = new ModelDescriptor(propName, PropertyGenerator.Name)
            {
                NamespaceName = namespaceName,
                ModuleName = moduleName
            };
            bProp.Set("PropertyType", "Simple");

            if (typeInfo.Name == "text")
            {
                bProp.Set("SimpleType", "string");
                bProp.Set("MaxSize", "true");
            }
            else
            {
                bProp.Set("SimpleType", typeInfo.Name);
            }
            bProp.Set("FieldSize", property.field_size?.ToString());
            bProp.Set("MaxSize", property.is_max_size?.ToString());
            bProp.Set("MinSize", property.min_size?.ToString());
            SetBasePropertyParameter(bProp, propName, property, objectName, baseObject, objectDescriptor);
            if (typeInfo.IsCalculated)
            {
                bProp.Set("SpecialType", "Calculated");
            }
            else if (typeInfo.IsNonPersisted)
            {
                bProp.Set("SpecialType", "NonPersisted");
            }
        }

        bProp.Set("Null", typeInfo.IsNull.ToString());
        bProp.Set("List", typeInfo.IsArray.ToString());
        if (typeInfo.IsSynchronized)
        {
            bProp.Set("Synchronized", "true");
        }
        if (bProp.Get("SpecialType") == null && (objectDescriptor.Get("DomainType") == "Transient" || bProp.Get("DomainType") == DomainType.Transient.ToString()))
        {
            bProp.Set("SpecialType", "NonPersisted");
        }

        var domainType = bProp.GetRelated("Object")?.Get("DomainType");
        if (domainType == DomainType.ValueObject.ToString() && bProp.Get("SpecialType") == SpecialType.Navigation.ToString())
        {
            throw new Exception($"value object property cannot be navigated: {propName}[{property.type}] in {objectDescriptor.Name}");
        }

        if (bProp.Is("List"))
        {
            if (domainType != DomainType.ValueObject.ToString() && bProp.Get("SpecialType") == null)
                throw new Exception($"only non persisted or calculated or navigation or value object property may be as list: {propName}[{property.type}] in {objectDescriptor.Name}");
        }

        return bProp;
    }

    private void SetBasePropertyParameter(ModelDescriptor baseProp, string name, Property property, string parentName, BaseObject parent, ModelDescriptor modelObject)
    {
        var initialName = baseProp.Name;
        var specialType = property.special_type;

        baseProp.Set("PropertyName", ConversionHelper.ConvertToPascalCase(initialName));
        baseProp.Set("FieldName", "_" + ConversionHelper.ConvertToCamelCase(initialName));
        if (baseProp.Get("PropertyType") == "Model" || baseProp.Get("PropertyType") == "ReferencedModel")
        {
            var relatedObject = baseProp.GetRelated("Object");
            if (relatedObject.Get("DomainType") != "ValueObject")
            {
                baseProp.Set("QueryPropertyName", ConversionHelper.ConvertToPascalCase(initialName) + "Id");
                baseProp.Set("IdPropertyName", ConversionHelper.ConvertToPascalCase(initialName) + "Id");
                baseProp.Set("ColumnName", specialType == SpecialType.DBAlias.ToString() ? property.db_column_name : initialName + "_id");
            }
            else
            {
                baseProp.Set("QueryPropertyName", ConversionHelper.ConvertToPascalCase(initialName));
                baseProp.Set("IdPropertyName", ConversionHelper.ConvertToPascalCase(initialName));
                baseProp.Set("ColumnName", specialType == SpecialType.DBAlias.ToString() ? property.db_column_name : initialName);
            }
        }
        else
        {
            baseProp.Set("QueryPropertyName", ConversionHelper.ConvertToPascalCase(initialName));
            baseProp.Set("ColumnName", specialType == SpecialType.DBAlias.ToString() ? property.db_column_name : initialName);
        }

        baseProp.Set("Unique", property.is_unique.ToString());
        baseProp.Set("UniqueCaseSensitive", property.is_unique_case_sensitive.ToString());
        baseProp.Set("Label", property.is_label.ToString());
        baseProp.Set("Queryable", property.is_queryable.ToString());
        SetMultipleUniqueConstraint(name, property, baseProp, parentName, parent, modelObject);
        baseProp.Set("DefaultValue", property.default_value);
        baseProp.Set("SpecialType", property.special_type);
        baseProp.Set("BackLinkNavigation", property.back_link_navigation);
        baseProp.Set("JoinNavigation", property.join_navigation);
        baseProp.Set("DBColumnName", property.db_column_name);
        baseProp.Set("Private", property.is_private.ToString());
        baseProp.Set("ReadOnly", property.is_readonly.ToString());
        baseProp.Set("IdColumnName", property.id_column_name);
        if (property.is_disabled)
        {
            baseProp.Set("Disabled", "true");
        }
        baseProp.Set("ColumnOrder", property.column_order?.ToString(CultureInfo.InvariantCulture));
    }

    // Composite key: the object has no persisted Id; its identity is the key properties joined
    // by '|' (ComposedId). Key members are numbered in declaration order for the templates.
    private static void SetCompositeKey(ModelDescriptor descriptor, BaseObject value)
    {
        var name = descriptor.Name;
        if (descriptor.Get("DomainType") != DomainType.Aggregate.ToString())
            throw new Exception($"key can only be set on an aggregate root: {name}");
        if (value.id_column_name != null)
            throw new Exception($"key and id_column_name cannot be used together: {name}");
        if (value.key.Count < 2)
            throw new Exception($"key needs at least two properties: {name}");
        if (value.key.Distinct().Count() != value.key.Count)
            throw new Exception($"key lists a property twice: {name}");

        var properties = descriptor.GetChildren(PropertyGenerator.Name);
        foreach (var keyName in value.key)
        {
            var property = properties.SingleOrDefault(p => p.Name == keyName)
                ?? throw new Exception($"key property {keyName} is not a property of {name}");
            var specialType = property.Get("SpecialType");
            if (specialType != null && specialType != SpecialType.DBAlias.ToString())
                throw new Exception($"key property {keyName} of {name} must be persisted and not calculated");
            if (property.Is("Null") || property.Is("List"))
                throw new Exception($"key property {keyName} of {name} cannot be nullable or a list");
            if (property.Get("PropertyType") == "Model" && property.GetRelated("Object")?.Get("DomainType") != DomainType.Aggregate.ToString())
                throw new Exception($"key property {keyName} of {name} must be a simple type, an enum or a reference to an aggregate root");
        }

        var keyProperties = properties.Where(p => value.key.Contains(p.Name)).ToList();
        if (!keyProperties.Select(p => p.Name).SequenceEqual(value.key))
            throw new Exception($"key properties must be listed in declaration order: {name}");

        if (properties.Any(p => p.Is("Unique") || p.Is("MultipleUniqueConstraint")))
            throw new Exception($"is_unique and multiple_unique_constraint_with are not supported on an object with a key: {name}");

        for (int i = 0; i < keyProperties.Count; i++)
        {
            keyProperties[i].Set("Key", "true");
            keyProperties[i].Set("KeyIndex", i.ToString(CultureInfo.InvariantCulture));
        }

        descriptor.Set("ComposedId", "true");
        // read by the MySQL scripts, which already split it on '|'
        descriptor.Set("IdColumnName", string.Join("|", keyProperties.Select(p => p.Get("ColumnName"))));
        // _KEYCOLUMNS_: the C# names of the key members (FooId for a reference), for a key list in any SQL dialect
        descriptor.Set("KeyColumns", string.Join(", ", keyProperties.Select(p => p.Get("IdPropertyName") ?? p.Get("PropertyName"))));
    }

    // A persisted reference to an object with a composite key would need a multi-column
    // foreign key, which the templates do not generate. Navigating to it is fine (the
    // children are found by their own reference to the parent), and so is a calculated or
    // non-persisted property.
    private static void CheckCompositeKeyReferences(ModelDescriptionsRepository modelsRepository)
    {
        foreach (var model in modelsRepository.modelDescriptions.Values
            .SelectMany(d => d.ModelDescriptors)
            .Where(m => m.DescriptorType == ObjectGenerator.Name))
        {
            foreach (var property in model.GetChildren(PropertyGenerator.Name))
            {
                var related = property.GetRelated("Object");
                var specialType = property.Get("SpecialType");
                bool persisted = specialType == null || specialType == SpecialType.DBAlias.ToString();
                if (related != null && related.Is("ComposedId") && persisted)
                    throw new Exception($"{model.Name}.{property.Name}: {related.Name} has a composite key and cannot be referenced");
            }
        }
    }

    // A list navigation (->child[]) finds its children by their reference to the parent. That
    // reference is the child's parent link (ParentLink, property [PL]) and the child is a list
    // element (ListElement, model [CH]), so that templates can write the children through the
    // parent. With several references to the parent, back_link_navigation names the link; a
    // join navigation has none.
    private static void SetParentLinks(ModelDescriptionsRepository modelsRepository)
    {
        foreach (var parent in modelsRepository.modelDescriptions.Values
            .SelectMany(d => d.ModelDescriptors)
            .Where(m => m.DescriptorType == ObjectGenerator.Name))
        {
            var navigations = parent.GetChildren(PropertyGenerator.Name)
                .Where(p => p.Get("SpecialType") == SpecialType.Navigation.ToString()
                    && p.Is("List")
                    && p.Get("JoinNavigation") == null);
            foreach (var navigation in navigations)
            {
                var child = navigation.GetRelated("Object");
                if (child == null)
                    continue;
                child.Set("ListElement", "true");

                var references = child.GetChildren(PropertyGenerator.Name)
                    .Where(p => p.Get("PropertyType") == "Model"
                        && !p.Is("List")
                        && (p.Get("SpecialType") == null || p.Get("SpecialType") == SpecialType.DBAlias.ToString())
                        && IsSameObject(p.GetRelated("Object"), parent))
                    .ToList();
                var backLink = navigation.Get("BackLinkNavigation");
                var link = backLink != null
                    ? references.SingleOrDefault(p => p.Name == backLink)
                    : references.Count == 1 ? references[0] : null;
                link?.Set("ParentLink", "true");
            }
        }
    }

    // is_disabled keeps a column in the table only: it must be a column, and nothing written
    // outside the PROPERTY loops (label, unique, queryable, key, navigation) may need it.
    // column_order orders the columns: on a column only, each value once per object.
    private static void CheckColumns(ModelDescriptionsRepository modelsRepository)
    {
        var objects = modelsRepository.modelDescriptions.Values
            .SelectMany(d => d.ModelDescriptors)
            .Where(m => m.DescriptorType == ObjectGenerator.Name)
            .ToList();

        // properties a navigation finds its children by, named by back_link_navigation or join_navigation
        var navigationLinks = new HashSet<(ModelDescriptor Object, string Property)>();
        foreach (var model in objects)
        {
            foreach (var navigation in model.GetChildren(PropertyGenerator.Name).Where(p => p.Get("SpecialType") == SpecialType.Navigation.ToString()))
            {
                var child = navigation.GetRelated("Object");
                foreach (var link in new[] { navigation.Get("BackLinkNavigation"), navigation.Get("JoinNavigation") }.Where(l => l != null))
                {
                    navigationLinks.Add((model, link));
                    if (child != null)
                        navigationLinks.Add((child, link));
                }
            }
        }

        foreach (var model in objects)
        {
            var properties = model.GetChildren(PropertyGenerator.Name);
            var coMembers = properties
                .Where(p => p.Is("MultipleUniqueConstraint"))
                .SelectMany(p => p.GetList("UniqueConstraintAdditionalMembers"))
                .ToHashSet();

            foreach (var property in properties)
            {
                string specialType = property.Get("SpecialType");
                bool isColumn = (specialType == null || specialType == SpecialType.DBAlias.ToString()) && !property.Is("List");
                string name = $"{model.Name}.{property.Name}";

                if (property.Get("ColumnOrder") != null && !isColumn)
                    throw new Exception($"column_order is only for a column, {name} is not one (navigation, calculated, non persisted or list)");

                if (!property.Is("Disabled"))
                    continue;

                if (!isColumn)
                    throw new Exception($"is_disabled is only for a column, {name} is not one (navigation, calculated, non persisted or list)");
                if (!property.Is("Null") && string.IsNullOrEmpty(property.Get("DefaultValue")))
                    throw new Exception($"disabled property {name} is not nullable and has no default_value: its column would get no value on insert");
                if (property.Is("Label"))
                    throw new Exception($"disabled property {name} cannot be the label");
                if (property.Is("Unique"))
                    throw new Exception($"disabled property {name} cannot be unique");
                if (property.Is("Queryable"))
                    throw new Exception($"disabled property {name} cannot be queryable");
                if (property.Is("MultipleUniqueConstraint") || coMembers.Contains(property.Name))
                    throw new Exception($"disabled property {name} cannot be part of a multiple_unique_constraint_with");
                if (property.Is("Key"))
                    throw new Exception($"disabled property {name} cannot be part of the key");
                if (property.Is("ParentLink") || navigationLinks.Contains((model, property.Name)))
                    throw new Exception($"disabled property {name} cannot be the link of a navigation (parent link, back_link_navigation or join_navigation)");
            }

            var duplicate = properties
                .Where(p => p.Get("ColumnOrder") != null)
                .GroupBy(p => p.Get<int?>("ColumnOrder"))
                .FirstOrDefault(g => g.Count() > 1);
            if (duplicate != null)
                throw new Exception($"column_order {duplicate.Key} is given to more than one property of {model.Name}: {string.Join(", ", duplicate.Select(p => p.Name))}");
        }
    }

    private static bool IsSameObject(ModelDescriptor a, ModelDescriptor b)
    {
        return a != null && a.Name == b.Name && a.FullModuleName == b.FullModuleName;
    }

    private void SetMultipleUniqueConstraint(string name, Property prop, ModelDescriptor property, string parentName, BaseObject parent, ModelDescriptor modelObject)
    {
        List<ModelDescriptor> uniqueConstraintCoMembers = new();
        string[] attributes = prop.multiple_unique_constraint_with?.Split("|");
        if (attributes?.Length > 0)
        {
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0} is multiple constraint {1}", parentName, prop.multiple_unique_constraint_with));

            foreach (string coMemberName in attributes)
            {
                ModelDescriptor otherProp = FindPropertyInModelObjectAndCreateIfNotExist(parentName, parent, coMemberName, modelObject);
                if (prop != null)
                {
                    uniqueConstraintCoMembers.Add(otherProp);
                }
            }

            property.Set("MultipleUniqueConstraint", "true");
            List<string> additionalMembers = new();
            foreach (ModelDescriptor item in uniqueConstraintCoMembers)
            {
                additionalMembers.Add(item.Name);
            }
            property.Set("UniqueConstraintAdditionalMembers", string.Join("|", additionalMembers));
        }
    }

    private ModelDescriptor FindPropertyInModelObjectAndCreateIfNotExist(string parentName, BaseObject parent, string propertyName, ModelDescriptor objectDescriptor)
    {
        ModelDescriptor descriptor = FindModelDescriptor(objectDescriptor.GetChildren(), "Property", propertyName);
        if (descriptor == null)
        {
            foreach (var kvp in parent.properties)
            {
                if (kvp.Key == propertyName)
                {
                    if (kvp.Value is Dictionary<object, object> dic)
                    {
                        var text = new YamlDotNet.Serialization.Serializer().Serialize(dic);
                        var property = new YamlDotNet.Serialization.Deserializer().Deserialize<Property>(text);
                        descriptor = CreatePropertyDescriptor(kvp.Key, property, objectDescriptor, parentName, parent);
                    }
                    else
                    {
                        descriptor = CreatePropertyDescriptor(kvp.Key, new Property() { type = kvp.Value as string }, objectDescriptor, parentName, parent);
                    }
                    objectDescriptor.AddChild(descriptor);
                }
            }
        }
        return descriptor;
    }
    #endregion
}
