using System.Collections.Generic;
using System.Threading.Tasks;
using LedovCompDoctor.App.Models;
using LedovCompDoctor.App.Services;
using Xunit;

namespace LedovCompDoctor.Tests
{
    public class SafetyPolicyTests
    {
        [Theory]
        [InlineData("disable_service")]
        [InlineData("quarantine_file")]
        [InlineData("clean_hosts_file")]
        public void AiCannotDowngradeHighRiskAction(string actionType)
        {
            string json = $$"""
            {
              "actions": [
                { "id": 1, "action_type": "{{actionType}}", "target": "test", "risk": "low", "reason": "test" }
              ]
            }
            """;

            bool parsed = AiActionPlanParser.TryParsePlan(json, out var plan);

            Assert.True(parsed);
            Assert.NotNull(plan);
            Assert.Single(plan!.Actions);
            Assert.True(plan.Actions[0].IsHighRisk);
            Assert.Equal("HIGH", plan.Actions[0].RiskNormalized);
            Assert.False(plan.Actions[0].IsSelected);
        }

        [Fact]
        public void AiCanEscalateLowRiskAction()
        {
            string json = """
            {
              "actions": [
                { "id": 1, "action_type": "clean_temp_files", "target": "", "risk": "high", "reason": "test" }
              ]
            }
            """;

            bool parsed = AiActionPlanParser.TryParsePlan(json, out var plan);

            Assert.True(parsed);
            Assert.NotNull(plan);
            Assert.True(plan!.Actions[0].IsHighRisk);
            Assert.False(plan.Actions[0].IsSelected);
        }

        [Fact]
        public void SafeActionSelectedByDefault()
        {
            string json = """
            {
              "actions": [
                { "id": 1, "action_type": "clean_temp_files", "target": "", "risk": "low", "reason": "Очистка кэша" }
              ]
            }
            """;

            bool parsed = AiActionPlanParser.TryParsePlan(json, out var plan);

            Assert.True(parsed);
            Assert.NotNull(plan);
            Assert.False(plan!.Actions[0].IsHighRisk);
            Assert.True(plan.Actions[0].IsSelected);
        }

        [Fact]
        public async Task UnknownActionNeverSelectedAndRejectedByExecutor()
        {
            string json = """
            {
              "actions": [
                { "id": 1, "action_type": "format_disk", "target": "C:", "risk": "low", "reason": "bad" }
              ]
            }
            """;

            bool parsed = AiActionPlanParser.TryParsePlan(json, out var plan);
            Assert.True(parsed);
            Assert.False(plan!.Actions[0].IsSelected);

            plan.Actions[0].IsSelected = true;
            bool called = false;
            var executor = new PlanExecutor(
                restorePointOverride: _ => Task.FromResult(true),
                singleActionOverride: (_, _, _, _, _) =>
                {
                    called = true;
                    return Task.FromResult(new ExecutionResult(true, "ok"));
                });

            bool result = await executor.ExecutePlanAsync(plan.Actions, createRestorePoint: false, exportDrivers: false);

            Assert.True(result);
            Assert.False(called);
            Assert.Equal("Отклонено", plan.Actions[0].ExecutionStatus);
        }

        [Fact]
        public async Task PlanAbortsWhenRestorePointFails()
        {
            bool actionCalled = false;
            var actions = new List<AiAction>
            {
                new() { Id = 1, ActionType = "clean_temp_files", Target = "", Risk = "low", IsSelected = true }
            };

            var executor = new PlanExecutor(
                restorePointOverride: _ => Task.FromResult(false),
                singleActionOverride: (_, _, _, _, _) =>
                {
                    actionCalled = true;
                    return Task.FromResult(new ExecutionResult(true, "ok"));
                });

            bool result = await executor.ExecutePlanAsync(actions, createRestorePoint: true, exportDrivers: false);

            Assert.False(result);
            Assert.False(actionCalled);
            Assert.Equal("Отменено", actions[0].ExecutionStatus);
        }

        [Fact]
        public async Task PlanRunsWhenRestorePointSucceeds()
        {
            bool actionCalled = false;
            var actions = new List<AiAction>
            {
                new() { Id = 1, ActionType = "clean_temp_files", Target = "", Risk = "low", IsSelected = true }
            };

            var executor = new PlanExecutor(
                restorePointOverride: _ => Task.FromResult(true),
                singleActionOverride: (_, _, _, _, _) =>
                {
                    actionCalled = true;
                    return Task.FromResult(new ExecutionResult(true, "Очищено"));
                });

            bool result = await executor.ExecutePlanAsync(actions, createRestorePoint: true, exportDrivers: false);

            Assert.True(result);
            Assert.True(actionCalled);
            Assert.Equal("Успешно", actions[0].ExecutionStatus);
        }

        [Theory]
        [InlineData("RpcSs", true)]
        [InlineData("WinDefend", true)]
        [InlineData("SomeUnknownUpdater", false)]
        public void ProtectedServicesAreBlocked(string serviceName, bool expected)
        {
            Assert.Equal(expected, PlanExecutor.IsProtectedService(serviceName));
        }
    }
}
