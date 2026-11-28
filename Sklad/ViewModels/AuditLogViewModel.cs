using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using System.Windows.Input;
using sklad.Helpers;
using sklad.Models;
using sklad.Services;

namespace sklad.ViewModels;

// Показує останні важливі події у вигляді таблиці для адміністратора.
public class AuditLogViewModel : ViewModelBase
{
    private const int MaxEntries = 300;
    private readonly UserSession _session;
    private readonly IMessageService _messages;
    private string _status = "";

    public AuditLogViewModel(UserSession session, IMessageService messages)
    {
        _session = session;
        _messages = messages;
        RefreshCommand = new RelayCommand(Refresh, () => _session.IsAdministrator);
        Refresh();
    }

    public ObservableCollection<AuditLogEntry> Entries { get; } = new();
    public ICommand RefreshCommand { get; }
    public string Folder => AuditLog.DirectoryPath;

    public string Status
    {
        get => _status;
        private set => SetProperty(ref _status, value);
    }

    private void Refresh()
    {
        if (!_session.IsAdministrator)
        {
            AuditLog.Record("Перегляд журналу", "Журнал подій", "Відмовлено");
            _messages.ShowError("Для перегляду журналу потрібні права адміністратора.");
            return;
        }

        try
        {
            Directory.CreateDirectory(Folder);
            string[] files = Directory.GetFiles(Folder, "audit-*.json")
                .OrderByDescending(file => file, StringComparer.Ordinal).ToArray();

            // Беремо не більше 300 останніх подій, починаючи з найновіших.
            List<AuditLogEntry> recent = new();
            int skipped = 0;
            foreach (string file in files)
            {
                if (recent.Count >= MaxEntries) break;

                List<string> lines = ReadRecentLines(file, MaxEntries * 2);
                for (int i = lines.Count - 1; i >= 0 && recent.Count < MaxEntries; i--)
                {
                    if (AuditLogEntry.TryParse(lines[i], out AuditLogEntry? entry) && entry != null)
                        recent.Add(entry);
                    else
                        skipped++;
                }
            }

            Entries.Clear();
            foreach (AuditLogEntry entry in recent)
                Entries.Add(entry);

            Status = Entries.Count == 0
                ? "Журнал поки порожній."
                : $"Показано {Entries.Count} останніх подій";
            if (skipped > 0)
                Status += $" (пропущено пошкоджених записів: {skipped})";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AuditLog.Record("Читання журналу", "Журнал подій", "Помилка", ex.Message, exception: ex);
            _messages.ShowError("Не вдалося відкрити журнал: " + ex.Message);
        }
    }

    // Читаємо тільки кінець файла, щоб великі журнали не сповільнювали програму.
    private static List<string> ReadRecentLines(string file, int count)
    {
        const int maxBytes = 1024 * 1024;
        using FileStream stream = new(file, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete);
        long start = Math.Max(0, stream.Length - maxBytes);
        stream.Seek(start, SeekOrigin.Begin);
        using StreamReader reader = new(stream, Encoding.UTF8);

        // Якщо читання почалося посеред рядка, пропускаємо його залишок.
        if (start > 0) reader.ReadLine();

        Queue<string> lines = new();
        string? line;
        while ((line = reader.ReadLine()) != null)
        {
            lines.Enqueue(line);
            if (lines.Count > count) lines.Dequeue();
        }
        return lines.ToList();
    }
}
