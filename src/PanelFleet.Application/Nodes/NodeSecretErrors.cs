using PanelFleet.Application.Abstractions;
using PanelFleet.Application.Models;
using PanelFleet.Application.Overview;
using PanelFleet.Domain.Model;

namespace PanelFleet.Application.Nodes;

/// <summary>节点 API Key 无法解密（主密钥不匹配、密文损坏或旧系统密钥环失效）时的统一提示与判定。</summary>
public static class NodeSecretErrors {
    public const string UnreadableMessage =
        "API Key 无法解密（主密钥可能不匹配、已变更，或密文已损坏）。请点击「编辑节点」重新录入 API Key。";

    public static bool IsUnreadable(Exception exception) =>
        exception is System.Security.Cryptography.CryptographicException or FormatException;

    public static PanelError CreatePanelError(string nodeName) =>
        new(PanelErrorKind.Protocol, $"[{nodeName}] {UnreadableMessage}");

    public static bool IsUnreadableError(PanelError? error) =>
        error?.Message.Contains(UnreadableMessage, StringComparison.Ordinal) == true;

    /// <summary>
    /// 构造调用 1Panel 所需的节点描述。密钥不可读时转换为携带友好错误的
    /// <see cref="PanelCallException"/>，由并发聚合或上层按节点隔离，不泄露异常栈。
    /// </summary>
    public static NodeDescriptor CreateDescriptor(NodeRecord record, INodeSecretProtector protector) {
        try {
            return new NodeDescriptor(
                record.Id,
                record.Name,
                record.BaseUrl,
                protector.Unprotect(record.ApiKeyProtected),
                record.AuthMode,
                record.TlsPolicy,
                ClockOffset: record.ClockOffsetSeconds is { } seconds ? TimeSpan.FromSeconds(seconds) : TimeSpan.Zero);
        } catch (Exception exception) when (IsUnreadable(exception)) {
            throw new PanelCallException(CreatePanelError(record.Name));
        }
    }
}
