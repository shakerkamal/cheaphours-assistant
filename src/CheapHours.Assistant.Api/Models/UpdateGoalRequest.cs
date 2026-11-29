using System.Text.Json.Serialization;

namespace CheapHours.Assistant.Api;

/// <summary>The body of changing a goal: only the members that are set are sent.</summary>
[ContractSchema("UpdateGoalRequest")]
public sealed record UpdateGoalRequest(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? TargetSocPercent = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTimeOffset? DepartureAt = null);
