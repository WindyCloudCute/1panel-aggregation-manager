using PanelFleet.Client;
using PanelFleet.Client.Dto.AppStore;

namespace PanelFleet.Application.AppStore;

/// <summary>升级前实时读取已安装应用配置得到的 Compose 安全检查结果。</summary>
public sealed record AppComposeCheckResult(AppComposeStatus Status, string? FailureDetail) {
    public bool IsSafeToUpgrade => Status == AppComposeStatus.MatchesTemplate;
}

/// <summary>
/// 1Panel 默认升级会用目标版本模板重渲染 Compose，仅保留少量运行字段；
/// 因此未显式传入 <c>dockerCompose</c> 时必须在提交升级前检查是否会覆盖用户自定义内容。
/// </summary>
public static class AppUpgradeComposeGuard {
    public static async Task<AppComposeCheckResult> InspectAsync(
        IPanelClient client,
        long installId,
        CancellationToken cancellationToken) {
        ArgumentNullException.ThrowIfNull(client);

        var result = await client
            .GetAsync<InstalledAppConfigDto>(AppStoreRoutes.InstalledParams(installId), cancellationToken)
            .ConfigureAwait(false);

        if (!result.IsSuccess || result.Data is null) {
            return new AppComposeCheckResult(
                AppComposeStatus.Unavailable,
                result.Error?.Message ?? "1Panel 未返回已安装应用配置。");
        }

        return new AppComposeCheckResult(
            AppComposeInspector.Compare(result.Data.DockerCompose, result.Data.RawCompose),
            null);
    }

    /// <summary>给执行结果/界面显示的阻止原因；未显式允许覆盖时调用。</summary>
    public static string DescribeBlocked(string displayName, AppComposeCheckResult check) => check.Status switch {
        AppComposeStatus.Customized =>
            $"检测到「{displayName}」的 Docker Compose 已自定义，继续升级会覆盖这些修改。"
            + "请确认风险并勾选“允许覆盖自定义 Compose”后重试。",
        AppComposeStatus.Unavailable when !string.IsNullOrWhiteSpace(check.FailureDetail) =>
            $"无法确认「{displayName}」的 Docker Compose 是否自定义（{check.FailureDetail}）。"
            + "为避免误覆盖已阻止升级；确认风险并勾选“允许覆盖自定义 Compose”后可继续。",
        AppComposeStatus.Unavailable =>
            $"无法确认「{displayName}」的 Docker Compose 是否自定义（1Panel 未返回升级模板或内容无法解析）。"
            + "为避免误覆盖已阻止升级；确认风险并勾选“允许覆盖自定义 Compose”后可继续。",
        _ => string.Empty
    };
}
