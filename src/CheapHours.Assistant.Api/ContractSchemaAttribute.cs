namespace CheapHours.Assistant.Api;

/// <summary>
/// Names the schema in <c>contracts/openapi.v1.json</c> that a type mirrors. The contract tests compare each such
/// type with its schema: member names, required members, nullability and JSON types.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Enum, Inherited = false)]
internal sealed class ContractSchemaAttribute(string name) : Attribute
{
    /// <summary>The schema's name under <c>components.schemas</c>; <c>{T}</c> stands for a type argument's schema.</summary>
    public string Name { get; } = name;
}
