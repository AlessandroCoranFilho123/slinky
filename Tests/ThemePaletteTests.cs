using Slinky.Services;
using Xunit;

namespace Slinky.Tests
{
    /// <summary>
    /// ThemePalette.IsDark is the single source of truth for the Light/Dark split —
    /// it decides root RequestedTheme, title bar tints and dialog theming. Palette
    /// contrast itself is covered by ContrastCalculatorTests.
    /// </summary>
    public class ThemePaletteTests
    {
        [Theory]
        [InlineData(AppTheme.LightDefault, false)]
        [InlineData(AppTheme.LightYellowish, false)]
        [InlineData(AppTheme.DarkDefault, true)]
        [InlineData(AppTheme.DarkBluish, true)]
        [InlineData(AppTheme.DarkDracula, true)]
        public void IsDark_ClassifiesByLightDarkGroup(AppTheme theme, bool expected)
            => Assert.Equal(expected, ThemePalette.IsDark(theme));

        [Theory]
        [InlineData(AppTheme.LightDefault, 0xFF, 0xFF, 0xFF)]
        [InlineData(AppTheme.LightYellowish, 0xF4, 0xEC, 0xD8)]
        [InlineData(AppTheme.DarkDefault, 0x1E, 0x1E, 0x1E)]
        [InlineData(AppTheme.DarkBluish, 0x10, 0x26, 0x3B)]
        [InlineData(AppTheme.DarkDracula, 0x28, 0x2A, 0x36)]
        public void Background_ReturnsExactRgbPerTheme(AppTheme theme, byte r, byte g, byte b)
            => Assert.Equal((r, g, b), ThemePalette.Background(theme));

        [Theory]
        [InlineData(AppTheme.LightDefault, 0x1A, 0x1A, 0x1A)]
        [InlineData(AppTheme.LightYellowish, 0x4B, 0x36, 0x21)]
        [InlineData(AppTheme.DarkDefault, 0xD4, 0xD4, 0xD4)]
        [InlineData(AppTheme.DarkBluish, 0xDC, 0xE8, 0xF1)]
        [InlineData(AppTheme.DarkDracula, 0xF8, 0xF8, 0xF2)]
        public void Foreground_ReturnsExactRgbPerTheme(AppTheme theme, byte r, byte g, byte b)
            => Assert.Equal((r, g, b), ThemePalette.Foreground(theme));

        [Theory]
        [InlineData(AppTheme.LightDefault, 0xF3, 0xF3, 0xF3)]
        [InlineData(AppTheme.LightYellowish, 0xEA, 0xDF, 0xC3)]
        [InlineData(AppTheme.DarkDefault, 0x28, 0x28, 0x28)]
        [InlineData(AppTheme.DarkBluish, 0x16, 0x30, 0x48)]
        [InlineData(AppTheme.DarkDracula, 0x44, 0x47, 0x5A)]
        public void Surface_ReturnsExactRgbPerTheme(AppTheme theme, byte r, byte g, byte b)
            => Assert.Equal((r, g, b), ThemePalette.Surface(theme));

        [Theory]
        [InlineData(AppTheme.LightDefault, 0x00, 0x67, 0xC0)]
        [InlineData(AppTheme.LightYellowish, 0x8A, 0x5A, 0x1E)]
        [InlineData(AppTheme.DarkDefault, 0x4F, 0xC1, 0xFF)]
        [InlineData(AppTheme.DarkBluish, 0x64, 0xD2, 0xFF)]
        [InlineData(AppTheme.DarkDracula, 0xBD, 0x93, 0xF9)]
        public void Accent_ReturnsExactRgbPerTheme(AppTheme theme, byte r, byte g, byte b)
            => Assert.Equal((r, g, b), ThemePalette.Accent(theme));
    }
}
