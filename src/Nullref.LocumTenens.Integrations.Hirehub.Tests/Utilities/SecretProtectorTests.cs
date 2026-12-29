using Nullref.LocumTenens.Infrastructure;

namespace Nullref.LocumTenens.Integrations.Hirehub.Tests.Utilities;

public class SecretProtectorTests
{
    private const string Key = "a-signing-key-that-is-long-enough-for-tests-0123456789";

    [Fact]
    public void Unprotect_RoundTripsWhatProtectWrote()
    {
        // Arrange
        var protector = new SecretProtector(Key);

        // Act
        var result = protector.Unprotect(protector.Protect("hh_live_abcdef123456"));

        // Assert
        Assert.Equal("hh_live_abcdef123456", result);
    }

    [Fact]
    public void Protect_DoesNotContainThePlainText_AndDiffersEveryCall()
    {
        // Arrange
        var protector = new SecretProtector(Key);

        // Act
        var first = protector.Protect("hh_live_abcdef123456");
        var second = protector.Protect("hh_live_abcdef123456");

        // Assert
        Assert.DoesNotContain("abcdef", first);
        Assert.NotEqual(first, second);
    }

    [Fact]
    public void Unprotect_ValueFromAnotherKey_IsNullNotAnException()
    {
        // Arrange
        var value = new SecretProtector(Key).Protect("secret-value");

        // Act
        var result = new SecretProtector(Key + "-rotated").Unprotect(value);

        // Assert
        Assert.Null(result);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not base64 at all!")]
    [InlineData("AAAA")]
    public void Unprotect_GarbageInput_IsNull(string garbage)
        => Assert.Null(new SecretProtector(Key).Unprotect(garbage));

    [Fact]
    public void Unprotect_TamperedCipherText_IsNull()
    {
        // Arrange
        var protector = new SecretProtector(Key);
        var bytes = Convert.FromBase64String(protector.Protect("secret-value"));
        bytes[^1] ^= 0x01;

        // Act
        var result = protector.Unprotect(Convert.ToBase64String(bytes));

        // Assert
        Assert.Null(result);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_BlankKey_Throws(string key)
        => Assert.Throws<ArgumentException>(() => new SecretProtector(key));
}
