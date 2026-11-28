using System.IO;
using System.Windows;
using System.Windows.Media;

namespace sklad.Services;

// Кольорові теми програми. Замінюємо спільні ресурси кольорів,
// тому відкриті вікна оновлюються без перезапуску.
public static class ThemeManager
{
    private sealed record Palette(
        string Main, string Sidebar, string Nav, string Hover,
        string Panel, string Border, string RowOdd, string Header,
        string Selected, string Divider, string Hint, string Caption,
        string Label, string Badge, string BadgeText, string Heading,
        string Muted, string Secondary);

    private static readonly Dictionary<string, Palette> Palettes = new()
    {
        ["Морська хвиля"] = new(
            "#087E86", "#172D40", "#274258", "#345A6F",
            "#EFF4F6", "#D7E2E8", "#F5F9FA", "#E7F0F3",
            "#D5EDF0", "#3D5B6D", "#91B2BD", "#A4C1CA",
            "#8DADB9", "#E7F1F2", "#28636C", "#263E50",
            "#6E808B", "#687989"),
        ["Океан"] = new(
            "#286ABD", "#142D4E", "#22466D", "#315B89",
            "#F1F5FB", "#D4E0EF", "#F4F8FD", "#E4EDF9",
            "#D8E8FF", "#446380", "#AAC4DB", "#B8CBDE",
            "#91B0D0", "#E5F0FD", "#27588D", "#243E5E",
            "#71859C", "#697E97"),
        ["Смарагд"] = new(
            "#187B61", "#123F35", "#235749", "#307360",
            "#F1F8F4", "#D3E7DD", "#F4FAF6", "#E4F2E9",
            "#D5F0E1", "#426A5B", "#B0D4C4", "#B5D8C8",
            "#9BCABA", "#E3F4EB", "#266C55", "#244A3B",
            "#718E80", "#647D71"),
        ["Аметист"] = new(
            "#7653AE", "#302343", "#46345E", "#61477D",
            "#F7F3FA", "#E4D9EE", "#FBF7FD", "#EFE6F5",
            "#EADCF6", "#655276", "#CCBBDD", "#CEBFDE",
            "#BCAAD3", "#F1EAF8", "#644388", "#493559",
            "#9684A4", "#857493"),
        ["Бордо"] = new(
            "#A04464", "#402334", "#5A3446", "#784358",
            "#FBF4F6", "#EBD9E0", "#FDF7F9", "#F5E7ED",
            "#F6DCE7", "#785367", "#E0BDCB", "#DDBBC9",
            "#D8ABBD", "#F8E8EE", "#88415D", "#5B3346",
            "#A08792", "#96717E"),
        ["Графіт"] = new(
            "#506477", "#222C36", "#354656", "#4D6174",
            "#F2F4F6", "#D9E0E5", "#F7F8F9", "#E9EEF2",
            "#DDE7EF", "#4F6070", "#B2C2CD", "#BAC7D0",
            "#A6B6C2", "#E9EEF3", "#455D73", "#344454",
            "#7B8A96", "#73818B")
    };

    public static IReadOnlyList<string> AvailableThemes { get; } =
        Array.AsReadOnly(new[] { "Морська хвиля", "Океан", "Смарагд", "Аметист", "Бордо", "Графіт" });

    public static string CurrentTheme { get; private set; } = "Морська хвиля";

    public static bool IsSupportedTheme(string? name) =>
        name != null && Palettes.ContainsKey(name);

    // Налаштування зберігаємо поруч з іншими робочими даними користувача,
    // але окремо від журналів Serilog.
    private static string ThemeFile => Path.Combine(StoragePaths.DataDirectory, "theme.txt");

    public static void Initialize()
    {
        string theme = CurrentTheme;
        try
        {
            if (File.Exists(ThemeFile))
                theme = File.ReadAllText(ThemeFile).Trim();
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        if (!IsSupportedTheme(theme))
            theme = "Морська хвиля";
        ApplyTheme(theme, save: false);
    }

    // Замінюємо ресурси кольорів, щоб усі елементи з DynamicResource
    // оновилися одразу, навіть якщо старі пензлі були заморожені WPF.
    public static void ApplyTheme(string name, bool save = true)
    {
        if (!Palettes.TryGetValue(name, out var p)) return;

        SetColor("PrimaryBrush", p.Main);
        SetColor("AccentBrush", p.Main);
        SetColor("SidebarBrush", p.Sidebar);
        SetColor("SidebarButtonBrush", p.Nav);
        SetColor("SidebarHoverBrush", p.Hover);
        SetColor("PanelBrush", p.Panel);
        SetColor("BorderBrushLight", p.Border);
        SetColor("RowOddBrush", p.RowOdd);
        SetColor("TableHeaderBrush", p.Header);
        SetColor("RowSelectedBrush", p.Selected);
        SetColor("SidebarRuleBrush", p.Divider);
        SetColor("SidebarHintBrush", p.Hint);
        SetColor("SidebarCaptionBrush", p.Caption);
        SetColor("SidebarLabelBrush", p.Label);
        SetColor("HeaderBadgeBrush", p.Badge);
        SetColor("HeaderBadgeTextBrush", p.BadgeText);
        SetColor("HeadingBrush", p.Heading);
        SetColor("FieldLabelBrush", p.Heading);
        SetColor("MutedTextBrush", p.Muted);
        SetColor("WorkspaceHintBrush", p.Muted);
        SetColor("SecondaryBrush", p.Secondary);
        CurrentTheme = name;

        if (!save) return;
        try
        {
            Directory.CreateDirectory(StoragePaths.DataDirectory);
            File.WriteAllText(ThemeFile, name);
        }
        catch (IOException) { } // Тема працює, навіть якщо записати вибір не вдалося.
        catch (UnauthorizedAccessException) { }
    }

    private static void SetColor(string key, string hex)
    {
        // У стилях WPF може заморозити SolidColorBrush, тому його колір
        // не можна просто змінити через brush.Color.
        // Заміна ресурсу разом із DynamicResource оновлює відкриті вікна.
        Application? app = Application.Current;
        if (app == null)
            return;

        Color color = (Color)ColorConverter.ConvertFromString(hex);
        app.Resources[key] = new SolidColorBrush(color);
    }
}
