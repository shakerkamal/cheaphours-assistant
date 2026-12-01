using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace CheapHours.Assistant.Api;

/// <summary>
/// The one send path of both clients. Every outcome is a result: HTTP errors, timeouts, refused connections and
/// unreadable bodies become problems. Only cancellation by the caller ends a call with an exception.
/// </summary>
internal sealed class CheapHoursHttp(HttpClient http, TimeProvider timeProvider, string keySetting)
{
    public const string ApiKeyHeader = "X-Api-Key";
    public const string IdempotencyKeyHeader = "Idempotency-Key";

    /// <summary>Whether the client was configured with its key (the execute key is optional).</summary>
    public bool HasApiKey => http.DefaultRequestHeaders.Contains(ApiKeyHeader);

    public Task<ApiResult<T>> GetAsync<T>(Uri path, CancellationToken cancellationToken) =>
        SendAsync<T>(new HttpRequestMessage(HttpMethod.Get, path), cancellationToken);

    public Task<ApiResult<T>> SendJsonAsync<T>(
        HttpMethod method, Uri path, object? body, IdempotencyKey? idempotencyKey, CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, body.GetType(), options: CheapHoursJson.Options);
        }

        if (idempotencyKey is { } key)
        {
            request.Headers.Add(
                IdempotencyKeyHeader,
                key.Value ?? throw new ArgumentException("The idempotency key was not created.", nameof(idempotencyKey)));
        }

        return SendAsync<T>(request, cancellationToken);
    }

    public async Task<ApiResult<T>> SendAsync<T>(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using (request)
        {
            HttpResponseMessage response;
            try
            {
                // Buffered (the default completion option), so HttpClient.Timeout bounds the body as well.
                response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return Fail<T>(new ApiProblem
                {
                    Kind = ProblemKind.Unreachable,
                    Title = "CheapHours did not answer in time.",
                    Detail = $"No answer within {http.Timeout.TotalSeconds.ToString("0.#", CultureInfo.InvariantCulture)} s.",
                });
            }
            catch (HttpRequestException)
            {
                return Fail<T>(new ApiProblem { Kind = ProblemKind.Unreachable, Title = "CheapHours could not be reached." });
            }

            using (response)
            {
                return response.IsSuccessStatusCode
                    ? await ReadSuccessAsync<T>(response, cancellationToken).ConfigureAwait(false)
                    : await ReadProblemAsync<T>(response, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    public ApiResult<T> NotConfigured<T>() => Fail<T>(new ApiProblem
    {
        Kind = ProblemKind.NotConfigured,
        Title = "The execute key is not configured.",
        Detail = $"Set {keySetting} to confirm plans, send device commands and cancel goals. Nothing was sent.",
        KeySetting = keySetting,
    });

    private static async Task<ApiResult<T>> ReadSuccessAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (IsMediaType(response, "application/json"))
        {
            try
            {
                var value = await response.Content.ReadFromJsonAsync<T>(CheapHoursJson.Options, cancellationToken).ConfigureAwait(false);
                if (value is not null)
                {
                    return new ApiResult<T>.Ok(value);
                }
            }
            catch (JsonException)
            {
                // Falls through to the unexpected-response problem; the body is never quoted.
            }
        }

        return Fail<T>(Unexpected(response, "CheapHours answered with a body the client cannot read as the documented response."));
    }

    private async Task<ApiResult<T>> ReadProblemAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        ProblemDocument? document = null;
        if (IsMediaType(response, "application/problem+json"))
        {
            try
            {
                document = await response.Content.ReadFromJsonAsync<ProblemDocument>(CheapHoursJson.Options, cancellationToken).ConfigureAwait(false);
            }
            catch (JsonException)
            {
                document = null;
            }
        }

        if (document is null)
        {
            return Fail<T>(Unexpected(response, "CheapHours answered with a body that is not Problem Details."));
        }

        var status = document.Status ?? (int)response.StatusCode;
        var kind = ProblemTypes.KindOf(document.Type);
        return Fail<T>(new ApiProblem
        {
            Kind = kind,
            Status = status,
            Type = document.Type,
            Title = document.Title ?? $"CheapHours answered {status}.",
            Detail = document.Detail,
            TraceId = document.TraceId,
            Errors = kind == ProblemKind.Validation && document.Errors is { } errors ? errors : ApiProblem.NoErrors,
            RetryAfter = RetryAfter(response),
            KeySetting = response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden ? keySetting : null,
        });
    }

    private TimeSpan? RetryAfter(HttpResponseMessage response)
    {
        if (response.Headers.RetryAfter is not { } retryAfter)
        {
            return null;
        }

        if (retryAfter.Delta is { } delta)
        {
            return delta;
        }

        if (retryAfter.Date is { } date)
        {
            var wait = date - timeProvider.GetUtcNow();
            return wait > TimeSpan.Zero ? wait : TimeSpan.Zero;
        }

        return null;
    }

    private static ApiProblem Unexpected(HttpResponseMessage response, string title) => new()
    {
        Kind = ProblemKind.UnexpectedResponse,
        Status = (int)response.StatusCode,
        Title = title,
        Detail = $"Status {(int)response.StatusCode}; the body is not shown.",
    };

    private static bool IsMediaType(HttpResponseMessage response, string mediaType) =>
        response.Content.Headers.ContentType?.MediaType is { } actual
        && string.Equals(actual, mediaType, StringComparison.OrdinalIgnoreCase);

    private static ApiResult<T> Fail<T>(ApiProblem problem) => new ApiResult<T>.Failed(problem);
}
