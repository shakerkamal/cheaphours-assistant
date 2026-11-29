using CheapHours.Assistant.Api;

namespace CheapHours.Assistant.Tests.Api;

internal static class ResultAssertions
{
    public static T Value<T>(this ApiResult<T> result)
    {
        if (result is ApiResult<T>.Ok ok)
        {
            return ok.Value;
        }

        Assert.Fail($"Expected a success; got {result}.");
        return default!;
    }

    public static ApiProblem Problem<T>(this ApiResult<T> result)
    {
        if (result is ApiResult<T>.Failed failed)
        {
            return failed.Problem;
        }

        Assert.Fail($"Expected a problem; got {result}.");
        return default!;
    }
}
