using System.Globalization;
using System.Windows;
using System.Windows.Markup;
using sklad.Services;
using sklad.ViewModels;

namespace sklad;

public partial class App : Application
{
    private UserService _userService = null!;
    private ProductService _productService = null!;
    private AuthService _authService = null!;
    private IMessageService _messages = null!;
    // Модуль складських операцій (Теміров А. В.)
    private CounterpartyService _counterpartyService = null!;
    private InvoiceService _invoiceService = null!;
    private AccessControlService _accessControl = null!;
    private IDialogService _dialogs = null!;
    private UserSession? _activeSession;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        try
        {
            AuditLog.Initialize();
            // Логуємо неочікувані помилки інтерфейсу, щоб вони не зникали без сліду.
            DispatcherUnhandledException += (_, args) =>
            {
                AuditLog.Record("Неочікувана помилка WPF", "Склад", "Помилка",
                    args.Exception.Message, exception: args.Exception);
                MessageBox.Show("Помилка програми: " + args.Exception.Message,
                    "Склад", MessageBoxButton.OK, MessageBoxImage.Error);
                args.Handled = true;
                Shutdown();
            };
            AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            {
                if (args.ExceptionObject is Exception exception)
                    AuditLog.Record("Неочікувана системна помилка", "Склад", "Помилка",
                        exception.Message, exception: exception);
            };
            AuditLog.Record("Запуск програми", "Склад", "Успішно", "Версія курсової роботи.");
            StoragePaths.MigrateOldData();
            // Завантажуємо кольорову тему до відкриття першого вікна.
            ThemeManager.Initialize();
            FrameworkElement.LanguageProperty.OverrideMetadata(
                typeof(FrameworkElement),
                new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(CultureInfo.CurrentCulture.IetfLanguageTag)));

            _userService = new UserService();
            _productService = new ProductService();
            _authService = new AuthService(_userService);
            _messages = new MessageService();
            // Один спільний ProductService передається і каталогу, і накладним.
            _accessControl = new AccessControlService();
            _counterpartyService = new CounterpartyService();
            _invoiceService = new InvoiceService(_productService, _counterpartyService, _accessControl);
            _dialogs = new DialogService();
            ShowLogin();
            if (_userService.CreatedDefaultAdministrator)
                _messages.ShowInfo("Перший запуск. Створено адміністратора admin / admin123. " +
                    "Після входу відкрийте 'Користувачі', виберіть admin і змініть пароль.");
        }
        catch (Exception ex)
        {
            AuditLog.Record("Запуск програми", "Склад", "Помилка", ex.Message, exception: ex);
            MessageBox.Show("Не вдалося запустити програму:\n" + ex.Message,
                "Склад — помилка", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
        }
    }

    private void ShowLogin()
    {
        var viewModel = new LoginViewModel(_authService);
        var loginWindow = new Views.LoginWindow { DataContext = viewModel };
        bool authenticated = false;

        viewModel.LoginSucceeded += session =>
        {
            authenticated = true;
            _activeSession = session;
            AuditLog.StartSession(session);
            OpenMainWindow(session);
            loginWindow.Close();
        };

        loginWindow.Closed += (_, _) =>
        {
            if (!authenticated) Shutdown();
        };
        loginWindow.Show();
    }

    private void OpenMainWindow(UserSession session)
    {
        var viewModel = new MainViewModel(session, _userService, _productService, _messages,
            _counterpartyService, _invoiceService, _accessControl, _dialogs);
        var window = new Views.MainWindow { DataContext = viewModel };
        bool logout = false;

        viewModel.LogoutRequested += () =>
        {
            logout = true;
            window.Close();
        };

        window.Closed += (_, _) =>
        {
            if (logout)
            {
                AuditLog.EndSession("Натиснуто кнопку виходу.");
                _activeSession = null;
                ShowLogin();
            }
            else Shutdown();
        };

        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_activeSession != null)
        {
            AuditLog.EndSession("Закрито вікно або завершено програму.");
            _activeSession = null;
        }
        AuditLog.Record("Завершення програми", "Склад", "Успішно");
        AuditLog.Close();
        base.OnExit(e);
    }
}
