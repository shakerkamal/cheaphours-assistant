using System.Text.Json.Serialization;

namespace CheapHours.Assistant.Api;

/// <summary>A CheapHours plan id (<c>plan_…</c>).</summary>
[ContractSchema("PlanId")]
[JsonConverter(typeof(TypedIdConverter<PlanId>))]
public readonly record struct PlanId : ITypedId<PlanId>
{
    public const string Prefix = "plan_";

    private PlanId(string value) => Value = value;

    public string Value { get; }

    public static PlanId Parse(string s) =>
        TryParse(s, out var id) ? id : throw new FormatException(TypedIds.Expected("plan", Prefix));

    public static bool TryParse(string? s, out PlanId id)
    {
        id = TypedIds.IsValid(s, Prefix) ? new PlanId(s!) : default;
        return id.Value is not null;
    }

    public override string ToString() => Value ?? "";
}
