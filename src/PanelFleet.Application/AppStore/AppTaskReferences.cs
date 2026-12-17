using System.Text.Json;
using PanelFleet.Application.Operations;
using PanelFleet.Domain.Model;

namespace PanelFleet.Application.AppStore;

/// <summary>一条可轮询的 1Panel 异步任务引用（节点 + 任务号）。</summary>
public sealed record AppTaskReference(NodeId NodeId, string NodeName, string TaskId);

/// <summary>
/// 从写操作执行结果中提取所有真实提交成功的 1Panel 异步任务。
/// 单应用操作每步只有一个 taskId；批量应用升级在同一步中有多个 taskIds，
/// 部分失败时只有 succeededTaskIds 中的任务真正提交成功。
/// </summary>
public static class AppTaskReferences {
    public static IReadOnlyList<AppTaskReference> FromExecution(OperationExecution execution) {
        ArgumentNullException.ThrowIfNull(execution);

        var references = new List<AppTaskReference>();
        var seen = new HashSet<(NodeId Node, string TaskId)>();
        foreach (var step in execution.Steps) {
            var taskIds = new List<string>();
            if (step.Success && !string.IsNullOrWhiteSpace(step.TaskId)) {
                taskIds.Add(step.TaskId.Trim());
            }

            ReadDetailTaskIds(step.DetailJson, "taskIds", taskIds);
            ReadDetailTaskIds(step.DetailJson, "succeededTaskIds", taskIds);

            foreach (var taskId in taskIds) {
                if (taskId.Length == 0 || !seen.Add((step.NodeId, taskId))) {
                    continue;
                }

                references.Add(new AppTaskReference(step.NodeId, step.NodeName, taskId));
            }
        }

        return references;
    }

    private static void ReadDetailTaskIds(string? detailJson, string propertyName, ICollection<string> target) {
        if (string.IsNullOrWhiteSpace(detailJson)) {
            return;
        }

        try {
            using var document = JsonDocument.Parse(detailJson);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty(propertyName, out var values)
                || values.ValueKind != JsonValueKind.Array) {
                return;
            }

            foreach (var value in values.EnumerateArray()) {
                if (value.ValueKind == JsonValueKind.String
                    && value.GetString() is { } taskId
                    && !string.IsNullOrWhiteSpace(taskId)) {
                    target.Add(taskId.Trim());
                }
            }
        } catch (JsonException) {
            // 详情是审计/展示用途的 JSON；格式损坏不应阻断其他任务继续展示进度。
        }
    }
}
