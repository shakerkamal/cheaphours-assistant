namespace CheapHours.Assistant.Api;

/// <summary>
/// Every <c>read</c>-scope operation of the CheapHours API, sent with the read key only. It holds no execute key,
/// so code that has only this client cannot confirm a plan or send a device command.
/// </summary>
public sealed class CheapHoursReadClient
{
    private readonly CheapHoursHttp _http;

    public CheapHoursReadClient(HttpClient httpClient, TimeProvider timeProvider) =>
        _http = new CheapHoursHttp(httpClient, timeProvider, CheapHoursApiOptions.ReadApiKeySetting);

    /// <summary><c>GET /v1/devices</c>: the owner's devices, oldest first, one page.</summary>
    public Task<ApiResult<Page<Device>>> ListDevicesAsync(
        string? cursor = null, int? limit = null, CancellationToken cancellationToken = default) =>
        _http.GetAsync<Page<Device>>(
            ApiPath.For(new QueryBuilder().Add("cursor", cursor).Add("limit", limit), "v1", "devices"),
            cancellationToken);

    /// <summary><c>GET /v1/devices/{id}</c>.</summary>
    public Task<ApiResult<Device>> GetDeviceAsync(DeviceId deviceId, CancellationToken cancellationToken = default) =>
        _http.GetAsync<Device>(ApiPath.For("v1", "devices", TypedIds.Require(deviceId, nameof(deviceId))), cancellationToken);

    /// <summary><c>GET /v1/devices/{id}/telemetry</c>: 15-minute buckets in a UTC range of at most 31 days.</summary>
    public Task<ApiResult<Page<TelemetryBucket>>> GetDeviceTelemetryAsync(
        DeviceId deviceId,
        DateTimeOffset from,
        DateTimeOffset to,
        string? cursor = null,
        int? limit = null,
        CancellationToken cancellationToken = default) =>
        _http.GetAsync<Page<TelemetryBucket>>(
            ApiPath.For(
                new QueryBuilder().Add("from", from).Add("to", to).Add("cursor", cursor).Add("limit", limit),
                "v1", "devices", TypedIds.Require(deviceId, nameof(deviceId)), "telemetry"),
            cancellationToken);

    /// <summary><c>GET /v1/prices</c>: one zone's day-ahead prices in a range.</summary>
    public Task<ApiResult<Page<PriceSlot>>> ListPricesAsync(
        string zone,
        DateTimeOffset from,
        DateTimeOffset to,
        string? cursor = null,
        int? limit = null,
        CancellationToken cancellationToken = default) =>
        _http.GetAsync<Page<PriceSlot>>(
            ApiPath.For(
                new QueryBuilder().Add("zone", zone).Add("from", from).Add("to", to).Add("cursor", cursor).Add("limit", limit),
                "v1", "prices"),
            cancellationToken);

    /// <summary><c>GET /v1/goals</c>: the owner's goals, newest first, each with its current plan.</summary>
    public Task<ApiResult<Page<GoalSummary>>> ListGoalsAsync(
        string? cursor = null, int? limit = null, CancellationToken cancellationToken = default) =>
        _http.GetAsync<Page<GoalSummary>>(
            ApiPath.For(new QueryBuilder().Add("cursor", cursor).Add("limit", limit), "v1", "goals"),
            cancellationToken);

    /// <summary>
    /// <c>POST /v1/goals</c>: a new goal and its draft plan. Nothing changes on a device until the plan is confirmed.
    /// Repeat with the same key only to retry the same request.
    /// </summary>
    public Task<ApiResult<GoalCreated>> CreateGoalAsync(
        CreateGoalRequest request, IdempotencyKey idempotencyKey, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return _http.SendJsonAsync<GoalCreated>(HttpMethod.Post, ApiPath.For("v1", "goals"), request, idempotencyKey, cancellationToken);
    }

    /// <summary><c>PATCH /v1/goals/{id}</c>: a new draft plan for the changed target or departure.</summary>
    public Task<ApiResult<GoalUpdated>> UpdateGoalAsync(
        GoalId goalId, UpdateGoalRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return _http.SendJsonAsync<GoalUpdated>(
            HttpMethod.Patch, ApiPath.For("v1", "goals", TypedIds.Require(goalId, nameof(goalId))), request, null, cancellationToken);
    }

    /// <summary><c>GET /v1/goals/{id}/plan</c>: the goal's current plan version.</summary>
    public Task<ApiResult<Plan>> GetGoalPlanAsync(GoalId goalId, CancellationToken cancellationToken = default) =>
        _http.GetAsync<Plan>(ApiPath.For("v1", "goals", TypedIds.Require(goalId, nameof(goalId)), "plan"), cancellationToken);

    /// <summary><c>GET /v1/commands/{id}</c>: a command's state and history.</summary>
    public Task<ApiResult<Command>> GetCommandAsync(CommandId commandId, CancellationToken cancellationToken = default) =>
        _http.GetAsync<Command>(ApiPath.For("v1", "commands", TypedIds.Require(commandId, nameof(commandId))), cancellationToken);

    /// <summary><c>GET /v1/savings</c>: what planned charging saved for goals departing in the range.</summary>
    public Task<ApiResult<Savings>> GetSavingsAsync(
        DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default) =>
        _http.GetAsync<Savings>(ApiPath.For(new QueryBuilder().Add("from", from).Add("to", to), "v1", "savings"), cancellationToken);
}
