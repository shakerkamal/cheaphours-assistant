using CheapHours.Assistant.Api;
using CheapHours.Assistant.Tests.Api;

namespace CheapHours.Assistant.Tests.Contracts;

/// <summary>
/// Every client call is a documented operation, sent with the key of its scope; every documented operation has a
/// call or a reason it is unused. A contract that gains an operation fails here until that decision is made.
/// </summary>
public sealed class ContractOperationTests
{
    /// <summary>Operations the assistant deliberately does not call, with the reason. Empty today.</summary>
    private static readonly Dictionary<string, string> Unused = [];

    private static readonly DateTimeOffset From = new(2026, 11, 28, 6, 0, 0, TimeSpan.Zero);

    private static readonly (string OperationId, Func<ApiHarness, CancellationToken, Task> Call)[] Calls =
    [
        ("ListDevices", (api, ct) => api.Read.ListDevicesAsync(cancellationToken: ct)),
        ("GetDevice", (api, ct) => api.Read.GetDeviceAsync(DeviceId.Parse("dev_1"), ct)),
        ("GetDeviceTelemetry", (api, ct) => api.Read.GetDeviceTelemetryAsync(DeviceId.Parse("dev_1"), From, From.AddHours(1), cancellationToken: ct)),
        ("ListPrices", (api, ct) => api.Read.ListPricesAsync("DE-LU", From, From.AddDays(1), cancellationToken: ct)),
        ("ListGoals", (api, ct) => api.Read.ListGoalsAsync(cancellationToken: ct)),
        ("CreateGoal", (api, ct) => api.Read.CreateGoalAsync(
            new CreateGoalRequest(DeviceId.Parse("dev_car"), DeviceId.Parse("dev_charger"), 80, From.AddDays(1)), IdempotencyKey.New(), ct)),
        ("UpdateGoal", (api, ct) => api.Read.UpdateGoalAsync(GoalId.Parse("goal_7"), new UpdateGoalRequest(TargetSocPercent: 90), ct)),
        ("GetGoalPlan", (api, ct) => api.Read.GetGoalPlanAsync(GoalId.Parse("goal_7"), ct)),
        ("GetCommand", (api, ct) => api.Read.GetCommandAsync(CommandId.Parse("cmd_1"), ct)),
        ("GetSavings", (api, ct) => api.Read.GetSavingsAsync(From, From.AddDays(1), ct)),
        ("ConfirmPlan", (api, ct) => api.Execute.ConfirmPlanAsync(PlanId.Parse("plan_1"), IdempotencyKey.New(), ct)),
        ("SendDeviceCommand", (api, ct) => api.Execute.SendDeviceCommandAsync(
            DeviceId.Parse("dev_1"), new CreateCommandRequest(CommandType.StartCharging, null), IdempotencyKey.New(), ct)),
        ("CancelGoal", (api, ct) => api.Execute.CancelGoalAsync(GoalId.Parse("goal_7"), IdempotencyKey.New(), ct)),
    ];

    public static TheoryData<string> OperationIds()
    {
        var data = new TheoryData<string>();
        foreach (var (operationId, _) in Calls)
        {
            data.Add(operationId);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(OperationIds))]
    public async Task A_call_sends_its_documented_operation_with_the_key_of_its_scope(string operationId)
    {
        var ct = TestContext.Current.CancellationToken;
        using var fake = new CheapHoursFake();
        using var api = ApiHarness.For(fake);

        await Calls.Single(c => c.OperationId == operationId).Call(api, ct);

        var request = Assert.Single(fake.Requests);
        var operation = OpenApiContract.Committed.Match(request.Method, request.Path);
        Assert.True(operation is not null, $"{request.Method} {request.Path} is not an operation in the contract.");
        Assert.Equal(operationId, operation.OperationId);

        var (expected, other) = operation.Scope switch
        {
            "read" => (api.ReadKey, api.ExecuteKey),
            "execute" => (api.ExecuteKey, api.ReadKey),
            _ => throw new InvalidOperationException($"{operationId} has scope '{operation.Scope}'."),
        };
        Assert.Equal(expected, request.Header("X-Api-Key"));
        Assert.DoesNotContain(other, string.Join('\n', request.Headers.Values), StringComparison.Ordinal);

        if (request.Method == "POST")
        {
            Assert.False(string.IsNullOrEmpty(request.Header("Idempotency-Key")), $"{operationId} sent no Idempotency-Key.");
        }
    }

    [Fact]
    public void Read_client_calls_are_read_operations_and_execute_client_calls_are_execute_operations()
    {
        var scopes = OpenApiContract.Committed.Operations.ToDictionary(o => o.OperationId, o => o.Scope);
        var readCalls = typeof(CheapHoursReadClient).GetMethods().Count(m => m.DeclaringType == typeof(CheapHoursReadClient));
        var executeCalls = typeof(CheapHoursExecuteClient).GetMethods().Count(m => m.DeclaringType == typeof(CheapHoursExecuteClient));

        Assert.All(Calls.Take(readCalls), c => Assert.Equal("read", scopes[c.OperationId]));
        Assert.All(Calls.Skip(readCalls), c => Assert.Equal("execute", scopes[c.OperationId]));
        Assert.Equal(Calls.Length, readCalls + executeCalls);
    }

    [Fact]
    public void Every_contract_operation_has_a_call_or_a_reason()
    {
        var missing = Uncovered(OpenApiContract.Committed.Operations.Select(o => o.OperationId));

        Assert.True(missing.Count == 0, Message(missing));
    }

    [Fact]
    public void A_new_contract_operation_fails_until_it_gets_a_call_or_a_reason()
    {
        var planted = OpenApiContract.Committed.Operations.Select(o => o.OperationId).Append("PlantedOperation");

        var missing = Uncovered(planted);

        Assert.Equal("PlantedOperation", Assert.Single(missing));
        Assert.Contains("PlantedOperation", Message(missing), StringComparison.Ordinal);
    }

    private static List<string> Uncovered(IEnumerable<string> operationIds) =>
        operationIds.Where(id => Calls.All(c => c.OperationId != id) && !Unused.ContainsKey(id)).ToList();

    private static string Message(IEnumerable<string> missing) =>
        "Contract operations without a client call: " + string.Join(", ", missing) +
        ". Add a call to CheapHoursReadClient or CheapHoursExecuteClient (and to this table), or list it in Unused with a reason.";
}
