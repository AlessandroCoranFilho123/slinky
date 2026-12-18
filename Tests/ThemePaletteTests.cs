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

        [Theory]
        [InlineData(AppTheme.LightDefault, 0xFF, 0xFF, 0xFF)]
        [InlineData(AppTheme.LightYellowish, 0xF4, 0xEC, 0xD8)]
        [InlineData(AppTheme.DarkDefault, 0x40, 0x40, 0x40)]
        [InlineData(AppTheme.DarkBluish, 0x26, 0x50, 0x6D)]
        [InlineData(AppTheme.DarkDracula, 0x5C, 0x56, 0x7A)]
        public void Hover_ReturnsExactRgbPerTheme(AppTheme theme, byte r, byte g, byte b)
            => Assert.Equal((r, g, b), ThemePalette.Hover(theme));

        [Theory]
        [InlineData(AppTheme.LightDefault, 0xCC, 0xCC, 0xCC)]
        [InlineData(AppTheme.LightYellowish, 0xD7, 0xC4, 0xA2)]
        [InlineData(AppTheme.DarkDefault, 0x1E, 0x1E, 0x1E)]
        [InlineData(AppTheme.DarkBluish, 0x10, 0x26, 0x3B)]
        [InlineData(AppTheme.DarkDracula, 0x28, 0x2A, 0x36)]
        public void Selection_ReturnsExactRgbPerTheme(AppTheme theme, byte r, byte g, byte b)
            => Assert.Equal((r, g, b), ThemePalette.Selection(theme));

        [Theory]
        [InlineData(AppTheme.LightDefault)]
        [InlineData(AppTheme.LightYellowish)]
        [InlineData(AppTheme.DarkDefault)]
        [InlineData(AppTheme.DarkBluish)]
        [InlineData(AppTheme.DarkDracula)]
        public void Selection_IsDarkerThanHover(AppTheme theme)
        {
            var selection = ThemePalette.Selection(theme);
            var hover = ThemePalette.Hover(theme);

            var lumSelection = ContrastCalculator.RelativeLuminance(selection.R, selection.G, selection.B);
            var lumHover = ContrastCalculator.RelativeLuminance(hover.R, hover.G, hover.B);

            Assert.True(lumSelection < lumHover,
                $"{theme}: Selection ({lumSelection:F3}) deve ser mais escura que Hover ({lumHover:F3})");
        }

        [Theory]
        [InlineData(AppTheme.LightDefault)]
        [InlineData(AppTheme.LightYellowish)]
        [InlineData(AppTheme.DarkDefault)]
        [InlineData(AppTheme.DarkBluish)]
        [InlineData(AppTheme.DarkDracula)]
        public void Selection_IsVisuallyDistinctFromSurfaceAndHover(AppTheme theme)
        {
            var selection = ThemePalette.Selection(theme);
            var surface = ThemePalette.Surface(theme);
            var hover = ThemePalette.Hover(theme);

            Assert.NotEqual(selection, surface);
            Assert.NotEqual(selection, hover);
            Assert.NotEqual(hover, surface);
        }

        [Theory]
        [InlineData(AppTheme.LightDefault)]
        [InlineData(AppTheme.LightYellowish)]
        [InlineData(AppTheme.DarkDefault)]
        [InlineData(AppTheme.DarkBluish)]
        [InlineData(AppTheme.DarkDracula)]
        public void CloseButtonHoverOverlay_IsVisibleOverHoverAndSelection(AppTheme theme)
        {
            var overlay = ThemePalette.CloseButtonHover(theme);
            foreach (var fill in new[] { ThemePalette.Hover(theme), ThemePalette.Selection(theme) })
            {
                var composited = ContrastCalculator.CompositeOver(overlay, fill, ThemePalette.CloseButtonHoverOpacity);
                var delta = Math.Max(
                    Math.Abs(composited.R - fill.R),
                    Math.Max(Math.Abs(composited.G - fill.G), Math.Abs(composited.B - fill.B)));

                Assert.True(delta >= 8, $"{theme}: overlay do \"x\" invisivel sobre ({fill.R},{fill.G},{fill.B}) — delta {delta}");
            }
        }
    }
}
