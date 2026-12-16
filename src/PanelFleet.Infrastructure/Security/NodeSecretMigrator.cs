using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PanelFleet.Application.Abstractions;
using PanelFleet.Application.Nodes;
using PanelFleet.Infrastructure.Persistence;

namespace PanelFleet.Infrastructure.Security;

/// <summary>
/// 启动时把当前仍能解密的旧版 DataProtection/DPAPI 节点密文迁移为 AES-256-GCM（v1）。
/// 无法解密的旧密文保持不动，由健康巡检/总览按节点降级，并让用户在编辑节点页重新录入。
/// </summary>
public sealed class NodeSecretMigrator {
    private readonly PanelFleetDbContext _dbContext;
    private readonly INodeSecretProtector _currentProtector;
    private readonly DataProtectionNodeSecretProtector _legacyProtector;
    private readonly ILogger<NodeSecretMigrator> _logger;

    public NodeSecretMigrator(
        PanelFleetDbContext dbContext,
        INodeSecretProtector currentProtector,
        DataProtectionNodeSecretProtector legacyProtector,
        ILogger<NodeSecretMigrator> logger) {
        _dbContext = dbContext;
        _currentProtector = currentProtector;
        _legacyProtector = legacyProtector;
        _logger = logger;
    }

    public async Task MigrateLegacySecretsAsync(CancellationToken cancellationToken = default) {
        var nodes = await _dbContext.Nodes.ToListAsync(cancellationToken).ConfigureAwait(false);
        var legacyNodes = nodes
            .Where(node => !node.ApiKeyProtected.StartsWith(AesGcmNodeSecretProtector.CipherPrefix, StringComparison.Ordinal))
            .ToList();
        if (legacyNodes.Count == 0) {
            return;
        }

        var migrated = 0;
        var failed = 0;
        foreach (var node in legacyNodes) {
            try {
                var apiKey = _legacyProtector.Unprotect(node.ApiKeyProtected);
                var protectedSecret = _currentProtector.Protect(apiKey);
                node.ApiKeyProtected = protectedSecret.CipherText;
                node.ApiKeyHint = protectedSecret.Hint;
                migrated++;
            } catch (Exception exception) when (NodeSecretErrors.IsUnreadable(exception)) {
                failed++;
            } catch (Exception exception) {
                failed++;
                _logger.LogWarning(
                    exception,
                    "节点「{NodeName}」旧格式 API Key 迁移失败，保留原密文。",
                    node.Name);
            }
        }

        if (migrated > 0) {
            await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            _logger.LogInformation("旧版 DPAPI 节点 API Key 已迁移到 AES-256-GCM：成功 {Migrated} 个。", migrated);
        }

        if (failed > 0) {
            _logger.LogWarning(
                "旧版 DPAPI 节点 API Key 无法自动迁移：{Failed} 个节点需要重新录入 API Key（本轮成功 {Migrated} 个）。",
                failed,
                migrated);
        }
    }
}
