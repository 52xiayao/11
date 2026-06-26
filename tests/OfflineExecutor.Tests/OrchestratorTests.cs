using System.Text.Json;
using OfflineExecutor.Core.Models;
using OfflineExecutor.Core.Scheduling;
using OfflineExecutor.Scheduling;

namespace OfflineExecutor.Tests;

public class OrchestratorTests
{
    [Fact]
    public async Task RuleBasedPlanner_ParsesDsl_FromDescription()
    {
        var task = new ExecutorTask { Name = "t", Description = "file:write path=a content=b\nsystem:run command=\"echo hi\"" };
        var planner = new RuleBasedPlanner();
        var steps = await planner.PlanStepsAsync(task);
        Assert.Equal(2, steps.Count);
        Assert.Equal(OperationType.File, steps[0].OperationType);
        Assert.Equal(OperationType.System, steps[1].OperationType);
    }

    [Fact]
    public async Task RuleBasedPlanner_ReadsSteps_FromMetadataJson()
    {
        var json = "[{\"operationType\":\"api\",\"action\":\"get\",\"parameters\":{\"url\":\"http://x\"}}]";
        using var doc = JsonDocument.Parse(json);
        var task = new ExecutorTask
        {
            Name = "t",
            Description = "should-be-ignored",
            Metadata = { ["steps"] = doc.RootElement.Clone() },
        };
        var planner = new RuleBasedPlanner();
        var steps = await planner.PlanStepsAsync(task);
        var s = Assert.Single(steps);
        Assert.Equal(OperationType.Api, s.OperationType);
        Assert.Equal("get", s.Action);
    }

    [Fact]
    public async Task Orchestrator_PlanAsync_FillsTaskStepsWithCorrectTaskIdAndOrder()
    {
        var task = new ExecutorTask { Name = "t", Description = "file:write path=a content=b\nfile:read path=a" };
        var orchestrator = new Orchestrator(new RuleBasedPlanner());
        var steps = await orchestrator.PlanAsync(task);
        Assert.Equal(2, task.Steps.Count);
        Assert.Same(task.Steps, steps);
        Assert.All(task.Steps, s => Assert.Equal(task.Id, s.TaskId));
        Assert.Equal(0, task.Steps[0].Order);
        Assert.Equal(1, task.Steps[1].Order);
    }

    [Fact]
    public async Task RuleBasedPlanner_EmptyDescription_ProducesZeroSteps()
    {
        var planner = new RuleBasedPlanner();
        var steps = await planner.PlanStepsAsync(new ExecutorTask { Name = "t" });
        Assert.Empty(steps);
    }
}
