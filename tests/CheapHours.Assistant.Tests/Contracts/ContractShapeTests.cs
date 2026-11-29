using System.Reflection;
using CheapHours.Assistant.Api;

namespace CheapHours.Assistant.Tests.Contracts;

/// <summary>Every request and response type of the client matches its schema in <c>contracts/openapi.v1.json</c>.</summary>
public sealed class ContractShapeTests
{
    private static readonly Assembly ApiAssembly = typeof(CheapHoursReadClient).Assembly;

    public static TheoryData<string> Records()
    {
        var data = new TheoryData<string>();
        foreach (var type in RecordTypes())
        {
            data.Add(type.AssemblyQualifiedName!);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Records))]
    public void A_record_matches_its_schema(string typeName)
    {
        var problems = ContractShape.Problems(Type.GetType(typeName, throwOnError: true)!, OpenApiContract.Committed);

        Assert.True(problems.Count == 0, string.Join('\n', problems));
    }

    [Fact]
    public void Every_page_the_clients_return_is_checked()
    {
        var pages = RecordTypes().Where(t => t.IsGenericType).Select(ContractShape.SchemaName).Order(StringComparer.Ordinal).ToArray();

        Assert.Equal<string>(["PageOfDeviceDto", "PageOfGoalSummaryDto", "PageOfPriceSlotDto", "PageOfTelemetryBucketDto"], pages);
    }

    [Fact]
    public void Every_enum_matches_its_schema()
    {
        var problems = ApiAssembly.GetTypes()
            .Where(t => t.IsEnum && t.GetCustomAttribute<ContractSchemaAttribute>() is not null)
            .SelectMany(t => ContractShape.EnumProblems(t, OpenApiContract.Committed))
            .ToList();

        Assert.True(problems.Count == 0, string.Join('\n', problems));
    }

    [Fact]
    public void Every_id_type_is_a_string_schema()
    {
        foreach (var type in new[] { typeof(DeviceId), typeof(GoalId), typeof(PlanId), typeof(CommandId) })
        {
            var schema = OpenApiContract.Committed.Schema(ContractShape.SchemaName(type));
            Assert.Equal("string", schema.GetProperty("type").GetString());
        }
    }

    [Fact]
    public void A_renamed_member_is_caught()
    {
        var problems = string.Join('\n', ContractShape.Problems(typeof(RenamedReading), OpenApiContract.Committed));

        Assert.Contains("RenamedReading (ReadingDto)", problems, StringComparison.Ordinal);
        Assert.Contains("'powerKw'", problems, StringComparison.Ordinal);
        Assert.Contains("'powerW'", problems, StringComparison.Ordinal);
    }

    [Fact]
    public void A_nullable_member_read_as_non_null_is_caught()
    {
        var problems = ContractShape.Problems(typeof(NonNullableReading), OpenApiContract.Committed);

        var problem = Assert.Single(problems);
        Assert.Contains("NonNullableReading (ReadingDto)", problem, StringComparison.Ordinal);
        Assert.Contains("'powerW' may be null in the contract but is not nullable", problem, StringComparison.Ordinal);
    }

    private static IEnumerable<Type> RecordTypes()
    {
        var records = ApiAssembly.GetTypes().Where(t =>
            t.IsClass && !t.IsGenericTypeDefinition && t.GetCustomAttribute<ContractSchemaAttribute>() is not null);

        // Page<T> is checked once per item type the clients return, against PageOf<item schema>.
        var pages = new[] { typeof(CheapHoursReadClient), typeof(CheapHoursExecuteClient) }
            .SelectMany(c => c.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Select(m => m.ReturnType.GetGenericArguments()[0].GetGenericArguments()[0])
            .Where(t => t.IsGenericType && t.GetGenericTypeDefinition() == typeof(Page<>))
            .Distinct();

        return records.Concat(pages);
    }

    [ContractSchema("ReadingDto")]
    private sealed record RenamedReading(DateTimeOffset Ts, int? PowerKw, long EnergyWh, decimal? SocPercent);

    [ContractSchema("ReadingDto")]
    private sealed record NonNullableReading(DateTimeOffset Ts, int PowerW, long EnergyWh, decimal? SocPercent);
}
