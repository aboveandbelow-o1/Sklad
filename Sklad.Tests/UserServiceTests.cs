using System.IO;
using sklad.Models;
using sklad.Services;

namespace sklad.Tests;

public class UserServiceTests : IDisposable
{
    private readonly TempDir _dir = new();

    public void Dispose() => _dir.Dispose();

    private UserService Create() => new(_dir.FullPath);

    [Fact]
    public void Constructor_FirstRun_CreatesDefaultAdministrator()
    {
        UserService service = Create();

        User? admin = service.Find("admin");

        Assert.NotNull(admin);
        Assert.Equal(Role.Administrator, admin!.Role);
    }

    [Fact]
    public void AddUser_ValidData_AddsUser()
    {
        UserService service = Create();

        string? error = service.AddUser("operator1", "pass1234", Role.Storekeeper);

        Assert.Null(error);
        Assert.NotNull(service.Find("operator1"));
    }

    [Fact]
    public void AddUser_DuplicateLogin_ReturnsError_CaseInsensitive()
    {
        UserService service = Create();

        string? error = service.AddUser("ADMIN", "pass1234", Role.Storekeeper);

        Assert.NotNull(error);
    }

    [Theory]
    [InlineData("ab")]          // надто короткий
    [InlineData("  ")]          // порожній
    [InlineData("two words")]   // містить пробіл
    public void AddUser_InvalidLogin_ReturnsError(string login)
    {
        UserService service = Create();

        Assert.NotNull(service.AddUser(login, "pass1234", Role.Storekeeper));
    }

    [Fact]
    public void AddUser_ShortPassword_ReturnsError()
    {
        UserService service = Create();

        Assert.NotNull(service.AddUser("operator1", "12345", Role.Storekeeper));
        Assert.Null(service.Find("operator1"));
    }

    [Fact]
    public void DeleteUser_LastAdministrator_ReturnsError()
    {
        UserService service = Create();

        Assert.NotNull(service.DeleteUser("admin"));
        Assert.NotNull(service.Find("admin"));
    }

    [Fact]
    public void DeleteUser_Storekeeper_RemovesUser()
    {
        UserService service = Create();
        service.AddUser("operator1", "pass1234", Role.Storekeeper);

        Assert.Null(service.DeleteUser("operator1"));
        Assert.Null(service.Find("operator1"));
    }

    [Fact]
    public void UpdateUser_ChangesRoleAndPassword()
    {
        UserService service = Create();
        service.AddUser("operator1", "pass1234", Role.Storekeeper);

        string? error = service.UpdateUser("operator1", Role.Administrator, "newpass99");

        Assert.Null(error);
        var auth = new AuthService(service);
        Assert.Null(auth.Authenticate("operator1", "pass1234"));
        Assert.Equal(Role.Administrator, auth.Authenticate("operator1", "newpass99")!.Role);
    }

    [Fact]
    public void UpdateUser_EmptyPassword_KeepsOldPassword()
    {
        UserService service = Create();
        service.AddUser("operator1", "pass1234", Role.Storekeeper);

        service.UpdateUser("operator1", Role.Storekeeper, "");

        Assert.NotNull(new AuthService(service).Authenticate("operator1", "pass1234"));
    }

    [Fact]
    public void UpdateUser_DemoteLastAdministrator_ReturnsError()
    {
        UserService service = Create();

        Assert.NotNull(service.UpdateUser("admin", Role.Storekeeper, null));
        Assert.Equal(Role.Administrator, service.Find("admin")!.Role);
    }

    [Fact]
    public void Data_IsPersistedBetweenInstances()
    {
        Create().AddUser("operator1", "pass1234", Role.Storekeeper);

        UserService second = Create();

        Assert.NotNull(second.Find("operator1"));
    }

    [Fact]
    public void UsersFile_DoesNotContainPlainPassword()
    {
        Create().AddUser("operator1", "SuperSecret77", Role.Storekeeper);

        string json = File.ReadAllText(Path.Combine(_dir.FullPath, "users.json"));

        Assert.DoesNotContain("SuperSecret77", json);
        Assert.DoesNotContain("admin123", json);
        Assert.Contains("PasswordHash", json);
    }

    [Fact]
    public void ExistingEmptyUsersFile_DoesNotRecreateAdmin()
    {
        File.WriteAllText(Path.Combine(_dir.FullPath, "users.json"), "[]");
        Assert.Throws<InvalidDataException>(() => Create());
    }

    [Fact]
    public void FailedSave_DoesNotChangeUsersInMemory()
    {
        UserService service = Create();
        Directory.CreateDirectory(Path.Combine(_dir.FullPath, "users.json.tmp"));
        Exception error = Record.Exception(() => service.AddUser("testuser", "pass1234", Role.Storekeeper))!;
        Assert.True(error is IOException or UnauthorizedAccessException);
        Assert.Null(service.Find("testuser"));
    }

    [Fact]
    public void SessionRoleReflectsSuccessfulUpdate()
    {
        UserService service = Create();
        service.AddUser("secondadmin", "pass1234", Role.Administrator);
        var session = new UserSession(service.Find("admin")!);
        Assert.Null(service.UpdateUser("admin", Role.Storekeeper, null));
        Assert.False(session.IsAdministrator);
    }
}
