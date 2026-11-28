using System.Text.Json.Serialization;

namespace sklad.Models;

public class User
{
    public string Login { get; set; } = string.Empty;

    // SHA-256 від (сіль + пароль), у вигляді hex-рядка. Пароль відкритим текстом не зберігається.
    public string PasswordHash { get; set; } = string.Empty;

    // Випадкова сіль, унікальна для кожного користувача (Base64).
    public string Salt { get; set; } = string.Empty;

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public Role Role { get; set; } = Role.Storekeeper;

    [JsonIgnore]
    public string RoleDisplay => Role == Role.Administrator ? "Адміністратор" : "Комірник";
}
