using sklad.Services;

namespace sklad.Tests;

public class PasswordHasherTests
{
    [Fact]
    public void Hash_SamePasswordAndSalt_GivesSameHash()
    {
        string h1 = PasswordHasher.Hash("secret1", "salt");
        string h2 = PasswordHasher.Hash("secret1", "salt");

        Assert.Equal(h1, h2);
    }

    [Fact]
    public void Hash_DifferentSalt_GivesDifferentHash()
    {
        string h1 = PasswordHasher.Hash("secret1", "salt-A");
        string h2 = PasswordHasher.Hash("secret1", "salt-B");

        Assert.NotEqual(h1, h2);
    }

    [Fact]
    public void Hash_IsSha256HexOf64Chars_AndDoesNotContainPassword()
    {
        string hash = PasswordHasher.Hash("secret1", "salt");

        Assert.Equal(64, hash.Length);
        Assert.DoesNotContain("secret1", hash);
    }

    [Fact]
    public void Verify_CorrectPassword_ReturnsTrue()
    {
        string salt = PasswordHasher.GenerateSalt();
        string hash = PasswordHasher.Hash("pass123", salt);

        Assert.True(PasswordHasher.Verify("pass123", salt, hash));
    }

    [Fact]
    public void Verify_WrongPassword_ReturnsFalse()
    {
        string salt = PasswordHasher.GenerateSalt();
        string hash = PasswordHasher.Hash("pass123", salt);

        Assert.False(PasswordHasher.Verify("pass124", salt, hash));
    }

    [Fact]
    public void GenerateSalt_ReturnsDifferentValuesEachTime()
    {
        Assert.NotEqual(PasswordHasher.GenerateSalt(), PasswordHasher.GenerateSalt());
    }
}
