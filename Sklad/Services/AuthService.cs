using sklad.Models;

namespace sklad.Services;

// Автентифікація: зіставлення введених логіна й пароля зі збереженими даними.
public class AuthService
{
    private readonly UserService _users;

    public AuthService(UserService users)
    {
        _users = users ?? throw new ArgumentNullException(nameof(users));
    }

    // Користувач, якщо дані вірні; інакше null.
    public User? Authenticate(string login, string password)
    {
        if (string.IsNullOrWhiteSpace(login) || string.IsNullOrEmpty(password))
            return null;

        User? user = _users.Find(login);
        if (user == null)
            return null;

        return PasswordHasher.Verify(password, user.Salt, user.PasswordHash) ? user : null;
    }
}
