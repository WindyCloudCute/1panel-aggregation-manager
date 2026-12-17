using System.Security.Cryptography;
using PanelFleet.Infrastructure.Security;

namespace PanelFleet.Client.UnitTests;

public sealed class AesGcmNodeSecretProtectorTests {
    [Fact]
    public void Protect_RoundTrips_MasksAndUsesRandomNonce() {
        using var protector = new AesGcmNodeSecretProtector(RandomNumberGenerator.GetBytes(32));

        var first = protector.Protect("test-api-key-1234");
        var second = protector.Protect("test-api-key-1234");

        Assert.StartsWith(AesGcmNodeSecretProtector.CipherPrefix, first.CipherText, StringComparison.Ordinal);
        Assert.NotEqual("test-api-key-1234", first.CipherText);
        Assert.NotEqual(first.CipherText, second.CipherText);
        Assert.Equal("1234", first.Hint);
        Assert.Equal("test-api-key-1234", protector.Unprotect(first.CipherText));
        Assert.Equal("test-api-key-1234", protector.Unprotect(second.CipherText));
    }

    [Fact]
    public void Protect_ShortKeyUsesMaskedHint() {
        using var protector = new AesGcmNodeSecretProtector(RandomNumberGenerator.GetBytes(32));

        var secret = protector.Protect("abc");

        Assert.Equal("••••", secret.Hint);
        Assert.Equal("abc", protector.Unprotect(secret.CipherText));
    }

    [Fact]
    public void Unprotect_WithDifferentMasterKey_Throws() {
        var key = RandomNumberGenerator.GetBytes(32);
        var wrongKey = key.ToArray();
        wrongKey[0] ^= 0xFF;
        using var protector = new AesGcmNodeSecretProtector(key);
        using var other = new AesGcmNodeSecretProtector(wrongKey);
        var secret = protector.Protect("test-api-key-1234");

        Assert.Throws<CryptographicException>(() => other.Unprotect(secret.CipherText));
    }

    [Fact]
    public void Unprotect_TamperedCiphertext_Throws() {
        using var protector = new AesGcmNodeSecretProtector(RandomNumberGenerator.GetBytes(32));
        var secret = protector.Protect("test-api-key-1234");
        var payload = Convert.FromBase64String(secret.CipherText[AesGcmNodeSecretProtector.CipherPrefix.Length..]);
        payload[12] ^= 0x01;
        var tampered = AesGcmNodeSecretProtector.CipherPrefix + Convert.ToBase64String(payload);

        Assert.Throws<CryptographicException>(() => protector.Unprotect(tampered));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-base64")]
    [InlineData("v1:")]
    [InlineData("v1:AAAA")]
    public void Unprotect_MalformedCiphertext_ThrowsCryptographicException(string cipherText) {
        using var protector = new AesGcmNodeSecretProtector(RandomNumberGenerator.GetBytes(32));

        Assert.Throws<CryptographicException>(() => protector.Unprotect(cipherText));
    }

    [Fact]
    public void Unprotect_LegacyDataProtectionCiphertext_IsRejected() {
        using var protector = new AesGcmNodeSecretProtector(RandomNumberGenerator.GetBytes(32));
        var legacyLike = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));

        Assert.Throws<CryptographicException>(() => protector.Unprotect(legacyLike));
    }

    [Fact]
    public void ParseMasterKey_AcceptsGeneratedHexWithSurroundingWhitespace() {
        var key = RandomNumberGenerator.GetBytes(32);
        var text = "  " + Convert.ToHexString(key) + Environment.NewLine;

        var parsed = AesGcmNodeSecretProtector.ParseMasterKey(text);

        Assert.Equal(key, parsed);
    }

    [Fact]
    public void ParseMasterKey_RejectsMissingMalformedAndAllZeroValues() {
        Assert.Throws<FormatException>(() => AesGcmNodeSecretProtector.ParseMasterKey(null));
        Assert.Throws<FormatException>(() => AesGcmNodeSecretProtector.ParseMasterKey(""));
        Assert.Throws<FormatException>(() => AesGcmNodeSecretProtector.ParseMasterKey("   "));
        Assert.Throws<FormatException>(() => AesGcmNodeSecretProtector.ParseMasterKey("abc"));
        Assert.Throws<FormatException>(() => AesGcmNodeSecretProtector.ParseMasterKey(new string('z', 64)));
        Assert.Throws<FormatException>(() => AesGcmNodeSecretProtector.ParseMasterKey(new string('0', 64)));
    }
}
