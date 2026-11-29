using System.Text.Json.Serialization;

namespace CheapHours.Assistant.Api;

/// <summary>A CheapHours command id (<c>cmd_…</c>).</summary>
[ContractSchema("CommandId")]
[JsonConverter(typeof(TypedIdConverter<CommandId>))]
public readonly record struct CommandId : ITypedId<CommandId>
{
    public const string Prefix = "cmd_";

    private CommandId(string value) => Value = value;

    public string Value { get; }

    public static CommandId Parse(string s) =>
        TryParse(s, out var id) ? id : throw new FormatException(TypedIds.Expected("command", Prefix));

    public static bool TryParse(string? s, out CommandId id)
    {
        id = TypedIds.IsValid(s, Prefix) ? new CommandId(s!) : default;
        return id.Value is not null;
    }

    public override string ToString() => Value ?? "";
}
