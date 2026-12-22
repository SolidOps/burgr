using SolidOps.Burgr.Core;
using SolidOps.Burgr.Core.Descriptors;
using SolidOps.Burgr.Core.Generators;
using SolidOps.Burgr.Essential.Generators.Common;
using SolidOps.Burgr.Essential.Generators.Objects.Factory;
using SolidOps.Burgr.Essential.Yaml.Model;
using SolidOps.SubZero;

namespace SolidOps.Burgr.Essential.Generators.Objects;

public class ObjectGenerator : BaseBurgrGenerator, IGenerator
{
    public static string Name = "Object";
    public override string DescriptorType => Name;

    public ObjectGenerator()
    {
        TemplateParser = new ObjectTemplateParser();
        SubGenerators.Add(new PropertyGenerator());
        SubGenerators.Add(new QueryablePropertyGenerator());
        SubGenerators.Add(new UniqueQueryablePropertyGenerator());
        SubGenerators.Add(new MultipleUniqueQueryablePropertyGenerator());
        SubGenerators.Add(new DependencyGenerator());
        SubGenerators.Add(new ConsumedEventGenerator());
        SubGenerators.Add(new DependentForGenerator());
        SubGenerators.Add(new RuleGenerator());
        SubGenerators.Add(new FactoryMethodGenerator());
    }

    protected override IModelParser InstantiateModelParser(string modelParserType)
    {
        return new Yaml.Model.Objects.ObjectModelParser();
    }

    protected override string CheckIfApply(ModelDescriptor model, TemplateDescriptor template)
    {
        if (template.Is("Aggregate") || template.Is("Entity") || template.Is("ValueObject") || template.Is("Transient"))
        {
            if (!template.Is("Aggregate") && model.Get("DomainType") == "Aggregate")
            {
                return "Template not aggregate root";
            }

            if (!template.Is("Entity") && model.Get("DomainType") == "Entity")
            {
                return "Template not entity";
            }

            if (!template.Is("ValueObject") && model.Get("DomainType") == "ValueObject")
            {
                return "Template not ValueObject";
            }

            if (!template.Is("Transient") && model.Get("DomainType") == "Transient")
            {
                return "Template not Transient";
            }
        }

        if (template.Is("AtLeastOneResource") && model.GetChildren(DescriptorTypes.RESOURCE_DEFINITION_DESCRIPTOR).Count() == 0)
            return "no resources";

        if (template.Is("OnlyEvent") && !model.Is("AlsoEvent") && !model.Is("OnlyEvent"))
            return "model not event";

        if (model.Is("OnlyEvent") && !template.Is("OnlyEvent"))
            return "template not event";

        if (template.Is("ListElement") && !model.Is("ListElement"))
            return "model is not the element of a list navigation";

        if (template.Is("OnlyExposed") && !model.Is("Exposed"))
            return "model not exposed";

        if (template.Is("ChangeTracking") && !model.Is("TrackingChanges"))
            return "model does not track changes";

        if (template.Is("Cacheable") && !model.Is("Cacheable"))
            return "model not cacheable";

        if (template.Is("NotCacheable") && model.Is("Cacheable"))
            return "model cacheable";

        if (template.Is("Component") && !model.Is("Component"))
            return "model not component";

        return null;
    }

    public override string Generate(string content, ModelDescriptor model, TemplateDescriptor template, string modelPrefix, string modelSuffix)
    {
        var conversionService = ConversionServices[template.DestinationLanguage];
        string result = base.Generate(content, model, template, modelPrefix, modelSuffix);
        if (result == string.Empty)
            return result;
        if (model.Get("EventDataType") != null)
        {
            result = result.Replace(Tags.DependencyEventDataType, ConversionHelper.ConvertToPascalCase(model.Get("EventDataType")));
        }

        if (model.Is("PrivateId"))
        {
            result = Utilities.RemoveRegions(result, ObjectTemplateParser.TOREMOVEIFPRIVATEID);
        }

        if (model.Is("ComposedId"))
        {
            result = Utilities.RemoveRegions(result, ObjectTemplateParser.TOREMOVEIFCOMPOSEDID);
        }
        else
        {
            result = Utilities.RemoveRegions(result, ObjectTemplateParser.TOREMOVEIFNOTCOMPOSEDID);
        }

        if (!model.Is("ExplicitIdColumnName"))
        {
            result = Utilities.RemoveRegions(result, ObjectTemplateParser.TOREMOVEIFNOIDCOLUMNNAME);
        }

        result = Utilities.RemoveRegions(result, GeneratorOptions.ZeroIsNoReference
            ? ObjectTemplateParser.TOREMOVEIFZEROISNOREFERENCE
            : ObjectTemplateParser.TOREMOVEIFNOTZEROISNOREFERENCE);

        if (model.Get("Label") != null)
        {
            result = result.Replace("_LABEL_", ConversionHelper.ConvertToPascalCase(model.Get("Label")));
            result = Utilities.RemoveRegions(result, ObjectTemplateParser.TOREMOVEIFLABEL);
        }
        else
        {
            result = Utilities.RemoveRegions(result, ObjectTemplateParser.TOREMOVEIFNOLABEL);
        }

        bool hasCollection = model.GetChildren(PropertyGenerator.Name)
            .Any(p => p.Get("SpecialType") == SpecialType.Navigation.ToString() && p.Is("List"));
        result = Utilities.RemoveRegions(result, hasCollection
            ? ObjectTemplateParser.TOREMOVEIFCOLLECTION
            : ObjectTemplateParser.TOREMOVEIFNOCOLLECTION);

        bool hasRule = model.GetChildren(RuleGenerator.Name).Any();
        result = Utilities.RemoveRegions(result, hasRule
            ? ObjectTemplateParser.TOREMOVEIFRULE
            : ObjectTemplateParser.TOREMOVEIFNORULE);

        bool hasRemoveRule = model.GetChildren(RuleGenerator.Name).Any(r => r.Is("before_remove") || r.Is("after_remove"));
        result = Utilities.RemoveRegions(result, hasRemoveRule
            ? ObjectTemplateParser.TOREMOVEIFREMOVERULE
            : ObjectTemplateParser.TOREMOVEIFNOREMOVERULE);

        if (!model.Is("TrackingChanges"))
        {
            result = Utilities.RemoveRegions(result, ObjectTemplateParser.TOREMOVEIFNOCHANGETRACKING);
        }
        else
        {

        }

        // Resources
        List<ModelDescriptor> resourceDefinitions = model.GetChildren(DescriptorTypes.RESOURCE_DEFINITION_DESCRIPTOR);
        result = HandleResource(result, resourceDefinitions.Where(r => r.Name.ToLowerInvariant() == "query").SingleOrDefault(), ObjectTemplateParser.TOREMOVEIFNOTGETBYQUERY);
        result = HandleResource(result, resourceDefinitions.Where(r => r.Name.ToLowerInvariant() == "get").SingleOrDefault(), ObjectTemplateParser.TOREMOVEIFNOTGETBYID);
        result = HandleResource(result, resourceDefinitions.Where(r => r.Name.ToLowerInvariant() == "add").SingleOrDefault(), ObjectTemplateParser.TOREMOVEIFNOTADD);
        result = HandleResource(result, resourceDefinitions.Where(r => r.Name.ToLowerInvariant() == "update").SingleOrDefault(), ObjectTemplateParser.TOREMOVEIFNOTUPDATE);
        result = HandleResource(result, resourceDefinitions.Where(r => r.Name.ToLowerInvariant() == "remove").SingleOrDefault(), ObjectTemplateParser.TOREMOVEIFNOTREMOVE);

        // Components
        List<ModelDescriptor> componentDefinitions = model.GetChildren(DescriptorTypes.COMPONENT_DEFINITION_DESCRIPTOR);
        result = HandleComponent(result, componentDefinitions.Where(r => r.Name.ToLowerInvariant() == "list").SingleOrDefault(), ObjectTemplateParser.TOREMOVEIFNOTLISTCOMPONENT,
            ObjectTemplateParser.TOREMOVEIFNOLISTCOMPONENTRIGHT, ObjectTemplateParser.TOREMOVEIFLISTCOMPONENTRIGHT, "_LISTRIGHT_");
        result = HandleComponent(result, componentDefinitions.Where(r => r.Name.ToLowerInvariant() == "details").SingleOrDefault(), ObjectTemplateParser.TOREMOVEIFNOTDETAILSCOMPONENT,
            ObjectTemplateParser.TOREMOVEIFNODETAILSCOMPONENTRIGHT, ObjectTemplateParser.TOREMOVEIFDETAILSCOMPONENTRIGHT, "_DETAILSRIGHT_");

        // Views
        List<ModelDescriptor> viewDefinitions = model.GetChildren(DescriptorTypes.VIEW_DEFINITION_DESCRIPTOR);
        result = HandleView(result, viewDefinitions.Where(r => r.Name.ToLowerInvariant() == "list").SingleOrDefault(), ObjectTemplateParser.TOREMOVEIFNOTLISTVIEW, resourceDefinitions.Where(r => r.Name.ToLowerInvariant() == "query").SingleOrDefault()?.Is("Anonymous"));
        result = HandleView(result, viewDefinitions.Where(r => r.Name.ToLowerInvariant() == "details").SingleOrDefault(), ObjectTemplateParser.TOREMOVEIFNOTDETAILSVIEW, false);

        List<ModelDescriptor> eventDefinitions = model.GetChildren(DescriptorTypes.PRODUCED_EVENT_DESCRIPTOR);
        result = HandleEvent(result, eventDefinitions.Where(r => r.Name.ToLowerInvariant() == "add").SingleOrDefault(), ObjectTemplateParser.TOREMOVEIFNOADDEVENT);
        result = HandleEvent(result, eventDefinitions.Where(r => r.Name.ToLowerInvariant() == "update").SingleOrDefault(), ObjectTemplateParser.TOREMOVEIFNOUPDATEEVENT);
        result = HandleEvent(result, eventDefinitions.Where(r => r.Name.ToLowerInvariant() == "remove").SingleOrDefault(), ObjectTemplateParser.TOREMOVEIFNOREMOVEEVENT);

        result = result.Replace("Slug_CLASSNAME_", TextHelper.GenerateSlug(ConversionHelper.ConvertToPascalCase(model.Name)));
        result = result.Replace("Slug_CLASSNAMES_", TextHelper.GenerateSlug(ConversionHelper.ConvertToPascalCase(model.PluralName)));
        result = result.Replace("_CLASSNAME_", ConversionHelper.ConvertToPascalCase(model.Name));
        result = result.Replace("_CLASSNAMES_", ConversionHelper.ConvertToPascalCase(model.PluralName));
        
        // legacy
        result = result.Replace("SlugCLASSNAME", TextHelper.GenerateSlug(ConversionHelper.ConvertToPascalCase(model.Name)));
        result = result.Replace("CLASSNAME", ConversionHelper.ConvertToPascalCase(model.Name));
        
        result = result.Replace("_FULLTABLE_", conversionService.ConvertToFullTableName(model.FullModuleName, model.Name, GeneratorOptions.ForcedPrefix, model.Get("TableName")));
        result = result.Replace("_TABLENAME_", conversionService.ConvertToTableName(model.ModuleName, model.Name, GeneratorOptions.ForcedPrefix, model.Get("TableName")));
        result = result.Replace("_SCHEMANAME_", conversionService.ConvertToSchemaName(model.ModuleName, model.Name, GeneratorOptions.ForcedPrefix, model.Get("TableName")));

        result = result.Replace("IDCOLUMNNAME", model.Get("IdColumnName"));
        result = result.Replace("IDPROPERTYNAME", ConversionHelper.ConvertToPascalCase(model.Get("IdColumnName")));
        result = result.Replace("TEMPLATEMODULE", model.Get("ModuleName"));
        result = result.Replace("PREFTABLENAME", model.Get("TableName"));
        result = result.Replace("FORCEDPREFIX", model.Get("ForcedPrefix") ?? "");
        result = result.Replace("_TR_", string.Empty);
        result = result.Replace("_VO_", string.Empty);
        result = result.Replace("_LIST_", string.Empty);

        result = result.Replace("_DOMAINTYPE_", conversionService.ConvertDomainType(model));

        result = result.Replace("_KEYCOLUMNS_", model.Get("KeyColumns") ?? ConversionHelper.ConvertToPascalCase(model.Get("IdColumnName")));

        if (model.Is("ComposedId"))
        {
            result = result.Replace("PRIMARYKEYCOLUMNNAME", "`" + string.Join("`,`", model.Get("IdColumnName").Split('|')) + "`");
            result = result.Replace("NEW_KEYCOLUMNVALUE", "CONCAT(NEW." + string.Join(", \"|\", NEW.", model.Get("IdColumnName").Split('|')) + ")");
            result = result.Replace("OLD_KEYCOLUMNVALUE", "CONCAT(OLD." + string.Join(", \"|\", OLD.", model.Get("IdColumnName").Split('|')) + ")");
        }
        else
        {
            result = result.Replace("PRIMARYKEYCOLUMNNAME", "`" + model.Get("IdColumnName") + "`");
            result = result.Replace("NEW_KEYCOLUMNVALUE", "NEW." + model.Get("IdColumnName"));
            result = result.Replace("OLD_KEYCOLUMNVALUE", "OLD." + model.Get("IdColumnName"));
        }

        string interfaces = string.Empty;
        foreach (string inter in model.GetList("ImplementsInterface"))
        {
            interfaces += ", " + inter;
        }

        foreach (string removeTemplate in Utilities.GetInnerTemplates(template.Content, Utilities.GetLoopIdentifiers(ObjectTemplateParser.TOREMOVEATGENERATION)))
        {
            result = result.Replace(removeTemplate, Utilities.SingleNewLine);
        }

        result = result.Replace("/*, INTERFACE */", interfaces);

        var type = model.Get("IdentityKeysType") ?? GeneratorOptions.IdentityKeysType;
        result = conversionService.ReplaceIdentityType(result, type);

        result = DomainTypeHelper.ReplaceDomainType(result, model.Get("DomainType"));

        return result;
    }

    private string HandleResource(string result, ModelDescriptor definition, string identifier)
    {
        if (definition == null)
        {
            result = Utilities.RemoveRegions(result, identifier);
        }
        else
        {
            if (definition.Is("Anonymous"))
            {
                foreach (string rightCheckTemplate in Utilities.GetInnerTemplates(result, Utilities.GetLoopIdentifiers(identifier)))
                {
                    string changedTemplate = rightCheckTemplate;
                    foreach (string anonymousTemplate in Utilities.GetInnerTemplates(rightCheckTemplate, Utilities.GetLoopIdentifiers(ObjectTemplateParser.TOREMOVEIFANONYMOUS)))
                    {
                        changedTemplate = changedTemplate.Replace(anonymousTemplate, Utilities.SingleNewLine);
                    }
                    changedTemplate = changedTemplate.Replace("_ACTOR_", "Anonymous");
                    result = result.Replace(rightCheckTemplate, changedTemplate);
                }
            }
            else
            {
                foreach (string mandatoryTemplate in Utilities.GetInnerTemplates(result, Utilities.GetLoopIdentifiers(identifier)))
                {
                    string changedTemplate = mandatoryTemplate;
                    foreach (string anonymousTemplate in Utilities.GetInnerTemplates(changedTemplate, Utilities.GetLoopIdentifiers(ObjectTemplateParser.TOREMOVEIFNOTANONYMOUS)))
                    {
                        changedTemplate = changedTemplate.Replace(anonymousTemplate, Utilities.SingleNewLine);
                    }
                    changedTemplate = changedTemplate.Replace("MANDATORYRIGHT", definition.Get("MandatoryRight"));
                    changedTemplate = changedTemplate.Replace("OWNERSHIPOVERRIDERIGHT", definition.Get("OwnershipOverrideRight"));

                    string actor = "User";
                    if (definition.Get("MandatoryRight") != null)
                    {
                        var right = definition.Get("MandatoryRight");
                        if (right == "*")
                        {
                            actor = "Admin";
                        }
                        else
                        {
                            actor = $"User with {right}";
                        }
                    }

                    if (definition.Get("OwnershipOverrideRight") != null)
                    {
                        var right = definition.Get("OwnershipOverrideRight");
                        if (right == "*")
                        {
                            actor = "Admin";
                        }
                        else
                        {
                            actor = $"User with {right}";
                        }
                    }

                    changedTemplate = changedTemplate.Replace("_ACTOR_", actor);

                    result = result.Replace(mandatoryTemplate, changedTemplate);
                }
            }
        }
        return result;
    }

    // A component may declare one mandatory right: the code in "to remove if NO_<X>COMPONENT_RIGHT"
    // is kept, with rightToken replaced by the right, when it does; the code in
    // "to remove if <X>COMPONENT_RIGHT" is kept when it does not (e.g. a check that the user is
    // logged in).
    private string HandleComponent(string result, ModelDescriptor definition, string identifier,
        string toRemoveIfNoRight, string toRemoveIfRight, string rightToken)
    {
        if (definition == null)
        {
            result = Utilities.RemoveRegions(result, identifier);
            result = Utilities.RemoveRegions(result, toRemoveIfNoRight);
            result = Utilities.RemoveRegions(result, toRemoveIfRight);
        }
        else
        {
            var includes = definition.Get("Includes") ?? string.Empty;
            result = result.Replace("_INCLUDES_", includes);

            var right = definition.Get("MandatoryRight");
            if (string.IsNullOrEmpty(right))
            {
                result = Utilities.RemoveRegions(result, toRemoveIfNoRight);
            }
            else
            {
                result = Utilities.RemoveRegions(result, toRemoveIfRight);
                result = result.Replace(rightToken, right);
            }
        }
        return result;
    }

    private string HandleView(string result, ModelDescriptor definition, string identifier, bool? isAnonymous)
    {
        if (definition == null)
        {
            result = Utilities.RemoveRegions(result, identifier);
        }
        else
        {
            result = result.Replace("_HIDDEN_FUNC_RESULT_", isAnonymous ?? false ? "false" : "!this.isUserLogged");
        }
        return result;
    }

    private string HandleEvent(string result, ModelDescriptor definition, string toRemoveIfNotEvent)
    {
        if (definition == null)
        {
            result = Utilities.RemoveRegions(result, toRemoveIfNotEvent);
        }
        else
        {

        }

        return result;
    }
}

public class ObjectTemplateParser : ITemplateParser
{
    public string LoopIdentifier => "foreach MODEL";

    public const string TOREMOVEIFPRIVATEID = "to remove if PRIVATE_ID";
    public const string TOREMOVEIFANONYMOUS = "to remove if ANONYMOUS";
    public const string TOREMOVEIFNOTANONYMOUS = "to remove if NOT_ANONYMOUS";
    public const string TOREMOVEIFNOTGETBYQUERY = "to remove if NOT_GETBYQUERY";
    public const string TOREMOVEIFNOTGETBYID = "to remove if NOT_GETBYID";
    public const string TOREMOVEIFNOTADD = "to remove if NOT_ADD";
    public const string TOREMOVEIFNOTUPDATE = "to remove if NOT_UPDATE";
    public const string TOREMOVEIFNOTREMOVE = "to remove if NOT_REMOVE";

    public const string TOREMOVEIFNOTLISTCOMPONENT = "to remove if NOT_LISTCOMPONENT";
    public const string TOREMOVEIFNOTDETAILSCOMPONENT = "to remove if NOT_DETAILSCOMPONENT";
    public const string TOREMOVEIFNOLISTCOMPONENTRIGHT = "to remove if NO_LISTCOMPONENT_RIGHT";
    public const string TOREMOVEIFLISTCOMPONENTRIGHT = "to remove if LISTCOMPONENT_RIGHT";
    public const string TOREMOVEIFNODETAILSCOMPONENTRIGHT = "to remove if NO_DETAILSCOMPONENT_RIGHT";
    public const string TOREMOVEIFDETAILSCOMPONENTRIGHT = "to remove if DETAILSCOMPONENT_RIGHT";

    public const string TOREMOVEIFNOTLISTVIEW = "to remove if NOT_LISTVIEW";
    public const string TOREMOVEIFNOTDETAILSVIEW = "to remove if NOT_DETAILSVIEW";

    public const string TOREMOVEATGENERATION = "to remove at generation";
    public const string TOREMOVEIFNOTCOMPOSEDID = "to remove if NOT_COMPOSED_ID";
    public const string TOREMOVEIFCOMPOSEDID = "to remove if COMPOSED_ID";
    public const string TOREMOVEIFNOIDCOLUMNNAME = "to remove if NO_ID_COLUMN_NAME";
    public const string TOREMOVEIFZEROISNOREFERENCE = "to remove if ZERO_IS_NO_REFERENCE";
    public const string TOREMOVEIFNOTZEROISNOREFERENCE = "to remove if NOT_ZERO_IS_NO_REFERENCE";

    public const string TOREMOVEIFNOADDEVENT = "to remove if NO_ADD_EVENT";
    public const string TOREMOVEIFNOUPDATEEVENT = "to remove if NO_UPDATE_EVENT";
    public const string TOREMOVEIFNOREMOVEEVENT = "to remove if NO_REMOVE_EVENT";

    public const string TOREMOVEIFNOLABEL = "to remove if NO_LABEL";
    public const string TOREMOVEIFLABEL = "to remove if LABEL";
    public const string TOREMOVEIFNOCOLLECTION = "to remove if NO_COLLECTION";
    public const string TOREMOVEIFCOLLECTION = "to remove if COLLECTION";
    public const string TOREMOVEIFNORULE = "to remove if NO_RULE";
    public const string TOREMOVEIFRULE = "to remove if RULE";
    public const string TOREMOVEIFNOREMOVERULE = "to remove if NO_REMOVE_RULE";
    public const string TOREMOVEIFREMOVERULE = "to remove if REMOVE_RULE";

    public const string TOREMOVEIFNOCHANGETRACKING = "to remove if NO_CHANGE_TRACKING";

    public List<string> AdditionalLoopIdentifiers => new List<string>() {
        TOREMOVEIFPRIVATEID,
        TOREMOVEIFANONYMOUS,
        TOREMOVEIFNOTANONYMOUS,
        TOREMOVEIFNOTGETBYQUERY,
        TOREMOVEIFNOTGETBYID,
        TOREMOVEIFNOTADD,
        TOREMOVEIFNOTUPDATE,
        TOREMOVEIFNOTREMOVE,
        TOREMOVEATGENERATION,
        TOREMOVEIFNOTCOMPOSEDID,
        TOREMOVEIFCOMPOSEDID,
        TOREMOVEIFNOIDCOLUMNNAME,
        TOREMOVEIFZEROISNOREFERENCE,
        TOREMOVEIFNOTZEROISNOREFERENCE,
        TOREMOVEIFNOADDEVENT,
        TOREMOVEIFNOUPDATEEVENT,
        TOREMOVEIFNOREMOVEEVENT,
        TOREMOVEIFNOTLISTCOMPONENT,
        TOREMOVEIFNOTDETAILSCOMPONENT,
        TOREMOVEIFNOLISTCOMPONENTRIGHT,
        TOREMOVEIFLISTCOMPONENTRIGHT,
        TOREMOVEIFNODETAILSCOMPONENTRIGHT,
        TOREMOVEIFDETAILSCOMPONENTRIGHT,
        TOREMOVEIFNOTLISTVIEW,
        TOREMOVEIFNOTDETAILSVIEW,
        TOREMOVEIFNOLABEL,
        TOREMOVEIFLABEL,
        TOREMOVEIFNOCOLLECTION,
        TOREMOVEIFCOLLECTION,
        TOREMOVEIFNORULE,
        TOREMOVEIFRULE,
        TOREMOVEIFNOREMOVERULE,
        TOREMOVEIFREMOVERULE,
        TOREMOVEIFNOCHANGETRACKING
    };

    public List<TemplateOption> Options { get; } = new List<TemplateOption>();

    public ObjectTemplateParser()
    {
        Options.Add(new TemplateOption() { Name = "Aggregate", Tag = "[AG]" });
        Options.Add(new TemplateOption() { Name = "Entity", Tag = "[EN]" });
        Options.Add(new TemplateOption() { Name = "Transient", Tag = "[TR]" });
        Options.Add(new TemplateOption() { Name = "ValueObject", Tag = "[VO]", });
        Options.Add(new TemplateOption() { Name = "AtLeastOneResource", Tag = "[R]", });
        Options.Add(new TemplateOption() { Name = "OnlyEvent", Tag = "[EVT]", });
        Options.Add(new TemplateOption() { Name = "Cacheable", Tag = "[CACHE]", });
        Options.Add(new TemplateOption() { Name = "ChangeTracking", Tag = "[CT]", });
        Options.Add(new TemplateOption() { Name = "OnlyExposed", Tag = "[EXP]", });
        // element of a list navigation (->x[]), written through its parent
        Options.Add(new TemplateOption() { Name = "ListElement", Tag = "[CH]", });
        // for dto used in component
        Options.Add(new TemplateOption() { Name = "Component", Tag = "[C]" });
    }
}

