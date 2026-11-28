using System.Windows;

namespace sklad.Services;

public class MessageService : IMessageService
{
    public void ShowError(string message)
        => MessageBox.Show(message, "Помилка", MessageBoxButton.OK, MessageBoxImage.Warning);

    public void ShowInfo(string message)
        => MessageBox.Show(message, "Склад", MessageBoxButton.OK, MessageBoxImage.Information);

    public bool Confirm(string message)
        => MessageBox.Show(message, "Підтвердження", MessageBoxButton.YesNo, MessageBoxImage.Question)
           == MessageBoxResult.Yes;
}
