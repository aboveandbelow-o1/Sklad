using System.Windows.Input;
using sklad.Helpers;
using sklad.Services;

namespace sklad.ViewModels;

public class LoginViewModel : ViewModelBase
{
    private readonly AuthService _authService;
    private string _login = string.Empty;
    private string _password = string.Empty;
    private string _errorMessage = string.Empty;

    public LoginViewModel(AuthService authService)
    {
        _authService = authService ?? throw new ArgumentNullException(nameof(authService));

        // Кнопка «Увійти» активна лише тоді, коли обидва поля заповнені.
        LoginCommand = new RelayCommand(
            () => TryLogin(),
            () => !string.IsNullOrWhiteSpace(Login) && !string.IsNullOrEmpty(Password));
    }

    // Виникає після успішного входу. Підписник (App) відкриває головне вікно.
    public event Action<UserSession>? LoginSucceeded;

    public string Login
    {
        get => _login;
        set
        {
            if (SetProperty(ref _login, value))
                ErrorMessage = string.Empty;
        }
    }

    public string Password
    {
        get => _password;
        set
        {
            if (SetProperty(ref _password, value))
                ErrorMessage = string.Empty;
        }
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (SetProperty(ref _errorMessage, value))
                OnPropertyChanged(nameof(HasError));
        }
    }

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    public ICommand LoginCommand { get; }

    private void TryLogin()
    {
        var user = _authService.Authenticate(Login, Password);

        if (user == null)
        {
            AuditLog.Record("Спроба входу", "Авторизація", "Відмовлено",
                "Невірний логін або пароль.", userName: Login.Trim());
            // Навмисно не уточнюємо, що саме невірне — логін чи пароль.
            Password = string.Empty;                    // очищаємо поле пароля (це також скидає старе повідомлення)
            ErrorMessage = "Невірний логін або пароль.";
            return;
        }

        Password = string.Empty; // Не залишаємо пароль у ViewModel після входу.
        LoginSucceeded?.Invoke(new UserSession(user));
    }
}
