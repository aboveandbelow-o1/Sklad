namespace sklad.Services;

// Абстракція діалогових повідомлень. ViewModel не викликає MessageBox напряму — завдяки цьому її можна тестувати без UI (у тестах підставляється фейкова реалізація).
public interface IMessageService
{
    void ShowError(string message);
    void ShowInfo(string message);

    // Запитує підтвердження дії (Так/Ні). Повертає true, якщо користувач підтвердив.
    bool Confirm(string message);
}
