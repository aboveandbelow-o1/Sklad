using sklad.Models;
using sklad.Services;
using sklad.ViewModels;

namespace sklad.Tests;

public class LoginViewModelTests : IDisposable
{
    private readonly TempDir _dir = new();
    private readonly LoginViewModel _vm;

    public LoginViewModelTests()
    {
        _vm = new LoginViewModel(new AuthService(new UserService(_dir.FullPath)));
    }

    public void Dispose() => _dir.Dispose();

    [Fact]
    public void LoginCommand_CannotExecute_WhenFieldsAreEmpty()
    {
        Assert.False(_vm.LoginCommand.CanExecute(null));

        _vm.Login = "admin";
        Assert.False(_vm.LoginCommand.CanExecute(null));

        _vm.Password = "admin123";
        Assert.True(_vm.LoginCommand.CanExecute(null));
    }

    [Fact]
    public void LoginCommand_ValidCredentials_RaisesLoginSucceeded_WithSession()
    {
        UserSession? session = null;
        _vm.LoginSucceeded += s => session = s;
        _vm.Login = "admin";
        _vm.Password = "admin123";

        _vm.LoginCommand.Execute(null);

        Assert.NotNull(session);
        Assert.True(session!.IsAdministrator);
        Assert.False(_vm.HasError);
    }

    [Fact]
    public void LoginCommand_InvalidCredentials_SetsError_AndClearsPassword()
    {
        bool raised = false;
        _vm.LoginSucceeded += _ => raised = true;
        _vm.Login = "admin";
        _vm.Password = "wrong-password";

        _vm.LoginCommand.Execute(null);

        Assert.False(raised);
        Assert.True(_vm.HasError);
        Assert.Equal(string.Empty, _vm.Password);
    }

    [Fact]
    public void ErrorMessage_IsCleared_WhenUserStartsTypingAgain()
    {
        _vm.Login = "admin";
        _vm.Password = "wrong";
        _vm.LoginCommand.Execute(null);
        Assert.True(_vm.HasError);

        _vm.Password = "a";

        Assert.False(_vm.HasError);
    }
}

public class UserManagementViewModelTests : IDisposable
{
    private readonly TempDir _dir = new();
    private readonly UserService _service;
    private readonly FakeMessageService _messages = new();
    private readonly UserManagementViewModel _vm;

    public UserManagementViewModelTests()
    {
        _service = new UserService(_dir.FullPath);
        _service.AddUser("operator1", "pass1234", Role.Storekeeper);

        var session = new UserSession(_service.Find("admin")!);
        _vm = new UserManagementViewModel(session, _service, _messages);
    }

    public void Dispose() => _dir.Dispose();

    [Fact]
    public void Constructor_LoadsUsers_AndStartsInNewMode()
    {
        Assert.Equal(2, _vm.Users.Count);
        Assert.True(_vm.HasItems);
        Assert.True(_vm.IsNewMode);
    }

    [Fact]
    public void DeleteCommand_CannotExecute_WhenNothingSelected()
        => Assert.False(_vm.DeleteCommand.CanExecute(null));

    [Fact]
    public void DeleteCommand_WhenNotConfirmed_DoesNotDeleteUser()
    {
        _messages.ConfirmResult = false;
        _vm.SelectedUser = _vm.Users.First(u => u.Login == "operator1");

        _vm.DeleteCommand.Execute(null);

        Assert.Equal(1, _messages.ConfirmCalls);
        Assert.NotNull(_service.Find("operator1"));
    }

    [Fact]
    public void DeleteCommand_WhenConfirmed_DeletesUser()
    {
        _messages.ConfirmResult = true;
        _vm.SelectedUser = _vm.Users.First(u => u.Login == "operator1");

        _vm.DeleteCommand.Execute(null);

        Assert.Null(_service.Find("operator1"));
        Assert.Single(_vm.Users);
    }

    [Fact]
    public void DeleteCommand_OwnAccount_ShowsError_AndDoesNotAskConfirmation()
    {
        _vm.SelectedUser = _vm.Users.First(u => u.Login == "admin");

        _vm.DeleteCommand.Execute(null);

        Assert.Single(_messages.Errors);
        Assert.Equal(0, _messages.ConfirmCalls);
        Assert.NotNull(_service.Find("admin"));
    }

    [Fact]
    public void StorekeeperCannotCreateUsersEvenWhenCommandExecutedDirectly()
    {
        var worker = new UserSession(_service.Find("operator1")!);
        var vm = new UserManagementViewModel(worker, _service, _messages);
        vm.Login = "hacker";
        vm.Password = "pass1234";

        vm.SaveCommand.Execute(null);
        Assert.Null(_service.Find("hacker"));
    }

    [Fact]
    public void SaveCommand_NewUserWithShortPassword_ShowsError()
    {
        _vm.Login = "newuser";
        _vm.Password = "123";

        _vm.SaveCommand.Execute(null);

        Assert.Single(_messages.Errors);
        Assert.Null(_service.Find("newuser"));
    }

    [Fact]
    public void SaveCommand_NewUser_IsCreated_AndAppearsInList()
    {
        _vm.Login = "newuser";
        _vm.Password = "goodpass1";
        _vm.SelectedRole = Role.Storekeeper;

        _vm.SaveCommand.Execute(null);

        Assert.NotNull(_service.Find("newuser"));
        Assert.Contains(_vm.Users, u => u.Login == "newuser");
        Assert.Empty(_messages.Errors);
    }
}
