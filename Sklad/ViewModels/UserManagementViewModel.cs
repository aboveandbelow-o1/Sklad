using System.IO;
using System.Collections.ObjectModel;
using System.Windows.Input;
using sklad.Helpers;
using sklad.Models;
using sklad.Services;

namespace sklad.ViewModels;

// Пункт випадного списку ролей: значення + підпис українською.
public class RoleOption
{
    public RoleOption(Role value, string title)
    {
        Value = value;
        Title = title;
    }

    public Role Value { get; }
    public string Title { get; }
}

// Керування користувачами (доступно лише адміністратору).
public class UserManagementViewModel : ViewModelBase
{
    private readonly UserSession _session;
    private readonly UserService _userService;
    private readonly IMessageService _messages;

    private User? _selectedUser;
    private string _login = string.Empty;
    private string _password = string.Empty;
    private Role _selectedRole = Role.Storekeeper;
    private string _statusText = string.Empty;

    public UserManagementViewModel(UserSession session, UserService userService, IMessageService messages)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _userService = userService ?? throw new ArgumentNullException(nameof(userService));
        _messages = messages ?? throw new ArgumentNullException(nameof(messages));

        Roles = new[]
        {
            new RoleOption(Role.Administrator, "Адміністратор"),
            new RoleOption(Role.Storekeeper, "Комірник")
        };

        Users.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(HasItems));
            OnPropertyChanged(nameof(IsEmpty));
        };

        SaveCommand = new RelayCommand(() => Save(), () => _session.IsAdministrator);
        NewCommand = new RelayCommand(() => StartNew(), () => _session.IsAdministrator);
        DeleteCommand = new RelayCommand(() => Delete(), () => _session.IsAdministrator && SelectedUser != null);

        Reload();
    }

    public ObservableCollection<User> Users { get; } = new();

    public IReadOnlyList<RoleOption> Roles { get; }

    public bool HasItems => Users.Count > 0;
    public bool IsEmpty => Users.Count == 0;

    public User? SelectedUser
    {
        get => _selectedUser;
        set
        {
            if (SetProperty(ref _selectedUser, value))
            {
                FillForm();
                OnPropertyChanged(nameof(IsNewMode));
                OnPropertyChanged(nameof(FormTitle));
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    // true — створюємо нового користувача; false — редагуємо вибраного.
    public bool IsNewMode => SelectedUser == null;

    public string FormTitle => IsNewMode ? "Новий користувач" : "Редагування користувача";

    public string PasswordHint => IsNewMode
        ? $"Мінімум {UserService.MinPasswordLength} символів"
        : "Залиште порожнім, щоб не змінювати пароль";

    public string Login
    {
        get => _login;
        set => SetProperty(ref _login, value);
    }

    public string Password
    {
        get => _password;
        set => SetProperty(ref _password, value);
    }

    public Role SelectedRole
    {
        get => _selectedRole;
        set => SetProperty(ref _selectedRole, value);
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public ICommand SaveCommand { get; }
    public ICommand NewCommand { get; }
    public ICommand DeleteCommand { get; }

    private void Reload()
    {
        SelectedUser = null;
        Users.Clear();
        foreach (User user in _userService.GetAll().OrderBy(u => u.Login))
            Users.Add(user);
    }

    private void FillForm()
    {
        if (_selectedUser == null)
        {
            ClearForm();
        }
        else
        {
            Login = _selectedUser.Login;
            Password = string.Empty;
            SelectedRole = _selectedUser.Role;
        }
        OnPropertyChanged(nameof(PasswordHint));
    }

    private void ClearForm()
    {
        Login = string.Empty;
        Password = string.Empty;
        SelectedRole = Role.Storekeeper;
        OnPropertyChanged(nameof(PasswordHint));
    }

    private void StartNew()
    {
        if (!CheckPermission("Відкриття форми користувача")) return;
        SelectedUser = null;
        ClearForm();
        StatusText = string.Empty;
    }

    private void Save()
    {
        if (!CheckPermission("Збереження користувача")) return;
        bool isNew = SelectedUser == null;
        string login = isNew ? Login.Trim() : SelectedUser!.Login;
        if (!isNew && string.Equals(login, _session.User.Login, StringComparison.OrdinalIgnoreCase)
            && SelectedRole != _session.User.Role)
        {
            AuditLog.Record("Редагування власної ролі", login, "Відмовлено");
            _messages.ShowError("Не можна змінити власну роль під час поточної сесії.");
            return;
        }

        string? error;
        try
        {
            error = isNew
                ? _userService.AddUser(Login, Password, SelectedRole)
                : _userService.UpdateUser(SelectedUser!.Login, SelectedRole, Password);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AuditLog.Record("Збереження користувача", login, "Помилка", ex.Message, exception: ex);
            _messages.ShowError("Помилка збереження: " + ex.Message);
            return;
        }

        if (error != null)
        {
            _messages.ShowError(error);
            return;
        }

        Reload();
        ClearForm();
        StatusText = isNew ? $"Користувача «{login}» створено." : $"Зміни користувача «{login}» збережено.";
    }

    private void Delete()
    {
        if (!CheckPermission("Видалення користувача") || SelectedUser == null) return;

        string login = SelectedUser.Login;

        if (string.Equals(login, _session.User.Login, StringComparison.OrdinalIgnoreCase))
        {
            AuditLog.Record("Видалення користувача", login, "Відмовлено", "Спроба видалення власного облікового запису.");
            _messages.ShowError("Не можна видалити власний обліковий запис, під яким ви зараз увійшли.");
            return;
        }

        if (!_messages.Confirm($"Видалити користувача «{login}»?"))
        {
            return;
        }

        string? error;
        try { error = _userService.DeleteUser(login); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AuditLog.Record("Видалення користувача", login, "Помилка", ex.Message, exception: ex);
            _messages.ShowError("Помилка збереження: " + ex.Message);
            return;
        }
        if (error != null)
        {
            _messages.ShowError(error);
            return;
        }

        Reload();
        ClearForm();
        StatusText = $"Користувача «{login}» видалено.";
    }
    private bool CheckPermission(string action)
    {
        if (_session.IsAdministrator) return true;
        AuditLog.Record(action, "Користувачі", "Відмовлено", "Немає прав адміністратора.");
        _messages.ShowError("Доступ заборонено.");
        return false;
    }
}
