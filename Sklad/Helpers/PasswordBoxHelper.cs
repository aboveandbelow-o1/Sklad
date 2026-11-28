using System.Windows;
using System.Windows.Controls;

namespace sklad.Helpers;

// PasswordBox.Password не є DependencyProperty, тому напряму прив'язати його до ViewModel не можна. Цей допоміжний клас додає приєднану властивість BoundPassword, яку вже можна прив'язувати.
public static class PasswordBoxHelper
{
    public static readonly DependencyProperty BoundPasswordProperty =
        DependencyProperty.RegisterAttached(
            "BoundPassword", typeof(string), typeof(PasswordBoxHelper),
            new PropertyMetadata(string.Empty, OnBoundPasswordChanged));

    public static readonly DependencyProperty AttachProperty =
        DependencyProperty.RegisterAttached(
            "Attach", typeof(bool), typeof(PasswordBoxHelper),
            new PropertyMetadata(false, OnAttachChanged));

    private static bool _isUpdating;

    public static string GetBoundPassword(DependencyObject d) => (string)d.GetValue(BoundPasswordProperty);
    public static void SetBoundPassword(DependencyObject d, string value) => d.SetValue(BoundPasswordProperty, value);

    public static bool GetAttach(DependencyObject d) => (bool)d.GetValue(AttachProperty);
    public static void SetAttach(DependencyObject d, bool value) => d.SetValue(AttachProperty, value);

    private static void OnAttachChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not PasswordBox box) return;

        if ((bool)e.OldValue) box.PasswordChanged -= OnPasswordChanged;
        if ((bool)e.NewValue) box.PasswordChanged += OnPasswordChanged;
    }

    // ViewModel -> PasswordBox (наприклад, ViewModel очищає поле пароля)
    private static void OnBoundPasswordChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not PasswordBox box || _isUpdating) return;

        string newValue = e.NewValue as string ?? string.Empty;
        if (box.Password != newValue)
            box.Password = newValue;
    }

    // PasswordBox -> ViewModel (користувач вводить пароль)
    private static void OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        var box = (PasswordBox)sender;
        _isUpdating = true;
        SetBoundPassword(box, box.Password);
        _isUpdating = false;
    }
}
