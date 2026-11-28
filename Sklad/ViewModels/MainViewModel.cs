using System.Windows.Input;
using sklad.Helpers;
using sklad.Models;
using sklad.Services;

namespace sklad.ViewModels;

// Головне вікно: меню (залежить від ролі) та область, у якій показується поточний розділ. Розділи Темірова А. В. (накладні, контрагенти, звіти) підключені так само, як каталог: команда, ViewModel і DataTemplate у MainWindow.xaml.
public class MainViewModel : ViewModelBase
{
    private readonly UserService _userService;
    private readonly ProductService _productService;
    private readonly IMessageService _messages;
    // Модуль складських операцій (Теміров А. В.)
    private readonly CounterpartyService _counterpartyService;
    private readonly InvoiceService _invoiceService;
    private readonly AccessControlService _access;
    private readonly IDialogService _dialogs;
    private ViewModelBase? _currentView;
    private string _selectedTheme = ThemeManager.CurrentTheme;

    public MainViewModel(UserSession session, UserService userService, ProductService productService, IMessageService messages,
        CounterpartyService counterpartyService, InvoiceService invoiceService, AccessControlService access, IDialogService dialogs)
    {
        Session = session ?? throw new ArgumentNullException(nameof(session));
        _userService = userService ?? throw new ArgumentNullException(nameof(userService));
        _productService = productService ?? throw new ArgumentNullException(nameof(productService));
        _messages = messages ?? throw new ArgumentNullException(nameof(messages));
        _counterpartyService = counterpartyService ?? throw new ArgumentNullException(nameof(counterpartyService));
        _invoiceService = invoiceService ?? throw new ArgumentNullException(nameof(invoiceService));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));

        ShowCatalogCommand = new RelayCommand(() => ShowCatalog());
        ShowAnalyticsCommand = new RelayCommand(() => ShowAnalytics());
        ShowUsersCommand = new RelayCommand(() => ShowUsers(), () => IsAdministrator);
        ShowLogsCommand = new RelayCommand(() => ShowLogs(), () => IsAdministrator);
        LogoutCommand = new RelayCommand(() => LogoutRequested?.Invoke());
        ShowInvoicesCommand = new RelayCommand(() => ShowInvoices(),
            () => _access.HasPermission(Session, Permission.ViewInvoices));
        ShowCounterpartiesCommand = new RelayCommand(() => ShowCounterparties(),
            () => _access.HasPermission(Session, Permission.ViewCounterparties));
        ShowReportsCommand = new RelayCommand(() => ShowReports(),
            () => _access.HasPermission(Session, Permission.ViewReports));

        ShowCatalog();
    }

    public event Action? LogoutRequested;

    public UserSession Session { get; }

    public string CurrentUserText => $"{Session.User.Login} ({Session.User.RoleDisplay})";

    public bool IsAdministrator => Session.IsAdministrator;

    // Список палітр для бокового меню.
    public IReadOnlyList<string> AvailableThemes => ThemeManager.AvailableThemes;

    // Оформлення змінюється одразу після вибору кольору.
    public string SelectedTheme
    {
        get => _selectedTheme;
        set
        {
            if (!ThemeManager.IsSupportedTheme(value)) return;
            if (SetProperty(ref _selectedTheme, value))
                ThemeManager.ApplyTheme(value);
        }
    }


    public ViewModelBase? CurrentView
    {
        get => _currentView;
        private set => SetProperty(ref _currentView, value);
    }

    public ICommand ShowCatalogCommand { get; }
    public ICommand ShowAnalyticsCommand { get; }
    public ICommand ShowUsersCommand { get; }
    public ICommand ShowLogsCommand { get; }
    public ICommand LogoutCommand { get; }
    public ICommand ShowInvoicesCommand { get; }
    public ICommand ShowCounterpartiesCommand { get; }
    public ICommand ShowReportsCommand { get; }

    private void ShowCatalog()
    {
        CurrentView = new ProductCatalogViewModel(Session, _productService, _messages);
    }

    private void ShowAnalytics()
    {
        CurrentView = new WarehouseAnalyticsViewModel(_productService);
    }

    private void ShowUsers()
    {
        if (!IsAdministrator)
        {
            AuditLog.Record("Перегляд розділу", "Користувачі", "Відмовлено", "Немає прав адміністратора.");
            return;
        }
        CurrentView = new UserManagementViewModel(Session, _userService, _messages);
    }

    private void ShowLogs()
    {
        if (!IsAdministrator)
        {
            AuditLog.Record("Перегляд розділу", "Журнал подій", "Відмовлено", "Немає прав адміністратора.");
            return;
        }
        CurrentView = new AuditLogViewModel(Session, _messages);
    }

    // ---------- Розділи складських операцій (Теміров А. В.) ----------

    private void ShowInvoices()
    {
        if (!_access.Demand(Session, Permission.ViewInvoices, "Перегляд розділу", "Накладні")) return;
        CurrentView = new InvoiceManagementViewModel(Session, _invoiceService, _productService,
            _counterpartyService, _access, _messages, _dialogs);
    }

    private void ShowCounterparties()
    {
        if (!_access.Demand(Session, Permission.ViewCounterparties, "Перегляд розділу", "Контрагенти")) return;
        CurrentView = new CounterpartyViewModel(Session, _counterpartyService, _invoiceService, _access, _messages);
    }

    private void ShowReports()
    {
        if (!_access.Demand(Session, Permission.ViewReports, "Перегляд розділу", "Звіти")) return;
        CurrentView = new ReportsViewModel(Session, _productService, _invoiceService, _access, _messages, _dialogs);
    }
}
