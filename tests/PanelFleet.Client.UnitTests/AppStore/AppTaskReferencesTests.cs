using PanelFleet.Application.AppStore;
using PanelFleet.Application.Operations;
using PanelFleet.Domain.Model;

namespace PanelFleet.Client.UnitTests.AppStore;

/// <summary>从写操作结果中提取 1Panel 异步任务：批量操作每个节点、每个应用都不能漏。</summary>
public sealed class AppTaskReferencesTests {
    [Fact]
    public void FromExecution_CollectsAllTasksAcrossNodes_AndPartialSuccesses_InOrder() {
        var nodeA = NodeId.New();
        var nodeB = NodeId.New();
        var now = DateTimeOffset.UnixEpoch;
        var execution = new OperationExecution(
            Guid.NewGuid(),
            "app.batch_upgrade",
            "批量升级应用",
            OperationRisk.Critical,
            OperationStatus.PartiallySucceeded,
            now,
            now,
            [
                new OperationStepResult(
                    nodeA,
                    "node-a",
                    true,
                    "submitted",
                    "task-a1",
                    """{"taskIds":["task-a1","task-a2"],"apps":[{"taskId":"task-a1"}]}""",
                    null,
                    TimeSpan.FromSeconds(1)),
                new OperationStepResult(
                    nodeB,
                    "node-b",
                    false,
                    "partial",
                    "task-not-created",
                    """{"succeededTaskIds":["task-b1"],"taskId":"task-not-created","succeededInstallIds":["install-b1"]}""",
                    null,
                    TimeSpan.FromSeconds(2))
            ]);

        var tasks = AppTaskReferences.FromExecution(execution);

        Assert.Equal(["task-a1", "task-a2", "task-b1"], tasks.Select(task => task.TaskId));
        Assert.All(tasks, task => Assert.Equal(nodeA == task.NodeId ? "node-a" : "node-b", task.NodeName));
        Assert.Equal(nodeB, tasks[2].NodeId);
    }

    [Fact]
    public void FromExecution_DeduplicatesTasks_AndIgnoresInvalidDetails() {
        var node = NodeId.New();
        var now = DateTimeOffset.UnixEpoch;
        var execution = new OperationExecution(
            Guid.NewGuid(),
            "app.batch_upgrade",
            "批量升级应用",
            OperationRisk.High,
            OperationStatus.Failed,
            now,
            now,
            [
                new OperationStepResult(
                    node,
                    "node-a",
                    true,
                    "submitted",
                    "task-1",
                    """{"taskIds":["task-1","task-1","task-2"]}""",
                    null,
                    TimeSpan.Zero),
                new OperationStepResult(
                    node,
                    "node-a",
                    true,
                    "submitted",
                    "task-2",
                    "not-json",
                    null,
                    TimeSpan.Zero),
                new OperationStepResult(
                    node,
                    "node-a",
                    false,
                    "failed",
                    "task-failed-placeholder",
                    """{"succeededInstallIds":["i-1"]}""",
                    null,
                    TimeSpan.Zero)
            ]);

        var tasks = AppTaskReferences.FromExecution(execution);

        Assert.Equal(["task-1", "task-2"], tasks.Select(task => task.TaskId));
    }

    [Fact]
    public void FromExecution_NoTasks_ReturnsEmpty() {
        var now = DateTimeOffset.UnixEpoch;
        var execution = new OperationExecution(
            Guid.NewGuid(),
            "app.install",
            "安装应用",
            OperationRisk.Medium,
            OperationStatus.Failed,
            now,
            now,
            [
                new OperationStepResult(
                    NodeId.New(),
                    "node-a",
                    false,
                    "failed",
                    null,
                    null,
                    null,
                    TimeSpan.Zero)
            ]);

        Assert.Empty(AppTaskReferences.FromExecution(execution));
    }
}
