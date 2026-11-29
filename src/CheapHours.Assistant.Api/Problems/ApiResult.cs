using System.Diagnostics.CodeAnalysis;

namespace CheapHours.Assistant.Api;

/// <summary>A call's outcome: the parsed response, or a problem. Calls never throw for HTTP or network failures.</summary>
[SuppressMessage("Design", "CA1034", Justification = "The two cases belong to the result: ApiResult<T>.Ok and .Failed.")]
public abstract record ApiResult<T>
{
    private ApiResult()
    {
    }

    public sealed record Ok(T Value) : ApiResult<T>;

    public sealed record Failed(ApiProblem Problem) : ApiResult<T>;
}
