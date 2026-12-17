namespace PanelFleet.Client.UnitTests.Ui;

/// <summary>
/// 本轮用户反馈的静态回归门禁：
/// 1. 应用商店版本下拉框不能把 record 直接交给 <c>@bind</c>（BindConverter 无法转换）；
/// 2. 计划任务首屏依赖 OnAfterRenderAsync 的交互式异步加载，完成后必须主动 StateHasChanged；
/// 3. 批量写操作确认弹窗必须展示逐节点进度，而不是只显示“执行中”。
/// </summary>
public sealed class UiRegressionTests {
    private static string ReadWebFile(params string[] parts) =>
        File.ReadAllText(Path.Combine([TestRepository.Root, "src", "PanelFleet.Web", .. parts]));

    [Fact]
    public void AppStoreUpgradeVersion_SelectBindsStringKeyNotRecord() {
        var source = ReadWebFile("Components", "Pages", "AppStore.razor");

        Assert.Contains("@bind=\"_upgradeVersionKey\"", source, StringComparison.Ordinal);
        Assert.Contains("<option value=\"@VersionKey(version)\">", source, StringComparison.Ordinal);
        Assert.DoesNotContain("@bind=\"_upgradeVersion\"", source, StringComparison.Ordinal);
        Assert.DoesNotContain("_upgradeVersion is not", source, StringComparison.Ordinal);
        Assert.Contains("SelectedUpgradeVersion is not { } version", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Cronjobs_FirstInteractiveLoad_RequestsRerenderAfterAsyncSelection() {
        var source = ReadWebFile("Components", "Cronjobs", "CronjobsView.razor");
        var methodStart = source.IndexOf(
            "protected override async Task OnAfterRenderAsync",
            StringComparison.Ordinal);
        Assert.True(methodStart >= 0, "CronjobsView 缺少 OnAfterRenderAsync 首屏加载。");

        var method = source[methodStart..];
        var savePreference = method.IndexOf("await SavePreferenceAsync();", StringComparison.Ordinal);
        var rerender = method.IndexOf("StateHasChanged();", StringComparison.Ordinal);
        Assert.True(savePreference >= 0, "CronjobsView 首屏没有保存偏好设置。");
        Assert.True(rerender > savePreference, "CronjobsView 首屏异步选择后必须调用 StateHasChanged。");
    }

    [Fact]
    public void WebsiteWorkspace_FirstInteractiveLoad_RequestsRerenderInFinally() {
        var source = ReadWebFile("Components", "Websites", "WebsiteWorkspace.razor");
        var methodStart = source.IndexOf(
            "protected override async Task OnAfterRenderAsync",
            StringComparison.Ordinal);
        Assert.True(methodStart >= 0, "WebsiteWorkspace 缺少 OnAfterRenderAsync 首屏加载。");

        var methodEnd = source.IndexOf(
            "private async Task ReloadNodesAsync",
            methodStart,
            StringComparison.Ordinal);
        Assert.True(methodEnd > methodStart, "无法定位 WebsiteWorkspace 首屏方法结尾。");
        var method = source[methodStart..methodEnd];
        var finallyIndex = method.LastIndexOf("finally", StringComparison.Ordinal);
        var rerender = method.LastIndexOf("StateHasChanged();", StringComparison.Ordinal);
        Assert.True(finallyIndex >= 0, "WebsiteWorkspace 首屏应使用 finally 保证刷新。");
        Assert.True(rerender > finallyIndex, "WebsiteWorkspace 首屏异步加载后必须调用 StateHasChanged。");
    }

    [Fact]
    public void NavTreeNode_DefaultExpanded_AutomaticallyLoadsChildrenOnce() {
        var source = ReadWebFile("Components", "Navigation", "NavTreeNodeView.razor");

        Assert.Contains("protected override async Task OnAfterRenderAsync", source, StringComparison.Ordinal);
        Assert.Contains("_autoLoadAttempted || !_open || Node.ChildrenLoaded || Node.IsLoading", source, StringComparison.Ordinal);
        Assert.Contains("_autoLoadAttempted = true;", source, StringComparison.Ordinal);
        Assert.Contains("await OnToggle.InvokeAsync(Node);", source, StringComparison.Ordinal);
        Assert.Contains("StateHasChanged();", source, StringComparison.Ordinal);
    }

    [Fact]
    public void AppStore_UpgradeDialog_OffersComposeComparisonAndEditing() {
        var source = ReadWebFile("Components", "Pages", "AppStore.razor");

        Assert.Contains("@bind:after=\"LoadUpgradeComposeForSelectedVersionAsync\"", source, StringComparison.Ordinal);
        Assert.Contains("查看对比", source, StringComparison.Ordinal);
        Assert.Contains("使用自定义 docker-compose.yml", source, StringComparison.Ordinal);
        Assert.Contains("Compose 文件对比", source, StringComparison.Ordinal);
        Assert.Contains("使用默认版本", source, StringComparison.Ordinal);
        Assert.Contains("使用自定义版本", source, StringComparison.Ordinal);
        Assert.Contains("AppComposeDiff.Compare(_upgradeOldCompose, _upgradeNewCompose)", source, StringComparison.Ordinal);
        Assert.Contains("parameters[\"dockerCompose\"] = _upgradeNewCompose", source, StringComparison.Ordinal);
        Assert.Contains("GetUpdateVersionsAsync(new NodeId(nodeId), target.Id, default, version.Version)", source, StringComparison.Ordinal);

        Assert.DoesNotContain("允许覆盖自定义 Compose", source, StringComparison.Ordinal);
        Assert.DoesNotContain("_upgradeAllowComposeOverwrite", source, StringComparison.Ordinal);
        Assert.DoesNotContain("allowComposeOverwrite", source, StringComparison.Ordinal);
    }

    [Fact]
    public void AppStore_BatchUpgrade_BlocksCustomComposeWithoutOverwriteBypass() {
        var source = ReadWebFile("Components", "Pages", "AppStore.razor");

        Assert.Contains("AppComposeInspector.Compare(config.DockerCompose, config.RawCompose)", source, StringComparison.Ordinal);
        Assert.Contains("批量升级不会直接覆盖", source, StringComparison.Ordinal);
        Assert.Contains("请取消勾选这些应用，逐个点击「升级」查看当前与目标版本的 Compose 对比并编辑后再提交", source, StringComparison.Ordinal);
    }

    [Fact]
    public void AppStore_ComposeDiff_UsesOverlayHighlightAndRealTextarea() {
        var source = ReadWebFile("Components", "Pages", "AppStore.razor");
        var css = ReadWebFile("Components", "Pages", "AppStore.razor.css");

        Assert.Contains("class=\"compose-diff-view compose-diff-highlight\" aria-hidden=\"true\"", source, StringComparison.Ordinal);
        Assert.Contains("@RenderUpgradeComposeSide(oldSide: true)", source, StringComparison.Ordinal);
        Assert.Contains("@RenderUpgradeComposeSide(oldSide: false)", source, StringComparison.Ordinal);
        Assert.Contains("private RenderFragment RenderUpgradeComposeSide(bool oldSide) => builder =>", source, StringComparison.Ordinal);
        Assert.Contains("builder.AddContent(sequence++, text);", source, StringComparison.Ordinal);
        Assert.DoesNotContain("MarkupString", source, StringComparison.Ordinal);
        Assert.Contains("class=\"compose-diff-editor\"", source, StringComparison.Ordinal);
        Assert.Contains("field-sizing: content", css, StringComparison.Ordinal);
        Assert.Contains("white-space: pre-wrap", css, StringComparison.Ordinal);
        Assert.Contains("pointer-events: none", css, StringComparison.Ordinal);
        // RenderFragment 通过 RenderTreeBuilder 输出 span，不走 Razor 标记编译，不会自动带上
        // CSS 隔离作用域属性；必须用 ::deep 从带作用域的父容器向下选择，否则 display:block 与高亮失效。
        Assert.Contains(".compose-diff-view ::deep .compose-diff-line {", css, StringComparison.Ordinal);
        Assert.Contains(".compose-diff-old ::deep .compose-diff-line.is-changed {", css, StringComparison.Ordinal);
        Assert.Contains(".compose-diff-highlight ::deep .compose-diff-line {", css, StringComparison.Ordinal);
    }

    [Fact]
    public void OperationConfirmDialog_RendersPerNodeProgress() {
        var dialog = ReadWebFile("Components", "Operations", "OperationConfirmDialog.razor");

        Assert.Contains("public OperationProgress? Progress { get; set; }", dialog, StringComparison.Ordinal);
        Assert.Contains("role=\"progressbar\"", dialog, StringComparison.Ordinal);
        Assert.Contains("已完成 @Progress.FinishedCount / @Progress.TotalCount 个节点", dialog, StringComparison.Ordinal);
        Assert.Contains("@foreach (var step in Progress.Steps)", dialog, StringComparison.Ordinal);
        Assert.Contains("@StateLabel(step.State)", dialog, StringComparison.Ordinal);
        Assert.Contains("@step.NodeName", dialog, StringComparison.Ordinal);
        Assert.Contains("执行中 {progress.FinishedCount}/{progress.TotalCount}", dialog, StringComparison.Ordinal);
    }

    [Fact]
    public void AppStore_TaskProgress_TracksEverySubmittedTask_AndRendersLiveLog() {
        var store = ReadWebFile("Components", "Pages", "AppStore.razor");
        var progress = ReadWebFile("Components", "AppStore", "AppTaskProgress.razor");
        var app = ReadWebFile("Components", "App.razor");
        var script = File.ReadAllText(Path.Combine(
            TestRepository.Root, "src", "PanelFleet.Web", "wwwroot", "js", "task-log.js"));
        var service = File.ReadAllText(Path.Combine(
            TestRepository.Root, "src", "PanelFleet.Application", "AppStore", "AppStoreService.cs"));

        Assert.Contains("_activeTasks = AppTaskReferences.FromExecution(_execution);", store, StringComparison.Ordinal);
        Assert.Contains("@foreach (var task in _activeTasks)", store, StringComparison.Ordinal);
        Assert.Contains("NodeName=\"@task.NodeName\"", store, StringComparison.Ordinal);
        Assert.DoesNotContain("_activeTaskId", store, StringComparison.Ordinal);
        Assert.Contains("public Task<AppTaskLogPage> GetTaskLogAsync(", service, StringComparison.Ordinal);

        Assert.Contains("实时日志", progress, StringComparison.Ordinal);
        Assert.Contains("GetTaskLogAsync", progress, StringComparison.Ordinal);
        Assert.Contains("当前步骤", progress, StringComparison.Ordinal);
        Assert.Contains("role=\"progressbar\"", progress, StringComparison.Ordinal);
        Assert.Contains("task-log-line", progress, StringComparison.Ordinal);
        Assert.Contains("panelFleetTaskLog.scrollToBottom", progress, StringComparison.Ordinal);
        Assert.Contains("panelFleetTaskLog.scrollToBottom", script, StringComparison.Ordinal);
        Assert.Contains("src=\"js/task-log.js\"", app, StringComparison.Ordinal);
    }
}
