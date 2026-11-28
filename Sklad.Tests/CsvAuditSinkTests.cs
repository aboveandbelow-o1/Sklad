using System.IO;
using Serilog;
using sklad.Services;

namespace sklad.Tests;

public class CsvAuditSinkTests : IDisposable
{
    private readonly TempDir _dir = new();
    public void Dispose() => _dir.Dispose();

    [Fact]
    public void Emit_WritesHeaderTimestampAndEscapedFields()
    {
        using var logger = new LoggerConfiguration()
            .WriteTo.Sink(new CsvAuditSink(_dir.FullPath))
            .CreateLogger();
        logger.ForContext("UserName", "admin")
            .ForContext("Action", "Створення товару")
            .ForContext("ObjectName", "=SUM(1;1)")
            .ForContext("Result", "Успішно")
            .Information("Перевірка");

        string[] files = Directory.GetFiles(_dir.FullPath, "audit-*.csv");
        Assert.Single(files);
        string content = File.ReadAllText(files[0]);
        Assert.Contains("ДатаЧас", content);
        Assert.Contains("admin", content);
        Assert.Contains("'=SUM(1;1)", content);
        Assert.Contains("Створення товару", content);
    }
}
