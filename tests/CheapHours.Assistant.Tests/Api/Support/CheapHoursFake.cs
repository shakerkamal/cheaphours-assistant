using System.Text.Json;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace CheapHours.Assistant.Tests.Api;

/// <summary>
/// A faked CheapHours API on a real HTTP port (WireMock): set up per operation with a sample body, a problem, a
/// delay or a non-JSON body, with a log of every request it received.
/// </summary>
internal sealed class CheapHoursFake : IDisposable
{
    public const string ProblemBase = "https://cheaphours.dev/errors/";

    private static readonly string SampleDirectory =
        Path.Combine(RepoLayout.RepoRoot, "tests", "CheapHours.Assistant.Tests", "Api", "Samples");

    private readonly WireMockServer _server = WireMockServer.Start();

    public Uri BaseUrl => new(_server.Url!.TrimEnd('/') + "/");

    public IReadOnlyList<LoggedRequest> Requests =>
        _server.LogEntries
            .Select(e => e.RequestMessage!)
            .Select(r => new LoggedRequest(
                r.Method,
                r.Path,
                Flatten(r.Headers),
                Flatten(r.Query).ToDictionary(p => p.Key, p => Uri.UnescapeDataString(p.Value), StringComparer.Ordinal),
                r.Body))
            .ToList();

    public static string Sample(string name) => File.ReadAllText(Path.Combine(SampleDirectory, name + ".json"));

    /// <summary>Answers with a sample from <c>Api/Samples</c>.</summary>
    public CheapHoursFake Answer(string method, string path, int status, string sampleName, TimeSpan? delay = null) =>
        AnswerBody(method, path, status, "application/json", Sample(sampleName), delay);

    /// <summary>Answers only requests carrying <paramref name="param"/>=<paramref name="value"/> (checked before others).</summary>
    public CheapHoursFake AnswerWithQuery(string method, string path, string param, string value, int status, string sampleName)
    {
        _server
            .Given(Request.Create().WithPath(path).UsingMethod(method).WithParam(param, value))
            .AtPriority(1)
            .RespondWith(Response.Create().WithStatusCode(status).WithHeader("Content-Type", "application/json").WithBody(Sample(sampleName)));
        return this;
    }

    /// <summary>Like <see cref="AnswerWithQuery"/>, with a JSON body given inline.</summary>
    public CheapHoursFake AnswerWithQueryBody(string method, string path, string param, string value, string body, int status = 200)
    {
        _server
            .Given(Request.Create().WithPath(path).UsingMethod(method).WithParam(param, value))
            .AtPriority(1)
            .RespondWith(Response.Create().WithStatusCode(status).WithHeader("Content-Type", "application/json").WithBody(body));
        return this;
    }

    public CheapHoursFake AnswerBody(string method, string path, int status, string contentType, string body, TimeSpan? delay = null)
    {
        var response = Response.Create().WithStatusCode(status).WithHeader("Content-Type", contentType).WithBody(body);
        if (delay is { } d)
        {
            response = response.WithDelay(d);
        }

        _server.Given(Request.Create().WithPath(path).UsingMethod(method)).AtPriority(10).RespondWith(response);
        return this;
    }

    /// <summary>Answers with Problem Details; <paramref name="type"/> is a slug under the CheapHours base or a full URI.</summary>
    public CheapHoursFake AnswerProblem(
        string method,
        string path,
        int status,
        string type,
        string title,
        string? detail = null,
        string? traceId = null,
        IReadOnlyDictionary<string, string[]>? errors = null,
        string? retryAfter = null)
    {
        var body = new Dictionary<string, object?>
        {
            ["type"] = type.Contains("://", StringComparison.Ordinal) ? type : ProblemBase + type,
            ["title"] = title,
            ["status"] = status,
            ["detail"] = detail,
            ["traceId"] = traceId,
        };
        if (errors is not null)
        {
            body["errors"] = errors;
        }

        var response = Response.Create()
            .WithStatusCode(status)
            .WithHeader("Content-Type", "application/problem+json")
            .WithBody(JsonSerializer.Serialize(body));
        if (retryAfter is not null)
        {
            response = response.WithHeader("Retry-After", retryAfter);
        }

        _server.Given(Request.Create().WithPath(path).UsingMethod(method)).AtPriority(10).RespondWith(response);
        return this;
    }

    public void Dispose()
    {
        _server.Stop();
        _server.Dispose();
    }

    private static Dictionary<string, string> Flatten<TList>(IDictionary<string, TList>? values)
        where TList : IEnumerable<string> =>
        values is null
            ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            : values.ToDictionary(p => p.Key, p => string.Join(",", p.Value), StringComparer.OrdinalIgnoreCase);
}
