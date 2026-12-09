using System;
using System.Collections.ObjectModel;

// Imitation minimale des métadonnées et messages du SDK utilisés par l'installateur (BackendSdk) : compilation hors ligne uniquement.
namespace Microsoft.Xrm.Sdk
{
    public sealed class LocalizedLabel { public LocalizedLabel() { } public LocalizedLabel(string label, int languageCode) { Label = label; LanguageCode = languageCode; } public string Label { get; set; } public int LanguageCode { get; set; } }
    public sealed class LocalizedLabelCollection : Collection<LocalizedLabel> { }
    public sealed class Label
    {
        public Label() { LocalizedLabels = new LocalizedLabelCollection(); }
        public Label(string label, int languageCode) : this() { var l = new LocalizedLabel(label, languageCode); LocalizedLabels.Add(l); UserLocalizedLabel = l; }
        public LocalizedLabel UserLocalizedLabel { get; set; }
        public LocalizedLabelCollection LocalizedLabels { get; set; }
    }
    public class ManagedProperty<T> { public T Value { get; set; } }
    public sealed class BooleanManagedProperty : ManagedProperty<bool> { public BooleanManagedProperty() { } public BooleanManagedProperty(bool value) { Value = value; } }
}

namespace Microsoft.Xrm.Sdk.Metadata
{
    [Flags] public enum EntityFilters { Default = 1, Entity = 1, Attributes = 2, Privileges = 4, Relationships = 8, All = 15 }
    public enum OwnershipTypes { None = 0, UserOwned = 1, OrganizationOwned = 8 }
    public enum AttributeTypeCode { Boolean, Customer, DateTime, Decimal, Double, Integer, Lookup, Memo, Money, Owner, PartyList, Picklist, State, Status, String, Uniqueidentifier, CalendarRules, Virtual, BigInt, ManagedProperty, EntityName }
    public enum AttributeRequiredLevel { None, SystemRequired, ApplicationRequired, Recommended }
    public enum StringFormat { Email, Text, TextArea, Url, TickerSymbol, PhoneticGuide, VersionNumber, Phone }
    public enum IntegerFormat { None, Duration, TimeZone, Language, Locale }
    public enum DateTimeFormat { DateOnly, DateAndTime }
    public enum OptionSetType { Picklist, State, Status, Boolean }
    public enum CascadeType { NoCascade, Cascade, Active, UserOwned, RemoveLink, Restrict }
    public enum PrivilegeType { None, Create, Read, Write, Delete, Assign, Share, Append, AppendTo }

    public sealed class StringFormatName { public static readonly StringFormatName Text = new StringFormatName(), Email = new StringFormatName(); }
    public sealed class AttributeRequiredLevelManagedProperty : ManagedProperty<AttributeRequiredLevel> { public AttributeRequiredLevelManagedProperty(AttributeRequiredLevel v) { Value = v; } }

    public abstract class MetadataBase { public Guid? MetadataId { get; set; } }
    public class AttributeMetadata : MetadataBase
    {
        public string LogicalName { get; set; }
        public string SchemaName { get; set; }
        public Label DisplayName { get; set; }
        public AttributeRequiredLevelManagedProperty RequiredLevel { get; set; }
        public AttributeTypeCode? AttributeType { get; set; }
    }
    public sealed class StringAttributeMetadata : AttributeMetadata { public int? MaxLength { get; set; } public StringFormatName FormatName { get; set; } }
    public sealed class MemoAttributeMetadata : AttributeMetadata { public int? MaxLength { get; set; } public StringFormat? Format { get; set; } }
    public sealed class IntegerAttributeMetadata : AttributeMetadata { public int? MinValue { get; set; } public int? MaxValue { get; set; } public IntegerFormat? Format { get; set; } }
    public sealed class DecimalAttributeMetadata : AttributeMetadata { public int? Precision { get; set; } public decimal? MinValue { get; set; } public decimal? MaxValue { get; set; } }
    public sealed class DateTimeAttributeMetadata : AttributeMetadata { public DateTimeFormat? Format { get; set; } }
    public sealed class LookupAttributeMetadata : AttributeMetadata { }
    public sealed class BooleanAttributeMetadata : AttributeMetadata { public bool? DefaultValue { get; set; } public BooleanOptionSetMetadata OptionSet { get; set; } }
    public sealed class PicklistAttributeMetadata : AttributeMetadata { public OptionSetMetadata OptionSet { get; set; } }

    public sealed class OptionMetadata { public OptionMetadata() { } public OptionMetadata(Label label, int? value) { Label = label; Value = value; } public Label Label { get; set; } public int? Value { get; set; } }
    public sealed class OptionMetadataCollection : Collection<OptionMetadata> { }
    public sealed class OptionSetMetadata { public OptionSetMetadata() { Options = new OptionMetadataCollection(); } public bool? IsGlobal { get; set; } public OptionSetType? OptionSetType { get; set; } public OptionMetadataCollection Options { get; } }
    public sealed class BooleanOptionSetMetadata { public BooleanOptionSetMetadata(OptionMetadata trueOption, OptionMetadata falseOption) { TrueOption = trueOption; FalseOption = falseOption; } public OptionMetadata TrueOption { get; set; } public OptionMetadata FalseOption { get; set; } }

    public sealed class CascadeConfiguration
    {
        public CascadeType? Assign { get; set; } public CascadeType? Delete { get; set; } public CascadeType? Merge { get; set; }
        public CascadeType? Reparent { get; set; } public CascadeType? Share { get; set; } public CascadeType? Unshare { get; set; }
    }
    public sealed class OneToManyRelationshipMetadata : MetadataBase { public string SchemaName { get; set; } public string ReferencedEntity { get; set; } public string ReferencingEntity { get; set; } public CascadeConfiguration CascadeConfiguration { get; set; } }
    public sealed class EntityKeyMetadata : MetadataBase { public string LogicalName { get; set; } public string SchemaName { get; set; } public Label DisplayName { get; set; } public string[] KeyAttributes { get; set; } }
    public sealed class SecurityPrivilegeMetadata { public Guid PrivilegeId { get; set; } public PrivilegeType PrivilegeType { get; set; } public string Name { get; set; } }

    public sealed class EntityMetadata : MetadataBase
    {
        public string LogicalName { get; set; }
        public int? ObjectTypeCode { get; set; }
        public string SchemaName { get; set; }
        public Label DisplayName { get; set; }
        public Label DisplayCollectionName { get; set; }
        public Label Description { get; set; }
        public OwnershipTypes? OwnershipType { get; set; }
        public bool? IsActivity { get; set; }
        public BooleanManagedProperty IsAuditEnabled { get; set; }
        public AttributeMetadata[] Attributes { get; set; }
        public EntityKeyMetadata[] Keys { get; set; }
        public SecurityPrivilegeMetadata[] Privileges { get; set; }
    }
}

namespace Microsoft.Xrm.Sdk.Messages
{
    using Microsoft.Xrm.Sdk.Metadata;
    public sealed class CreateRequest : OrganizationRequest { public Entity Target { get; set; } }
    public sealed class CreateResponse : OrganizationResponse { public Guid id { get; set; } }
    public sealed class RetrieveEntityRequest : OrganizationRequest { public string LogicalName { get; set; } public EntityFilters EntityFilters { get; set; } public bool RetrieveAsIfPublished { get; set; } }
    public sealed class RetrieveEntityResponse : OrganizationResponse { public EntityMetadata EntityMetadata { get; set; } }
    public sealed class CreateEntityRequest : OrganizationRequest { public EntityMetadata Entity { get; set; } public StringAttributeMetadata PrimaryAttribute { get; set; } public bool HasActivities { get; set; } public bool HasNotes { get; set; } public string SolutionUniqueName { get; set; } }
    public sealed class UpdateEntityRequest : OrganizationRequest { public EntityMetadata Entity { get; set; } public bool? HasActivities { get; set; } public bool MergeLabels { get; set; } public string SolutionUniqueName { get; set; } }
    public sealed class CreateAttributeRequest : OrganizationRequest { public string EntityName { get; set; } public AttributeMetadata Attribute { get; set; } public string SolutionUniqueName { get; set; } }
    public sealed class RetrieveAttributeRequest : OrganizationRequest { public string EntityLogicalName { get; set; } public string LogicalName { get; set; } }
    public sealed class RetrieveAttributeResponse : OrganizationResponse { public AttributeMetadata AttributeMetadata { get; set; } }
    public sealed class UpdateAttributeRequest : OrganizationRequest { public string EntityName { get; set; } public AttributeMetadata Attribute { get; set; } public bool MergeLabels { get; set; } public string SolutionUniqueName { get; set; } }
    public sealed class CreateOneToManyRequest : OrganizationRequest { public OneToManyRelationshipMetadata OneToManyRelationship { get; set; } public LookupAttributeMetadata Lookup { get; set; } public string SolutionUniqueName { get; set; } }
    public sealed class CreateEntityKeyRequest : OrganizationRequest { public string EntityName { get; set; } public EntityKeyMetadata EntityKey { get; set; } public string SolutionUniqueName { get; set; } }
    public sealed class InsertOptionValueRequest : OrganizationRequest { public string EntityLogicalName { get; set; } public string AttributeLogicalName { get; set; } public int? Value { get; set; } public Label Label { get; set; } public string SolutionUniqueName { get; set; } }
}

namespace Microsoft.Crm.Sdk.Messages
{
    using Microsoft.Xrm.Sdk;
    public enum PrivilegeDepth { Basic = 0, Local = 1, Deep = 2, Global = 3 }
    public sealed class RolePrivilege { public Guid PrivilegeId { get; set; } public PrivilegeDepth Depth { get; set; } public Guid BusinessUnitId { get; set; } }
    public sealed class WhoAmIRequest : OrganizationRequest { }
    public sealed class WhoAmIResponse : OrganizationResponse { public Guid UserId { get; set; } public Guid BusinessUnitId { get; set; } public Guid OrganizationId { get; set; } }
    public sealed class RetrieveVersionRequest : OrganizationRequest { }
    public sealed class RetrieveVersionResponse : OrganizationResponse { public string Version { get; set; } }
    public sealed class PublishAllXmlRequest : OrganizationRequest { }
    public sealed class PublishXmlRequest : OrganizationRequest { public string ParameterXml { get; set; } }
    public sealed class AddSolutionComponentRequest : OrganizationRequest { public Guid ComponentId { get; set; } public int ComponentType { get; set; } public string SolutionUniqueName { get; set; } public bool AddRequiredComponents { get; set; } }
    public sealed class AddPrivilegesRoleRequest : OrganizationRequest { public Guid RoleId { get; set; } public RolePrivilege[] Privileges { get; set; } }
    public sealed class AddAppComponentsRequest : OrganizationRequest { public Guid AppId { get; set; } public EntityReferenceCollection Components { get; set; } }
    public sealed class ExportSolutionRequest : OrganizationRequest { public string SolutionName { get; set; } public bool Managed { get; set; } }
    public sealed class ExportSolutionResponse : OrganizationResponse { public byte[] ExportSolutionFile { get; set; } }
    public sealed class ImportSolutionRequest : OrganizationRequest { public byte[] CustomizationFile { get; set; } public bool OverwriteUnmanagedCustomizations { get; set; } public bool PublishWorkflows { get; set; } public Guid ImportJobId { get; set; } }
}
