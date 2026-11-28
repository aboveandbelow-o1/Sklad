using System.IO;
using sklad.Models;

namespace sklad.Services;

// Перевіряє й зберігає користувачів. Паролі записуються лише як хеш і сіль.
public class UserService
{
    public const int MinLoginLength = 3;
    public const int MinPasswordLength = 6;

    private readonly JsonStorageService<User> _storage;
    private readonly List<User> _users;

    public UserService(string? dataDirectory = null)
    {
        _storage = new JsonStorageService<User>("users.json", dataDirectory);
        bool firstRun = !_storage.Exists;
        _users = _storage.LoadData();

        // Стандартний адміністратор створюється лише якщо файлу ще ніколи не було.
        if (firstRun)
        {
            User administrator = CreateUser("admin", "admin123", Role.Administrator);
            _storage.SaveData(new[] { administrator });
            _users.Add(administrator);
            CreatedDefaultAdministrator = true;
            AuditLog.Record("Початковий адміністратор", "admin", "Успішно",
                "Змініть стандартний пароль після першого входу.");
        }
        else if (_users.Count == 0 || !_users.Any(u => u.Role == Role.Administrator))
        {
            throw new InvalidDataException("У файлі users.json немає адміністратора. " +
                "Автоматичне створення адміністратора заборонено.");
        }
    }

    public bool CreatedDefaultAdministrator { get; private set; }

    public IReadOnlyList<User> GetAll() => _users.ToList();

    public User? Find(string login) => _users.FirstOrDefault(u =>
        string.Equals(u.Login, login?.Trim(), StringComparison.OrdinalIgnoreCase));

    private static string? Reject(string action, string target, string error)
    {
        AuditLog.Record(action, target, "Відмовлено", error);
        return error;
    }

    public string? AddUser(string login, string password, Role role)
    {
        login = (login ?? "").Trim();
        if (login.Length < MinLoginLength) return Reject("Створення користувача", login, "Замалий логін.");
        if (login.Any(char.IsWhiteSpace)) return Reject("Створення користувача", login, "Логін містить пробіли.");
        if (Find(login) != null) return Reject("Створення користувача", login, "Логін уже існує.");
        if (!Enum.IsDefined(role)) return Reject("Створення користувача", login, "Невідома роль.");
        string? passwordError = ValidatePassword(password);
        if (passwordError != null) return Reject("Створення користувача", login, passwordError);

        User user = CreateUser(login, password, role);
        List<User> next = _users.ToList();
        next.Add(user);
        _storage.SaveData(next); // Спершу зберігаємо файл, потім змінюємо список у пам'яті.
        _users.Add(user);
        AuditLog.Record("Створення користувача", login, "Успішно", "Роль: " + role);
        return null;
    }

    // Порожній newPassword означає, що пароль залишається без змін.
    public string? UpdateUser(string login, Role role, string? newPassword)
    {
        User? user = Find(login);
        if (user == null) return Reject("Редагування користувача", login, "Не знайдено.");
        if (!Enum.IsDefined(role)) return Reject("Редагування користувача", login, "Невідома роль.");
        if (user.Role == Role.Administrator && role != Role.Administrator && CountAdministrators() == 1)
            return Reject("Редагування користувача", login, "Не можна змінити роль єдиного адміністратора.");

        string salt = user.Salt;
        string hash = user.PasswordHash;
        bool changePassword = !string.IsNullOrEmpty(newPassword);
        if (changePassword)
        {
            string? error = ValidatePassword(newPassword!);
            if (error != null) return Reject("Редагування користувача", login, error);
            salt = PasswordHasher.GenerateSalt();
            hash = PasswordHasher.Hash(newPassword!, salt);
        }

        List<User> next = _users.Select(u => u == user
            ? new User { Login = user.Login, Salt = salt, PasswordHash = hash, Role = role }
            : u).ToList();
        _storage.SaveData(next);
        // Зберігаємо старий об'єкт User, щоб поточна сесія бачила оновлену роль.
        user.Role = role;
        user.Salt = salt;
        user.PasswordHash = hash;
        AuditLog.Record("Редагування користувача", login, "Успішно",
            "Роль: " + role + "; пароль змінено: " + (changePassword ? "так" : "ні"));
        return null;
    }

    public string? DeleteUser(string login)
    {
        User? user = Find(login);
        if (user == null) return Reject("Видалення користувача", login, "Не знайдено.");
        if (user.Role == Role.Administrator && CountAdministrators() == 1)
            return Reject("Видалення користувача", login, "Не можна видалити єдиного адміністратора.");

        List<User> next = _users.Where(u => u != user).ToList();
        _storage.SaveData(next);
        _users.Remove(user);
        AuditLog.Record("Видалення користувача", login, "Успішно");
        return null;
    }

    private int CountAdministrators() => _users.Count(u => u.Role == Role.Administrator);

    private static string? ValidatePassword(string password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < MinPasswordLength)
            return $"Пароль має містити щонайменше {MinPasswordLength} символів.";
        return null;
    }

    private static User CreateUser(string login, string password, Role role)
    {
        string salt = PasswordHasher.GenerateSalt();
        return new User { Login = login, Salt = salt,
            PasswordHash = PasswordHasher.Hash(password, salt), Role = role };
    }
}
