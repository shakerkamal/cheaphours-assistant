using System.Reflection;
using CheapHours.Assistant.Api;
using CheapHours.Assistant.McpServer.Tools;
using ModelContextProtocol.Server;

namespace CheapHours.Assistant.Tests.Tools;

/// <summary>
/// The rule "only confirmation may use the execute key" is enforced by the code's shape: no tool method can receive the
/// execute client, and the write tools receive no CheapHours client at all.
/// </summary>
public sealed class ToolShapeTests
{
    private static readonly MethodInfo[] ToolMethods = typeof(ToolResults).Assembly.GetTypes()
        .Where(t => t.GetCustomAttribute<McpServerToolTypeAttribute>() is not null)
        .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance))
        .Where(m => m.GetCustomAttribute<McpServerToolAttribute>() is not null)
        .ToArray();

    [Fact]
    public void The_seven_tool_methods_are_found()
    {
        Assert.Equal(7, ToolMethods.Length);
    }

    [Fact]
    public void No_tool_method_takes_the_execute_client()
    {
        var offenders = ToolMethods
            .Where(m => m.GetParameters().Any(p => p.ParameterType == typeof(CheapHoursExecuteClient)))
            .Select(m => $"{m.DeclaringType!.Name}.{m.Name}");

        Assert.Empty(offenders);
    }

    [Fact]
    public void The_write_tools_take_no_CheapHours_client_at_all()
    {
        var writeTools = ToolMethods.Where(m => m.GetCustomAttribute<McpServerToolAttribute>()!.Destructive).ToArray();

        Assert.Equal(["cancel_charging", "confirm_charging_plan"], writeTools.Select(m => m.GetCustomAttribute<McpServerToolAttribute>()!.Name).Order());
        Assert.All(writeTools, m => Assert.DoesNotContain(
            m.GetParameters(),
            p => p.ParameterType == typeof(CheapHoursReadClient) || p.ParameterType == typeof(CheapHoursExecuteClient)));
    }

    [Fact]
    public void No_tool_type_holds_a_CheapHours_client_in_a_field()
    {
        var offenders = ToolMethods.Select(m => m.DeclaringType!).Distinct()
            .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance))
            .Where(f => f.FieldType == typeof(CheapHoursExecuteClient) || f.FieldType == typeof(CheapHoursReadClient))
            .Select(f => $"{f.DeclaringType!.Name}.{f.Name}");

        Assert.Empty(offenders);
    }
}
