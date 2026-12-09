// Sous-ensemble des signatures publiques de Microsoft.Xrm.Sdk 9.x utilisées par CustomerVoice.Plugins.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Microsoft.Xrm.Sdk
{
    public interface IPlugin { void Execute(IServiceProvider serviceProvider); }
    public interface ITracingService { void Trace(string format, params object[] args); }

    public interface IOrganizationService
    {
        Guid Create(Entity entity);
        Entity Retrieve(string entityName, Guid id, Query.ColumnSet columnSet);
        void Update(Entity entity);
        void Delete(string entityName, Guid id);
        OrganizationResponse Execute(OrganizationRequest request);
        EntityCollection RetrieveMultiple(Query.QueryBase query);
        void Associate(string entityName, Guid entityId, Relationship relationship, EntityReferenceCollection relatedEntities);
        void Disassociate(string entityName, Guid entityId, Relationship relationship, EntityReferenceCollection relatedEntities);
    }

    public sealed class Relationship { public Relationship() { } public Relationship(string schemaName) { SchemaName = schemaName; } public string SchemaName { get; set; } }
    public sealed class EntityReferenceCollection : System.Collections.ObjectModel.Collection<EntityReference> { }

    public interface IOrganizationServiceFactory { IOrganizationService CreateOrganizationService(Guid? userId); }

    public interface IExecutionContext
    {
        string MessageName { get; }
        string PrimaryEntityName { get; }
        Guid PrimaryEntityId { get; }
        Guid UserId { get; }
        Guid InitiatingUserId { get; }
        int Depth { get; }
        ParameterCollection InputParameters { get; }
        ParameterCollection OutputParameters { get; }
        ParameterCollection SharedVariables { get; }
        EntityImageCollection PreEntityImages { get; }
        EntityImageCollection PostEntityImages { get; }
    }

    public interface IPluginExecutionContext : IExecutionContext
    {
        int Stage { get; }
        IPluginExecutionContext ParentContext { get; }
    }

    public class DataCollection<T> : Collection<T> { public void AddRange(IEnumerable<T> items) { foreach (var i in items) Add(i); } }

    public class DataCollection<TKey, TValue> : Dictionary<TKey, TValue> { public bool Contains(TKey key) { return ContainsKey(key); } }

    public sealed class ParameterCollection : DataCollection<string, object> { }
    public sealed class AttributeCollection : DataCollection<string, object> { }
    public sealed class EntityImageCollection : DataCollection<string, Entity> { }

    public class Entity
    {
        public Entity() { Attributes = new AttributeCollection(); }
        public Entity(string entityName) : this() { LogicalName = entityName; }
        public Entity(string entityName, Guid id) : this(entityName) { Id = id; }
        public string LogicalName { get; set; }
        public Guid Id { get; set; }
        public AttributeCollection Attributes { get; set; }
        public object this[string attributeName] { get { return Attributes[attributeName]; } set { Attributes[attributeName] = value; } }
        public bool Contains(string attributeName) { return Attributes.ContainsKey(attributeName); }
        public T GetAttributeValue<T>(string attributeLogicalName)
        { object v; return Attributes.TryGetValue(attributeLogicalName, out v) && v != null ? (T)v : default(T); }
        public EntityReference ToEntityReference() { return new EntityReference(LogicalName, Id); }
    }

    public sealed class EntityReference
    {
        public EntityReference() { }
        public EntityReference(string logicalName, Guid id) { LogicalName = logicalName; Id = id; }
        public string LogicalName { get; set; }
        public Guid Id { get; set; }
        public string Name { get; set; }
    }

    public sealed class OptionSetValue
    {
        public OptionSetValue() { }
        public OptionSetValue(int value) { Value = value; }
        public int Value { get; set; }
    }

    public sealed class AliasedValue
    {
        public AliasedValue(string entityLogicalName, string attributeLogicalName, object value) { EntityLogicalName = entityLogicalName; AttributeLogicalName = attributeLogicalName; Value = value; }
        public string EntityLogicalName { get; }
        public string AttributeLogicalName { get; }
        public object Value { get; }
    }

    public sealed class EntityCollection
    {
        public EntityCollection() { Entities = new DataCollection<Entity>(); }
        public EntityCollection(System.Collections.Generic.IList<Entity> list) : this() { foreach (var e in list) Entities.Add(e); }
        public DataCollection<Entity> Entities { get; private set; }
        public string EntityName { get; set; }
    }

    public class InvalidPluginExecutionException : Exception
    {
        public InvalidPluginExecutionException(string message) : base(message) { }
        public InvalidPluginExecutionException(string message, Exception inner) : base(message, inner) { }
    }

    public class OrganizationRequest
    {
        public OrganizationRequest() { Parameters = new ParameterCollection(); }
        public OrganizationRequest(string requestName) : this() { RequestName = requestName; }
        public string RequestName { get; set; }
        public ParameterCollection Parameters { get; set; }
        public object this[string parameterName] { get { return Parameters[parameterName]; } set { Parameters[parameterName] = value; } }
    }

    public class OrganizationResponse
    {
        public OrganizationResponse() { Results = new ParameterCollection(); }
        public ParameterCollection Results { get; set; }
        public object this[string parameterName] { get { return Results[parameterName]; } }
    }
}

namespace Microsoft.Xrm.Sdk.Query
{
    public sealed class ColumnSet
    {
        public ColumnSet() { Columns = new DataCollection<string>(); }
        public ColumnSet(bool allColumns) : this() { AllColumns = allColumns; }
        public ColumnSet(params string[] columns) : this() { Columns.AddRange(columns); }
        public bool AllColumns { get; set; }
        public DataCollection<string> Columns { get; private set; }
    }

    public abstract class QueryBase { }
    public sealed class FetchExpression : QueryBase { public FetchExpression(string query) { Query = query; } public string Query { get; set; } }

    public enum ConditionOperator { Equal, NotEqual, GreaterThan, LessThan, GreaterEqual, LessEqual, Null, NotNull }
    public enum OrderType { Ascending, Descending }
    public enum LogicalOperator { And, Or }

    public sealed class ConditionExpression
    {
        public ConditionExpression(string attributeName, ConditionOperator conditionOperator, params object[] values)
        { AttributeName = attributeName; Operator = conditionOperator; Values = new DataCollection<object>(); Values.AddRange(values); }
        public string AttributeName { get; set; }
        public ConditionOperator Operator { get; set; }
        public DataCollection<object> Values { get; private set; }
    }

    public sealed class FilterExpression
    {
        public FilterExpression() { Conditions = new DataCollection<ConditionExpression>(); }
        public FilterExpression(LogicalOperator op) : this() { FilterOperator = op; }
        public LogicalOperator FilterOperator { get; set; }
        public DataCollection<ConditionExpression> Conditions { get; private set; }
        public void AddCondition(string attributeName, ConditionOperator conditionOperator, params object[] values)
        { Conditions.Add(new ConditionExpression(attributeName, conditionOperator, values)); }
    }

    public sealed class OrderExpression
    {
        public OrderExpression(string attributeName, OrderType orderType) { AttributeName = attributeName; OrderType = orderType; }
        public string AttributeName { get; set; }
        public OrderType OrderType { get; set; }
    }

    public sealed class QueryExpression : QueryBase
    {
        public QueryExpression() { ColumnSet = new ColumnSet(); Criteria = new FilterExpression(); Orders = new DataCollection<OrderExpression>(); }
        public QueryExpression(string entityName) : this() { EntityName = entityName; }
        public string EntityName { get; set; }
        public ColumnSet ColumnSet { get; set; }
        public FilterExpression Criteria { get; set; }
        public DataCollection<OrderExpression> Orders { get; private set; }
        public int? TopCount { get; set; }
        public void AddOrder(string attributeName, OrderType orderType) { Orders.Add(new OrderExpression(attributeName, orderType)); }
    }
}

namespace Microsoft.Crm.Sdk.Messages
{
    using Microsoft.Xrm.Sdk;

    public sealed class InstantiateTemplateRequest : OrganizationRequest
    {
        public Guid TemplateId { get; set; }
        public string ObjectType { get; set; }
        public Guid ObjectId { get; set; }
    }

    public sealed class InstantiateTemplateResponse : OrganizationResponse
    {
        public EntityCollection EntityCollection { get; set; }
    }

    public sealed class SendEmailRequest : OrganizationRequest
    {
        public Guid EmailId { get; set; }
        public bool IssueSend { get; set; }
        public string TrackingToken { get; set; }
    }

    public sealed class AddToQueueRequest : OrganizationRequest
    {
        public Guid DestinationQueueId { get; set; }
        public EntityReference Target { get; set; }
    }
}
