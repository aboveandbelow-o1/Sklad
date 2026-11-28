using sklad.Models;

namespace sklad.Tests;

public class AuditLogEntryTests
{
    [Fact]
    public void TryParse_ReadsSerilogProperties()
    {
        string json = """
            {"@t":"2026-11-24T01:37:02.299+02:00","@mt":"Дія {Action}: {Result}","UserName":"admin","Action":"Вхід у систему","ObjectName":"Сесія","Result":"Успішно","Details":"Роль: Адміністратор"}
            """;

        Assert.True(AuditLogEntry.TryParse(json, out AuditLogEntry? entry));
        Assert.NotNull(entry);
        Assert.Equal("admin", entry.User);
        Assert.Equal("Вхід у систему", entry.Action);
        Assert.Equal("Сесія", entry.ObjectName);
        Assert.Equal("Успішно", entry.Result);
        Assert.Contains("Адміністратор", entry.Details);
    }

    [Fact]
    public void TryParse_InvalidJson_DoesNotThrow()
    {
        Assert.False(AuditLogEntry.TryParse("{invalid", out AuditLogEntry? entry));
        Assert.Null(entry);
    }

    [Fact]
    public void TryParse_WithoutTimestamp_ReturnsFalse()
    {
        Assert.False(AuditLogEntry.TryParse("{\"Action\":\"Вхід\"}", out AuditLogEntry? entry));
        Assert.Null(entry);
    }
}
