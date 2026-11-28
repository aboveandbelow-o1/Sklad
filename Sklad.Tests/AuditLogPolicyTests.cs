using sklad.Services;

namespace sklad.Tests;

public class AuditLogPolicyTests
{
    [Theory]
    [InlineData("Пошук товарів", "Успішно")]
    [InlineData("Фільтрація товарів", "Успішно")]
    [InlineData("Скидання фільтрів", "Успішно")]
    [InlineData("Перегляд розділу", "Успішно")]
    [InlineData("Оновлення журналу", "Успішно")]
    [InlineData("Відкриття форми", "Успішно")]
    [InlineData("Перевірка форми товару", "Відмовлено")]
    [InlineData("Читання JSON", "Успішно")]
    [InlineData("Запис JSON", "Успішно")]
    [InlineData("Видалення товару", "Скасовано")]
    public void RoutineEventsAreNotLogged(string action, string result)
    {
        Assert.False(AuditLog.ShouldRecord(action, result));
    }

    [Theory]
    [InlineData("Вхід у систему", "Успішно")]
    [InlineData("Спроба входу", "Відмовлено")]
    [InlineData("Вихід із системи", "Успішно")]
    [InlineData("Створення товару", "Успішно")]
    [InlineData("Редагування товару", "Успішно")]
    [InlineData("Видалення товару", "Успішно")]
    [InlineData("Зміна залишку", "Успішно")]
    [InlineData("Створення категорії", "Успішно")]
    [InlineData("Створення користувача", "Успішно")]
    [InlineData("Редагування користувача", "Успішно")]
    [InlineData("Видалення користувача", "Успішно")]
    [InlineData("Перегляд розділу", "Відмовлено")]
    [InlineData("Запис JSON", "Помилка")]
    [InlineData("Читання журналу", "Помилка")]
    [InlineData("Перегляд розділу", "Відмовлено")]
    [InlineData("Неочікувана помилка WPF", "Помилка")]
    public void SecurityAndDataChangesAreLogged(string action, string result)
    {
        Assert.True(AuditLog.ShouldRecord(action, result));
    }
}
