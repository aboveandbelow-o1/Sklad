using sklad.Services;

namespace sklad.Tests;

// Перевіряє список доступних кольорових тем.
public class ThemeManagerTests
{
    [Fact]
    public void AvailableThemes_ContainSixDifferentNames()
    {
        Assert.Equal(6, ThemeManager.AvailableThemes.Count);
        Assert.Equal(6, ThemeManager.AvailableThemes.Distinct().Count());
    }

    [Fact]
    public void AvailableThemes_AllAreSupported()
    {
        foreach (string theme in ThemeManager.AvailableThemes)
            Assert.True(ThemeManager.IsSupportedTheme(theme));
    }

    [Fact]
    public void UnknownTheme_IsNotSupported()
    {
        Assert.False(ThemeManager.IsSupportedTheme("Неіснуюча"));
        Assert.False(ThemeManager.IsSupportedTheme(null));
    }
}
