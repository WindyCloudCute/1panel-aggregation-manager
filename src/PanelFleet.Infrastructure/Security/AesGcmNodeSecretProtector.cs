using System.Security.Cryptography;
using System.Text;
using PanelFleet.Application.Abstractions;

namespace PanelFleet.Infrastructure.Security;

/// <summary>
/// 使用应用自持的 256 位随机主密钥以 AES-256-GCM 保护节点 API Key。
/// 密文带 v1: 前缀，每次加密使用随机 nonce；主密钥只从环境变量读取，应用不会自动生成。
/// </summary>
public sealed class AesGcmNodeSecretProtector : INodeSecretProtector, IDisposable {
    public const string CipherPrefix = "v1:";
    public const int MasterKeyBytes = 32;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private static readonly byte[] AssociatedData = Encoding.UTF8.GetBytes("PanelFleet.NodeApiKeys.aesgcm.v1");
    private readonly byte[] _key;

    public AesGcmNodeSecretProtector(ReadOnlyMemory<byte> masterKey) {
        if (masterKey.Length != MasterKeyBytes) {
            throw new ArgumentException($"节点 API Key 主密钥必须为 {MasterKeyBytes} 字节。", nameof(masterKey));
        }

        _key = masterKey.ToArray();
    }

    /// <summary>解析 <c>PanelFleet__MasterKey</c>：手动生成的 64 位十六进制字符串（openssl rand -hex 32）。</summary>
    public static byte[] ParseMasterKey(string? value) {
        if (string.IsNullOrWhiteSpace(value)) {
            throw new FormatException(
                "未配置节点 API Key 主密钥（PanelFleet__MasterKey）。请手动生成：openssl rand -hex 32，并仅通过环境变量注入；应用不会自动生成主密钥。");
        }

        var text = value.Trim();
        if (text.Length != MasterKeyBytes * 2) {
            throw new FormatException(
                $"节点 API Key 主密钥格式无效（PanelFleet__MasterKey）：必须为 {MasterKeyBytes * 2} 位十六进制字符串。请用 openssl rand -hex 32 手动生成。");
        }

        byte[] key;
        try {
            key = Convert.FromHexString(text);
        } catch (FormatException exception) {
            throw new FormatException(
                $"节点 API Key 主密钥格式无效（PanelFleet__MasterKey）：必须为 {MasterKeyBytes * 2} 位十六进制字符串。请用 openssl rand -hex 32 手动生成。",
                exception);
        }

        if (key.All(static value => value == 0)) {
            throw new FormatException("节点 API Key 主密钥格式无效（PanelFleet__MasterKey）：不能使用全 0 密钥，请用 openssl rand -hex 32 手动生成。");
        }

        return key;
    }

    public ProtectedSecret Protect(string apiKey) {
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);

        var plaintext = Encoding.UTF8.GetBytes(apiKey);
        var payload = new byte[NonceSize + plaintext.Length + TagSize];
        var nonce = payload.AsSpan(0, NonceSize);
        var ciphertext = payload.AsSpan(NonceSize, plaintext.Length);
        var tag = payload.AsSpan(NonceSize + plaintext.Length, TagSize);
        RandomNumberGenerator.Fill(nonce);

        using (var aes = new AesGcm(_key, TagSize)) {
            aes.Encrypt(nonce, plaintext, ciphertext, tag, AssociatedData);
        }

        var hint = apiKey.Length >= 4 ? apiKey[^4..] : "••••";
        return new ProtectedSecret(CipherPrefix + Convert.ToBase64String(payload), hint);
    }

    public string Unprotect(string cipherText) {
        if (string.IsNullOrWhiteSpace(cipherText)) {
            throw new CryptographicException("节点 API Key 密文为空或格式无效。");
        }

        if (!cipherText.StartsWith(CipherPrefix, StringComparison.Ordinal)) {
            throw new CryptographicException("节点 API Key 密文不是受支持的 v1 AES-GCM 格式。");
        }

        byte[] payload;
        try {
            payload = Convert.FromBase64String(cipherText[CipherPrefix.Length..]);
        } catch (FormatException exception) {
            throw new CryptographicException("节点 API Key 密文格式无效。", exception);
        }

        if (payload.Length <= NonceSize + TagSize) {
            throw new CryptographicException("节点 API Key 密文格式无效。");
        }

        var plaintext = new byte[payload.Length - NonceSize - TagSize];
        try {
            using var aes = new AesGcm(_key, TagSize);
            aes.Decrypt(
                payload.AsSpan(0, NonceSize),
                payload.AsSpan(NonceSize, plaintext.Length),
                payload.AsSpan(NonceSize + plaintext.Length, TagSize),
                plaintext,
                AssociatedData);
        } catch (CryptographicException exception) {
            throw new CryptographicException("节点 API Key 无法解密（主密钥不匹配或密文已损坏）。", exception);
        }

        return Encoding.UTF8.GetString(plaintext);
    }

    public void Dispose() {
        CryptographicOperations.ZeroMemory(_key);
    }
}
