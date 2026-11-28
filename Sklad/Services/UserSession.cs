using sklad.Models;

namespace sklad.Services;

// Дані користувача, який увійшов у програму.
public class UserSession
{
    public UserSession(User user)
    {
        User = user ?? throw new ArgumentNullException(nameof(user));
        SessionId = Guid.NewGuid().ToString("N")[..12];
    }

    public User User { get; }
    public string SessionId { get; }
    public DateTime StartedAt { get; } = DateTime.Now;
    public bool IsAdministrator => User.Role == Role.Administrator;
}
