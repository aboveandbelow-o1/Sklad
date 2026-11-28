using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

namespace sklad.Services;

// Усі важливі дії надходять до одного журналу Serilog (TXT, JSON, CSV).
public static class AuditLog
{
    private static readonly object Sync = new();
    private static string _user = "Система";
    private static string _sessionId = "-";

    public static string DirectoryPath => StoragePaths.LogDirectory;

    public static void Initialize()
    {
        string directory = DirectoryPath;
        System.IO.Directory.CreateDirectory(directory);

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(
                System.IO.Path.Combine(directory, "audit-.txt"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 90,
                shared: true,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] " +
                                "Користувач={UserName} Сесія={SessionId} Дія={Action} " +
                                "Об'єкт={ObjectName} Результат={Result} Деталі={Details}{NewLine}{Exception}")
            .WriteTo.File(
                new CompactJsonFormatter(),
                System.IO.Path.Combine(directory, "audit-.json"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 90,
                shared: true)
            .WriteTo.Sink(new CsvAuditSink(directory))
            .CreateLogger();
    }

    public static void StartSession(UserSession session)
    {
        lock (Sync)
        {
            _user = session.User.Login;
            _sessionId = session.SessionId;
        }
        Record("Вхід у систему", "Сесія", "Успішно", "Роль: " + session.User.RoleDisplay);
    }

    public static void EndSession(string description)
    {
        Record("Вихід із системи", "Сесія", "Успішно", description);
        lock (Sync)
        {
            _user = "Система";
            _sessionId = "-";
        }
    }

    // Відсікає технічні й звичайні дії, навіть якщо хтось знову додасть їх виклики.
    // Відмови в доступі та помилки зберігаються, щоб було видно підозрілі спроби.
    public static bool ShouldRecord(string action, string result)
    {
        if (result == "Скасовано") return false;
        if (result == "Помилка") return true;
        if (result == "Відмовлено" && action != "Перевірка форми товару") return true;

        if (action == "Пошук товарів" || action == "Фільтрація товарів" ||
            action == "Скидання фільтрів" || action == "Оновлення журналу" ||
            action == "Відкриття форми" || action == "Перевірка форми товару")
            return false;

        if (action == "Перегляд розділу" && result == "Успішно") return false;
        if ((action == "Читання JSON" || action == "Запис JSON") && result == "Успішно")
            return false;

        return true;
    }

    public static void Record(string action, string objectName, string result,
        string details = "", string? userName = null, Exception? exception = null)
    {
        if (!ShouldRecord(action, result)) return;
        string currentUser;
        string currentSession;
        lock (Sync)
        {
            currentUser = _user;
            currentSession = _sessionId;
        }
        static string Safe(string value) => (value ?? "").Replace('\r', ' ').Replace('\n', ' ');
        var logger = Log.ForContext("UserName", Safe(userName ?? currentUser))
            .ForContext("SessionId", currentSession)
            .ForContext("Action", Safe(action))
            .ForContext("ObjectName", Safe(objectName))
            .ForContext("Result", Safe(result))
            .ForContext("Details", Safe(details));

        if (exception != null) logger.Error(exception, "Помилка дії {Action}", action);
        else if (result == "Відмовлено" || result == "Помилка") logger.Warning("Дія {Action}: {Result}", action, result);
        else logger.Information("Дія {Action}: {Result}", action, result);
    }

    public static void Close() => Log.CloseAndFlush();
}
