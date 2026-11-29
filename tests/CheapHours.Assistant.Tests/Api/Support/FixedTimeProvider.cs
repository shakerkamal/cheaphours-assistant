namespace CheapHours.Assistant.Tests.Api;

/// <summary>A clock that stands still, for reading <c>Retry-After</c> dates.</summary>
internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}
