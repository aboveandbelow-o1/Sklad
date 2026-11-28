using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace sklad.Services;

// Завантажує та зберігає списки об'єктів у JSON.
public class JsonStorageService<T>
{
    private static readonly object FileLock = new();
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly string _filePath;

    public JsonStorageService(string fileName, string? directory = null)
    {
        string dir = directory ?? StoragePaths.DataDirectory;
        Directory.CreateDirectory(dir);
        _filePath = Path.Combine(dir, fileName);
    }

    public string FilePath => _filePath;
    public bool Exists => File.Exists(_filePath);

    public List<T> LoadData()
    {
        lock (FileLock)
        {
            if (!File.Exists(_filePath)) return new List<T>();

            try
            {
                string json = File.ReadAllText(_filePath);
                List<T> items = JsonSerializer.Deserialize<List<T>>(json, Options)
                    ?? throw new JsonException("Кореневий елемент JSON не повинен бути null.");
                return items;
            }
            catch (JsonException ex)
            {
                // Зберігаємо пошкоджений файл; не перезаписуємо його порожніми даними.
                File.Copy(_filePath, _filePath + ".bak", overwrite: true);
                AuditLog.Record("Читання JSON", Path.GetFileName(_filePath), "Помилка",
                    "Пошкоджений JSON. Створено резервну копію.", exception: ex);
                throw new InvalidDataException("Не вдалося прочитати " + Path.GetFileName(_filePath) +
                    ". Резервна копія: " + _filePath + ".bak", ex);
            }
        }
    }

    public void SaveData(IEnumerable<T> items)
    {
        lock (FileLock)
        {
            string json = JsonSerializer.Serialize(items, Options);
            string tempPath = _filePath + ".tmp";
            try
            {
                File.WriteAllText(tempPath, json);
                File.Move(tempPath, _filePath, overwrite: true);
            }
            catch (Exception ex)
            {
                // Після збою залишаємо попередній JSON та прибираємо тимчасовий файл.
                try { if (File.Exists(tempPath)) File.Delete(tempPath); }
                catch (IOException) { }
                AuditLog.Record("Запис JSON", Path.GetFileName(_filePath), "Помилка",
                    ex.Message, exception: ex);
                throw;
            }
        }
    }
}
