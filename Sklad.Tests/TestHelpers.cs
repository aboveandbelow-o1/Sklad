using System.IO;
using sklad.Services;

namespace sklad.Tests;

// Тимчасова папка для JSON-файлів: кожен тест працює у власній папці й прибирає за собою.
public sealed class TempDir : IDisposable
{
    public TempDir()
    {
        FullPath = Path.Combine(Path.GetTempPath(), "sklad_tests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(FullPath);
    }

    public string FullPath { get; }

    public void Dispose()
    {
        try { Directory.Delete(FullPath, recursive: true); }
        catch (IOException) { /* не критично для тестів */ }
    }
}

// Фейкова реалізація діалогів: запам'ятовує помилки й повертає наперед задану відповідь на Confirm.
public class FakeMessageService : IMessageService
{
    public bool ConfirmResult { get; set; } = true;
    public List<string> Errors { get; } = new();
    public int ConfirmCalls { get; private set; }

    public void ShowError(string message) => Errors.Add(message);
    public void ShowInfo(string message) { }

    public bool Confirm(string message)
    {
        ConfirmCalls++;
        return ConfirmResult;
    }
}
