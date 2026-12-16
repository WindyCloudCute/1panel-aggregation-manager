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
    public void AppStore_ComposeGuard_RequiresExplicitOverwritePermission() {
        var source = ReadWebFile("Components", "Pages", "AppStore.razor");

        Assert.Contains("允许覆盖自定义 Compose", source, StringComparison.Ordinal);
        Assert.Contains("_upgradeAllowComposeOverwrite", source, StringComparison.Ordinal);
        Assert.Contains("AppComposeInspector.Compare(config.DockerCompose, config.RawCompose)", source, StringComparison.Ordinal);
        Assert.Contains("AppUpgradeComposeGuard.DescribeBlocked", source, StringComparison.Ordinal);
        Assert.Contains("[\"allowComposeOverwrite\"] = _upgradeAllowComposeOverwrite", source, StringComparison.Ordinal);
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
}
