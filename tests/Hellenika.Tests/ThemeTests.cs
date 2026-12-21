using Hellenika.Desktop.Wpf.Services;
using Xunit;
using ThemeMode = Hellenika.Desktop.Wpf.Services.ThemeMode;

namespace Hellenika.Tests;

/// <summary>Every theme must be readable, as in the Opsis.UI family audit.</summary>
public sealed class ThemeTests
{
    public static IEnumerable<object[]> Themes() => Enum.GetValues<ThemeMode>().Select(m => new object[] { m });

    [Theory]
    [MemberData(nameof(Themes))]
    public void TextIsReadableOnEverySurface(ThemeMode mode)
    {
        var p = ThemeManager.Palette(mode);
        foreach (var surface in new[] { p.Shell, p.Panel, p.PanelAlt, p.Hover, p.Selection })
            foreach (var text in new[] { p.Foreground, p.Muted, p.Accent })
                Assert.True(ThemeManager.Contrast(text, surface) >= 4.5, $"{mode}: {text} on {surface} is {ThemeManager.Contrast(text, surface):0.00}");
        Assert.True(ThemeManager.Contrast(p.ReaderText, p.Reader) >= 4.5, $"{mode}: reader text");
        Assert.True(ThemeManager.Contrast(p.OnAccent, p.AccentFill) >= 4.5, $"{mode}: text on accent is {ThemeManager.Contrast(p.OnAccent, p.AccentFill):0.00}");
    }

    [Theory]
    [MemberData(nameof(Themes))]
    public void KeyboardFocusColorsRemainDistinct(ThemeMode mode)
    {
        var p=ThemeManager.Palette(mode);
        var focus=ThemeManager.FocusOutline(mode);
        foreach(var surface in new[]{p.Shell,p.Panel,p.PanelAlt,p.Hover,p.Selection})
        {
            Assert.True(ThemeManager.Contrast(focus,surface)>=3.0);
            Assert.True(ThemeManager.Contrast(p.Foreground,surface)>=3.0);
        }
        Assert.True(ThemeManager.Contrast(p.OnAccent,p.AccentFill)>=3.0);
    }

    [Fact]
    public void EveryThemeHasItsOwnName() =>
        Assert.Equal(Enum.GetValues<ThemeMode>().Length, Enum.GetValues<ThemeMode>().Select(ThemeManager.NameOf).Distinct().Count());
}
