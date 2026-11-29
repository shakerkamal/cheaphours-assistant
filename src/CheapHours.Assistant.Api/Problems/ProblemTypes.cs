using System.Collections.Frozen;

namespace CheapHours.Assistant.Api;

/// <summary>CheapHours's documented problem types (<c>x-problem-types</c>), matched by exact URI.</summary>
internal static class ProblemTypes
{
    public const string BaseUri = "https://cheaphours.dev/errors/";

    public static IReadOnlyList<ProblemType> All { get; } =
    [
        new(BaseUri + "validation", ProblemKind.Validation, 400),
        new(BaseUri + "unauthorized", ProblemKind.Unauthorized, 401),
        new(BaseUri + "forbidden", ProblemKind.Forbidden, 403),
        new(BaseUri + "not-found", ProblemKind.NotFound, 404),
        new(BaseUri + "conflict", ProblemKind.Conflict, 409),
        new(BaseUri + "idempotency-key-reused", ProblemKind.IdempotencyKeyReused, 409),
        new(BaseUri + "plan-expired", ProblemKind.PlanExpired, 410),
        new(BaseUri + "unprocessable", ProblemKind.Unprocessable, 422),
        new(BaseUri + "capability-not-supported", ProblemKind.CapabilityNotSupported, 422),
        new(BaseUri + "rate-limited", ProblemKind.RateLimited, 429),
        new(BaseUri + "internal", ProblemKind.Internal, 500),
        new(BaseUri + "not-implemented", ProblemKind.NotImplemented, 501),
    ];

    private static readonly FrozenDictionary<string, ProblemKind> ByUri =
        All.ToFrozenDictionary(t => t.Uri, t => t.Kind, StringComparer.Ordinal);

    public static ProblemKind KindOf(string? type) =>
        type is not null && ByUri.TryGetValue(type, out var kind) ? kind : ProblemKind.Unknown;
}
