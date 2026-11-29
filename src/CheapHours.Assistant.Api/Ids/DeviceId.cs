using System.Text.Json.Serialization;

namespace CheapHours.Assistant.Api;

/// <summary>A CheapHours device id (<c>dev_…</c>).</summary>
[ContractSchema("DeviceId")]
[JsonConverter(typeof(TypedIdConverter<DeviceId>))]
public readonly record struct DeviceId : ITypedId<DeviceId>
{
    public const string Prefix = "dev_";

    private DeviceId(string value) => Value = value;

    public string Value { get; }

    public static DeviceId Parse(string s) =>
        TryParse(s, out var id) ? id : throw new FormatException(TypedIds.Expected("device", Prefix));

    public static bool TryParse(string? s, out DeviceId id)
    {
        id = TypedIds.IsValid(s, Prefix) ? new DeviceId(s!) : default;
        return id.Value is not null;
    }

    public override string ToString() => Value ?? "";
}
