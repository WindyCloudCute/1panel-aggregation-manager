namespace PanelFleet.Application.AppStore;

/// <summary>Compose 文本行在差异对比中的状态。</summary>
public enum AppComposeDiffLineKind {
    /// <summary>两侧一致的未修改行。</summary>
    Unchanged,

    /// <summary>仅存在于新版本（可编辑侧）的行。</summary>
    Added,

    /// <summary>仅存在于当前已安装版本的行。</summary>
    Removed
}

/// <summary>按行对齐后的单条差异；两侧文本有一侧为 null 表示该侧没有对应行。</summary>
public sealed record AppComposeDiffLine(AppComposeDiffLineKind Kind, string? OldText, string? NewText);

/// <summary>升级窗口 Compose 对比结果。按行展示，不做 YAML 语义归一，便于用户逐行确认并在新版本上编辑。</summary>
public sealed record AppComposeDiffResult(IReadOnlyList<AppComposeDiffLine> Lines) {
    public int AddedCount => Lines.Count(line => line.Kind == AppComposeDiffLineKind.Added);

    public int RemovedCount => Lines.Count(line => line.Kind == AppComposeDiffLineKind.Removed);

    public bool HasChanges => AddedCount > 0 || RemovedCount > 0;
}

/// <summary>
/// 轻量行级 LCS 对比：当前已安装的 Compose 与 1Panel 生成的目标版本 Compose 逐行比较。
/// 保留原始空白与缩进，只规范换行符并忽略文件末尾是否有换行，便于用户在编辑器里精确修改。
/// </summary>
public static class AppComposeDiff {
    private const long MaxMatrixCells = 4_000_000;

    public static AppComposeDiffResult Compare(string? oldCompose, string? newCompose) {
        var oldLines = SplitLines(oldCompose);
        var newLines = SplitLines(newCompose);

        var prefix = 0;
        while (prefix < oldLines.Length && prefix < newLines.Length
               && string.Equals(oldLines[prefix], newLines[prefix], StringComparison.Ordinal)) {
            prefix++;
        }

        var suffix = 0;
        while (suffix < oldLines.Length - prefix && suffix < newLines.Length - prefix
               && string.Equals(oldLines[^(suffix + 1)], newLines[^(suffix + 1)], StringComparison.Ordinal)) {
            suffix++;
        }

        var result = new List<AppComposeDiffLine>(Math.Max(oldLines.Length, newLines.Length));
        for (var index = 0; index < prefix; index++) {
            result.Add(new AppComposeDiffLine(AppComposeDiffLineKind.Unchanged, oldLines[index], newLines[index]));
        }

        var oldCount = oldLines.Length - prefix - suffix;
        var newCount = newLines.Length - prefix - suffix;
        if ((long)(oldCount + 1) * (newCount + 1) > MaxMatrixCells) {
            AddFallback(result, oldLines, prefix, oldCount, newLines, prefix, newCount);
        }
        else {
            AddMiddle(result, oldLines, prefix, oldCount, newLines, prefix, newCount);
        }

        for (var index = suffix; index > 0; index--) {
            result.Add(new AppComposeDiffLine(
                AppComposeDiffLineKind.Unchanged,
                oldLines[^index],
                newLines[^index]));
        }

        return new AppComposeDiffResult(result);
    }

    private static void AddMiddle(
        List<AppComposeDiffLine> result,
        string[] oldLines,
        int oldStart,
        int oldCount,
        string[] newLines,
        int newStart,
        int newCount) {
        if (oldCount == 0 && newCount == 0) {
            return;
        }

        var lcs = new int[oldCount + 1, newCount + 1];
        for (var i = oldCount - 1; i >= 0; i--) {
            for (var j = newCount - 1; j >= 0; j--) {
                lcs[i, j] = string.Equals(oldLines[oldStart + i], newLines[newStart + j], StringComparison.Ordinal)
                    ? lcs[i + 1, j + 1] + 1
                    : Math.Max(lcs[i + 1, j], lcs[i, j + 1]);
            }
        }

        var oldIndex = 0;
        var newIndex = 0;
        while (oldIndex < oldCount && newIndex < newCount) {
            var oldLine = oldLines[oldStart + oldIndex];
            var newLine = newLines[newStart + newIndex];
            if (string.Equals(oldLine, newLine, StringComparison.Ordinal)) {
                result.Add(new AppComposeDiffLine(AppComposeDiffLineKind.Unchanged, oldLine, newLine));
                oldIndex++;
                newIndex++;
            }
            else if (lcs[oldIndex + 1, newIndex] >= lcs[oldIndex, newIndex + 1]) {
                result.Add(new AppComposeDiffLine(AppComposeDiffLineKind.Removed, oldLine, null));
                oldIndex++;
            }
            else {
                result.Add(new AppComposeDiffLine(AppComposeDiffLineKind.Added, null, newLine));
                newIndex++;
            }
        }

        while (oldIndex < oldCount) {
            result.Add(new AppComposeDiffLine(AppComposeDiffLineKind.Removed, oldLines[oldStart + oldIndex++], null));
        }

        while (newIndex < newCount) {
            result.Add(new AppComposeDiffLine(AppComposeDiffLineKind.Added, null, newLines[newStart + newIndex++]));
        }
    }

    private static void AddFallback(
        List<AppComposeDiffLine> result,
        string[] oldLines,
        int oldStart,
        int oldCount,
        string[] newLines,
        int newStart,
        int newCount) {
        // 极端大文本避免分配过大的 LCS 矩阵；退化为整段删除+新增仍能准确表示两侧内容有变化。
        for (var index = 0; index < oldCount; index++) {
            result.Add(new AppComposeDiffLine(AppComposeDiffLineKind.Removed, oldLines[oldStart + index], null));
        }

        for (var index = 0; index < newCount; index++) {
            result.Add(new AppComposeDiffLine(AppComposeDiffLineKind.Added, null, newLines[newStart + index]));
        }
    }

    private static string[] SplitLines(string? text) {
        if (string.IsNullOrEmpty(text)) {
            return [];
        }

        var normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        var lines = normalized.Split('\n');
        if (lines.Length > 1 && lines[^1].Length == 0) {
            return lines[..^1];
        }

        return lines;
    }
}
