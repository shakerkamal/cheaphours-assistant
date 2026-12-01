namespace CheapHours.Assistant.Api;

/// <summary>
/// The three <c>execute</c>-scope operations, sent with the execute key only. Without that key, each call returns a
/// not-configured problem and sends nothing.
/// </summary>
public sealed class CheapHoursExecuteClient
{
    private readonly CheapHoursHttp _http;

    public CheapHoursExecuteClient(HttpClient httpClient, TimeProvider timeProvider) =>
        _http = new CheapHoursHttp(httpClient, timeProvider, CheapHoursApiOptions.ExecuteApiKeySetting);

    /// <summary>
    /// <c>POST /v1/plans/{id}/confirm</c>: confirms a draft plan, which schedules its device commands. Repeat with the
    /// same key only to retry the same confirmation.
    /// </summary>
    public Task<ApiResult<PlanConfirmed>> ConfirmPlanAsync(
        PlanId planId, IdempotencyKey idempotencyKey, CancellationToken cancellationToken = default)
    {
        var path = ApiPath.For("v1", "plans", TypedIds.Require(planId, nameof(planId)), "confirm");
        return _http.HasApiKey
            ? _http.SendJsonAsync<PlanConfirmed>(HttpMethod.Post, path, null, idempotencyKey, cancellationToken)
            : Task.FromResult(_http.NotConfigured<PlanConfirmed>());
    }

    /// <summary>
    /// <c>POST /v1/devices/{id}/commands</c>: sends one command to a device. Repeat with the same key only to retry
    /// the same command.
    /// </summary>
    public Task<ApiResult<CommandAccepted>> SendDeviceCommandAsync(
        DeviceId deviceId,
        CreateCommandRequest request,
        IdempotencyKey idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var path = ApiPath.For("v1", "devices", TypedIds.Require(deviceId, nameof(deviceId)), "commands");
        return _http.HasApiKey
            ? _http.SendJsonAsync<CommandAccepted>(HttpMethod.Post, path, request, idempotencyKey, cancellationToken)
            : Task.FromResult(_http.NotConfigured<CommandAccepted>());
    }

    /// <summary>
    /// <c>POST /v1/goals/{id}/cancel</c>: cancels a goal, which ends its plan and stops the charging it started. Repeat
    /// with the same key only to retry the same cancel.
    /// </summary>
    public Task<ApiResult<GoalCancelled>> CancelGoalAsync(
        GoalId goalId, IdempotencyKey idempotencyKey, CancellationToken cancellationToken = default)
    {
        var path = ApiPath.For("v1", "goals", TypedIds.Require(goalId, nameof(goalId)), "cancel");
        return _http.HasApiKey
            ? _http.SendJsonAsync<GoalCancelled>(HttpMethod.Post, path, null, idempotencyKey, cancellationToken)
            : Task.FromResult(_http.NotConfigured<GoalCancelled>());
    }
}
