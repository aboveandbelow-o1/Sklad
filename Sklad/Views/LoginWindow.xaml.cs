using System.Windows;

namespace sklad.Views;

public partial class LoginWindow : Window
{
    public LoginWindow()
    {
        InitializeComponent();
    }

    // Суто «візуальна» дія — закрити вікно; бізнес-логіки тут немає, тому в code-behind це допустимо.
    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}
