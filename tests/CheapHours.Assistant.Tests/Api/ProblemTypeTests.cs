using CheapHours.Assistant.Api;
using CheapHours.Assistant.Tests.Contracts;

namespace CheapHours.Assistant.Tests.Api;

/// <summary>Every problem type in <c>x-problem-types</c> has its own kind; an undocumented one is kept, not guessed.</summary>
public sealed class ProblemTypeTests
{
    [Fact]
    public void Every_documented_type_maps_to_its_own_kind_with_the_same_status()
    {
        var documented = OpenApiContract.Committed.ProblemTypes.ToList();
        var problems = new List<string>();

        foreach (var (type, status) in documented)
        {
            var known = ProblemTypes.All.SingleOrDefault(t => t.Uri == type);
            if (known is null || ProblemTypes.KindOf(type) == ProblemKind.Unknown)
            {
                problems.Add($"'{type}' has no ProblemKind.");
            }
            else if (known.Status != status)
            {
                problems.Add($"'{type}' is {status} in the contract but {known.Status} in ProblemTypes.");
            }
        }

        problems.AddRange(ProblemTypes.All
            .Where(t => documented.All(d => d.Type != t.Uri))
            .Select(t => $"'{t.Uri}' is in ProblemTypes but not in the contract."));

        Assert.True(problems.Count == 0, string.Join('\n', problems));
        Assert.Equal(documented.Count, ProblemTypes.All.Select(t => t.Kind).Distinct().Count());
    }

    [Fact]
    public async Task An_undocumented_type_is_kept_as_Unknown()
    {
        var ct = TestContext.Current.CancellationToken;
        using var fake = new CheapHoursFake().AnswerProblem(
            "GET", "/v1/goals/goal_7/plan", 422, "https://cheaphours.dev/errors/brand-new", "A new rule.", "Added later.");
        using var api = ApiHarness.For(fake);

        var problem = (await api.Read.GetGoalPlanAsync(GoalId.Parse("goal_7"), ct)).Problem();

        Assert.Equal(ProblemKind.Unknown, problem.Kind);
        Assert.Equal("https://cheaphours.dev/errors/brand-new", problem.Type);
        Assert.Equal(422, problem.Status);
        Assert.Equal("A new rule.", problem.Title);
        Assert.Equal("Added later.", problem.Detail);
    }
}
