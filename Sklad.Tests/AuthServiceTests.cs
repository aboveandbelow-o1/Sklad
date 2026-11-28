using sklad.Models;
using sklad.Services;

namespace sklad.Tests;

public class AuthServiceTests : IDisposable
{
    private readonly TempDir _dir = new();
    private readonly AuthService _auth;

    public AuthServiceTests()
    {
        _auth = new AuthService(new UserService(_dir.FullPath));
    }

    public void Dispose() => _dir.Dispose();

    [Fact]
    public void Authenticate_CorrectCredentials_ReturnsUser()
    {
        User? user = _auth.Authenticate("admin", "admin123");

        Assert.NotNull(user);
        Assert.Equal(Role.Administrator, user!.Role);
    }

    [Fact]
    public void Authenticate_WrongPassword_ReturnsNull()
        => Assert.Null(_auth.Authenticate("admin", "wrong"));

    [Fact]
    public void Authenticate_UnknownLogin_ReturnsNull()
        => Assert.Null(_auth.Authenticate("nobody", "admin123"));

    [Fact]
    public void Authenticate_LoginIsCaseInsensitive()
        => Assert.NotNull(_auth.Authenticate("ADMIN", "admin123"));

    [Theory]
    [InlineData("", "admin123")]
    [InlineData("admin", "")]
    [InlineData("   ", "   ")]
    public void Authenticate_EmptyFields_ReturnsNull(string login, string password)
        => Assert.Null(_auth.Authenticate(login, password));

    [Fact]
    public void Authenticate_PasswordIsCaseSensitive()
        => Assert.Null(_auth.Authenticate("admin", "ADMIN123"));
}
