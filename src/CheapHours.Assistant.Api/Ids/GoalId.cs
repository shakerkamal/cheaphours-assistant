using System.Text.Json.Serialization;

namespace CheapHours.Assistant.Api;

/// <summary>A CheapHours goal id (<c>goal_…</c>).</summary>
[ContractSchema("GoalId")]
[JsonConverter(typeof(TypedIdConverter<GoalId>))]
public readonly record struct GoalId : ITypedId<GoalId>
{
    public const string Prefix = "goal_";

    private GoalId(string value) => Value = value;

    public string Value { get; }

    public static GoalId Parse(string s) =>
        TryParse(s, out var id) ? id : throw new FormatException(TypedIds.Expected("goal", Prefix));

    public static bool TryParse(string? s, out GoalId id)
    {
        id = TypedIds.IsValid(s, Prefix) ? new GoalId(s!) : default;
        return id.Value is not null;
    }

    public override string ToString() => Value ?? "";
}
