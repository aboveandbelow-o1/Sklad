using System.Globalization;
using System.IO;
using System.Text;
using Serilog.Core;
using Serilog.Events;

namespace sklad.Services;

// Записує події Serilog у таблицю CSV; щодня створюється окремий файл.
public class CsvAuditSink : ILogEventSink
{
    private readonly string _directory;
    private readonly object _fileLock = new();
    private static readonly Encoding Utf8 = new UTF8Encoding(false);

    public CsvAuditSink(string directory)
    {
        _directory = directory;
        Directory.CreateDirectory(directory);
        foreach (string file in Directory.GetFiles(directory, "audit-*.csv"))
        {
            if (File.GetLastWriteTime(file) < DateTime.Now.AddDays(-90))
                File.Delete(file);
        }
    }

    public void Emit(LogEvent logEvent)
    {
        string day = logEvent.Timestamp.LocalDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string path = Path.Combine(_directory, "audit-" + day + ".csv");
        string[] fields =
        {
            logEvent.Timestamp.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss.fff zzz", CultureInfo.InvariantCulture),
            logEvent.Level.ToString(),
            Get(logEvent, "UserName"),
            Get(logEvent, "SessionId"),
            Get(logEvent, "Action"),
            Get(logEvent, "ObjectName"),
            Get(logEvent, "Result"),
            Get(logEvent, "Details"),
            logEvent.Exception?.Message ?? string.Empty
        };
        string line = string.Join(";", fields.Select(Escape)) + Environment.NewLine;
        lock (_fileLock)
        {
            Directory.CreateDirectory(_directory);
            if (!File.Exists(path) || new FileInfo(path).Length == 0)
                File.AppendAllText(path,
                    "ДатаЧас;Рівень;Користувач;Сесія;Дія;Об'єкт;Результат;Деталі;Помилка" + Environment.NewLine,
                    Utf8);
            File.AppendAllText(path, line, Utf8);
        }
    }

    private static string Get(LogEvent e, string property)
    {
        if (!e.Properties.TryGetValue(property, out LogEventPropertyValue? value)) return string.Empty;
        return value is ScalarValue scalar ? Convert.ToString(scalar.Value, CultureInfo.InvariantCulture) ?? "" : value.ToString();
    }

    private static string Escape(string value)
    {
        // Excel не повинен виконувати формули, введені як назва товару чи логін.
        string trimmed = value.TrimStart();
        if (trimmed.Length > 0 && "=+-@".Contains(trimmed[0])) value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"").Replace("\r", " ").Replace("\n", " ") + "\"";
    }
}
