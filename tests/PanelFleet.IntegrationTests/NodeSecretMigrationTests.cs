using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PanelFleet.Application.Abstractions;
using PanelFleet.Infrastructure.Persistence;
using PanelFleet.Infrastructure.Persistence.Entities;
using PanelFleet.Infrastructure.Security;

namespace PanelFleet.IntegrationTests;

public sealed class NodeSecretMigrationTests {
    [Fact]
    public async Task LegacySecrets_AreMigratedToV1_AndUnreadableLegacyIsKept() {
        using var factory = new PanelFleetWebApplicationFactory();
        var legacy = factory.Services.GetRequiredService<DataProtectionNodeSecretProtector>();
        var legacyCipher = legacy.Protect("legacy-api-key-1234").CipherText;
        var brokenLegacyCipher = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        var now = DateTime.UtcNow.ToString("O");

        using (var scope = factory.Services.CreateScope()) {
            var db = scope.ServiceProvider.GetRequiredService<PanelFleetDbContext>();
            db.Nodes.AddRange(
                new NodeEntity {
                    Id = Guid.NewGuid().ToString("D"),
                    Name = "legacy-valid-node",
                    BaseUrl = "https://legacy-valid-node.example.test",
                    ApiKeyProtected = legacyCipher,
                    ApiKeyHint = "1234",
                    CreatedAt = now,
                    UpdatedAt = now
                },
                new NodeEntity {
                    Id = Guid.NewGuid().ToString("D"),
                    Name = "legacy-broken-node",
                    BaseUrl = "https://legacy-broken-node.example.test",
                    ApiKeyProtected = brokenLegacyCipher,
                    ApiKeyHint = "9999",
                    CreatedAt = now,
                    UpdatedAt = now
                });
            await db.SaveChangesAsync();
        }

        using (var scope = factory.Services.CreateScope()) {
            var migrator = scope.ServiceProvider.GetRequiredService<NodeSecretMigrator>();
            await migrator.MigrateLegacySecretsAsync();
        }

        using (var scope = factory.Services.CreateScope()) {
            var db = scope.ServiceProvider.GetRequiredService<PanelFleetDbContext>();
            var protector = scope.ServiceProvider.GetRequiredService<INodeSecretProtector>();
            var valid = await db.Nodes.AsNoTracking().SingleAsync(node => node.Name == "legacy-valid-node");
            var broken = await db.Nodes.AsNoTracking().SingleAsync(node => node.Name == "legacy-broken-node");

            Assert.StartsWith(AesGcmNodeSecretProtector.CipherPrefix, valid.ApiKeyProtected, StringComparison.Ordinal);
            Assert.Equal("1234", valid.ApiKeyHint);
            Assert.Equal("legacy-api-key-1234", protector.Unprotect(valid.ApiKeyProtected));
            Assert.Equal(brokenLegacyCipher, broken.ApiKeyProtected);
            Assert.Equal("9999", broken.ApiKeyHint);
        }
    }
}
