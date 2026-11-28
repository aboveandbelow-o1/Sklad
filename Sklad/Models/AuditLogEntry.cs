using System.Globalization;
using System.Text.Json;

namespace sklad.Models;

// Один запис журналу для відображення в таблиці.
public class AuditLogEntry
{
    public DateTime Time { get; set; }
    public string User { get; set; } = "";
    public string Action { get; set; } = "";
    public string ObjectName { get; set; } = "";
    public string Result { get; set; } = "";
    public string Details { get; set; } = "";

    // Перетворює один JSON-рядок Serilog на запис таблиці.
    public static bool TryParse(string json, out AuditLogEntry? entry)
    {
        entry = null;
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return false;

            if (!DateTimeOffset.TryParse(Get(root, "@t"), CultureInfo.InvariantCulture,
                DateTimeStyles.None, out DateTimeOffset timestamp))
                return false;

            string details = Get(root, "Details");
            string error = Get(root, "@x");
            if (!string.IsNullOrWhiteSpace(error))
            {
                // У таблиці показуємо лише перший рядок помилки, без довгого стека.
                string errorMessage = error.Split('\n')[0].TrimEnd('\r');
                details = string.IsNullOrWhiteSpace(details)
                    ? errorMessage
                    : details + " | " + errorMessage;
            }

            entry = new AuditLogEntry
            {
                Time = timestamp.ToLocalTime().DateTime,
                User = Get(root, "UserName"),
                Action = Get(root, "Action"),
                ObjectName = Get(root, "ObjectName"),
                Result = Get(root, "Result"),
                Details = details
            };
            return true;
        }
        catch (JsonException)
        {
            // Незавершений або пошкоджений рядок не повинен ламати весь журнал.
            return false;
        }
    }

    private static string Get(JsonElement root, string property)
    {
        if (!root.TryGetProperty(property, out JsonElement value) ||
            value.ValueKind == JsonValueKind.Null)
            return "";

        return value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : value.ToString();
    }
}
